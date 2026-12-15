using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// NavMesh enemy: Patrol -> Chase -> Attack -> Search -> Patrol.
/// Hears noises (gunshots, grenades). Flashlight ON = seen from farther and any angle. Crouching = harder to see.
/// Melee by default; assign a Bullet Prefab + Fire Point to make it shoot instead.
/// </summary>
[RequireComponent(typeof(NavMeshAgent), typeof(Health))]
public class EnemyAI : MonoBehaviour
{
    enum State { Patrol, Chase, Attack, Search, Dead }

    [Header("Movement")]
    [Tooltip("Leave empty to wander around the spawn point.")]
    [SerializeField] Transform[] waypoints;
    [SerializeField] float wanderRadius = 15f;
    [SerializeField] float patrolSpeed = 1.5f;
    [SerializeField] float chaseSpeed = 4.5f;
    [SerializeField] float waitAtPoint = 2f;

    [Header("Senses")]
    [SerializeField] Transform eyes;
    [SerializeField] float sightRange = 14f;
    [SerializeField] float flashlightSightRange = 30f;
    [SerializeField] float crouchSightMultiplier = 0.6f;
    [SerializeField] float fieldOfView = 110f;
    [Tooltip("What blocks sight (terrain, trees). Exclude Player and Enemy layers.")]
    [SerializeField] LayerMask sightBlockers = 1;
    [SerializeField] float loseSightTime = 3f;
    [SerializeField] float searchDuration = 8f;

    [Header("Attack")]
    [Tooltip("~1.8 for melee, ~15 for ranged.")]
    [SerializeField] float attackRange = 1.8f;
    [SerializeField] float attackCooldown = 1.2f;
    [SerializeField] float meleeDamage = 15f;
    [Tooltip("Optional. Set both to make this a ranged enemy.")]
    [SerializeField] Bullet bulletPrefab;
    [SerializeField] Transform firePoint;
    [SerializeField] float bulletSpeed = 25f;
    [SerializeField] float shootSpread = 2f;

    [SerializeField] Animator animator; // optional: float "Speed", triggers "Attack", "Die"

    NavMeshAgent agent;
    Health health;
    Transform player;
    Health playerHealth;
    Flashlight playerLight;
    ThirdPersonController playerMove;

    State state;
    Vector3 spawnPoint, lastKnownPos;
    float lastSeenTime, waitTimer, searchEndTime, nextAttackTime;
    int waypointIndex;

    bool IsRanged => bulletPrefab != null && firePoint != null;

