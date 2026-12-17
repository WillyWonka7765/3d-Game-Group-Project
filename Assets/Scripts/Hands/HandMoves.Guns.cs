using System;
using UnityEngine;

// Reloading and changing guns.
public partial class HandMoves
{
    static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

    // Left hand around a magazine, from the side
    static readonly Vector3 AroundF = V(0.15f, 0.1f, 1f), AroundP = V(1f, 0f, -0.15f);
    // Left hand at the pouch on the left hip
    static readonly Vector3 Pouch = V(-0.19f, 0.98f, 0.1f), PouchF = V(0.1f, -1f, 0.1f), PouchP = V(1f, 0.1f, 0f);
    // Left hand under the front of a long gun
    static readonly Vector3 UnderF = V(0.75f, 0.3f, 0.6f), UnderP = V(0f, 1f, -0.4f);

    static readonly Vector3 PistolF = V(0.5f, 0.3f, 0.8f), PistolP = V(0.8f, 0.2f, -0.5f);

    float pistolRun;
    Vector3 pistolChest;
    int lastPistolFrame = -2;

    // A pistol has no stock. Put the grip in front of the chest and solve both elbows
    // from that shared position instead of pulling the left hand across to the right hip.
    public void CarryPistol(Vector3 hold, float support, float dt)
    {
        // Filter the chest offset locally so the switch to the leaning run clip doesn't
        // snap the hands forward. World movement and turns still follow the player exactly.
        Vector3 offset = Quaternion.Inverse(player.rotation) * (chest.position - player.position) - ChestStanding;
        float target = body.SprintPose ? 1f : 0f;
        bool resume = Time.frameCount - lastPistolFrame > 1;
        lastPistolFrame = Time.frameCount;
        pistolChest = resume ? offset : Vector3.Lerp(pistolChest, offset, 1f - Mathf.Exp(-16f * dt));
        pistolRun = resume ? target : Mathf.MoveTowards(pistolRun, target, dt / 0.2f);
        float run = Mathf.SmoothStep(0f, 1f, pistolRun);
        float carry = body.CarryWeight;
        if (carry > 0f)
        {
            Vector3 at = Vector3.Lerp(V(0.035f, 1.27f, 0.51f), V(0.045f, 1.19f, 0.40f), run);
            Quaternion barrel = player.rotation * Quaternion.Euler(7f + 6f * run, -3f - 5f * run, 0f);
            right.turn = barrel * Quaternion.Inverse(gunInHandTurn);
            right.wrist = player.position + player.rotation * (at + pistolChest) - right.turn * gunInHandAt;
            right.curl = -1f;
            Apply(right, carry, false);
        }
        SupportPose(hold, out left.wrist, out left.turn);
        left.curl = 0.6f;
        Apply(left, support, false);
    }

    // Match the palm centre and wrist angle at the start and end of the reload.
    public void SupportPose(Vector3 hold, out Vector3 wrist, out Quaternion rotation)
    {
        Quaternion palm = weapon.Gun.pistolGrip ? Quaternion.LookRotation(PistolF, PistolP)
                                             : Quaternion.LookRotation(UnderF, UnderP);
        rotation = gunT.rotation * palm * Quaternion.Inverse(left.turnIn);
        wrist = gunT.TransformPoint(hold) - rotation * left.gripIn;
    }

    Transform slide;
    Vector3 slideAt;

    // The part that is pulled back and let go during a reload (a slide or a pump)
    string pullPart;
    float pullFrom, pullTo, pullEnd, pullLength;

    Transform Part(string n) => belt.Model.Find(n);

    void ShowGunParts()
    {
        Transform mag = Part("Magazine");
        if (mag != null) mag.gameObject.SetActive(true);
        if (slide != null) slide.localPosition = slideAt;
        slide = null;
        pullPart = null;
    }

