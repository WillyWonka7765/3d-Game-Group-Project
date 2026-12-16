using System.Collections;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Gives an EnemyAI a zombie body: raises the gun, flinches, falls over, and deals damage
/// at the moment the swing or shot lands in the animation (so attacks can be dodged).
/// EnemyAI still does all the thinking. It sets Speed, Attack and Die on the same Animator.
/// Sits on the model, next to the Animator. AttackHit and Shoot are called by the animation clips.
/// </summary>
[RequireComponent(typeof(Animator))]
public class ZombieBody : MonoBehaviour
{
    [Header("Claws")]
    [Tooltip("Damage each time a swing lands.")]
    [SerializeField] float swingDamage = 15f;
    [SerializeField] float swingReach = 2.3f;
    [SerializeField] float swingAngle = 70f;

    [Header("Gun (leave the bullet empty for no gun)")]
    [SerializeField] Bullet bulletPrefab;
    [SerializeField] Transform muzzle;
    [SerializeField] GameObject muzzleFlash;
    [SerializeField] float bulletDamage = 10f;
    [SerializeField] float bulletSpeed = 30f;
    [Tooltip("How far shots can stray, in degrees.")]
    [SerializeField] float spread = 3f;
    [SerializeField] int bulletsPerShot = 1;

    [Header("Reactions")]
    [SerializeField] float flinchCooldown = 0.8f;
    [SerializeField] Material deadEyes;
    [SerializeField] LayerMask ground = 1;

    /// <summary>How many zombies are up and about right now.</summary>
    public static int Alive { get; private set; }

    static readonly int AimId = Animator.StringToHash("Aim");
    static readonly int AttackId = Animator.StringToHash("Attack");
    static readonly int HitId = Animator.StringToHash("Hit");
    static readonly int DeathId = Animator.StringToHash("Death");
    const int FlinchLayer = 1;

    Animator animator;
    NavMeshAgent agent;
    Health health;
    Transform player;
    Health playerHealth;
    float nextFlinch;
    bool counted, settled;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetCount() => Alive = 0;

    void Awake()
    {
        animator = GetComponent<Animator>();
        agent = GetComponentInParent<NavMeshAgent>();
        health = GetComponentInParent<Health>();
        if (muzzleFlash != null) muzzleFlash.SetActive(false);
    }

    void Start()
    {
        GameObject p = GameObject.FindGameObjectWithTag("Player");
        if (p != null)
        {
            player = p.transform;
            playerHealth = p.GetComponent<Health>();
        }
        animator.SetInteger(DeathId, Random.Range(0, 2));
        animator.Play(0, 0, Random.value); // so a group doesn't move in step
    }

    void OnEnable()
    {
        health.Damaged += OnDamaged;
        health.Died += OnDied;
        Count(!health.IsDead);
    }

    void OnDisable()
    {
        health.Damaged -= OnDamaged;
        health.Died -= OnDied;
        Count(false);
    }

    void Count(bool alive)
    {
        if (alive == counted) return;
        counted = alive;
        Alive += alive ? 1 : -1;
    }

    void Update()
    {
        if (health.IsDead || !agent.enabled || !agent.isOnNavMesh) return;

        // EnemyAI only stops its agent while it is attacking
        bool attacking = agent.isStopped;
        animator.SetBool(AimId, attacking);
        if (!attacking) animator.ResetTrigger(AttackId);

        // Finish the swing before chasing again, instead of sliding along
        if (animator.GetCurrentAnimatorStateInfo(0).IsTag("Attack")) agent.velocity = Vector3.zero;
    }

    // The walkable surface can sit a little above the real ground, so keep the feet on the ground itself
    void LateUpdate()
    {
        if (health.IsDead) return;
        Vector3 root = transform.parent.position;
        if (!Physics.Raycast(root + Vector3.down * 0.4f, Vector3.down, out RaycastHit hit, 1.4f, ground, QueryTriggerInteraction.Ignore)) return;
        float target = hit.point.y - root.y;
        Vector3 local = transform.localPosition;
        local.y = settled ? Mathf.MoveTowards(local.y, target, 2f * Time.deltaTime) : target;
        transform.localPosition = local;
        settled = true;
    }

    /// <summary>Called by the claw animations when the swing lands.</summary>
    public void AttackHit()
    {
        if (health.IsDead || player == null || playerHealth.IsDead) return;
        Vector3 to = player.position - transform.position;
        if (Mathf.Abs(to.y) > 2f) return;
        to.y = 0f;
        if (to.magnitude > swingReach || Vector3.Angle(transform.forward, to) > swingAngle) return;
        playerHealth.TakeDamage(swingDamage, player.position + Vector3.up, health.gameObject);
    }

    /// <summary>Called by the shooting animations for every shot.</summary>
    public void Shoot()
    {
        if (health.IsDead || bulletPrefab == null || player == null || playerHealth.IsDead) return;
        Vector3 aim = (player.position + Vector3.up * 1.2f - muzzle.position).normalized;
        for (int i = 0; i < bulletsPerShot; i++)
        {
            Vector2 stray = Random.insideUnitCircle * spread;
            Vector3 dir = Quaternion.LookRotation(aim) * Quaternion.Euler(stray.x, stray.y, 0f) * Vector3.forward;
            Bullet bullet = Instantiate(bulletPrefab, muzzle.position, Quaternion.LookRotation(dir));
            bullet.damage = bulletDamage;
            bullet.owner = health.gameObject;
            bullet.GetComponent<Rigidbody>().linearVelocity = dir * bulletSpeed;
        }
        if (muzzleFlash != null) StartCoroutine(Flash());
    }

    IEnumerator Flash()
    {
        muzzleFlash.transform.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
        muzzleFlash.SetActive(true);
        yield return new WaitForSeconds(0.05f);
        muzzleFlash.SetActive(false);
    }

    void OnDamaged(GameObject source)
    {
        if (health.IsDead || Time.time < nextFlinch) return;
        nextFlinch = Time.time + flinchCooldown;
        animator.SetTrigger(HitId);
    }

    void OnDied()
    {
        Count(false);
        StopAllCoroutines();
        if (muzzleFlash != null) muzzleFlash.SetActive(false);
        animator.SetLayerWeight(FlinchLayer, 0f);
        if (deadEyes != null)
        {
            Renderer body = GetComponentInChildren<Renderer>();
            Material[] mats = body.sharedMaterials;
            mats[mats.Length - 1] = deadEyes;
            body.sharedMaterials = mats;
        }
        StartCoroutine(LieOnGround());
    }

    // Tip the body to match the slope, so it doesn't float or sink on a hill
    IEnumerator LieOnGround()
    {
        if (!Physics.Raycast(transform.position + Vector3.up, Vector3.down, out RaycastHit hit, 3f, ground, QueryTriggerInteraction.Ignore))
            yield break;
        Quaternion from = transform.rotation;
        Quaternion to = Quaternion.FromToRotation(Vector3.up, hit.normal) * from;
        Vector3 start = transform.position;
        for (float t = 0f; t < 1f; t += Time.deltaTime)
        {
            transform.SetPositionAndRotation(Vector3.Lerp(start, hit.point, t), Quaternion.Slerp(from, to, t));
            yield return null;
        }
        transform.SetPositionAndRotation(hit.point, to);
    }
}
