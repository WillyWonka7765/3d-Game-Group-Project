using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The machete you always carry, in slot 3 of the Hotbar. Click to swing it, hold to keep swinging.
/// You have to get close, but it is nearly silent and never runs out.
/// HandMoves does the movement and says when the blade lands.
/// </summary>
[DefaultExecutionOrder(220)] // after HandMoves has posed the arms
public class Machete : MonoBehaviour
{
    [SerializeField] GameObject model;
    [SerializeField] Sprite icon;
    [SerializeField] float damage = 50f;
    [Tooltip("How far in front of the chest it reaches.")]
    [SerializeField] float reach = 2f;
    [Tooltip("Degrees to each side that a swing covers.")]
    [SerializeField] float arc = 65f;
    [Tooltip("Zombies that one swing can cut.")]
    [SerializeField, Min(1)] int maxTargets = 2;
    [Tooltip("How far zombies hear it.")]
    [SerializeField] float noiseRadius = 6f;
    [Tooltip("Marks and sounds, the same one bullets use.")]
    [SerializeField] GameObject impactPrefab;

    [Header("Strapped to the backpack, measured from the player's feet")]
    [SerializeField] Vector3 handleAt = new Vector3(0.15f, 1.5f, -0.315f);
    [SerializeField] Vector3 bladeTowards = new Vector3(-0.42f, -1f, -0.03f);

    readonly Collider[] near = new Collider[48];
    readonly List<(IDamageable who, Vector3 at, float distance)> targets = new List<(IDamageable, Vector3, float)>();
    Transform player;
    GameObject onBack;

    public Sprite Icon => icon;
    public GameObject Model => model;

    void Awake()
    {
        GameObject p = GameObject.FindGameObjectWithTag("Player");
        if (p == null) { enabled = false; return; }
        player = p.transform;
        Animator body = p.GetComponentInChildren<Animator>();
        onBack = Instantiate(model);
        onBack.name = "Machete on back";
        onBack.transform.SetPositionAndRotation(player.TransformPoint(handleAt), player.rotation * Quaternion.LookRotation(bladeTowards, Vector3.left));
        onBack.transform.SetParent(body.GetBoneTransform(HumanBodyBones.UpperChest), true);
    }

    void LateUpdate() => onBack.SetActive(HandMoves.Instance == null || !HandMoves.Instance.MacheteOut);

    /// <summary>One swing, and another one for as long as again says so.</summary>
    public void Swing(System.Func<bool> again)
    {
        if (HandMoves.Instance != null && HandMoves.Instance.isActiveAndEnabled) HandMoves.Instance.SwingMachete(Hit, again);
    }

    void Hit()
    {
        Vector3 chest = player.position + Vector3.up * 1.2f;
        NoiseSystem.Emit(chest, noiseRadius, player.gameObject);
        int mask = ~(1 << player.gameObject.layer);
        targets.Clear();
        int count = Physics.OverlapSphereNonAlloc(chest, reach, near, mask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            IDamageable who = near[i].GetComponentInParent<IDamageable>();
            if (who == null || who is Health { IsDead: true }) continue;
            Vector3 at = near[i].bounds.ClosestPoint(chest), to = at - player.position;
            to.y = 0f;
            if (Vector3.Angle(player.forward, to) > arc || Covered(chest, near[i], who, mask)) continue;
            float distance = to.sqrMagnitude;
            int known = targets.FindIndex(t => t.who == who);
            if (known < 0) targets.Add((who, at, distance));
            else if (distance < targets[known].distance) targets[known] = (who, at, distance);
        }
        targets.Sort((a, b) => a.distance.CompareTo(b.distance));
        for (int i = 0; i < targets.Count && i < maxTargets; i++)
        {
            targets[i].who.TakeDamage(damage * GearUpgrades.Damage(Gear.Machete), targets[i].at, player.gameObject);
            Mark(targets[i].at, (chest - targets[i].at).normalized);
        }
        if (targets.Count == 0 && Physics.Raycast(chest, player.forward, out RaycastHit wall, reach * 0.7f, mask, QueryTriggerInteraction.Ignore))
            Mark(wall.point, wall.normal);
    }

    // No cutting through walls and fences
    static bool Covered(Vector3 from, Collider target, IDamageable who, int mask)
    {
        Vector3 to = target.bounds.center;
        return Physics.Linecast(from, to, out RaycastHit hit, mask, QueryTriggerInteraction.Ignore)
            && hit.collider.GetComponentInParent<IDamageable>() == null && hit.collider != target;
    }

    void Mark(Vector3 at, Vector3 outward)
    {
        if (impactPrefab != null) Destroy(Instantiate(impactPrefab, at, Quaternion.LookRotation(outward)), 2f);
    }
}
