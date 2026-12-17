using UnityEngine;

/// <summary>Local progress shared across raids. Purchases apply on the next spawn.</summary>
public static class RaidProgress
{
    const string CashKey = "DarkForest.Cash";
    const string TierKey = "DarkForest.BagTier";
    static readonly int[] Prices = { 750, 2000 };
    static int Tier => Mathf.Clamp(PlayerPrefs.GetInt(TierKey), 0, Prices.Length);
    public static int Level => Tier;
    public static int Upgrades => Prices.Length;
    public static int Cash => PlayerPrefs.GetInt(CashKey);
    public static int Capacity => 12 + 4 * Tier;
    public static int NextCapacity => Capacity + 4;
    public static int Price => Tier < Prices.Length ? Prices[Tier] : 0;

    public static void StartOver()
    {
        PlayerPrefs.DeleteKey(CashKey);
        PlayerPrefs.DeleteKey(TierKey);
    }

    public static void Deposit(int value)
    {
        if (value <= 0) return;
        PlayerPrefs.SetInt(CashKey, Cash + value);
        PlayerPrefs.Save();
    }

    public static bool Spend(int price)
    {
        if (price < 0 || Cash < price) return false;
        PlayerPrefs.SetInt(CashKey, Cash - price);
        PlayerPrefs.Save();
        return true;
    }

    public static bool BuyUpgrade()
    {
        int price = Price;
        if (price == 0 || !Spend(price)) return false;
        PlayerPrefs.SetInt(TierKey, Tier + 1);
        PlayerPrefs.Save();
        return true;
    }
}
