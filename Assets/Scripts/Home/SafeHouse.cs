using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// The lookout you come home to between raids. Keeps the backpack and stash saved,
/// buys, sells and crafts, and starts the next raid.
/// </summary>
[DefaultExecutionOrder(-200)] // before the backpack loads, so it knows it is at home
public class SafeHouse : MonoBehaviour
{
    public const string ScenePath = "Assets/Scenes/SafeHouse.unity";

    [Serializable]
    public class Offer
    {
        public ItemData item;
        [Min(1)] public int amount = 1;
        [Min(1)] public int price = 50;
    }

    [Serializable]
    public class Recipe
    {
        public ItemData makes;
        [Min(1)] public int amount = 1;
        public ItemStack[] needs = new ItemStack[0];
    }

    [SerializeField] string raidScene = "DarkForest_Map";
    [SerializeField] Inventory pack;
    [SerializeField] Inventory stash;
    [SerializeField] PlayerInputReader input;
    [SerializeField] HomeScreen screen;
    [SerializeField] PauseScreen pause;
    [Tooltip("What the pilot sells.")]
    [SerializeField] List<Offer> offers = new List<Offer>();
    [Tooltip("What the workbench can make.")]
    [SerializeField] List<Recipe> recipes = new List<Recipe>();
    [Tooltip("Comes with the free pistol and machete.")]
    [SerializeField] List<ItemStack> basics = new List<ItemStack>();

    bool leaving;

    /// <summary>Null during a raid.</summary>
    public static SafeHouse Current { get; private set; }
    public Inventory Pack => pack;
    public Inventory Stash => stash;
    public IReadOnlyList<Offer> Offers => offers;
    public IReadOnlyList<Recipe> Recipes => recipes;

    void Awake() => Current = this;

    void OnDestroy()
    {
        if (Current == this) Current = null;
        pack.Changed -= Save;
        stash.Changed -= Save;
    }

    IEnumerator Start()
    {
        Time.timeScale = 1f;
        HomeSave.LoadStash(stash);
        pack.Changed += Save;
        stash.Changed += Save;
        HomeSave.TakeBack(pack, stash);
        StartCoroutine(screen.Fade(1f, 0f, 1.2f));
        yield return null; // after the pause screen has written its own objective
        if (pause != null) pause.SetObjective("Get ready", "Then head out through the door");
    }

    void Save()
    {
        if (leaving) return;
        HomeSave.SavePack(pack);
        HomeSave.SaveStash(stash);
    }

    public void Use(HomeStation.Kind station)
    {
        if (leaving) return;
        HomeSave.TakeBack(pack, stash); // there may be room now
        screen.Open(station);
    }

    /// <summary>Moves one stack, or as much of it as fits. Returns false if nothing did.</summary>
    public static bool Move(Inventory from, int slot, Inventory to)
    {
        ItemStack s = from.GetSlot(slot);
        if (s.IsEmpty) return false;
        int moved = s.amount - to.Add(s.item, s.amount);
        if (moved > 0) from.RemoveFromSlot(slot, moved);
        return moved > 0;
    }

    public bool Buy(Offer offer)
    {
        if (!pack.Fits(offer.item, offer.amount) || !RaidProgress.Spend(offer.price)) return false;
        pack.Add(offer.item, offer.amount);
        return true;
    }

    /// <summary>How many you own, in the backpack and the stash together.</summary>
    public int Owned(ItemData item) => pack.Count(item) + stash.Count(item);

    public bool CanMake(Recipe recipe) => Array.TrueForAll(recipe.needs, n => Owned(n.item) >= n.amount);

    /// <summary>Makes it from what you own. It goes in the backpack, or the stash when the backpack is full.</summary>
    public bool Craft(Recipe recipe)
    {
        if (!CanMake(recipe)) return false;
        Inventory into = pack.Fits(recipe.makes, recipe.amount) ? pack : stash;
        if (!into.Fits(recipe.makes, recipe.amount)) return false;
        foreach (ItemStack need in recipe.needs)
        {
            int left = need.amount - stash.Remove(need.item, need.amount);
            pack.Remove(need.item, left);
        }
        into.Add(recipe.makes, recipe.amount);
        return true;
    }

    /// <summary>Sells one stack from the backpack or stash. Returns what it earned.</summary>
    public int Sell(Inventory from, int slot)
    {
        ItemStack sold = from.RemoveFromSlot(slot, from.GetSlot(slot).amount);
        if (sold.IsEmpty) return 0;
        int value = sold.item.value * sold.amount;
        RaidProgress.Deposit(value);
        return value;
    }

    /// <summary>Sells cash, watches, gold and so on from both the backpack and the stash.</summary>
    public int SellValuables()
    {
        int total = ValuablesWorth();
        if (total == 0) return 0;
        foreach (Inventory inventory in new[] { pack, stash })
            for (int i = 0; i < inventory.StackCount; i++)
            {
                ItemStack s = inventory.GetSlot(i);
                if (!s.IsEmpty && s.item.type == ItemType.Valuable) inventory.RemoveFromSlot(i, s.amount);
            }
        RaidProgress.Deposit(total);
        return total;
    }

    public int ValuablesWorth()
    {
        int total = 0;
        foreach (Inventory inventory in new[] { pack, stash })
            foreach (ItemStack s in inventory.Slots)
                if (!s.IsEmpty && s.item.type == ItemType.Valuable) total += s.item.value * s.amount;
        return total;
    }

    /// <summary>Buys the next backpack and makes the one you are wearing bigger straight away.</summary>
    public bool BuyBackpack()
    {
        if (!RaidProgress.BuyUpgrade()) return false;
        pack.Resize(RaidProgress.Capacity);
        return true;
    }

    /// <summary>Anything left lying on the floor goes into the stash, so dropping it can't lose it.</summary>
    public void Tidy()
    {
        foreach (ItemPickup left in FindObjectsByType<ItemPickup>(FindObjectsInactive.Exclude)) left.PutIn(stash);
    }

    public bool HasGun
    {
        get
        {
            foreach (ItemStack s in pack.Slots) if (!s.IsEmpty && s.item.type == ItemType.Gun) return true;
            return false;
        }
    }

    /// <summary>Into the forest with your own backpack, or with the free loadout while your own things stay here.</summary>
    public void SetOut(bool free)
    {
        if (leaving) return;
        if (!Application.CanStreamedLevelBeLoaded(raidScene))
        {
            Debug.LogError($"SafeHouse: add '{raidScene}' to the scene list in File > Build Profiles.", this);
            return;
        }
        StartCoroutine(Leave(free));
    }

    IEnumerator Leave(bool free)
    {
        if (free)
        {
            HomeSave.LeaveAtHome(pack);
            foreach (ItemStack s in basics)
                if (!s.IsEmpty) pack.Add(s.item, s.amount);
        }
        HomeSave.ChooseLoadout(free);
        Save();
        leaving = true;
        input.SetGameplayEnabled(false);
        Cursor.visible = false;
        yield return screen.Fade(0f, 1f, 0.8f);
        RaidIntro.FromHome = true;
        SceneManager.LoadScene(raidScene);
    }
}