    void MoveParts()
    {
        if (pullPart == null || move == null || clock < pullFrom) return;
        if (clock > pullEnd) { if (slide != null) slide.localPosition = slideAt; slide = null; pullPart = null; return; }
        if (slide == null)
        {
            slide = Part(pullPart);
            if (slide == null) { pullPart = null; return; }
            slideAt = slide.localPosition;
        }
        float t = clock < pullTo ? Mathf.SmoothStep(0f, 1f, (clock - pullFrom) / (pullTo - pullFrom)) : 1f - (clock - pullTo) / (pullEnd - pullTo);
        slide.localPosition = slideAt + slide.parent.InverseTransformVector(-gunT.forward * (pullLength * t));
    }

    void Pull(string part, float from, float to, float end, float length)
    {
        pullPart = part; pullFrom = from; pullTo = to; pullEnd = end; pullLength = length;
    }

    void Reload()
    {
        Move m = belt.Current == 0 ? RifleReload() : belt.Current == 1 ? PistolReload() : ShotgunReload();
        Sound("Grip_Shift", belt.Current == 1 ? 0.55f : 1f);
        m.keepGoing = () => weapon.IsReloading || clock > m.length - 0.5f;
        m.done = ShowGunParts;
        m.stopped = DropHeld;
        Play(m);
    }

    // A copy of the gun's own magazine, held the way the hand will hold it inside the gun
    GameObject MagazineInHand(Vector3 gripAt)
    {
        Transform mag = Part("Magazine");
        Quaternion back = Quaternion.Inverse(Quaternion.LookRotation(AroundF, AroundP)), gun = Quaternion.Inverse(gunT.rotation);
        GameObject g = Hold(left, mag.gameObject, back * (gun * (mag.position - gunT.position) - gripAt), back * (gun * mag.rotation));
        g.SetActive(true);
        return g;
    }

    Move RifleReload()
    {
        Vector3 grab = V(0f, -0.075f, 0.135f);
        GameObject mag = null;
        var m = new Move { name = "Rifle reload", length = 2.4f };
        m.speed = m.length / weapon.ReloadTime;

        m.Gun(0f, V(0.17f, 1.19f, 0.27f), V(-0.35f, 0.28f, 1f), V(0.45f, 1f, 0f))
         .Gun(0.42f, V(0.17f, 1.21f, 0.28f), V(-0.4f, 0.38f, 1f), V(0.7f, 1f, 0f))
         .Gun(0.52f, V(0.17f, 1.23f, 0.27f), V(-0.4f, 0.45f, 1f), V(0.6f, 1f, 0f))       // kicks up as the magazine comes out
         .Gun(1.28f, V(0.17f, 1.21f, 0.28f), V(-0.42f, 0.4f, 1f), V(0.75f, 1f, 0f))
         .Gun(1.4f, V(0.17f, 1.235f, 0.27f), V(-0.4f, 0.42f, 1f), V(0.7f, 1f, 0f), true) // pushed up by the new one
         .Gun(1.72f, V(0.16f, 1.2f, 0.29f), V(-0.35f, 0.2f, 1f), V(-0.45f, 1f, 0f))
         .Gun(1.88f, V(0.17f, 1.19f, 0.25f), V(-0.35f, 0.24f, 1f), V(-0.5f, 1f, 0f), true)
         .Gun(1.98f, V(0.16f, 1.2f, 0.3f), V(-0.35f, 0.18f, 1f), V(-0.4f, 1f, 0f))
         .Gun(2.4f, V(0.14f, 1.16f, 0.27f), V(-0.45f, 0.05f, 1f), V(0.1f, 1f, 0f));

        m.L(0f, From.Gun, V(0f, 0.03f, 0.28f), UnderF, UnderP, 0.55f)
         .L(0.28f, From.Gun, grab, AroundF, AroundP, 0.35f, true)
         .L(0.4f, From.Gun, grab, AroundF, AroundP, 0.75f, true)
         .L(0.56f, From.Gun, grab + V(-0.02f, -0.17f, 0.03f), AroundF, AroundP, 0.75f)
         .L(0.68f, From.Body, V(-0.2f, 1.08f, 0.3f), V(0.2f, -0.4f, 1f), V(0.4f, -1f, 0f), 0.15f) // let it fall
         .L(0.88f, From.Body, Pouch, PouchF, PouchP, 0.3f, true)
         .L(0.98f, From.Body, Pouch, PouchF, PouchP, 0.75f)
         .L(1.24f, From.Gun, grab + V(-0.01f, -0.15f, 0.03f), AroundF, AroundP, 0.75f)
         .L(1.4f, From.Gun, grab, AroundF, AroundP, 0.75f, true)
         .L(1.5f, From.Gun, grab + V(-0.05f, -0.04f, 0f), AroundF, AroundP, 0.2f)
         .L(1.72f, From.Gun, V(0.01f, 0.15f, 0.13f), V(1f, -0.35f, 0.1f), V(0.15f, -1f, 0f), 0.5f, true) // over the top, onto the bolt
         .L(1.88f, From.Gun, V(0.01f, 0.15f, 0.02f), V(1f, -0.35f, 0.1f), V(0.15f, -1f, 0f), 0.75f, true)
         .L(2f, From.Gun, V(-0.03f, 0.17f, 0.1f), V(1f, -0.1f, 0.3f), V(0.15f, -1f, 0f), 0.2f)
         .L(2.22f, From.Gun, V(0f, 0.03f, 0.28f), UnderF, UnderP, 0.55f);

        m.Bend(0f, V(4f, 0f, 0f), V(14f, -8f, 0f)).Bend(0.5f, V(6f, -5f, 0f), V(22f, -10f, 4f)).Bend(0.9f, V(8f, -8f, -4f), V(26f, -20f, 0f))
         .Bend(1.4f, V(5f, -2f, 0f), V(20f, -8f, 4f)).Bend(1.85f, V(3f, 6f, 0f), V(10f, -4f, 0f)).Bend(2.3f, Vector3.zero, Vector3.zero);

        m.On(0.42f, () => { Sound("Mag_Out"); mag = MagazineInHand(grab); Part("Magazine").gameObject.SetActive(false); })
         .On(0.66f, () => LetGo(mag, player.TransformDirection(V(-0.5f, -0.3f, 0.5f))))
         .On(0.92f, () => { Sound("Mag_Draw"); mag = MagazineInHand(grab); })
         .On(1.4f, () => { Sound("Mag_In"); PutAway(mag); Part("Magazine").gameObject.SetActive(true); })
         .On(1.8f, () => Sound("Bolt_Back")).On(1.95f, () => Sound("Bolt_Forward"));
        return m;
    }

