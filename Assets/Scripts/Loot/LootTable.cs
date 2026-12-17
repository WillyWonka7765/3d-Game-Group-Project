using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>A list of things that can be found. Higher weight = more common. Used by containers and zombies.</summary>
[CreateAssetMenu(menuName = "Extraction/Loot Table", fileName = "NewLootTable")]
public class LootTable : ScriptableObject
{
    [Serializable]
    public struct Entry
    {
        public ItemData item;
        [Min(1)] public int min, max;
        public float weight;
    }

    [SerializeField] Entry[] entries;

    [Header("Crafting materials, on top of the normal loot")]
    [SerializeField] LootTable extra;
    [SerializeField, Range(0f, 1f)] float extraChance;

    /// <summary>One more thing from the materials list, if there is one and you are lucky.</summary>
    public ItemStack RollExtra(List<ItemStack> not = null) =>
        extra != null && UnityEngine.Random.value < extraChance ? extra.Roll(not) : new ItemStack();

    /// <summary>Picks one thing from the list, skipping anything already in "not" (so a crate never holds two of the same).</summary>
    public ItemStack Roll(List<ItemStack> not = null)
    {
        float total = 0f;
        foreach (Entry e in entries) if (Allowed(e, not)) total += e.weight;
        float roll = UnityEngine.Random.value * total;
        foreach (Entry e in entries)
        {
            if (!Allowed(e, not)) continue;
            roll -= e.weight;
            if (roll <= 0f) return new ItemStack(e.item, UnityEngine.Random.Range(e.min, Mathf.Max(e.min, e.max) + 1));
        }
        return new ItemStack();
    }

    static bool Allowed(Entry e, List<ItemStack> not) =>
        e.item != null && e.weight > 0f && (not == null || !not.Exists(s => s.item == e.item));
}
