using UnityEngine;
using UnityEngine.AI;

[DisallowMultipleComponent]
public class EnemySpawner : MonoBehaviour
{
    [SerializeField] private GameObject enemyPrefab;
    [SerializeField, Min(0.1f)] private float spawnInterval = 4f;

    private float nextSpawnTime;
    private bool warnedAboutNavMesh;

    private void Update()
    {
        if (Time.time < nextSpawnTime)
            return;

        if (enemyPrefab == null)
        {
            enabled = false;
            return;
        }

        NavMeshAgent agent = enemyPrefab.GetComponent<NavMeshAgent>();
        var filter = new NavMeshQueryFilter
        {
            agentTypeID = agent.agentTypeID,
            areaMask = agent.areaMask
        };

        if (!NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 2f, filter))
        {

            warnedAboutNavMesh = true;
            nextSpawnTime = Time.time + 1f;
            return;
        }

        warnedAboutNavMesh = false;
        Vector3 position = hit.position + Vector3.up * agent.baseOffset;
        Instantiate(enemyPrefab, position, transform.rotation);
        nextSpawnTime = Time.time + spawnInterval;
    }
}