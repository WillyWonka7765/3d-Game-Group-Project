using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Crate / backpack / body you can search. Contents are rolled from a loot table once,
/// then E takes everything that fits; what doesn't fit stays inside.
/// </summary>
public class LootContainer : MonoBehaviour, IInteractable
{
    [Serializable]
    public class LootEntry
    {
        public ItemData item;
        [Min(1)] public int minAmount = 1;
        [Min(1)] public int maxAmount = 1;
        [Range(0f, 1f)] public float chance = 0.5f;
    }

    [SerializeField] string containerName = "Crate";
    [SerializeField] List<LootEntry> lootTable = new List<LootEntry>();
    [SerializeField] float searchNoiseRadius = 0f; // >0 lets nearby enemies hear you loot

    readonly List<ItemStack> contents = new List<ItemStack>();
    public IReadOnlyList<ItemStack> Contents => contents;

    void Start() => Roll();

    public void Roll()
    {
        contents.Clear();
        foreach (LootEntry e in lootTable)
        {
            if (e.item == null || UnityEngine.Random.value > e.chance) continue;
            contents.Add(new ItemStack(e.item, UnityEngine.Random.Range(e.minAmount, e.maxAmount + 1)));
        }
    }

    public string GetPrompt() =>
        contents.Count == 0 ? $"{containerName} (empty)" : $"[E] Loot {containerName} ({contents.Count} items)";

    public void Interact(Interactor interactor)
    {
        for (int i = contents.Count - 1; i >= 0; i--)
        {
            ItemStack s = contents[i];
            s.amount = interactor.Inventory.Add(s.item, s.amount);
            if (s.amount <= 0) contents.RemoveAt(i);
        }

        if (searchNoiseRadius > 0f)
            NoiseSystem.Emit(transform.position, searchNoiseRadius, interactor.gameObject);
    }
}
