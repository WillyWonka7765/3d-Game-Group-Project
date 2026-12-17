using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Something you can search: crate, backpack, locker. Press E and hold still: the lid opens and items are
/// uncovered one at a time. Moving, aiming, firing or getting hit stops the search, but what you found stays found.
/// Press E again to take the chosen item (see LootWindow). Zombies can hear you searching.
/// </summary>
public class SearchSpot : MonoBehaviour, IInteractable
{
    [SerializeField] string spotName = "Crate";
    [Tooltip("Leave empty to use the table of the place it stands in (LootZones).")]
    [SerializeField] LootTable table;
    [SerializeField, Min(1)] int minItems = 1;
    [SerializeField, Min(1)] int maxItems = 3;
    [Tooltip("How often it is already empty. Empty ones start open, so nobody wastes a search.")]
    [SerializeField, Range(0f, 1f)] float emptyChance = 0.25f;

    [Header("Opening")]
    [SerializeField] Transform lid;
    [SerializeField] Vector3 openTurn = new Vector3(-105f, 0f, 0f);
    [SerializeField] float openTime = 0.9f;

    [Header("Noise")]
    [Tooltip("How far zombies hear the search. Half when crouching, but crouching is slower.")]
    [SerializeField] float noiseRadius = 10f;

    [Header("Always inside")]
    [Tooltip("Things that are in here every raid, on top of the random loot. Used for keys and special guns.")]
    [SerializeField] ItemStack[] always = new ItemStack[0];

    readonly List<ItemStack> hidden = new List<ItemStack>();
    readonly List<ItemStack> found = new List<ItemStack>();

    Interactor searcher;
    PlayerInputReader input;
    ThirdPersonController mover;
    Health health;
    Quaternion closed;
    Vector3 startedAt;
    float opened, reveal, nextNoise, nextSightCheck;
    int choice;
    bool inSight;

    /// <summary>Set by KeyLock. Until it opens, this spot shows the lock instead.</summary>
    public KeyLock LockedBy { get; set; }
    bool Shut => LockedBy != null && LockedBy.Locked;
    public string SpotName => spotName;
    public bool Searching => searcher != null;
    public IReadOnlyList<ItemStack> Found => found;
    public int HiddenCount => hidden.Count;
    public int Choice => Mathf.Clamp(choice, 0, Mathf.Max(0, found.Count - 1));
    public bool Started => opened > 0f;
    /// <summary>0-1 for the item being uncovered right now.</summary>
    public float RevealProgress => hidden.Count == 0 ? 1f : reveal / hidden[0].item.rarity.RevealTime();
    public static event System.Action<ItemData> Revealed;

    void Awake()
    {
        if (lid != null) closed = lid.localRotation;
    }

    void Start()
    {
        if (table == null)
        {
            LootZones zones = FindAnyObjectByType<LootZones>();
            if (zones != null) table = zones.TableAt(transform.position);
        }
        foreach (ItemStack s in always) if (!s.IsEmpty) hidden.Add(new ItemStack(s.item, s.amount));
        if (table != null && Random.value >= emptyChance)
        {
            int count = Random.Range(minItems, Mathf.Max(minItems, maxItems) + 1);
            for (int i = 0; i < count; i++)
            {
                ItemStack s = table.Roll(hidden);
                if (!s.IsEmpty) hidden.Add(s);
            }
            ItemStack material = hidden.Count < 4 ? table.RollExtra(hidden) : new ItemStack(); // the loot window shows four
            if (!material.IsEmpty) hidden.Add(material);
        }
        hidden.Sort((a, b) => a.item.rarity.CompareTo(b.item.rarity)); // the best one comes last
        if (hidden.Count == 0) SetLid(opened = 1f);
    }

    public string GetPrompt()
    {
        if (!CanReach()) return null;
        if (Shut) return LockedBy.GetPrompt();
        if (hidden.Count == 0 && found.Count == 0) return $"{spotName} (empty)";
        if (found.Count > 0 && (Searching || hidden.Count == 0))
        {
            ItemStack s = found[Choice];
            return $"[E] Take {s.item.rarity.Paint(s.item.displayName)}{(s.amount > 1 ? " x" + s.amount : "")}";
        }
        if (Searching) return $"Searching {spotName.ToLower()}...";
        return Started ? "[E] Keep searching" : $"[E] Search {spotName.ToLower()}";
    }

