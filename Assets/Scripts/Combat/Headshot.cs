using UnityEngine;

/// <summary>
/// Shots that hit this collider deal damage times Damage Multiplier.
/// </summary>
[RequireComponent(typeof(Collider))]
public class Headshot : MonoBehaviour
{
    [Tooltip("2 = double damage")]
     public float damageMultiplier = 1.5f;
}