    void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        health = GetComponent<Health>();
        spawnPoint = transform.position;
    }

    void Start()
    {
        GameObject p = GameObject.FindGameObjectWithTag("Player");
        if (p == null) return;
        player = p.transform;
        playerHealth = p.GetComponent<Health>();
        playerLight = p.GetComponentInChildren<Flashlight>();
        playerMove = p.GetComponent<ThirdPersonController>();
        SetState(State.Patrol);
    }

    void OnEnable()
    {
        NoiseSystem.NoiseMade += OnNoise;
        health.Damaged += OnDamaged;
        health.Died += OnDied;
    }

    void OnDisable()
    {
        NoiseSystem.NoiseMade -= OnNoise;
        health.Damaged -= OnDamaged;
        health.Died -= OnDied;
    }

    void Update()
    {
        if (state == State.Dead || player == null) return;

        bool canSee = !playerHealth.IsDead && CanSeePlayer();
        if (canSee) { lastKnownPos = player.position; lastSeenTime = Time.time; }
        float dist = Vector3.Distance(transform.position, player.position);

        switch (state)
        {
            case State.Patrol:
            case State.Search:
                if (canSee) { SetState(State.Chase); break; }
                if (state == State.Search && Time.time > searchEndTime) { SetState(State.Patrol); break; }
                if (Arrived() && (waitTimer += Time.deltaTime) >= waitAtPoint) PickNextPoint();
                break;

            case State.Chase:
                if (playerHealth.IsDead) SetState(State.Patrol);
                else if (canSee && dist <= attackRange) SetState(State.Attack);
                else if (Time.time - lastSeenTime > loseSightTime) SetState(State.Search);
                else agent.SetDestination(lastKnownPos);
                break;

            case State.Attack:
                if (playerHealth.IsDead || dist > attackRange * 1.2f || (IsRanged && !canSee)) { SetState(State.Chase); break; }
                FacePlayer();
                if (Time.time >= nextAttackTime) Attack();
                break;
        }

        if (animator != null) animator.SetFloat("Speed", agent.velocity.magnitude);
    }

    void SetState(State next)
    {
        state = next;
        waitTimer = 0f;
        if (next == State.Dead) { agent.enabled = false; return; }

        agent.isStopped = next == State.Attack;
        agent.speed = next == State.Chase ? chaseSpeed : next == State.Search ? patrolSpeed * 1.5f : patrolSpeed;

        if (next == State.Search)
        {
            searchEndTime = Time.time + searchDuration;
            agent.SetDestination(lastKnownPos);
        }
        else if (next == State.Patrol) PickNextPoint();
    }

    // Patrol: next waypoint or random spot near spawn. Search: random spot near last known position.
    void PickNextPoint()
    {
        waitTimer = 0f;
        if (state == State.Patrol && waypoints.Length > 0)
        {
            agent.SetDestination(waypoints[waypointIndex].position);
            waypointIndex = (waypointIndex + 1) % waypoints.Length;
            return;
        }

        Vector3 center = state == State.Search ? lastKnownPos : spawnPoint;
        float radius = state == State.Search ? 6f : wanderRadius;
        Vector3 random = center + Random.insideUnitSphere * radius;
        if (NavMesh.SamplePosition(random, out NavMeshHit hit, radius, NavMesh.AllAreas))
            agent.SetDestination(hit.position);
    }

    void Attack()
    {
        nextAttackTime = Time.time + attackCooldown;
        if (animator != null) animator.SetTrigger("Attack");

        if (!IsRanged)
        {
            playerHealth.TakeDamage(meleeDamage, player.position, gameObject);
            return;
        }

        Vector3 dir = (player.position + Vector3.up * 1.2f - firePoint.position).normalized;
        dir = Quaternion.Euler(Random.Range(-shootSpread, shootSpread), Random.Range(-shootSpread, shootSpread), 0f) * dir;
        Bullet bullet = Instantiate(bulletPrefab, firePoint.position, Quaternion.LookRotation(dir));
        bullet.owner = gameObject;
        bullet.GetComponent<Rigidbody>().linearVelocity = dir * bulletSpeed;
    }

    bool CanSeePlayer()
    {
        Vector3 eyePos = eyes != null ? eyes.position : transform.position + Vector3.up * 1.6f;
        Vector3 toPlayer = player.position + Vector3.up * 1.2f - eyePos;
        float dist = toPlayer.magnitude;

        float range = playerMove != null && playerMove.IsCrouching ? sightRange * crouchSightMultiplier : sightRange;
        bool inCone = dist <= range && Vector3.Angle(transform.forward, toPlayer) <= fieldOfView * 0.5f;
        bool seesLight = playerLight != null && playerLight.IsOn && dist <= flashlightSightRange;

        return (inCone || seesLight) &&
               !Physics.Raycast(eyePos, toPlayer / dist, dist, sightBlockers, QueryTriggerInteraction.Ignore);
    }

    void OnNoise(Vector3 position, float radius, GameObject source)
    {
        if (state == State.Dead || state == State.Chase || state == State.Attack || source == gameObject) return;
        if (Vector3.Distance(transform.position, position) > radius) return;
        lastKnownPos = position;
        SetState(State.Search);
    }

    void OnDamaged(GameObject source)
    {
        if (state == State.Dead || state == State.Attack || player == null) return;
        lastKnownPos = player.position;
        lastSeenTime = Time.time;
        SetState(State.Chase);
    }

    void OnDied()
    {
        SetState(State.Dead);
        if (animator != null) animator.SetTrigger("Die");
        foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = false;
        Destroy(gameObject, 15f);
    }

    void FacePlayer()
    {
        Vector3 to = player.position - transform.position; to.y = 0f;
        if (to.sqrMagnitude > 0.001f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), 10f * Time.deltaTime);
    }

    bool Arrived() => !agent.pathPending && agent.remainingDistance <= agent.stoppingDistance + 0.2f;

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow; Gizmos.DrawWireSphere(transform.position, sightRange);
        Gizmos.color = Color.red;    Gizmos.DrawWireSphere(transform.position, attackRange);
    }
}