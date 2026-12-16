using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Marks a box of water deep enough to swim in. The top of the box is the water surface.
/// It is not a collider, so it never gets in the way of shots, the camera or picking things up.
/// </summary>
public class WaterArea : MonoBehaviour
{
    [SerializeField] Vector3 size = new Vector3(10f, 4f, 10f);

    static readonly List<WaterArea> all = new List<WaterArea>();

    void OnEnable() => all.Add(this);
    void OnDisable() => all.Remove(this);

    /// <summary>How far below the surface a point is (0 when it isn't in any water).</summary>
    public static float DepthAt(Vector3 point)
    {
        foreach (WaterArea water in all)
        {
            Vector3 p = point - water.transform.position;
            if (p.y < 0f && p.y > -water.size.y &&
                Mathf.Abs(p.x) < water.size.x * 0.5f && Mathf.Abs(p.z) < water.size.z * 0.5f) return -p.y;
        }
        return 0f;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.2f, 0.6f, 1f, 0.5f);
        Gizmos.DrawWireCube(transform.position + Vector3.down * size.y * 0.5f, size);
    }
}
