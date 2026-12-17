using UnityEngine;

public enum Rarity { Common, Uncommon, Rare, Epic, Legendary }

/// <summary>One look for rarity everywhere: a colour plus 1-5 dots, so it also works for colour-blind players.</summary>
public static class RarityStyle
{
    static readonly string[] hex = { "C9CDCF", "7FD083", "6BB0F0", "BD8CF0", "F2C94C" };

    public static string Hex(this Rarity r) => "#" + hex[(int)r];
    public static string Dots(this Rarity r) => new string('•', (int)r + 1);
    public static string Paint(this Rarity r, string text) => $"<color={r.Hex()}>{text}</color>";
    public static Color Color(this Rarity r) => ColorUtility.TryParseHtmlString(r.Hex(), out Color c) ? c : UnityEngine.Color.white;

    /// <summary>Seconds it takes to uncover an item. Better things take longer, so a pause means hope.</summary>
    public static float RevealTime(this Rarity r) => r switch
    {
        Rarity.Common => 0.35f, Rarity.Uncommon => 0.5f, Rarity.Rare => 0.8f, Rarity.Epic => 1.1f, _ => 1.5f
    };
}
