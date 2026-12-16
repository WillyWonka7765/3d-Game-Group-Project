using System;
using UnityEngine;

/// <summary>
/// Turns into one random zombie from the list as soon as it appears.
/// Works anywhere an enemy prefab is expected, such as the EnemySpawner.
/// </summary>
public class RandomZombie : MonoBehaviour
{
    [Serializable]
    public struct Option
    {
        public GameObject prefab;
        [Tooltip("Higher = more common.")]
        public float chance;
    }

    [SerializeField] Option[] options;
    [Tooltip("Map-wide limit: nothing appears while this many zombies are already alive. 0 = no limit.")]
    [SerializeField] int maxAlive = 12;

    /// <summary>The zombie this placeholder turned into (null if the map-wide limit was reached).</summary>
    public GameObject Result { get; private set; }

    void Awake()
    {
        Destroy(gameObject);
        if (maxAlive > 0 && ZombieBody.Alive >= maxAlive) return;

        float total = 0f;
        foreach (Option o in options) total += o.chance;
        float roll = UnityEngine.Random.value * total;
        foreach (Option o in options)
        {
            roll -= o.chance;
            if (roll > 0f) continue;
            Result = Instantiate(o.prefab, transform.position, transform.rotation);
            return;
        }
    }
}