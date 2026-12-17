using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Saves what is in the backpack and the stash between raids.
/// The backpack is wiped from the save once a raid starts, so only escaping brings it home.
/// </summary>
public static class HomeSave
{
    const string PackKey = "DarkForest.Pack";
    const string StashKey = "DarkForest.Stash";
    const string LeftKey = "DarkForest.LeftHome";
    const string FreeKey = "DarkForest.FreeLoadout";

    /// <summary>This raid was started with the free pistol. Also when you start the raid scene by itself.</summary>
    public static bool FreeLoadout { get; private set; } = true;
    public static void ChooseLoadout(bool free) => PlayerPrefs.SetInt(FreeKey, free ? 1 : 0);

    [Serializable] class Entry { public string item; public int amount; }
    [Serializable] class Box { public List<Entry> items = new List<Entry>(); }

    public static void SaveStash(Inventory stash) => Save(StashKey, stash, true);
    public static void LoadStash(Inventory stash) => stash.SetContents(Load(StashKey));

    public static void SavePack(Inventory bag) => Save(PackKey, bag, true);
    public static List<ItemStack> LoadPack() => Load(PackKey);

    /// <summary>Escaped: everything carried comes home, except keys. Their locks reset every raid.</summary>
    public static void BringHome(Inventory bag) => Save(PackKey, bag, false);

    /// <summary>Deletes all progress: money, backpack, stash and upgrades. Settings stay.</summary>
    public static void StartOver()
    {
        foreach (string key in new[] { PackKey, StashKey, LeftKey, FreeKey }) PlayerPrefs.DeleteKey(key);
        RaidProgress.StartOver();
        GearUpgrades.StartOver();
        RaidIntro.StartOver();
        PlayerPrefs.Save();
    }

    /// <summary>A raid has started: what you carry now is at risk.</summary>
    public static void RiskPack()
    {
        FreeLoadout = PlayerPrefs.GetInt(FreeKey, 1) == 1;
        PlayerPrefs.DeleteKey(FreeKey);
        PlayerPrefs.DeleteKey(PackKey);
        PlayerPrefs.Save();
    }

    /// <summary>Going with the free loadout: what is in the backpack stays at home.</summary>
    public static void LeaveAtHome(Inventory bag)
    {
        var all = new List<ItemStack>(Load(LeftKey));
        foreach (ItemStack s in WornFirst(bag)) if (!s.IsEmpty) all.Add(new ItemStack(s.item, s.amount));
        Write(LeftKey, all);
        bag.SetContents(new List<ItemStack>());
    }

    /// <summary>Back home: it goes in the backpack again, or in the stash. What fits in neither waits for the next time.</summary>
    public static void TakeBack(Inventory bag, Inventory stash)
    {
        List<ItemStack> all = Load(LeftKey);
        if (all.Count == 0) return;
        foreach (ItemStack s in all)
        {
            s.amount = bag.Add(s.item, s.amount);
            if (s.amount > 0) s.amount = stash.Add(s.item, s.amount);
        }
        all.RemoveAll(s => s.IsEmpty);
        Write(LeftKey, all);
    }

    // Loading fills the weapon and equipment slots with what comes first
    static IEnumerable<ItemStack> WornFirst(Inventory bag) => bag.Slots.OrderByDescending(s => s.worn);

    static void Write(string key, List<ItemStack> items)
    {
        var box = new Box();
        foreach (ItemStack s in items) box.items.Add(new Entry { item = s.item.name, amount = s.amount });
        PlayerPrefs.SetString(key, JsonUtility.ToJson(box));
        PlayerPrefs.Save();
    }

    static void Save(string key, Inventory from, bool keepKeys)
    {
        var box = new Box();
        foreach (ItemStack s in WornFirst(from))
            if (!s.IsEmpty && (keepKeys || s.item.type != ItemType.Key))
                box.items.Add(new Entry { item = s.item.name, amount = s.amount });
        PlayerPrefs.SetString(key, JsonUtility.ToJson(box));
        PlayerPrefs.Save();
    }

    static List<ItemStack> Load(string key)
    {
        var found = new List<ItemStack>();
        string json = PlayerPrefs.GetString(key, "");
        if (json == "") return found;
        foreach (Entry e in JsonUtility.FromJson<Box>(json).items)
        {
            ItemData item = ItemCatalog.Find(e.item);
            if (item != null) found.Add(new ItemStack(item, e.amount));
            else Debug.LogWarning($"Saved item '{e.item}' is missing from Resources/ItemCatalog.");
        }
        return found;
    }
}
