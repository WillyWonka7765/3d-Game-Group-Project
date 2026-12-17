using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// A lock on a door, shutter, till, safe or case. The right key opens it quickly and quietly.
/// Some can also be forced, which is slow and very loud. Once open it stays open.
/// </summary>
public class KeyLock : SlowTask
{
    [Serializable]
    public struct Part
    {
        public Transform what;
        [Tooltip("How it moves when it opens.")]
        public Vector3 turn, slide;
    }

    [SerializeField] string thing = "Door";
    [SerializeField] ItemData key;
    [Tooltip("Shown when you have no key. Say where to look.")]
    [SerializeField] string hint;
    [Tooltip("Shown when it opens.")]
    [SerializeField] string openedNote;
    [SerializeField] float keyTime = 1f;

    [Header("Breaking in")]
    [SerializeField] bool canForce = true;
    [SerializeField] float forceTime = 7f;
    [SerializeField] float forceNoise = 40f;

    [Header("What opens")]
    [SerializeField] Part[] parts;
    [SerializeField] float openTime = 0.8f;
    [Tooltip("Containers behind this lock. They can't be searched until it opens.")]
    [SerializeField] SearchSpot[] inside;
    [Tooltip("Keep zombies from walking through the closed door.")]
    [SerializeField] NavMeshObstacle[] blockers;
    [Tooltip("Places to stand and press E, such as the front and the back door.")]
    [SerializeField] Collider[] handles;
    [SerializeField] Renderer[] lamps;
    [SerializeField] Color lockedLight = new Color(1f, 0.1f, 0.05f), openLight = new Color(0.1f, 1f, 0.3f);
    [SerializeField] AudioClip openSound;

    public static readonly List<KeyLock> All = new List<KeyLock>();
    public ItemData Key => key;
    public bool Locked { get; private set; } = true;
    public bool Forcing => forcing;
    public string Thing => thing;

    Inventory bag;
    bool forcing;

    bool HasKey
    {
        get
        {
            if (bag == null)
            {
                GameObject player = GameObject.FindGameObjectWithTag("Player");
                if (player != null) bag = player.GetComponent<Inventory>();
            }
            return bag != null && key != null && bag.Count(key) > 0;
        }
    }

    void Awake()
    {
        foreach (SearchSpot spot in inside) if (spot != null) spot.LockedBy = this;
        Light(lockedLight);
    }

    void OnEnable() => All.Add(this);

    protected override void OnDisable()
    {
        All.Remove(this);
        base.OnDisable();
    }

    // Looking at the safe itself counts as looking at its lock
    protected override bool FacedBy(Interactor player) =>
        base.FacedBy(player) || (player.Current is SearchSpot spot && spot.LockedBy == this);

    public override string GetPrompt()
    {
        if (!Locked) return null;
        if (Working) return $"{(forcing ? "Forcing" : "Unlocking")} {thing}  {Mathf.FloorToInt(Progress * 100f)}%";
        if (HasKey) return $"[E] Unlock {thing} ({key.displayName})";
        string need = $"Needs {key.rarity.Paint(key.displayName)}. {hint}";
        return canForce ? $"[E] Force {thing} (very loud)\n<size=85%>{need}</size>" : $"Locked\n<size=85%>{need}</size>";
    }

    public override void Interact(Interactor player)
    {
        if (!Locked || Working) return;
        forcing = !HasKey;
        if (forcing && !canForce) return;
        Begin(player, forcing ? forceTime : keyTime, forcing ? forceNoise : 0f);
    }

    protected override void Finish(Interactor player)
    {
        if (!forcing && player.Inventory.Remove(key, 1) == 0) return; // dropped it half way
        Locked = false;
        foreach (Collider handle in handles) if (handle != null) handle.enabled = false;
        foreach (NavMeshObstacle blocker in blockers) if (blocker != null) blocker.enabled = false;
        Light(openLight);
        Play(openSound);
        if (!string.IsNullOrEmpty(openedNote)) Notice.Show(openedNote);
        StartCoroutine(Open());
    }

    IEnumerator Open()
    {
        var turns = new Quaternion[parts.Length];
        var places = new Vector3[parts.Length];
        for (int i = 0; i < parts.Length; i++)
        {
            turns[i] = parts[i].what.localRotation;
            places[i] = parts[i].what.localPosition;
            // A moving door must not shove the player
            foreach (Collider c in parts[i].what.GetComponentsInChildren<Collider>()) c.enabled = false;
        }
        for (float t = 0f; t < 1f;)
        {
            t = Mathf.Min(1f, t + Time.deltaTime / openTime);
            float s = Mathf.SmoothStep(0f, 1f, t);
            for (int i = 0; i < parts.Length; i++)
            {
                parts[i].what.localRotation = turns[i] * Quaternion.Euler(parts[i].turn * s);
                parts[i].what.localPosition = places[i] + parts[i].slide * s;
            }
            yield return null;
        }
    }

    void Light(Color color)
    {
        foreach (Renderer lamp in lamps)
        {
            if (lamp == null) continue;
            lamp.material.EnableKeyword("_EMISSION");
            lamp.material.SetColor("_EmissionColor", color * 2.5f);
        }
    }
}
