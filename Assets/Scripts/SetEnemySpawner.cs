using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// A spawner placed at a specific spot for difficulty spikes.
/// When the player walks within Trigger Radius, it releases a burst of enemies around this spot
/// and alerts them to the player. Can fire once, or again after a cooldown.
/// </summary>
public class FixedEnemySpawner : MonoBehaviour
{
    [Tooltip("A zombie prefab or a RandomZombie placeholder. Must have a NavMeshAgent.")]
    [SerializeField] GameObject enemyPrefab;
    [Tooltip("Leave empty to find the object tagged Player.")]
    [SerializeField] Transform player;

    [Header("Trigger")]
    [Tooltip("The spike starts when the player comes this close.")]
    [SerializeField] float triggerRadius = 25f;
    [Tooltip("Only trigger once per game. Off = can trigger again after the cooldown.")]
    [SerializeField] bool triggerOnce = true;
    [SerializeField] float cooldown = 120f;

    [Header("Burst")]
    [SerializeField, Min(1)] int burstCount = 6;
    [Tooltip("Seconds between each enemy in the burst, so they pour out instead of popping in together.")]
    [SerializeField, Min(0f)] float timeBetweenSpawns = 0.5f;
    [Tooltip("Enemies appear in a ring around the spawner, between Inner Radius and Spread.")]
    [SerializeField] float spread = 12f;
    [Tooltip("No enemy appears closer than this to the spawner's center.")]
    [SerializeField] float innerRadius = 4f;
    [Tooltip("Enemies in the same burst keep at least this far apart.")]
    [SerializeField] float minSpacing = 3f;
    [Tooltip("Most living enemies from this spawner at once.")]
    [SerializeField, Min(1)] int maxAlive = 8;
    [Tooltip("Send the spawned enemies toward the player right away (uses the noise system).")]
    [SerializeField] bool alertToPlayer = true;

    readonly List<GameObject> spawned = new List<GameObject>();
    NavMeshQueryFilter filter;
    float baseOffset, readyTime;
    bool used, bursting;

    public int AliveCount => spawned.Count;

    void Start()
    {
        if (player == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) player = p.transform;
        }

        if (player == null || enemyPrefab == null || !enemyPrefab.TryGetComponent(out NavMeshAgent agent))
        {
            enabled = false;
            return;
        }

        filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
        baseOffset = agent.baseOffset;
    }

    void Update()
    {
        if (bursting || used || Time.time < readyTime) return;

        Vector3 offset = player.position - transform.position; offset.y = 0f;
        if (offset.magnitude <= triggerRadius) StartCoroutine(Burst());
    }

    IEnumerator Burst()
    {
        bursting = true;
        spawned.RemoveAll(e => e == null || (e.TryGetComponent(out Health h) && h.IsDead));

        // Each enemy gets its own slice of the circle, so the burst surrounds the spot instead of bunching up
        float startAngle = Random.Range(0f, 360f);
        var placed = new List<Vector3>();

        for (int i = 0; i < burstCount && spawned.Count < maxAlive; i++)
        {
            SpawnOne(startAngle + i * 360f / burstCount, 360f / burstCount, placed);
            if (timeBetweenSpawns > 0f) yield return new WaitForSeconds(timeBetweenSpawns);
        }

        if (alertToPlayer)
            NoiseSystem.Emit(player.position, triggerRadius + spread + 10f, gameObject);

        bursting = false;
        if (triggerOnce) used = true;
        else readyTime = Time.time + cooldown;
    }

    void SpawnOne(float angle, float slice, List<Vector3> placed)
    {
        for (int attempt = 0; attempt < 12; attempt++)
        {
            // Random spot inside this enemy's slice of the ring (widen to the whole circle after a few misses)
            float a = (angle + Random.Range(-0.4f, 0.4f) * (attempt < 6 ? slice : 360f)) * Mathf.Deg2Rad;
            float d = Random.Range(Mathf.Min(innerRadius, spread), spread);
            Vector3 guess = transform.position + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * d;
            if (!NavMesh.SamplePosition(guess, out NavMeshHit hit, 3f, filter)) continue;
            if (TooClose(hit.position, placed)) continue;
            placed.Add(hit.position);

            Vector3 toPlayer = player.position - hit.position; toPlayer.y = 0f;
            Quaternion facing = toPlayer.sqrMagnitude > 0.01f ? Quaternion.LookRotation(toPlayer) : transform.rotation;

            GameObject enemy = Instantiate(enemyPrefab, hit.position + Vector3.up * baseOffset, facing);

            // A RandomZombie placeholder deletes itself and spawns the real zombie: track that one instead
            if (enemy.TryGetComponent(out RandomZombie random)) enemy = random.Result;
            if (enemy != null) spawned.Add(enemy);
            return;
        }
    }

    bool TooClose(Vector3 position, List<Vector3> placed)
    {
        foreach (Vector3 other in placed)
            if (Vector3.Distance(position, other) < minSpacing) return true;
        return false;
    }

    void OnDrawGizmos()
    {
        Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.6f);
        Gizmos.DrawWireSphere(transform.position, spread);
        Gizmos.DrawWireSphere(transform.position, innerRadius);
        Gizmos.color = new Color(1f, 0.8f, 0f, 0.35f);
        Gizmos.DrawWireSphere(transform.position, triggerRadius);
    }
}