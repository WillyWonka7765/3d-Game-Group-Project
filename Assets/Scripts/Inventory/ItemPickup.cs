using UnityEngine;

/// <summary>An item lying in the world. Press E to pick up (partial pickup if inventory is nearly full).</summary>
public class ItemPickup : MonoBehaviour, IInteractable
{
    [SerializeField] ItemData item;
    [SerializeField, Min(1)] int amount = 1;

    public void Init(ItemData newItem, int newAmount)
    {
        item = newItem;
        amount = newAmount;
    }

    public string GetPrompt() =>
        item == null ? null : $"[E] Pick up {item.rarity.Paint(item.displayName)}{(amount > 1 ? " x" + amount : "")}{item.SizeHint}";

    public void Interact(Interactor interactor)
    {
        int leftover = interactor.Inventory.Add(item, amount);
        if (leftover <= 0) Destroy(gameObject);
        else amount = leftover; // inventory full: keep the rest on the ground
    }

    /// <summary>Moves it into a container, such as the stash at home.</summary>
    public void PutIn(Inventory box)
    {
        amount = box.Add(item, amount);
        if (amount <= 0) Destroy(gameObject);
    }

    /// <summary>Spawns a pickup in the world (used for dropping and enemy loot).</summary>
    public static ItemPickup Spawn(ItemData item, int amount, Vector3 position)
    {
        if (item == null || item.worldPrefab == null)
        {
            Debug.LogWarning($"Can't drop {item?.displayName}: no World Prefab set on the ItemData.");
            return null;
        }

        GameObject go = Instantiate(item.worldPrefab, position, Quaternion.identity);
        if (!go.TryGetComponent(out ItemPickup pickup)) pickup = go.AddComponent<ItemPickup>();
        pickup.Init(item, amount);
        return pickup;
    }
}
