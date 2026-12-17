using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Serialization;

/// <summary>
/// Keeps 2-3 spawn points on the NavMesh in a ring around the player and spawns enemies from them.
/// Points move when the player gets too close, too far, or after a while, so spawns follow the player.
/// Waits a grace period, then spawns faster and keeps more enemies alive as time passes.
/// </summary>
[DisallowMultipleComponent]
public class EnemySpawner : MonoBehaviour
{
    [Tooltip("A zombie prefab or a RandomZombie placeholder. Must have a NavMeshAgent.")]
    [SerializeField] GameObject enemyPrefab;
    [Tooltip("Leave empty to find the object tagged Player.")]
    [SerializeField] Transform player;

    [Header("Spawn points")]
    [SerializeField, Range(1, 5)] int minPoints = 2;
    [SerializeField, Range(1, 5)] int maxPoints = 3;
    [SerializeField] float minRadius = 20f;
    [SerializeField] float maxRadius = 40f;
    [SerializeField] float minPointSpacing = 10f;
    [Tooltip("Seconds before a point moves somewhere new, even if still in range.")]
    [SerializeField] float pointLifetime = 45f;
    [Tooltip("Never place or use a point the camera can see.")]
    [SerializeField] bool avoidCameraView = true;

    [Header("Spawning")]
    [Tooltip("Seconds after the level starts before the first enemy spawns.")]
    [SerializeField, Min(0f)] float gracePeriod = 20f;
    [Tooltip("Seconds between spawns right after the grace period.")]
    [FormerlySerializedAs("spawnInterval")]
    [SerializeField, Min(0.1f)] float startInterval = 6f;
    [Tooltip("Seconds between spawns once fully ramped up.")]
    [SerializeField, Min(0.1f)] float endInterval = 2f;
    [Tooltip("Most living enemies at once right after the grace period.")]
    [FormerlySerializedAs("maxAlive")]
    [SerializeField, Min(1)] int startMaxAlive = 3;
    [Tooltip("Most living enemies at once when fully ramped up.")]
    [SerializeField, Min(1)] int endMaxAlive = 10;
    [Tooltip("Seconds (after the grace period) to go from the start values to the end values.")]
    [SerializeField, Min(1f)] float rampDuration = 300f;
    [Tooltip("Enemies left this far behind are removed so new ones can spawn near the player.")]
    [SerializeField] float despawnDistance = 70f;

    class SpawnPoint
    {
        public Vector3 position;
        public bool valid;
        public float expires;
    }

    readonly List<SpawnPoint> points = new List<SpawnPoint>();
    readonly List<GameObject> spawned = new List<GameObject>();
    NavMeshPath path; // created in Start: Unity doesn't allow it in a field initializer
    NavMeshQueryFilter filter;
    float baseOffset, nextSpawnTime, startTime;
    int nextPoint;
    Camera cam;

    public int AliveCount => spawned.Count;

    /// <summary>0 during the grace period, rising to 1 after Ramp Duration.</summary>
    public float Difficulty01 => Mathf.Clamp01((Time.time - startTime - gracePeriod) / rampDuration);
    float CurrentInterval => Mathf.Lerp(startInterval, endInterval, Difficulty01);
    int CurrentMaxAlive => Mathf.RoundToInt(Mathf.Lerp(startMaxAlive, endMaxAlive, Difficulty01));

    void Start()
    {
        if (player == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) player = p.transform;
        }
        cam = Camera.main;
        path = new NavMeshPath();

        if (player == null || enemyPrefab == null || !enemyPrefab.TryGetComponent(out NavMeshAgent agent))
        {
            Debug.LogWarning($"{name}: needs a Player (tagged 'Player') and an Enemy Prefab with a NavMeshAgent. Spawner disabled.", this);
            enabled = false;
            return;
        }

        filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
        baseOffset = agent.baseOffset;

