using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Slot-based inventory with stacking. Put on the player (and reuse for stashes later).
/// </summary>
public class Inventory : MonoBehaviour
{
    [SerializeField] int slotCount = 20;
    [SerializeField] bool useBagUpgrades;
    [SerializeField] List<ItemStack> startingItems = new List<ItemStack>();

    ItemStack[] slots;

    public int SlotCount => slots.Length;
    public int UsedSlots
    {
        get
        {
            int used = 0;
            foreach (ItemStack stack in slots)
                if (!stack.IsEmpty) used += stack.item.SlotCost;
            return used;
        }
    }
    public IReadOnlyList<ItemStack> Slots => slots;
    public event Action Changed;
    public event Action<ItemData, int> ItemAdded;
    public event Action<ItemData> InventoryFull;
    bool notify;

    void Awake()
    {
        slots = new ItemStack[useBagUpgrades ? RaidProgress.Capacity : slotCount];
        for (int i = 0; i < slots.Length; i++) slots[i] = new ItemStack();
        foreach (ItemStack s in startingItems)
            if (!s.IsEmpty) Add(s.item, s.amount);
#if UNITY_EDITOR
        // Local Play Mode loadout. UserSettings is ignored by Git.
        if (useBagUpgrades && System.IO.File.Exists("UserSettings/TestWeapons.flag"))
        {
            AddTestGun("Assets/Guns/Pistol.asset");
            AddTestGun("Assets/Guns/Shotgun.asset");
        }
#endif
        notify = true;
    }

#if UNITY_EDITOR
    void AddTestGun(string path)
    {
        GunData gun = UnityEditor.AssetDatabase.LoadAssetAtPath<GunData>(path);
        if (gun == null) return;
        if (Count(gun.item) == 0) Add(gun.item, 1);
        // GunBelt starts each magazine full. Only the remaining rounds go in the bag.
        int spare = 20 - gun.magazineSize - Count(gun.ammo);
        if (spare > 0) Add(gun.ammo, spare);
    }
#endif

    public ItemStack GetSlot(int index) => slots[index];

    /// <summary>Adds items, filling existing stacks first. Returns how many did NOT fit.</summary>
    public int Add(ItemData item, int amount)
    {
        if (item == null || amount <= 0) return amount;
        int start = amount;

        // Top up existing stacks
        foreach (ItemStack s in slots)
        {
            if (amount == 0) break;
            if (s.item != item || s.amount >= item.maxStack) continue;
            int add = Mathf.Min(amount, item.maxStack - s.amount);
            s.amount += add;
            amount -= add;
        }

        // A stack pays its space cost once. Topping up still works in a full bag.
        int free = SlotCount - UsedSlots;
        foreach (ItemStack s in slots)
        {
            if (amount == 0 || free < item.SlotCost) break;
            if (!s.IsEmpty) continue;
            free -= item.SlotCost;
            int add = Mathf.Min(amount, item.maxStack);
            s.item = item;
            s.amount = add;
            amount -= add;
        }

        if (amount != start) Changed?.Invoke();
        if (notify && amount != start) ItemAdded?.Invoke(item, start - amount);
        if (notify && amount > 0) InventoryFull?.Invoke(item);
        return amount;
    }

    /// <summary>Removes up to <paramref name="amount"/>. Returns how many were actually removed.</summary>
    public int Remove(ItemData item, int amount)
    {
        if (item == null || amount <= 0) return 0;
        int removed = 0;

        // Take from the last stacks first so the first stacks stay full
        for (int i = slots.Length - 1; i >= 0 && removed < amount; i--)
        {
            ItemStack s = slots[i];
            if (s.item != item) continue;
            int take = Mathf.Min(amount - removed, s.amount);
            s.amount -= take;
            removed += take;
            if (s.amount <= 0) s.Clear();
        }

        if (removed > 0) Changed?.Invoke();
        return removed;
    }

    /// <summary>Takes items out of one slot (for dropping). Returns what was taken.</summary>
    public ItemStack RemoveFromSlot(int index, int amount)
    {
        ItemStack s = slots[index];
        if (s.IsEmpty) return new ItemStack();
        int take = Mathf.Min(amount, s.amount);
        var taken = new ItemStack(s.item, take);
        s.amount -= take;
        if (s.amount <= 0) s.Clear();
        Changed?.Invoke();
        return taken;
    }

    public int Count(ItemData item)
    {
        int total = 0;
        foreach (ItemStack s in slots)
            if (s.item == item) total += s.amount;
        return total;
    }

    public ItemData FindFirstOfType(ItemType type)
    {
        foreach (ItemStack s in slots)
            if (!s.IsEmpty && s.item.type == type) return s.item;
        return null;
    }

    public void Swap(int a, int b)
    {
        if (a == b) return;
        (slots[a], slots[b]) = (slots[b], slots[a]);
        Changed?.Invoke();
    }

    /// <summary>Total currency value of everything carried (use at extraction).</summary>
    public int TotalValue()
    {
        int total = 0;
        foreach (ItemStack s in slots)
            if (!s.IsEmpty) total += s.item.value * s.amount;
        return total;
    }

    /// <summary>Wipe everything (e.g. on death in an extraction shooter).</summary>
    public void ClearAll()
    {
        foreach (ItemStack s in slots) s.Clear();
        Changed?.Invoke();
    }
}
