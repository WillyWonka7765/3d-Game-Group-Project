using System;
using UnityEngine;

// Walking around with something other than a gun in the hand, and changing between them. Hotbar decides what and when.
public partial class HandMoves
{
    public enum Carry { None, Gun, Machete, Item }

    [Header("Without a gun")]
    [SerializeField] Machete machete;
    [Tooltip("The same animations with the arms free.")]
    [SerializeField] RuntimeAnimatorController emptyHands;

    RuntimeAnimatorController withGun;
    GameObject carried;
    ItemData carriedItem;
    float carryWeight;

    public Carry Holding { get; private set; } = Carry.Gun;
    public bool Has(Carry what, ItemData item) => Holding == what && carried != null && carriedItem == item;
    public bool MacheteOut => Holding == Carry.Machete && carried != null;

    // Where the hand goes to get things: the handle over the shoulder, or the pouch on the right hip
    static readonly Vector3 BladeHome = V(0.23f, 1.6f, -0.1f), RightPouch = V(0.22f, 0.97f, 0.08f);

    static void AtBlade(Move m, float t) => Grip(m, t, BladeHome, V(-0.3f, -1f, -0.15f), V(0f, 0.15f, -1f));
    static void AtPouch(Move m, float t, float curl) => m.R(t, From.Body, RightPouch, V(-0.1f, -1f, 0.1f), V(-1f, 0f, 0f), curl);

    // How it is carried around
    void AtRest(Move m, float t, Carry what, ItemData item)
    {
        if (what == Carry.Machete) Grip(m, t, V(0.27f, 1.03f, 0.2f), V(-0.12f, 0.5f, 1f), V(-0.1f, -1f, 0.5f));
        else if (item != null && item.effectAmount >= 50f && item.type == ItemType.Medical) m.R(t, From.Body, V(0.2f, 1.08f, 0.32f), V(-0.35f, 0f, 1f), V(0f, 1f, 0f), 0.2f);
        else m.R(t, From.Body, V(0.22f, 1.12f, 0.3f), V(-0.35f, 0.25f, 1f), V(-0.8f, 0.45f, -0.2f), 0.66f);
    }

    // ---------------------------------------------------------------- putting away and taking out

    /// <summary>Puts away what is in the hand and takes this instead.</summary>
    public void TakeOut(Carry what, ItemData item)
    {
        var m = new Move { name = "Take out", speed = 1.15f, stopped = DropHeld };
        float t = PutHandAway(m), there = t + 0.15f;
        if (what == Carry.Machete) AtBlade(m, there); else { AtPouch(m, there - 0.05f, 0.25f); AtPouch(m, there + 0.03f, 0.62f); }
        m.On(there, () =>
        {
            Sound(what == Carry.Machete ? "Grip_Shift" : "Pouch", 0.6f);
            Holding = what;
            carriedItem = item;
            ShowCarried();
        });
        m.length = there + 0.26f;
        AtRest(m, m.length, what, item);
        Play(m);
    }

    /// <summary>Back to a gun. swap puts the right one in the holster first, out of sight.</summary>
    public void TakeOutGun(bool onHip, Action swap)
    {
        var m = new Move { name = "Take out gun", speed = 1.15f, stopped = DropHeld };
        float t = PutHandAway(m);
        m.On(t, () =>
        {
            swap();
            gunT.SetParent(Holster, false);
            gunT.localPosition = Vector3.zero;
            gunT.localRotation = Quaternion.identity;
            gunMove = 1f;
        });
        AtHolster(m, t + 0.14f, onHip);
        m.On(t + 0.13f, () => { Holding = Carry.Gun; GunTo(hand); Sound("Gun_Ready", 0.6f); });
        m.length = t + 0.4f;
        Ready(m, m.length);
        m.L(t + 0.1f, From.Body, V(-0.16f, 1.08f, 0.26f), V(0.4f, -0.2f, 1f), V(0.8f, -0.4f, 0f), 0.35f);
        Play(m);
    }