    Move PistolReload()
    {
        Vector3 grab = V(0f, -0.085f, -0.03f), axis = V(0f, 0.978f, 0.208f); // the magazine slides along the slanted grip
        Vector3 hold = weapon.Gun.leftHand, holdF = PistolF, holdP = PistolP;
        Vector3 overF = V(1f, -0.25f, 0.25f), overP = V(0.1f, -1f, 0f);
        GameObject mag = null;
        var m = new Move { name = "Pistol reload", length = 1.75f };
        m.speed = m.length / weapon.ReloadTime;

        m.Gun(0f, V(0.09f, 1.28f, 0.34f), V(-0.25f, 0.25f, 1f), V(0.3f, 1f, 0f))
         .Gun(0.16f, V(0.1f, 1.33f, 0.33f), V(-0.3f, 0.5f, 1f), V(0.65f, 1f, 0f), true)  // a flick throws the old one out
         .Gun(0.28f, V(0.1f, 1.31f, 0.34f), V(-0.3f, 0.38f, 1f), V(0.5f, 1f, 0f))
         .Gun(0.86f, V(0.09f, 1.31f, 0.33f), V(-0.3f, 0.42f, 1f), V(0.55f, 1f, 0f))
         .Gun(0.96f, V(0.09f, 1.335f, 0.33f), V(-0.3f, 0.42f, 1f), V(0.5f, 1f, 0f), true)
         .Gun(1.2f, V(0.07f, 1.32f, 0.34f), V(-0.25f, 0.12f, 1f), V(-0.15f, 1f, 0f))
         .Gun(1.36f, V(0.07f, 1.32f, 0.37f), V(-0.22f, 0.1f, 1f), V(-0.2f, 1f, 0f), true)
         .Gun(1.75f, V(0.08f, 1.26f, 0.36f), V(-0.2f, 0f, 1f), V(0f, 1f, 0f));

        m.L(0f, From.Gun, hold, holdF, holdP, 0.6f)
         .L(0.36f, From.Body, Pouch, PouchF, PouchP, 0.3f, true)
         .L(0.46f, From.Body, Pouch, PouchF, PouchP, 0.75f)
         .L(0.8f, From.Gun, grab - axis * 0.12f, AroundF, AroundP, 0.75f)
         .L(0.96f, From.Gun, grab, AroundF, AroundP, 0.75f, true)
         .L(1.04f, From.Gun, grab + V(-0.04f, -0.03f, 0f), AroundF, AroundP, 0.3f)
         .L(1.22f, From.Gun, V(0f, 0.12f, 0f), overF, overP, 0.65f, true) // hand over the slide
         .L(1.36f, From.Gun, V(0f, 0.12f, -0.045f), overF, overP, 0.75f, true)
         .L(1.44f, From.Gun, V(-0.03f, 0.14f, -0.07f), V(1f, 0.1f, 0.3f), overP, 0.2f)
         .L(1.66f, From.Gun, hold, holdF, holdP, 0.6f);

        m.Bend(0f, V(2f, 0f, 0f), V(8f, -4f, 0f)).Bend(0.4f, V(5f, -8f, -3f), V(18f, -14f, 0f))
         .Bend(0.95f, V(3f, -3f, 0f), V(14f, -4f, 3f)).Bend(1.6f, Vector3.zero, Vector3.zero);

        m.On(0.12f, () =>
        {
            Sound("Pistol_Out", 0.8f);
            Transform own = Part("Magazine");
            mag = MagazineInHand(grab);
            mag.transform.SetPositionAndRotation(own.position, own.rotation);
            own.gameObject.SetActive(false);
            LetGo(mag, gunT.rotation * -axis * 1.2f);
        });
        m.On(0.4f, () => { Sound("Mag_Draw"); mag = MagazineInHand(grab); })
         .On(0.95f, () => { Sound("Pistol_In", 0.8f); PutAway(mag); Part("Magazine").gameObject.SetActive(true); })
         .On(1.24f, () => Sound("Slide_Back", 0.8f)).On(1.4f, () => Sound("Slide_Forward", 0.8f));
        Pull("Slide", 1.24f, 1.36f, 1.41f, 0.042f);
        return m;
    }

