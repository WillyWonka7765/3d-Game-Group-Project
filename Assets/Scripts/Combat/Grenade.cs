using System.Collections.Generic;
using UnityEngine;

/// <summary>Put on a grenade prefab with a Rigidbody and a collider.</summary>
[RequireComponent(typeof(Rigidbody))]
public class Grenade : MonoBehaviour
{
    [SerializeField] float fuseTime = 3f;
    [SerializeField] float radius = 6f;
    [SerializeField] float maxDamage = 120f;
    [SerializeField] float explosionForce = 12f;
    [SerializeField] float noiseRadius = 60f;
    [SerializeField] GameObject explosionVfx;

    public GameObject Owner { get; set; }
    /// <summary>Seconds left. Less than normal when it was held for a while first.</summary>
    public float Fuse { get => fuseTime; set => fuseTime = value; }

    void Start() => Invoke(nameof(Explode), fuseTime);

    void Explode()
    {
        Vector3 center = transform.position;
        var alreadyHit = new HashSet<IDamageable>();

        foreach (Collider col in Physics.OverlapSphere(center, radius, ~0, QueryTriggerInteraction.Ignore))
        {
            float dist = Vector3.Distance(center, col.ClosestPoint(center));
            float falloff = 1f - Mathf.Clamp01(dist / radius);

            IDamageable target = col.GetComponentInParent<IDamageable>();
            if (target != null && alreadyHit.Add(target))
                target.TakeDamage(maxDamage * falloff, center, Owner);

            if (col.attachedRigidbody != null && col.attachedRigidbody != GetComponent<Rigidbody>())
                col.attachedRigidbody.AddExplosionForce(explosionForce, center, radius, 0.5f, ForceMode.Impulse);
        }

        if (explosionVfx != null) Destroy(Instantiate(explosionVfx, center, Quaternion.identity), 4f);
        NoiseSystem.Emit(center, noiseRadius, Owner);
        Destroy(gameObject);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.4f, 0f, 0.4f);
        Gizmos.DrawWireSphere(transform.position, radius);
    }
}