    // Empties the hand. Returns when that is done
    float PutHandAway(Move m)
    {
        if (Holding == Carry.Gun && belt.Armed)
        {
            Ready(m, 0f);
            AtHolster(m, 0.22f, belt.Current == GunBelt.Pistol);
            m.On(0.04f, () => Sound("Cloth", 0.7f)).On(0.21f, () => { GunTo(Holster); Holding = Carry.None; });
            return 0.24f;
        }
        if (carried == null)
        {
            m.On(0f, () => { GunTo(Holster); Holding = Carry.None; });
            return 0.04f;
        }
        if (Holding == Carry.Machete) AtBlade(m, 0.24f); else AtPouch(m, 0.22f, 0.6f);
        m.On(0.22f, () => { Sound("Cloth", 0.6f); HideCarried(); Holding = Carry.None; });
        return 0.24f;
    }

    // Start of a move that needs both hands empty, like pouring fuel. Hotbar or Rearm brings it back
    void PutGunAway(Move m)
    {
        if (Holding != Carry.Gun) { PutHandAway(m); return; }
        Ready(m, 0f);
        AtHolster(m, 0.24f, belt.Current == GunBelt.Pistol);
        m.On(0.05f, () => Sound("Cloth", 0.7f)).On(0.23f, () => GunTo(Holster));
    }

    void Rearm()
    {
        if (Holding == Carry.Gun && weapon.isActiveAndEnabled) GunTo(hand);
    }

    void ShowCarried()
    {
        HideCarried();
        if (Holding == Carry.Machete) carried = Hold(right, machete.Model, Vector3.zero, InFist);
        else if (carriedItem.type == ItemType.Grenade) carried = Hold(right, grenadeInHand, V(0f, 0.012f, 0.012f), Quaternion.LookRotation(Vector3.down, Vector3.right));
        else if (carriedItem.effectAmount >= 50f) carried = Hold(right, traumaKit, V(0f, -0.015f, 0f), Quaternion.Euler(0f, 155f, 0f), 0.78f);
        else carried = Hold(right, bandageRoll, V(0f, 0.015f, 0.01f), Quaternion.identity);
        held.Remove(carried); // it outlives the move
    }

    void HideCarried()
    {
        if (carried != null) Destroy(carried);
        carried = null;
    }

    /// <summary>A move takes over what is in the hand. When it is over, Hotbar takes out the next one.</summary>
    GameObject UseCarried()
    {
        GameObject g = carried;
        carried = null;
        if (g != null) held.Add(g);
        return g;
    }

    // ---------------------------------------------------------------- every frame

    void UpdateCarry()
    {
        bool free = Holding != Carry.Gun && gunT.parent != hand;
        if (emptyHands != null)
        {
            if (withGun == null) withGun = animator.runtimeAnimatorController;
            RuntimeAnimatorController want = free ? emptyHands : withGun;
            if (animator.runtimeAnimatorController != want) animator.runtimeAnimatorController = want; // the same states, so nothing restarts
        }
        bool sprinting = animator.GetFloat("Speed") > 4.5f;
        carryWeight = Mathf.MoveTowards(carryWeight, !free || carried == null ? 0f : move != null || !sprinting ? 1f : MacheteOut ? 0.5f : 0f, Time.deltaTime / 0.2f);
    }

    readonly Move rest = new Move();

    // No move going on: keep it in front of you. While sprinting the arm swings along, with the blade kept away from the face
    void HoldCarried()
    {
        rest.right.Clear();
        AtRest(rest, 0f, Holding, carriedItem);
        Key k = rest.right[0];
        Place(right, k, out Vector3 at, out Quaternion turn);
        float ease = 1f - Mathf.Exp(-13f * Time.deltaTime);
        right.wrist = FromBody(Vector3.Lerp(right.lastAt, ToBody(at), ease));
        right.turn = Quaternion.Slerp(player.rotation * right.lastTurn, turn, ease);
        right.curl = k.curl;
        Apply(right, Mathf.SmoothStep(0f, 1f, carryWeight));
    }
}
