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
        ItemData med = inventory.FindFirstOfType(ItemType.Medical);
        if (med != null) Use(med);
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