    // Shells go in one at a time, so firing can stop it at any moment
    Move ShotgunReload()
    {
        int shells = Mathf.Min(weapon.MagazineSize - weapon.AmmoInMag, weapon.ReserveAmmo);
        float start = Weapon.ShellStart, each = weapon.ReloadTime, end = start + shells * each;
        Vector3 port = V(0f, 0f, 0.1f), belly = V(0.75f, 0.7f, 0f), barrel = V(-0.45f, 0.3f, 1f), pump = weapon.Gun.leftHand;
        Vector3 pouch = Pouch + V(0.04f, 0.06f, 0.03f), pouchF = V(0.3f, -1f, 0.2f), pouchP = V(1f, 0.1f, 0.2f);
        var m = new Move { name = "Shotgun reload", length = end + Weapon.ShellEnd };
        GameObject one = null;

        m.Gun(0f, V(0.17f, 1.17f, 0.25f), V(-0.35f, 0.2f, 1f), V(0.3f, 1f, 0f)).Gun(start, V(0.17f, 1.2f, 0.24f), barrel, belly);
        m.L(0f, From.Gun, pump, UnderF, UnderP, 0.55f);
        for (int i = 0; i < shells; i++)
        {
            float t = start + i * each;
            string seatSound = i % 2 == 0 ? "Shell_In" : "Shell_Seat";
            m.Gun(t + each * 0.78f, V(0.17f, 1.2f, 0.24f), barrel, belly).Gun(t + each * 0.92f, V(0.175f, 1.208f, 0.262f), barrel + V(0f, 0.04f, 0f), belly);
            m.L(t + each * 0.05f, From.Body, pouch, pouchF, pouchP, 0.35f, true)
             .L(t + each * 0.22f, From.Body, pouch, pouchF, pouchP, 0.62f)
             .L(t + each * 0.66f, From.Gun, port + V(-0.01f, -0.05f, -0.02f), V(0.35f, 0.1f, 1f), V(0.35f, 1f, 0f), 0.55f)
             .L(t + each * 0.88f, From.Gun, port + V(0f, -0.022f, 0.06f), V(0.3f, 0.25f, 1f), V(0.35f, 1f, 0f), 0.4f, true);
            m.On(t + each * 0.14f, () => { Sound("Mag_Draw", 0.5f); one = Hold(left, shell, V(0.015f, 0.022f, 0.03f), Quaternion.identity); })
             .On(t + each * 0.86f, () => { Sound(seatSound); PutAway(one); });
        }
        m.L(end + 0.2f, From.Gun, pump, UnderF, UnderP, 0.6f, true).L(end + 0.32f, From.Gun, pump - V(0f, 0f, 0.095f), UnderF, UnderP, 0.6f, true)
         .L(end + 0.43f, From.Gun, pump, UnderF, UnderP, 0.6f, true);
        m.Gun(end + 0.2f, V(0.15f, 1.2f, 0.26f), V(-0.35f, 0.25f, 1f), V(0.1f, 1f, 0f)).Gun(end + 0.32f, V(0.15f, 1.19f, 0.28f), V(-0.35f, 0.3f, 1f), V(0.1f, 1f, 0f), true)
         .Gun(end + 0.43f, V(0.15f, 1.2f, 0.25f), V(-0.35f, 0.22f, 1f), V(0.1f, 1f, 0f));
        m.On(end + 0.22f, () => Sound("Pump_Back")).On(end + 0.36f, () => Sound("Pump_Forward"));
        m.Bend(0f, V(3f, 0f, 0f), V(10f, -6f, 0f)).Bend(start, V(6f, -6f, 0f), V(22f, -12f, 4f)).Bend(end, V(6f, -6f, 0f), V(22f, -12f, 4f)).Bend(end + 0.4f, Vector3.zero, Vector3.zero);
        Pull("Pump", end + 0.2f, end + 0.32f, end + 0.43f, 0.095f);
        return m;
    }