    public void Interact(Interactor player)
    {
        if (player == null || player.Inventory == null || !CanReach()) return;
        if (Shut) { LockedBy.Interact(player); return; }
        if (found.Count > 0 && (Searching || hidden.Count == 0)) { Take(player); return; }
        if (Searching || hidden.Count == 0) return;

        searcher = player;
        input = player.GetComponent<PlayerInputReader>();
        mover = player.GetComponent<ThirdPersonController>();
        health = player.GetComponent<Health>();
        if (health != null) health.Damaged += OnHurt;
        startedAt = player.transform.position;
        nextNoise = 0f;
    }

    void Take(Interactor player)
    {
        choice = Choice;
        ItemStack s = found[choice];
        s.amount = player.Inventory.Add(s.item, s.amount);
        if (s.amount <= 0) found.RemoveAt(choice); // what didn't fit stays here
    }

    /// <summary>Mouse wheel: choose a different item to take.</summary>
    public void MoveChoice(int by) => choice = Mathf.Clamp(Choice + by, 0, Mathf.Max(0, found.Count - 1));

    void Update()
    {
        if (!Searching) return;
        if (!searcher.isActiveAndEnabled || !ReferenceEquals(searcher.Current, this) || input == null || !input.GameplayEnabled
            || input.FireHeld || input.AimHeld || (searcher.transform.position - startedAt).sqrMagnitude > 0.35f * 0.35f)
        {
            Stop();
            return;
        }

        bool quiet = mover != null && mover.IsCrouching;
        if (Time.time >= nextNoise && noiseRadius > 0f)
        {
            nextNoise = Time.time + 2f;
            NoiseSystem.Emit(transform.position, quiet ? noiseRadius * 0.5f : noiseRadius, searcher.gameObject);
        }

        float dt = Time.deltaTime / (quiet ? 1.5f : 1f);
        if (opened < 1f)
        {
            opened = Mathf.Min(1f, opened + dt / openTime);
            SetLid(opened);
            return;
        }

        reveal += dt;
        if (reveal < hidden[0].item.rarity.RevealTime()) return;
        reveal = 0f;
        ItemStack s = hidden[0];
        hidden.RemoveAt(0);
        bool first = found.Count == 0;
        found.Insert(0, s); // best on top
        if (!first && choice > 0) choice++;
        Revealed?.Invoke(s.item);
        if (hidden.Count == 0) Stop();
    }

    void OnHurt(GameObject source) => Stop();
    void OnDisable() => Stop();

    void Stop()
    {
        if (health != null) health.Damaged -= OnHurt;
        searcher = null;
        health = null;
        reveal = 0f;
    }

    void SetLid(float t)
    {
        if (lid != null) lid.localRotation = closed * Quaternion.Euler(openTurn * Mathf.SmoothStep(0f, 1f, t));
    }

    // No looting through walls: something solid between the player's chest and head and this means out of reach
    bool CanReach()
    {
        if (Time.time < nextSightCheck) return inSight;
        nextSightCheck = Time.time + 0.2f;
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player == null || !TryGetComponent(out Collider box)) return inSight = true;
        Vector3 top = box.bounds.center + Vector3.up * box.bounds.extents.y * 0.8f;
        return inSight = Clear(player.transform, 1.0f, top) || Clear(player.transform, 1.6f, top);
    }

    bool Clear(Transform player, float height, Vector3 target)
    {
        Vector3 from = player.position + Vector3.up * height, way = target - from;
        foreach (RaycastHit hit in Physics.RaycastAll(from, way.normalized, way.magnitude - 0.45f, ~0, QueryTriggerInteraction.Ignore))
            if (!hit.transform.IsChildOf(transform) && !hit.transform.IsChildOf(player) && hit.collider.GetComponentInParent<EnemyAI>() == null)
                return false;
        return true;
    }
}
