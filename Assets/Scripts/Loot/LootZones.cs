using System;
using UnityEngine;

/// <summary>Decides which loot table a container uses from where it stands. Dangerous places hold better loot.</summary>
public class LootZones : MonoBehaviour
{
    [Serializable]
    public struct Zone
    {
        public string name;
        public Vector3 center;
        public float radius;
        public LootTable table;
    }

    [Tooltip("Used anywhere outside the zones.")]
    [SerializeField] LootTable everywhereElse;
    [Tooltip("Where zones overlap, the smallest one wins.")]
    [SerializeField] Zone[] zones;

    public LootTable TableAt(Vector3 position)
    {
        LootTable best = everywhereElse;
        float smallest = float.MaxValue;
        foreach (Zone z in zones)
        {
            Vector3 d = position - z.center; d.y = 0f;
            if (d.magnitude > z.radius || z.radius >= smallest) continue;
            smallest = z.radius;
            best = z.table;
        }
        return best;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.8f, 0.2f);
        if (zones != null) foreach (Zone z in zones) Gizmos.DrawWireSphere(z.center, z.radius);
    }
}
