using UnityEngine;

public enum Gear { Machete, Pistol, Rifle, Shotgun }

/// <summary>Weapon upgrades bought from the pilot. They belong to you, not to the weapon, so dying never costs you one.</summary>
public static class GearUpgrades
{
    static readonly int[][] prices =
    {
        new[] { 250, 700, 1500 },   // machete
        new[] { 400, 1000, 2200 },  // pistol
        new[] { 900, 2000, 4000 },  // rifle
        new[] { 700, 1600, 3200 },  // shotgun
    };

    static string Name(Gear gear) => "DarkForest.Gear." + gear;
    public static int MaxLevel(Gear gear) => prices[(int)gear].Length;
    public static int Level(Gear gear) => Mathf.Clamp(PlayerPrefs.GetInt(Name(gear)), 0, MaxLevel(gear));
    /// <summary>0 when there is nothing left to buy.</summary>
    public static int Price(Gear gear) => Level(gear) < MaxLevel(gear) ? prices[(int)gear][Level(gear)] : 0;

    static float DamageStep(Gear gear) => gear == Gear.Machete ? 0.3f : 0.15f;
    public static float Damage(Gear gear) => 1f + DamageStep(gear) * Level(gear);
    public static float Reload(Gear gear) => 1f - 0.1f * Level(gear);

    public static string Describe(Gear gear) => gear == Gear.Machete
        ? "Each level cuts 30% deeper."
        : "Each level hits 15% harder and reloads 10% faster.";

    public static bool Buy(Gear gear)
    {
        int price = Price(gear);
        if (price == 0 || !RaidProgress.Spend(price)) return false;
        PlayerPrefs.SetInt(Name(gear), Level(gear) + 1);
        PlayerPrefs.Save();
        return true;
    }

    public static void StartOver()
    {
        foreach (Gear gear in System.Enum.GetValues(typeof(Gear))) PlayerPrefs.DeleteKey(Name(gear));
    }

    /// <summary>The same gun with your upgrades on it. The asset itself is left alone.</summary>
    public static GunData Upgrade(GunData gun, Gear gear)
    {
        GunData mine = Object.Instantiate(gun);
        mine.name = gun.name;
        mine.damage *= Damage(gear);
        mine.reloadTime *= Reload(gear);
        return mine;
    }

    public static bool AllMaxed
    {
        get
        {
            foreach (Gear gear in System.Enum.GetValues(typeof(Gear))) if (Price(gear) > 0) return false;
            return RaidProgress.Price == 0;
        }
    }
}
