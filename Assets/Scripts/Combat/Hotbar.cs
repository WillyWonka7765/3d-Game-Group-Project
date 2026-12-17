using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// The five slots at the bottom of the screen: two guns (1, 2), the machete (3) and two kinds of equipment (4, 5).
/// Picking a slot only takes the thing in your hand. Clicking then shoots, swings, throws or heals.
/// What is in a slot takes no space in the backpack. Only spare stacks do.
/// Slots fill up by themselves with what you pick up. On the backpack screen you drag things in and out of them.
/// </summary>
[DefaultExecutionOrder(160)] // after GunBelt knows its guns
public class Hotbar : MonoBehaviour
{
    public const int Melee = 2, Count = 5;

    [SerializeField] GunBelt belt;
    [SerializeField] Machete machete;

    public static Hotbar Current { get; private set; }
    /// <summary>Something other than a gun is in the hand, so right click uses it and doesn't aim.</summary>
    public static bool HoldingItem => Current != null && !Current.OnGun;

    readonly int[] guns = { -1, -1 };
    readonly ItemData[] gear = new ItemData[2];
    readonly HashSet<ItemData> putAway = new HashSet<ItemData>(); // taken out of a slot on purpose, so don't fill it in again
    Inventory bag;
    PlayerInputReader input;
    ItemUser user;
    GrenadeThrower thrower;
    Weapon weapon;
    Health health;
    int lastGear;
    bool wasUsing;
    float readyAt;

    public int Selected { get; private set; } = Melee;
    public bool OnGun => Selected < Melee;
    /// <summary>Slots or what is in them changed.</summary>
    public event Action Changed;

    bool Using => input.FireHeld || input.AimHeld;
    static bool IsGear(ItemData item) => item.type == ItemType.Grenade || item.type == ItemType.Medical;
    public static bool Fits(ItemData item) => item != null && (item.type == ItemType.Gun || IsGear(item));
    public static bool Takes(ItemData item, int slot) => Fits(item) && slot >= 0 && slot < Count && slot != Melee && item.type == ItemType.Gun == slot < Melee;

    public bool IsEmpty(int slot) => slot < Melee ? guns[slot] < 0 : slot > Melee && gear[slot - 3] == null;
    public Sprite Icon(int slot) => IsEmpty(slot) ? null : slot < Melee ? belt.Icon(guns[slot]) : slot == Melee ? machete.Icon : gear[slot - 3].icon;
    public string NameOf(int slot) => IsEmpty(slot) ? "Empty" : slot < Melee ? belt.NameOf(guns[slot]) : slot == Melee ? "Machete" : gear[slot - 3].displayName;
    /// <summary>How many are left, for equipment.</summary>
    public int Amount(int slot) => slot > Melee && !IsEmpty(slot) ? bag.Count(gear[slot - 3]) : 0;
    /// <summary>How many are in the slot itself, without the spare ones in the backpack.</summary>
    public int AmountInSlot(int slot)
    {
        int worn = bag.WornIndex(ItemAt(slot));
        return worn < 0 ? 0 : bag.GetSlot(worn).amount;
    }
    public string AmmoText(int slot) => slot < Melee && !IsEmpty(slot) ? belt.AmmoText(guns[slot]) : "";
    public ItemData ItemAt(int slot) => IsEmpty(slot) || slot == Melee ? null : slot < Melee ? belt.ItemOf(guns[slot]) : gear[slot - 3];
    /// <summary>The slot this item is in, or -1.</summary>
    public int SlotOf(ItemData item)
    {
        for (int i = 0; i < Count; i++) if (item != null && ItemAt(i) == item) return i;
        return -1;
    }
    public bool IsHeal(int slot) => slot > Melee && !IsEmpty(slot) && gear[slot - 3].type == ItemType.Medical;