    /// <summary>Put this gun away and take out another. The swap itself happens out of sight, behind the back.</summary>
    public void ChangeGun(int to, Action swap)
    {
        if (move != null) return;
        bool fromHip = belt.Current == GunBelt.Pistol, toHip = to == GunBelt.Pistol, swapped = false;
        var m = new Move { name = "Change gun", length = 0.75f };
        Ready(m, 0f);
        AtHolster(m, 0.26f, fromHip);
        AtHolster(m, 0.36f, toHip);
        Ready(m, 0.75f);
        m.L(0.1f, From.Body, V(-0.16f, 1.08f, 0.26f), V(0.4f, -0.2f, 1f), V(0.8f, -0.4f, 0f), 0.35f);
        m.Bend(0f, Vector3.zero, Vector3.zero).Bend(0.28f, V(2f, 12f, fromHip ? 4f : -3f), V(6f, fromHip ? 10f : -6f, 0f)).Bend(0.7f, Vector3.zero, Vector3.zero);
        m.On(0.1f, () => Sound("Cloth", 0.8f)).On(0.31f, () => { swapped = true; swap(); }).On(0.5f, () => Sound("Gun_Ready", 0.7f));
        m.stopped = () => { if (!swapped) swap(); };
        Play(m);
    }

    // The right hand with the gun, low and ready in front
    static void Ready(Move m, float t) => m.Gun(t, V(0.15f, 1.12f, 0.26f), V(-0.5f, -0.05f, 1f), V(0.1f, 1f, 0f));

    // The right hand with the gun, where the gun is kept
    static void AtHolster(Move m, float t, bool onHip)
    {
        if (onHip) m.Gun(t, V(0.24f, 0.98f, 0.02f), V(0.05f, -1f, 0.15f), V(0f, 0.15f, 1f));
        else m.Gun(t, V(0.2f, 1.5f, -0.04f), V(-0.25f, 0.75f, -0.7f), V(0.1f, 0.7f, 0.75f));
    }
}
