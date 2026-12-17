using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Slot-based inventory with stacking. Put on the player (and reuse for stashes later).
/// The player's also has two weapon and two equipment slots. A stack in one of those is "worn" and takes no backpack space.
/// </summary>
public class Inventory : MonoBehaviour
{
    [SerializeField] int slotCount = 20;
    [SerializeField] bool useBagUpgrades;
    [SerializeField] List<ItemStack> startingItems = new List<ItemStack>();

    const int WornSlots = 4;
    ItemStack[] slots; // the backpack, plus room for what is worn
    int Extra => useBagUpgrades ? WornSlots : 0;

    /// <summary>How much space the backpack has.</summary>
    public int SlotCount => slots.Length - Extra;
    /// <summary>How many stacks GetSlot can be asked for, worn ones included.</summary>
    public int StackCount => slots.Length;
    public int FreeSlots => Mathf.Max(0, SlotCount - UsedSlots);
    /// <summary>Set by the Hotbar: would this go straight into a free slot there? Without it (at home) the first things you carry are worn.</summary>
    public Func<ItemData, bool> WearsNext;
    public int UsedSlots
    {
        get
        {
            int used = 0;
            foreach (ItemStack stack in slots)
                if (!stack.IsEmpty && !stack.worn) used += stack.item.SlotCost;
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
        slots = new ItemStack[useBagUpgrades ? RaidProgress.Capacity + WornSlots : slotCount];
        for (int i = 0; i < slots.Length; i++) slots[i] = new ItemStack();
        if (useBagUpgrades)
        {
            // The backpack you packed at home. In a raid it is yours to lose.
            foreach (ItemStack s in HomeSave.LoadPack()) Add(s.item, s.amount);
            if (SafeHouse.Current == null) HomeSave.RiskPack();
        }
        foreach (ItemStack s in startingItems)
            if (!s.IsEmpty) Add(s.item, s.amount);
#if UNITY_EDITOR
        // Local Play Mode loadout. UserSettings is ignored by Git.
        if (useBagUpgrades && SafeHouse.Current == null && System.IO.File.Exists("UserSettings/TestWeapons.flag"))
        {
            ItemData rifle = UnityEditor.AssetDatabase.LoadAssetAtPath<ItemData>("Assets/Items/Rifle.asset");
            if (rifle != null && Count(rifle) == 0) Add(rifle, 1);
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

    /// <summary>Replaces everything, without the pickup messages (loading a save).</summary>
    public void SetContents(IEnumerable<ItemStack> items)
    {
        notify = false;
        foreach (ItemStack s in slots) s.Clear();
        foreach (ItemStack s in items) Add(s.item, s.amount);
        notify = true;
        Notify();
    }

    /// <summary>Makes room for more slots, keeping what is inside.</summary>
    public void Resize(int count)
    {
        int old = slots.Length;
        if (count <= SlotCount) return;
        Array.Resize(ref slots, count + Extra);
        for (int i = old; i < slots.Length; i++) slots[i] = new ItemStack();
        Notify();
    }

    /// <summary>Would all of it go in?</summary>
    public bool Fits(ItemData item, int amount)
    {
        foreach (ItemStack s in slots)
            if (s.item == item) amount -= item.maxStack - s.amount;
        int stacks = FreeSlots / item.SlotCost + (WouldWear(item) ? 1 : 0);
        return amount <= stacks * item.maxStack;
    }

    // ---- Worn: in a weapon or equipment slot ----

    bool IsWorn(ItemData item) => Array.Exists(slots, s => s.worn && s.item == item);

    bool WouldWear(ItemData item)
    {
        if (!useBagUpgrades || !Hotbar.Fits(item) || IsWorn(item)) return false;
        if (WearsNext != null) return WearsNext(item);
        int same = 0;
        foreach (ItemStack s in slots) if (s.worn && s.item.type == ItemType.Gun == (item.type == ItemType.Gun)) same++;
        return same < WornSlots / 2;
    }

    /// <summary>The worn stack of this item, or -1.</summary>
    public int WornIndex(ItemData item) => Array.FindIndex(slots, s => s.worn && s.item == item);

    /// <summary>The worn stack for a slot of the Hotbar when there is no Hotbar (at home), or -1.</summary>
    public int WornIndex(int hotbarSlot)
    {
        bool gun = hotbarSlot < Hotbar.Melee;
        int skip = gun ? hotbarSlot : hotbarSlot - Hotbar.Melee - 1;
        return Array.FindIndex(slots, s => s.worn && s.item.type == ItemType.Gun == gun && skip-- == 0);
    }

    /// <summary>The Hotbar says what is in its slots. One stack of each is worn, the rest stays in the backpack.</summary>
    public void Wear(Func<ItemData, bool> inSlot)
    {
        foreach (ItemStack s in slots) if (s.worn && !inSlot(s.item)) s.worn = false;
        foreach (ItemStack s in slots) if (!s.IsEmpty && !IsWorn(s.item) && inSlot(s.item)) WearFullest(s.item);
    }

    void WearFullest(ItemData item)
    {
        ItemStack best = null;
        foreach (ItemStack s in slots) if (s.item == item && (best == null || s.amount > best.amount)) best = s;
        best.worn = true;
    }

    void Notify()
    {
        // Nobody to arrange the slots at home, so they fill up by themselves
        if (WearsNext == null) foreach (ItemStack s in slots) if (!s.IsEmpty && WouldWear(s.item)) WearFullest(s.item);
        Changed?.Invoke();
    }

    /// <summary>Adds items, filling existing stacks first. Returns how many did NOT fit.</summary>
    public int Add(ItemData item, int amount)
    {
        if (item == null || amount <= 0) return amount;
        int start = amount;

        // Top up existing stacks, the worn one first
        foreach (bool worn in new[] { true, false })
            foreach (ItemStack s in slots)
            {
                if (amount == 0) break;
                if (s.item != item || s.worn != worn || s.amount >= item.maxStack) continue;
                int add = Mathf.Min(amount, item.maxStack - s.amount);
                s.amount += add;
                amount -= add;
            }

        // A stack pays its space cost once. Topping up still works in a full bag.
        // One that goes straight into a weapon or equipment slot costs nothing.
        int free = FreeSlots;
        foreach (ItemStack s in slots)
        {
            if (amount == 0) break;
            if (!s.IsEmpty) continue;
            bool wear = WouldWear(item);
            if (!wear && free < item.SlotCost) break;
            if (wear) s.worn = true; else free -= item.SlotCost;
            int add = Mathf.Min(amount, item.maxStack);
            s.item = item;
            s.amount = add;
            amount -= add;
        }

        if (amount != start) Notify();
        if (notify && amount != start) ItemAdded?.Invoke(item, start - amount);
        if (notify && amount > 0) InventoryFull?.Invoke(item);
        return amount;
    }

    /// <summary>Removes up to <paramref name="amount"/>. Returns how many were actually removed.</summary>
    public int Remove(ItemData item, int amount)
    {
        if (item == null || amount <= 0) return 0;
        int removed = 0;

        // Take from the last stacks first so the first stacks stay full, and from the worn one last of all
        foreach (bool worn in new[] { false, true })
            for (int i = slots.Length - 1; i >= 0 && removed < amount; i--)
            {
                ItemStack s = slots[i];
                if (s.item != item || s.worn != worn) continue;
                int take = Mathf.Min(amount - removed, s.amount);
                s.amount -= take;
                removed += take;
                if (s.amount <= 0) s.Clear();
            }

        if (removed > 0) Notify();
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
        Notify();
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
        Notify();
    }

    /// <summary>The last place with something in it.</summary>
    public int LastUsed => Array.FindLastIndex(slots, s => !s.IsEmpty);

    /// <summary>Puts this stack behind all the others.</summary>
    public void MoveToEnd(int index)
    {
        int last = LastUsed;
        if (index < 0 || index >= last) return;
        ItemStack moved = slots[index];
        Array.Copy(slots, index + 1, slots, index, last - index);
        slots[last] = moved;
        Notify();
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
        Notify();
    }
}
