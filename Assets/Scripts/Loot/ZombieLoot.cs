using UnityEngine;

/// <summary>Some zombies carry one thing, and it fits who they were. Evac attackers carry nothing.</summary>
[RequireComponent(typeof(Health))]
public class ZombieLoot : MonoBehaviour
{
    [SerializeField] LootTable table;
    [Tooltip("How often it carries something. Never more than one item.")]
    [SerializeField, Range(0f, 1f)] float chance = 0.3f;
    [Tooltip("Seconds before something nobody picked up disappears.")]
    [SerializeField] float lifetime = 180f;

    Health health;

    void Awake() => health = GetComponent<Health>();
    void OnEnable() => health.Died += Drop;
    void OnDisable() => health.Died -= Drop;

    void Drop()
    {
        if (table == null || Random.value > chance) return;
        EvacHoldout evac = FindAnyObjectByType<EvacHoldout>();
        if (evac != null && evac.State != EvacHoldout.Phase.Waiting) return;

        ItemStack s = table.Roll();
        if (s.IsEmpty) return;
        ItemPickup drop = ItemPickup.Spawn(s.item, s.amount, transform.position + transform.right * 0.6f + Vector3.up * 0.5f);
        if (drop != null) Destroy(drop.gameObject, lifetime);
    }
}
