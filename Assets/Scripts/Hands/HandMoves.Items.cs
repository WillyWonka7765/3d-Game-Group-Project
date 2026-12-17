using System;
using UnityEngine;

// Healing, grenades and everything you do to the world: picking up, searching, unlocking.
public partial class HandMoves
{
    bool kneel;
    Action tick;         // runs every frame of the move
    GameObject wrapOnArm;

    // ---------------------------------------------------------------- healing

    /// <summary>Plays the right healing move and calls heal at the moment it works. False = the hands are busy.</summary>
    public bool Heal(ItemData item, Action heal)
    {
        if (move != null || !weapon.isActiveAndEnabled || weapon.IsReloading) return false;
        Move m = item.effectAmount >= 50f ? UseTraumaKit(heal) : UseBandage(heal);
        m.keepGoing = () => !input.FireHeld && !input.SprintHeld; // shooting or running away stops it, and nothing is used up
        m.stopped = DropHeld;
        Play(m);
        return true;
    }

    Move UseBandage(Action heal)
    {
        const float WrapFrom = 0.95f, WrapTo = 2.15f;
        GameObject roll = null, wrap = null;
        var m = new Move { name = "Bandage", length = 3.15f, leftFirst = true };
        PutGunAway(m);

        // The left arm comes up across the body and stays there
        Vector3 armF = V(0.85f, 0.2f, 0.45f), armP = V(0.1f, -0.45f, -1f);
        m.L(0f, From.Body, V(-0.16f, 1.1f, 0.26f), V(0.4f, -0.1f, 1f), V(0.8f, -0.5f, 0f), 0.35f)
         .L(0.7f, From.Body, V(0.02f, 1.2f, 0.37f), armF, armP, 0.75f)
         .L(WrapTo, From.Body, V(0.02f, 1.2f, 0.37f), armF, armP, 0.8f)
         .L(2.3f, From.Body, V(-0.01f, 1.22f, 0.36f), armF, armP, 0.95f, true)    // makes a fist while it is pulled tight
         .L(2.62f, From.Body, V(0f, 1.2f, 0.37f), armF, armP, 0.4f)
         .L(3.1f, From.Body, V(-0.16f, 1.1f, 0.28f), V(0.4f, -0.1f, 1f), V(0.8f, -0.5f, 0f), 0.35f);

        m.R(0.5f, From.Body, V(0.2f, 0.98f, 0.1f), V(-0.1f, -1f, 0.1f), V(-1f, 0f, 0f), 0.25f, true)
         .R(0.6f, From.Body, V(0.2f, 0.98f, 0.1f), V(-0.1f, -1f, 0.1f), V(-1f, 0f, 0f), 0.6f);
        const int Steps = 12; // three times around the forearm, from the elbow to the wrist
        for (int i = 0; i <= Steps; i++)
        {
            float done = i / (float)Steps, angle = (100f - done * 1080f) * Mathf.Deg2Rad;
            Vector3 around = V(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
            m.R(Mathf.Lerp(WrapFrom, WrapTo, done), From.LeftArm, around * 0.085f + V(0f, 0f, 0.08f + done * 0.11f), V(0f, 0f, -1f) - around * 0.45f, V(0f, -0.35f, 0f) - around, 0.6f);
        }
        m.R(2.32f, From.LeftArm, V(0.12f, 0.2f, 0.2f), V(-0.3f, -0.5f, -1f), V(-0.4f, -1f, 0f), 0.8f, true)      // pull it tight
         .R(2.5f, From.LeftArm, V(0.01f, 0.06f, 0.14f), V(0f, -0.2f, -1f), V(0f, -1f, 0f), 0.35f, true)         // press it down
         .R(2.62f, From.LeftArm, V(0.01f, 0.055f, 0.12f), V(0f, -0.2f, -1f), V(0f, -1f, 0f), 0.35f, true);
        TakeGun(m, 2.65f);

        m.Bend(0f, Vector3.zero, Vector3.zero).Bend(0.4f, V(4f, 10f, -2f), V(10f, 4f, 0f)).Bend(0.9f, V(9f, -4f, 0f), V(24f, -6f, 4f))
         .Bend(WrapTo, V(9f, -4f, 0f), V(24f, -4f, 5f)).Bend(2.32f, V(5f, 4f, 0f), V(18f, -2f, -4f)).Bend(2.6f, V(8f, 0f, 0f), V(20f, -4f, 0f)).Bend(3.1f, Vector3.zero, Vector3.zero);

        m.On(0.56f, () => { Sound("Pouch", 0.6f); roll = Hold(right, bandageRoll, V(0f, 0.015f, 0.01f), Quaternion.identity); })
         .On(WrapFrom, () =>
         {
             Sound("Wrap");
             wrap = Instantiate(bandageWrap);
             held.Add(wrap);
             wrap.transform.SetParent(left.lower, true);
         })
         .On(1.35f, () => Sound("Wrap")).On(1.75f, () => Sound("Wrap"))
         .On(2.26f, () => Sound("Cloth_Tight"))
         .On(2.36f, () => PutAway(roll))
         .On(2.5f, () =>
         {
             heal();
             if (wrapOnArm != null) Destroy(wrapOnArm);
             wrapOnArm = wrap; // it stays on the arm
             held.Remove(wrap);
         });
        tick = () =>
        {
            if (wrap == null || clock > 2.5f) return;
            Vector3 bone = left.hand.position - left.lower.position;
            wrap.transform.SetPositionAndRotation(left.lower.position + bone * 0.3f, Quaternion.LookRotation(bone, player.up));
            float on = Mathf.Clamp01((clock - WrapFrom) / (WrapTo - WrapFrom));
            SetWorldScale(wrap.transform, V(0.05f, 0.05f, Mathf.Max(0.02f, on)));
        };
        return m;
    }

    static void SetWorldScale(Transform t, Vector3 size)
    {
        Vector3 p = t.parent.lossyScale;
        t.localScale = V(size.x / p.x, size.y / p.y, size.z / p.z);
    }

    Move UseTraumaKit(Action heal)
    {
        GameObject kit = null, pen = null;
        Transform lid = null;
        Quaternion lidShut = Quaternion.identity;
        Transform thigh = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg), knee = animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
        aimPoint = null; // the target is the leg
        var m = new Move { name = "Trauma kit", length = 4.2f };
        kneel = true;
        PutGunAway(m);

        Vector3 kitAt = V(-0.1f, 1.07f, 0.4f), trayF = V(0.45f, 0f, 1f), trayP = V(0f, 1f, 0f);
        m.L(0f, From.Body, V(-0.16f, 1.1f, 0.26f), V(0.4f, -0.1f, 1f), V(0.8f, -0.5f, 0f), 0.35f)
         .L(0.35f, From.Body, V(-0.24f, 0.98f, -0.08f), V(0f, -0.5f, -0.6f), V(0.5f, 0.5f, -0.5f), 0.3f)
         .L(0.8f, From.Body, kitAt, trayF, trayP, 0.15f)
         .L(2.9f, From.Body, kitAt, trayF, trayP, 0.15f)
         .L(3.2f, From.Body, kitAt + V(-0.14f, -0.12f, -0.02f), V(-0.2f, -0.3f, 1f), V(-0.8f, 0.4f, 0f), 0.1f) // tip it away
         .L(3.6f, From.Body, V(-0.16f, 1.1f, 0.28f), V(0.4f, -0.1f, 1f), V(0.8f, -0.5f, 0f), 0.35f);

        m.R(0.8f, From.Body, V(0.1f, 1.24f, 0.3f), V(-0.6f, -0.2f, 1f), V(-0.2f, -1f, 0f), 0.3f)
         .R(1f, From.Body, V(-0.04f, 1.22f, 0.3f), V(-0.5f, -0.3f, 1f), V(-0.2f, -1f, 0.2f), 0.4f)
         .R(1.22f, From.Body, V(-0.04f, 1.36f, 0.4f), V(-0.4f, 0.4f, 1f), V(-0.2f, -0.7f, 0.8f), 0.2f)    // lid up
         .R(1.45f, From.Body, V(-0.06f, 1.2f, 0.38f), V(-0.4f, -1f, 0.5f), V(-0.8f, 0f, -0.3f), 0.2f, true) // reach in
         .R(1.56f, From.Body, V(-0.06f, 1.2f, 0.38f), V(-0.4f, -1f, 0.5f), V(-0.8f, 0f, -0.3f), 0.8f)
         .R(1.85f, From.Body, V(0.16f, 1.32f, 0.36f), V(-0.2f, 0.1f, 1f), V(-1f, 0.05f, 0f), 0.95f)
         .R(2.02f, From.Target, V(0.02f, 0.24f, 0.03f), V(-0.25f, -0.05f, 1f), V(-1f, 0f, -0.2f), 0.95f)
         .R(2.12f, From.Target, V(0f, 0.11f, 0f), V(-0.25f, -0.05f, 1f), V(-1f, 0f, -0.2f), 0.95f, true)     // stab
         .R(2.72f, From.Target, V(0f, 0.1f, 0f), V(-0.25f, -0.05f, 1f), V(-1f, 0f, -0.2f), 0.95f, true)
         .R(2.9f, From.Body, V(0.28f, 1.14f, 0.3f), V(0.3f, 0.1f, 1f), V(-1f, -0.2f, 0.2f), 0.9f)
         .R(3.05f, From.Body, V(0.36f, 1.08f, 0.2f), V(0.6f, -0.2f, 0.7f), V(-0.4f, -1f, 0f), 0.1f);        // throw it away
        TakeGun(m, 3.7f);

        m.Bend(0f, Vector3.zero, Vector3.zero).Bend(0.35f, V(4f, -8f, 0f), V(6f, -8f, 0f)).Bend(0.9f, V(8f, -4f, 0f), V(24f, -8f, 0f)).Bend(1.6f, V(8f, -4f, 0f), V(26f, -8f, 0f))
         .Bend(1.95f, V(10f, 6f, 0f), V(26f, 10f, 0f)).Bend(2.12f, V(16f, 6f, 2f), V(26f, 8f, -6f)).Bend(2.35f, V(6f, 4f, 0f), V(-14f, 0f, 5f)) // head back: that hurt
         .Bend(2.8f, V(8f, 2f, 0f), V(10f, 8f, 0f)).Bend(3.6f, Vector3.zero, Vector3.zero);

        m.On(0.36f, () =>
         {
             Sound("Pouch");
             kit = Hold(left, traumaKit, V(0f, -0.015f, 0f), Quaternion.Euler(0f, 205f, 0f), 0.78f);
             lid = kit.transform.Find("Lid");
             if (lid != null) lidShut = lid.localRotation;
         })
         .On(1.02f, () => Sound("Latch"))
         .On(1.5f, () => { Sound("Pouch", 0.5f); pen = Hold(right, injector, V(0f, 0.005f, 0f), Quaternion.LookRotation(Vector3.left)); })
         .On(2.1f, () => Sound("Inject"))
         .On(2.55f, () => heal())
         .On(3f, () => LetGo(pen, player.TransformDirection(V(1.2f, 0.6f, 0.4f))))
         .On(3.18f, () => LetGo(kit, player.TransformDirection(V(-0.9f, 0.2f, 0.3f))));
        tick = () =>
        {
            target = Vector3.Lerp(thigh.position, knee.position, 0.5f) + player.up * 0.03f + player.forward * 0.02f;
            if (lid != null) lid.localRotation = lidShut * Quaternion.Euler(110f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.02f, 1.25f, clock)), 0f, 0f);
        };
        return m;
    }

    // Start of a move that needs both hands
    void PutGunAway(Move m)
    {
        Ready(m, 0f);
        AtHolster(m, 0.24f, belt.Current == 1);
        m.On(0.05f, () => Sound("Cloth", 0.7f)).On(0.23f, () => GunTo(Holster));
    }

    // End of it
    void TakeGun(Move m, float t)
    {
        bool onHip = belt.Current == 1;
        AtHolster(m, t + 0.22f, onHip);
        Ready(m, t + 0.48f);
        m.On(t + 0.2f, () => { GunTo(hand); Sound("Gun_Ready", 0.6f); });
    }

    // ---------------------------------------------------------------- grenades (GrenadeThrower decides when)

    GameObject grenade;
    /// <summary>Where the grenade in the hand is.</summary>
    public Vector3 GrenadeAt => grenade != null ? grenade.transform.position : right.grip.position;

    /// <summary>Take out a grenade, pull the pin and hold it up, ready to throw. armed is called when the lever flies off.</summary>
    public bool DrawGrenade(Action pinOut, Action armed, Action stopped)
    {
        if (move != null || !weapon.isActiveAndEnabled || weapon.IsReloading) return false;
        GameObject pin = null;
        var m = new Move { name = "Grenade", length = 1.12f, stay = true };
        PutGunAway(m);

        Vector3 showF = V(-0.55f, 0.35f, 1f), showP = V(-0.85f, 0.1f, -0.45f);
        m.R(0.4f, From.Body, V(0.22f, 0.97f, 0.08f), V(-0.1f, -1f, 0.1f), V(-1f, 0f, 0f), 0.25f, true)
         .R(0.48f, From.Body, V(0.22f, 0.97f, 0.08f), V(-0.1f, -1f, 0.1f), V(-1f, 0f, 0f), 0.62f)
         .R(0.7f, From.Body, V(0.1f, 1.25f, 0.34f), showF, showP, 0.66f, true)
         .R(0.82f, From.Body, V(0.13f, 1.26f, 0.33f), showF, showP, 0.66f, true)
         .R(1.12f, From.Body, V(0.33f, 1.55f, -0.1f), V(-0.1f, 1f, -0.35f), V(-0.2f, 0.3f, 1f), 0.66f);

        m.L(0f, From.Body, V(-0.16f, 1.1f, 0.26f), V(0.4f, -0.1f, 1f), V(0.8f, -0.5f, 0f), 0.35f)
         .L(0.66f, From.RightHand, V(0.075f, 0.03f, 0.03f), V(-0.35f, -0.6f, 0.3f), V(-0.8f, 0.5f, 0.2f), 0.5f, true)
         .L(0.74f, From.RightHand, V(0.075f, 0.03f, 0.03f), V(-0.35f, -0.6f, 0.3f), V(-0.8f, 0.5f, 0.2f), 0.85f, true)
         .L(0.9f, From.Body, V(-0.2f, 1.27f, 0.3f), V(0.6f, 0.2f, 0.8f), V(0.6f, -0.3f, -0.5f), 0.8f)     // rip the pin out
         .L(1.12f, From.Body, V(-0.15f, 1.43f, 0.5f), V(0.05f, 0.2f, 1f), V(0.3f, -1f, 0.1f), 0.12f);      // point at the target

        m.Bend(0f, Vector3.zero, Vector3.zero).Bend(0.4f, V(3f, 10f, 2f), V(10f, 2f, 0f)).Bend(0.72f, V(5f, 0f, 0f), V(20f, -2f, 0f)).Bend(0.88f, V(2f, 6f, 0f), V(10f, -4f, 0f))
         .Bend(1.12f, V(-5f, 32f, 4f), V(2f, -26f, 0f));

        m.On(0.45f, () =>
         {
             Sound("Pouch", 0.6f);
             grenade = Hold(right, grenadeInHand, V(0f, 0.012f, 0.012f), Quaternion.LookRotation(Vector3.down, Vector3.right));
         })
         .On(0.76f, () =>
         {
             Sound("Pin");
             pinOut();
             Transform p = grenade.transform.Find("Pin");
             if (p == null) return;
             p.SetParent(left.grip, true);
             pin = p.gameObject;
             held.Add(pin);
         })
         .On(1f, () => LetGo(pin, player.TransformDirection(V(-0.8f, 0.3f, 0.4f))))
         .On(1.1f, () =>
         {
             Sound("Lever");
             Transform lever = grenade.transform.Find("Lever");
             if (lever != null) LetGo(lever.gameObject, player.TransformDirection(V(0.7f, 1.8f, -0.4f)));
             armed();
         });
        m.stopped = () => { if (throwing) return; DropHeld(); stopped(); };
        shake = 1f;
        tick = () => shake = Mathf.MoveTowards(shake, 2.2f, Time.deltaTime * 0.35f);
        throwing = false;
        Play(m);
        return true;
    }

    bool throwing;

    /// <summary>Throw what DrawGrenade took out. release is called when it leaves the hand.</summary>
    public void ThrowGrenade(Action release)
    {
        throwing = true;
        bool gone = false;
        var m = new Move { name = "Throw", length = 1.05f };
        m.R(0.09f, From.Body, V(0.34f, 1.56f, -0.2f), V(-0.1f, 0.9f, -0.6f), V(-0.2f, 0.5f, 1f), 0.7f, true)
         .R(0.2f, From.Body, V(0.2f, 1.74f, 0.3f), V(0f, 1f, 0.35f), V(-0.1f, -0.2f, 1f), 0.45f)
         .R(0.28f, From.Body, V(0.06f, 1.5f, 0.54f), V(-0.1f, 0.1f, 1f), V(-0.2f, -1f, 0.1f), 0.1f)
         .R(0.42f, From.Body, V(-0.1f, 1.12f, 0.38f), V(-0.4f, -0.7f, 0.6f), V(-0.5f, -0.5f, -0.6f), 0.25f)
         .R(0.58f, From.Body, V(0.06f, 1.12f, 0.3f), V(-0.2f, -0.5f, 0.8f), V(-0.8f, -0.4f, 0f), 0.4f);
        m.L(0.09f, From.Body, V(-0.14f, 1.46f, 0.5f), V(0.05f, 0.25f, 1f), V(0.3f, -1f, 0.1f), 0.1f)
         .L(0.28f, From.Body, V(-0.24f, 1.12f, 0.1f), V(0f, -0.2f, 1f), V(0.9f, 0f, 0f), 0.6f)
         .L(0.6f, From.Body, V(-0.2f, 1.08f, 0.22f), V(0.3f, -0.3f, 1f), V(0.8f, -0.4f, 0f), 0.35f);
        m.Bend(0f, V(-5f, 32f, 4f), V(2f, -26f, 0f)).Bend(0.08f, V(-9f, 38f, 5f), V(4f, -30f, 0f)).Bend(0.24f, V(18f, -26f, -3f), V(-10f, 20f, 0f))
         .Bend(0.42f, V(20f, -28f, -3f), V(-12f, 20f, 0f)).Bend(0.75f, Vector3.zero, Vector3.zero);
        TakeGun(m, 0.57f);
        m.On(0.12f, () => Sound("Throw")).On(0.23f, () => { gone = true; release(); PutAway(grenade); grenade = null; });
        m.stopped = () => { if (!gone) release(); DropHeld(); };
        Play(m);
    }

    /// <summary>It went off in the hand.</summary>
    public void LoseGrenade()
    {
        PutAway(grenade);
        grenade = null;
        throwing = true;
        Stop();
    }

    // ---------------------------------------------------------------- the world

    void OnInteract()
    {
        if (move != null || !weapon.isActiveAndEnabled || !(interactor.Current is ItemPickup item) || item == null) return;
        PickUp(item);
    }

    void PickUp(ItemPickup item)
    {
        AimAt(item.transform);
        bool low = kneel = target.y < player.position.y + 0.75f;
        // The real one is gone at once. This copy shows where it went
        GameObject copy = Instantiate(item.gameObject);
        foreach (MonoBehaviour b in copy.GetComponentsInChildren<MonoBehaviour>()) Destroy(b);
        foreach (Collider c in copy.GetComponentsInChildren<Collider>()) Destroy(c);
        foreach (Light l in copy.GetComponentsInChildren<Light>()) Destroy(l);
        foreach (Rigidbody rb in copy.GetComponentsInChildren<Rigidbody>()) Destroy(rb);
        copy.transform.SetPositionAndRotation(item.transform.position, item.transform.rotation);
        held.Add(copy);

        float reach = low ? 0.34f : 0.24f;
        var m = new Move { name = "Pick up", length = reach + 0.5f };
        LowGun(m);
        m.L(0f, From.Body, V(-0.2f, 1.02f, 0.2f), V(0.2f, -0.5f, 1f), V(0.6f, -0.8f, 0f), 0.2f)
         .L(reach, From.Target, V(0f, 0.04f, -0.03f), V(0.15f, -0.6f, 1f), V(0.1f, -1f, -0.4f), 0.15f, true)
         .L(reach + 0.07f, From.Target, V(0f, 0.04f, -0.03f), V(0.15f, -0.6f, 1f), V(0.1f, -1f, -0.4f), 0.7f, true)
         .L(reach + 0.34f, From.Body, V(-0.21f, 1.04f, 0.02f), V(0.2f, -0.8f, -0.3f), V(0.8f, 0f, -0.3f), 0.7f)
         .L(reach + 0.44f, From.Body, V(-0.21f, 1.02f, 0.02f), V(0.2f, -0.8f, -0.3f), V(0.8f, 0f, -0.3f), 0.2f);
        Vector3 lean = V(low ? 44f : 8f, 14f, 0f);
        m.Bend(0f, Vector3.zero, Vector3.zero).Bend(reach, lean, V(low ? -4f : 10f, -8f, 0f)).Bend(reach + 0.1f, lean, V(low ? -4f : 10f, -8f, 0f)).Bend(reach + 0.45f, Vector3.zero, Vector3.zero);
        m.On(0.04f, () => { if (item != null) PutAway(copy); }) // the bag was full, so it is still there
         .On(reach + 0.06f, () => { if (copy != null) copy.transform.SetParent(left.grip, true); })
         .On(reach + 0.12f, () => Sound("Cloth", 0.5f))
         .On(reach + 0.36f, () => PutAway(copy));
        Vector3 from = copy.transform.position, size = copy.transform.localScale;
        tick = () => // the last bit of the way it comes to the hand
        {
            if (copy == null || clock > reach + 0.06f) return;
            float t = Mathf.InverseLerp(reach - 0.1f, reach + 0.05f, clock);
            copy.transform.position = Vector3.Lerp(from, left.grip.position, t * t);
            copy.transform.localScale = size * Mathf.Lerp(1f, 0.7f, t);
        };
        m.stopped = DropHeld;
        Play(m);
    }

    // The gun hand keeps the gun, low and out of the way
    static void LowGun(Move m) => m.Gun(0f, V(0.31f, 1.02f, 0.08f), V(0.05f, -0.65f, 1f), V(0.1f, 1f, 0.6f));

    void AimAt(Transform thing)
    {
        Vector3 shoulder = left.upper.position;
        Collider box = thing.GetComponentInChildren<Collider>();
        Vector3 at = box != null ? box.bounds.center : thing.position;
        if (box != null && (at - shoulder).magnitude > 0.3f) at = Vector3.Lerp(at, box.ClosestPointOnBounds(shoulder), 0.7f);
        aimPoint = target = at;
    }

    void LookForWork()
    {
        kneel = false;
        tick = null;
        if (weapon.IsReloading) { Reload(); return; }

        object thing = interactor.Current;
        if (thing is SearchSpot spot && spot != null)
        {
            if (spot.Searching) { Search(spot); return; }
            if (spot.LockedBy != null) thing = spot.LockedBy;
        }
        if (!(thing is SlowTask task) || task == null || !task.Working) return;
        if (task is KeyLock door) { if (door.Forcing) Force(door); else Unlock(door); }
        else if (task is Generator) Pour(task);
        else Tune(task);
    }

    // One round of digging. It starts again for as long as the search goes on
    void Search(SearchSpot spot)
    {
        AimAt(spot.transform);
        kneel = target.y < player.position.y + 0.8f;
        var m = new Move { name = "Search", length = 1.5f, keepGoing = () => spot != null && spot.Searching };
        LowGun(m);
        Vector3 f = V(0.2f, -0.75f, 0.8f), p = V(0.5f, -0.8f, -0.5f);
        m.L(0f, From.Target, V(-0.05f, 0.12f, -0.1f), f, p, 0.2f)
         .L(0.22f, From.Target, V(-0.08f, 0f, 0.02f), f, p, 0.3f, true)
         .L(0.42f, From.Target, V(0.06f, 0.01f, 0.04f), V(0.5f, -0.7f, 0.7f), p, 0.55f)
         .L(0.62f, From.Target, V(0.09f, 0.07f, -0.03f), f, p, 0.7f)
         .L(0.82f, From.Target, V(0.03f, -0.01f, 0.06f), V(-0.2f, -0.8f, 0.7f), V(0.1f, -0.7f, -0.7f), 0.2f, true)
         .L(1.05f, From.Target, V(-0.1f, 0.01f, 0.03f), V(-0.3f, -0.7f, 0.7f), V(0.3f, -0.8f, -0.5f), 0.5f)
         .L(1.3f, From.Target, V(-0.04f, 0.09f, -0.07f), f, p, 0.6f);
        Vector3 lean = V(kneel ? 34f : 16f, 8f, 0f);
        m.Bend(0f, lean, V(14f, -6f, 0f)).Bend(0.5f, lean + V(3f, 4f, 2f), V(16f, 4f, 3f)).Bend(1f, lean + V(0f, -5f, -2f), V(14f, -12f, -3f)).Bend(1.45f, lean, V(14f, -6f, 0f));
        m.stopped = DropHeld;
        Play(m);
    }

    void Unlock(KeyLock door)
    {
        AimAt(door.transform);
        kneel = target.y < player.position.y + 0.7f;
        GameObject key = null;
        var m = new Move { name = "Unlock", length = 1.1f, stay = true, keepGoing = () => door != null && door.Working };
        LowGun(m);
        Vector3 f = V(0.15f, 0.1f, 1f);
        m.L(0f, From.Body, V(-0.2f, 1f, 0.1f), V(0.1f, -1f, 0.1f), V(1f, 0f, 0f), 0.7f)
         .L(0.32f, From.Target, V(0f, 0f, -0.16f), f, V(1f, 0f, 0f), 0.75f)
         .L(0.5f, From.Target, V(0f, 0f, -0.1f), f, V(1f, 0f, 0f), 0.75f, true)
         .L(0.78f, From.Target, V(0f, 0f, -0.1f), f, V(0.1f, -1f, 0f), 0.75f, true)  // turn it
         .L(1.1f, From.Target, V(0f, 0f, -0.09f), f, V(0.1f, -1f, 0f), 0.75f, true);
        m.Bend(0f, Vector3.zero, Vector3.zero).Bend(0.45f, V(8f, 8f, 0f), V(12f, -4f, 4f)).Bend(1f, V(10f, 8f, 0f), V(12f, -4f, 7f));
        m.On(0.02f, () =>
         {
             if (door.Key == null || door.Key.worldPrefab == null) return;
             key = Hold(left, door.Key.worldPrefab, V(0f, 0.02f, 0.05f), Quaternion.identity, 0.8f);
         })
         .On(0.5f, () => Sound("Key_In")).On(0.74f, () => Sound("Latch"));
        m.done = m.stopped = DropHeld;
        Play(m);
    }

    // Throw your weight against it, again and again
    void Force(KeyLock door)
    {
        AimAt(door.transform);
        kneel = false;
        var m = new Move { name = "Force", length = 0.9f, keepGoing = () => door != null && door.Working };
        m.Gun(0f, V(0.16f, 1.2f, 0.12f), V(-0.8f, 0.5f, 0.5f), V(0.3f, 1f, 0f)).Gun(0.42f, V(0.16f, 1.22f, 0.06f), V(-0.8f, 0.6f, 0.4f), V(0.3f, 1f, 0f))
         .Gun(0.56f, V(0.12f, 1.22f, 0.26f), V(-0.9f, 0.4f, 0.4f), V(0.3f, 1f, 0f), true).Gun(0.9f, V(0.16f, 1.2f, 0.12f), V(-0.8f, 0.5f, 0.5f), V(0.3f, 1f, 0f));
        Vector3 f = V(0.15f, 1f, 0.25f), p = V(0f, -0.2f, 1f);
        m.L(0f, From.Target, V(0f, 0.15f, -0.1f), f, p, 0.1f).L(0.4f, From.Target, V(0f, 0.16f, -0.32f), f, p, 0.2f).L(0.56f, From.Target, V(0f, 0.14f, 0f), f, p, 0.05f, true)
         .L(0.68f, From.Target, V(0f, 0.14f, 0f), f, p, 0.05f);
        m.Bend(0f, V(4f, 10f, 0f), Vector3.zero).Bend(0.42f, V(-14f, 6f, -4f), V(6f, -4f, 0f)).Bend(0.52f, V(34f, 42f, 8f), V(-12f, -20f, 8f)).Bend(0.64f, V(30f, 40f, 8f), V(-12f, -20f, 8f)).Bend(0.9f, V(4f, 10f, 0f), Vector3.zero);
        m.On(0.52f, () => Sound("Slam"));
        m.stopped = DropHeld;
        Play(m);
    }

    // Both hands on the fuel can, tipping it further and further
    void Pour(SlowTask task)
    {
        AimAt(task.transform);
        kneel = false;
        GameObject can = null;
        var m = new Move { name = "Pour", length = 1.4f, stay = true, keepGoing = () => task != null && task.Working };
        PutGunAway(m);
        Quaternion level = Quaternion.identity, tipped = Quaternion.Euler(62f, 0f, 0f);
        Key Can(float t, Vector3 at, Quaternion tip, bool leftHand)
        {
            // The right hand has the handle on top, the left hand lifts the bottom
            Vector3 place = at + tip * (leftHand ? V(0f, -0.12f, -0.12f) : V(0f, 0.2f, 0f));
            return new Key { time = t, at = place, fingers = tip * (leftHand ? V(0.6f, -0.2f, 1f) : V(-1f, 0f, 0.25f)), palm = tip * (leftHand ? V(0f, 0.9f, 0.5f) : V(0f, -1f, 0f)), curl = leftHand ? 0.25f : 0.85f };
        }
        Vector3 up = V(0.02f, 1.02f, 0.36f), over = V(0.02f, 1.14f, 0.42f);
        m.right.Add(Can(0.65f, up, level, false)); m.right.Add(Can(1.1f, over, Quaternion.Euler(45f, 0f, 0f), false)); m.right.Add(Can(1.4f, over, tipped, false));
        m.L(0f, From.Body, V(-0.16f, 1.1f, 0.26f), V(0.4f, -0.1f, 1f), V(0.8f, -0.5f, 0f), 0.35f);
        m.left.Add(Can(0.65f, up, level, true)); m.left.Add(Can(1.1f, over, Quaternion.Euler(45f, 0f, 0f), true)); m.left.Add(Can(1.4f, over, tipped, true));
        m.Bend(0f, Vector3.zero, Vector3.zero).Bend(0.7f, V(-4f, 0f, 0f), V(10f, 0f, 0f)).Bend(1.4f, V(14f, 0f, 0f), V(16f, 0f, 0f));
        m.On(0.5f, () => can = fuelCan == null ? null : Hold(right, fuelCan, V(0f, 0.2f, 0f), Quaternion.LookRotation(Vector3.right, Vector3.down), 0.85f));
        m.done = m.stopped = () => { DropHeld(); GunTo(hand); };
        Play(m);
    }

    // Turning dials on the radio
    void Tune(SlowTask task)
    {
        AimAt(task.transform);
        var m = new Move { name = "Radio", length = 1.6f, keepGoing = () => task != null && task.Working };
        LowGun(m);
        Vector3 f = V(0.15f, 0.1f, 1f);
        m.L(0f, From.Target, V(-0.05f, 0.05f, -0.08f), f, V(1f, -0.3f, 0f), 0.5f).L(0.3f, From.Target, V(-0.05f, 0.05f, -0.04f), f, V(1f, -0.3f, 0f), 0.6f, true)
         .L(0.6f, From.Target, V(-0.05f, 0.05f, -0.04f), f, V(0f, -1f, 0f), 0.6f, true).L(0.9f, From.Target, V(0.08f, 0.02f, -0.06f), f, V(1f, -0.3f, 0f), 0.45f, true)
         .L(1.3f, From.Target, V(0.08f, 0.02f, -0.05f), f, V(0f, -1f, 0f), 0.6f, true);
        m.Bend(0f, V(8f, 6f, 0f), V(10f, -4f, 0f)).Bend(0.8f, V(9f, 8f, 0f), V(12f, 2f, 6f)).Bend(1.55f, V(8f, 6f, 0f), V(10f, -4f, 0f));
        m.On(0.4f, () => Sound("Latch", 0.4f)).On(1.1f, () => Sound("Latch", 0.4f));
        m.stopped = DropHeld;
        Play(m);
    }
}
