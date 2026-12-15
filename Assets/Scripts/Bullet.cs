using UnityEngine;

public class Bullet : MonoBehaviour
{
    public float damage = 10f;
    public float lifetime = 5f;
    [HideInInspector] public GameObject owner;

    void Start() => Destroy(gameObject, lifetime);

    void OnTriggerEnter(Collider other)
    {
        if (other.isTrigger) return;
        if (owner != null && other.transform.root == owner.transform.root) return; // don't hit the shooter

        other.GetComponentInParent<IDamageable>()?.TakeDamage(damage, transform.position, owner);
        Destroy(gameObject); // also destroys on walls/trees
    }
}