    void Awake()
    {
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player == null) { enabled = false; return; }
        Current = this;
        bag = player.GetComponent<Inventory>();
        input = player.GetComponent<PlayerInputReader>();
        user = player.GetComponent<ItemUser>();
        thrower = player.GetComponent<GrenadeThrower>();
        health = player.GetComponent<Health>();
        weapon = FindAnyObjectByType<Weapon>();
    }

    void Start()
    {
        bag.WearsNext = WearsNext;
        bag.Changed += Fill;
        bag.ItemAdded += OnAdded;
        input.MeleePressed += TakeMachete;
        input.GrenadePressed += TakeGrenade;
        input.HealPressed += TakeHeal;
        Fill();
        Selected = guns[0] >= 0 ? 0 : guns[1] >= 0 ? 1 : Melee;
        if (OnGun) belt.Take(guns[Selected]); else belt.Hide();
        Tell();
    }

    void OnDestroy()
    {
        if (Current == this) Current = null;
        if (bag != null) { bag.Changed -= Fill; bag.ItemAdded -= OnAdded; }
        if (input == null) return;
        input.MeleePressed -= TakeMachete;
        input.GrenadePressed -= TakeGrenade;
        input.HealPressed -= TakeHeal;
    }

    // ---------------------------------------------------------------- what is in the slots

    void Fill()
    {
        for (int i = 0; i < guns.Length; i++) if (guns[i] >= 0 && !belt.Has(guns[i])) guns[i] = -1;
        for (int i = 0; i < gear.Length; i++) if (gear[i] != null && bag.Count(gear[i]) == 0) gear[i] = null;
        putAway.RemoveWhere(i => bag.Count(i) == 0);
        foreach (ItemStack s in bag.Slots)
        {
            if (s.IsEmpty || putAway.Contains(s.item)) continue;
            if (s.item.type == ItemType.Gun) PutInFree(belt.IndexOf(s.item));
            else if (IsGear(s.item) && Array.IndexOf(gear, s.item) < 0)
            {
                int free = Array.IndexOf(gear, null);
                if (free >= 0) gear[free] = s.item;
            }
        }
        FreePistol();
        if (IsEmpty(Selected)) Selected = Fallback;
        Tell();
    }

    void Tell()
    {
        bag.Wear(i => SlotOf(i) >= 0);
        Changed?.Invoke();
    }

    // The same choice Fill makes, so a full backpack doesn't stop you from filling an empty slot
    bool WearsNext(ItemData item)
    {
        if (putAway.Contains(item)) return false;
        if (SlotOf(item) >= 0) return true;
        return item.type == ItemType.Gun ? belt.IndexOf(item) >= 0 && Array.IndexOf(guns, -1) >= 0 : Array.IndexOf(gear, null) >= 0;
    }

    // It is not in the bag
    void FreePistol()
    {
        for (int g = 0; g < belt.Count; g++) if (belt.Has(g) && bag.Count(belt.ItemOf(g)) == 0) PutInFree(g);
    }

    void OnAdded(ItemData item, int amount)
    {
        if (item.type == ItemType.Gun && Array.IndexOf(guns, belt.IndexOf(item)) < 0) Notice.Show("Both weapon slots are full. Equip it from your backpack.");
    }

    void PutInFree(int gun)
    {
        if (gun < 0 || Array.IndexOf(guns, gun) >= 0) return;
        int free = Array.IndexOf(guns, -1);
        if (free >= 0) guns[free] = gun;
    }

    int Fallback => guns[0] >= 0 ? 0 : guns[1] >= 0 ? 1 : Melee;

    /// <summary>Puts something from the backpack in a slot and takes it in the hand. Without a slot it picks one itself.</summary>
    public bool Equip(ItemData item, int slot = -1)
    {
        if (!Fits(item)) return false;
        if (slot < 0) slot = BestSlot(item);
        if (!Assign(item, slot)) return false;
        Select(slot);
        return true;
    }

    // Where it already is, else an empty one, else the one used last
    public int BestSlot(ItemData item)
    {
        int now = SlotOf(item);
        if (now >= 0) return now;
        int first = item.type == ItemType.Gun ? 0 : Melee + 1;
        for (int i = first; i < first + 2; i++) if (IsEmpty(i)) return i;
        return item.type == ItemType.Gun ? OnGun ? Selected : 0 : lastGear + 3;
    }

    /// <summary>Puts something from the backpack in a slot. What was in there goes in the backpack.</summary>
    public bool Assign(ItemData item, int slot)
    {
        if (!Takes(item, slot) || bag.Count(item) == 0) return false;
        int now = SlotOf(item);
        if (now == slot) return true;
        if (now >= 0) return Trade(now, slot);
        ItemData before = ItemAt(slot);
        if (slot < Melee)
        {
            int gun = belt.IndexOf(item);
            if (gun < 0) return false;
            guns[slot] = gun;
        }
        else gear[slot - 3] = item;
        putAway.Remove(item);
        if (before != null && bag.Count(before) > 0) putAway.Add(before);
        FreePistol();
        if (slot == Selected) LetGo();
        Tell();
        return true;
    }

    /// <summary>Two slots of the same kind trade places. What you hold stays in the hand.</summary>
    public bool Trade(int a, int b)
    {
        if (a == b || a == Melee || b == Melee || a < Melee != b < Melee) return false;
        if (a < Melee) (guns[a], guns[b]) = (guns[b], guns[a]);
        else (gear[a - 3], gear[b - 3]) = (gear[b - 3], gear[a - 3]);
        Selected = Selected == a ? b : Selected == b ? a : Selected;
        Changed?.Invoke();
        return true;
    }

    /// <summary>Empties a slot. The item goes in the backpack and nothing else takes its place.</summary>
    public bool PutAway(int slot)
    {
        ItemData item = ItemAt(slot);
        if (item == null) return false;
        if (bag.Count(item) == 0) { Notice.Show("The free pistol stays with you. Drag another gun on to it to swap."); return false; }
        if (bag.FreeSlots < item.SlotCost) { Notice.Show("Your backpack is full."); return false; }
        foreach (ItemStack s in bag.Slots) if (!s.IsEmpty && Fits(s.item) && SlotOf(s.item) < 0) putAway.Add(s.item);
        putAway.Add(item);
        if (slot < Melee) guns[slot] = -1; else gear[slot - 3] = null;
        FreePistol();
        if (slot == Selected) { LetGo(); if (IsEmpty(slot)) Selected = Fallback; }
        Tell();
        return true;
    }

    void LetGo()
    {
        if (weapon.IsReloading) weapon.CancelReload();
        if (HandMoves.Instance != null) HandMoves.Instance.StopHealing();
    }

    // ---------------------------------------------------------------- picking a slot

    void TakeMachete() => Select(Melee);
    void TakeGrenade() => TakeGear(ItemType.Grenade, "You have no grenades.");
    void TakeHeal() => TakeGear(ItemType.Medical, "You have nothing to heal with.");

    void TakeGear(ItemType type, string none)
    {
        for (int i = 0; i < gear.Length; i++) if (gear[i] != null && gear[i].type == type) { Select(i + 3); return; }
        foreach (ItemStack s in bag.Slots) if (!s.IsEmpty && s.item.type == type) { Equip(s.item); return; }
        Notice.Show(none);
    }

    public void Select(int slot)
    {
        if (IsEmpty(slot)) { Notice.Show("That slot is empty."); return; }
        if (slot == Selected) return;
        Selected = slot;
        if (slot > Melee) lastGear = slot - 3;
        LetGo();
        Changed?.Invoke();
    }

    void Update()
    {
        Keyboard kb = Keyboard.current;
        if (kb != null && input.GameplayEnabled && weapon.isActiveAndEnabled)
            for (int i = 0; i < Count; i++)
                if (kb[Key.Digit1 + i].wasPressedThisFrame) Select(i);

        bool press = Using && !wasUsing;
        wasUsing = Using;
        // Climbing and swimming take the gun themselves. Give them a moment to hand it back
        if (!weapon.isActiveAndEnabled) { readyAt = Time.time + 0.5f; return; }
        HandMoves hands = HandMoves.Instance;
        if (hands == null || !hands.isActiveAndEnabled || hands.Busy || weapon.IsReloading || Time.time < readyAt) return;
        if (InHand(hands)) { if (press && !OnGun) Use(); }
        else TakeOut(hands);
    }

    bool InHand(HandMoves hands) =>
        OnGun ? hands.Holding == HandMoves.Carry.Gun && belt.Armed && belt.Current == guns[Selected]
        : Selected == Melee ? hands.Has(HandMoves.Carry.Machete, null)
        : hands.Has(HandMoves.Carry.Item, gear[Selected - 3]);

    void TakeOut(HandMoves hands)
    {
        if (!OnGun) hands.TakeOut(Selected == Melee ? HandMoves.Carry.Machete : HandMoves.Carry.Item, Selected == Melee ? null : gear[Selected - 3]);
        else if (hands.Holding == HandMoves.Carry.Gun && belt.Armed) belt.Switch(guns[Selected]);
        else
        {
            int gun = guns[Selected];
            hands.TakeOutGun(gun == GunBelt.Pistol, () => belt.Take(gun));
        }
    }

    void Use()
    {
        if (Selected == Melee) { machete.Swing(() => Using && Selected == Melee); return; }
        ItemData item = gear[Selected - 3];
        if (item.type == ItemType.Grenade) thrower.Begin();
        else if (health.Current >= health.Max) Notice.Show("You are not hurt.");
        else HandMoves.Instance.Heal(item, () => user.Use(item));
    }
}
