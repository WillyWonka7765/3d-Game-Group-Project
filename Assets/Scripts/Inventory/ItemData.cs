using System;
using UnityEngine;

public enum ItemType { Ammo, Grenade, Medical, Battery, Valuable, Misc, Key, Gun }

/// <summary>
/// One asset per item type. Create with: Right-click in Project > Create > Extraction > Item.
/// </summary>
[CreateAssetMenu(menuName = "Extraction/Item", fileName = "NewItem")]
public class ItemData : ScriptableObject
{
    public string displayName = "New Item";
    [TextArea] public string description;
    public Sprite icon;
    public ItemType type = ItemType.Misc;
    [Min(1)] public int maxStack = 1;
    [SerializeField, Min(1)] int slotsPerStack = 1;
    public int SlotCost => Mathf.Max(1, slotsPerStack);
    public string SizeHint => SlotCost > 1 ? $"  ({SlotCost} slots)" : "";

    [Tooltip("Currency value when sold/extracted.")]
    public int value = 10;

    [Tooltip("Medical: HP healed. Battery: seconds of flashlight added.")]
    public float effectAmount;

    [Tooltip("Prefab spawned when dropped. Needs a collider on the Interactable layer.")]
    public GameObject worldPrefab;

    public Rarity rarity;
}

[Serializable]
public class ItemStack
{
    public ItemData item;
    public int amount;
    /// <summary>In a weapon or equipment slot, so it takes no space in the backpack.</summary>
    [NonSerialized] public bool worn;

    public ItemStack() { }
    public ItemStack(ItemData item, int amount) { this.item = item; this.amount = amount; }

    public bool IsEmpty => item == null || amount <= 0;
    public void Clear() { item = null; amount = 0; worn = false; }
}
