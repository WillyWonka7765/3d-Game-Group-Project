using UnityEngine;

/// <summary>
/// On the player. Uses consumables (medkits, batteries). H = quick-heal with the first medical item.
/// </summary>
public class ItemUser : MonoBehaviour
{
    [SerializeField] PlayerInputReader input;
    [SerializeField] Inventory inventory;
    [SerializeField] Health health;
    [SerializeField] Flashlight flashlight;

    void OnEnable()  => input.HealPressed += QuickHeal;
    void OnDisable() => input.HealPressed -= QuickHeal;

    void QuickHeal()
    {
        ItemData med = BestMedical();
        if (med == null) return;
        if (HandMoves.Instance == null) { Use(med); return; }
        if (health != null && health.Current < health.Max) HandMoves.Instance.Heal(med, () => Use(med));
    }

    // The smallest one that heals you fully, or the biggest you have. Saves trauma kits for bad wounds.
    ItemData BestMedical()
    {
        float missing = health != null ? health.Max - health.Current : 0f;
        ItemData best = null;
        foreach (ItemStack s in inventory.Slots)
        {
            if (s.IsEmpty || s.item.type != ItemType.Medical) continue;
            bool enough = s.item.effectAmount >= missing;
            if (best == null || (enough ? best.effectAmount < missing || s.item.effectAmount < best.effectAmount
                                        : s.item.effectAmount > best.effectAmount && best.effectAmount < missing)) best = s.item;
        }
        return best;
    }

    /// <summary>Returns true if the item was consumed.</summary>
    public bool Use(ItemData item)
    {
        if (item == null || inventory.Count(item) == 0) return false;

        bool used = false;
        switch (item.type)
        {
            case ItemType.Medical:
                used = health != null && health.Heal(item.effectAmount);
                break;
            case ItemType.Battery:
                if (flashlight != null) { flashlight.AddBattery(item.effectAmount); used = true; }
                break;
        }

        if (used) inventory.Remove(item, 1);
        return used;
    }
}