        int count = Random.Range(minPoints, Mathf.Max(minPoints, maxPoints) + 1);
        for (int i = 0; i < count; i++)
        {
            var sp = new SpawnPoint();
            points.Add(sp);
            Relocate(sp);
        }
        startTime = Time.time;
        nextSpawnTime = startTime + gracePeriod;
    }

    void Update()
    {
        // Move points that expired or ended up too close / too far; retry failed ones every second
        foreach (SpawnPoint sp in points)
        {
            bool expired = Time.time > sp.expires;
            float d = FlatDistance(sp.position, player.position);
            bool needsMove = sp.valid ? expired || d < minRadius * 0.5f || d > maxRadius * 1.5f : expired;
            if (needsMove) Relocate(sp);
        }

        if (Time.time < nextSpawnTime) return;
        nextSpawnTime = Time.time + CurrentInterval;

        CleanUp();
        if (spawned.Count >= CurrentMaxAlive) return;

        // Take turns between points, skipping ones that are invalid or on screen
        for (int i = 0; i < points.Count; i++)
        {
            int index = (nextPoint + i) % points.Count;
            SpawnPoint sp = points[index];
            if (!sp.valid || (avoidCameraView && InView(sp.position))) continue;

            nextPoint = (index + 1) % points.Count;
            Spawn(sp.position);
            return;
        }
    }

    void Relocate(SpawnPoint sp)
    {
        bool playerOnMesh = NavMesh.SamplePosition(player.position, out NavMeshHit playerHit, 3f, filter);

        for (int attempt = 0; attempt < 15; attempt++)
        {
            Vector2 dir = Random.insideUnitCircle.normalized;
            Vector3 guess = player.position + new Vector3(dir.x, 0f, dir.y) * Random.Range(minRadius, maxRadius);

            if (!NavMesh.SamplePosition(guess, out NavMeshHit hit, 4f, filter)) continue;
            if (FlatDistance(hit.position, player.position) < minRadius) continue;
            if (avoidCameraView && InView(hit.position)) continue;
            if (TooCloseToOtherPoints(hit.position, sp)) continue;

            // Must be able to walk to the player (no spawning on a cut-off island)
            if (playerOnMesh &&
                (!NavMesh.CalculatePath(hit.position, playerHit.position, filter, path) ||
                 path.status != NavMeshPathStatus.PathComplete)) continue;

            sp.position = hit.position;
            sp.valid = true;
            sp.expires = Time.time + pointLifetime;
            return;
        }

        sp.valid = false;
        sp.expires = Time.time + 1f; // try again in a second
    }

    void Spawn(Vector3 position)
    {
        Vector3 toPlayer = player.position - position; toPlayer.y = 0f;
        Quaternion facing = toPlayer.sqrMagnitude > 0.01f ? Quaternion.LookRotation(toPlayer) : Quaternion.identity;

        GameObject enemy = Instantiate(enemyPrefab, position + Vector3.up * baseOffset, facing);

        // A RandomZombie placeholder deletes itself and spawns the real zombie: track that one instead
        if (enemy.TryGetComponent(out RandomZombie random)) enemy = random.Result;
        if (enemy != null) spawned.Add(enemy);
    }

    void CleanUp()
    {
        // Forget destroyed or dead enemies; remove living ones left far behind (and off screen)
        for (int i = spawned.Count - 1; i >= 0; i--)
        {
            GameObject e = spawned[i];
            if (e == null || (e.TryGetComponent(out Health h) && h.IsDead))
            {
                spawned.RemoveAt(i);
            }
            else if (FlatDistance(e.transform.position, player.position) > despawnDistance && !InView(e.transform.position))
            {
                Destroy(e);
                spawned.RemoveAt(i);
            }
        }
    }

    bool TooCloseToOtherPoints(Vector3 position, SpawnPoint self)
    {
        foreach (SpawnPoint other in points)
            if (other != self && other.valid && FlatDistance(position, other.position) < minPointSpacing)
                return true;
        return false;
    }

    bool InView(Vector3 position)
    {
        if (cam == null) return false;
        Vector3 vp = cam.WorldToViewportPoint(position + Vector3.up);
        return vp.z > 0f && vp.x > -0.1f && vp.x < 1.1f && vp.y > -0.1f && vp.y < 1.1f;
    }

    static float FlatDistance(Vector3 a, Vector3 b)
    {
        a.y = 0f; b.y = 0f;
        return Vector3.Distance(a, b);
    }

    void OnDrawGizmosSelected()
    {
        Transform center = player != null ? player : transform;
        Gizmos.color = new Color(1f, 0.5f, 0f, 0.5f);
        Gizmos.DrawWireSphere(center.position, minRadius);
        Gizmos.DrawWireSphere(center.position, maxRadius);

        Gizmos.color = Color.red;
        foreach (SpawnPoint sp in points)
            if (sp.valid) Gizmos.DrawWireCube(sp.position + Vector3.up, new Vector3(1f, 2f, 1f));
    }
}