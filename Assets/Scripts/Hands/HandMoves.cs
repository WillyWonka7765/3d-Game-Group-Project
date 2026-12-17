using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Everything the player does with their hands: reloading, healing, grenades, picking things up, opening locks.
/// A move is a list of keys (where each hand is, and when) plus things that happen at a moment (a magazine drops, a sound plays).
/// It is laid over the normal walking animation, so every move also works while walking or crouching.
/// The moves themselves are in HandMoves.Guns and HandMoves.Items.
/// </summary>
[DefaultExecutionOrder(200)] // after SurvivorAnimator and GunBelt have posed the body
public partial class HandMoves : MonoBehaviour
{
    public static HandMoves Instance { get; private set; }

    [SerializeField] GunBelt belt;
    [SerializeField] AudioSource voice;
    [SerializeField] AudioClip[] sounds;

    [Header("Things in the hands")]
    [SerializeField] GameObject shell;
    [SerializeField] GameObject bandageRoll, bandageWrap, traumaKit, injector, grenadeInHand, fuelCan;

    // Where a key is measured from
    enum From { Body, Gun, RightHand, LeftArm, Target, Pose }

    struct Key
    {
        public float time;
        public From from;
        public Vector3 at;       // Body: metres from the feet of a standing player. Gun: metres from the grip
        public Vector3 fingers;  // which way the fingers point (gun held: the barrel)
        public Vector3 palm;     // which way the palm faces (gun held: up)
        public float curl;       // 0 = flat hand, 1 = fist, below 0 = leave the fingers alone
        public bool gun;         // this places the gun, and the hand follows
        public bool stop;        // come to a full stop here
        public Quaternion turn;  // only for From.Pose
    }

    struct Lean { public float time; public Vector3 spine, head; } // degrees: x = forward, y = right, z = tilt

    class Move
    {
        public string name;
        public float length, speed = 1f;
        public bool stay;        // wait in the last pose until something else starts
        public bool leftFirst;   // the right hand works on the left arm
        public Func<bool> keepGoing;
        public Action done, stopped;
        public readonly List<Key> left = new List<Key>(), right = new List<Key>();
        public readonly List<Lean> leans = new List<Lean>();
        public readonly List<(float time, Action what)> events = new List<(float, Action)>();

        public Move L(float t, From from, Vector3 at, Vector3 fingers, Vector3 palm, float curl = 0.5f, bool stop = false)
        { left.Add(new Key { time = t, from = from, at = at, fingers = fingers, palm = palm, curl = curl, stop = stop }); return this; }
        public Move R(float t, From from, Vector3 at, Vector3 fingers, Vector3 palm, float curl = 0.5f, bool stop = false)
        { right.Add(new Key { time = t, from = from, at = at, fingers = fingers, palm = palm, curl = curl, stop = stop }); return this; }
        public Move Gun(float t, Vector3 at, Vector3 barrel, Vector3 up, bool stop = false)
        { right.Add(new Key { time = t, at = at, fingers = barrel, palm = up, curl = -1f, gun = true, stop = stop }); return this; }
        public Move Bend(float t, Vector3 spine, Vector3 head) { leans.Add(new Lean { time = t, spine = spine, head = head }); return this; }
        public Move On(float t, Action what) { events.Add((t, what)); return this; }
    }

    class Arm
    {
        public Transform upper, lower, hand, grip;
        public Transform[] fingers;
        public Quaternion turnIn;   // hand bone -> fingers forward, palm up
        public Vector3 gripIn;      // middle of the palm, seen from the hand bone
        public float side;
        public Vector3 wrist; public Quaternion turn; public float curl = -1f; // what the move asks for
        public Vector3 lastAt; public Quaternion lastTurn = Quaternion.identity; public float lastCurl = -1f;
    }

    Transform player, chest, spineLow, spineMid, head, cam, gunT, hand, back, hip;
    Arm left, right;
    Weapon weapon;
    Interactor interactor;
    PlayerInputReader input;
    SurvivorAnimator body;
    CharacterController feet;
    Animator animator;
    Vector3 gunAt, gunInHandAt, target;
    Vector3? aimPoint; // the thing being touched
    Quaternion gunTurn, gunInHandTurn;
    Transform gunGoing;
    float gunMove = 1f;

    Move move;
    float clock, weight;
    int nextEvent;
    Vector3 spineLean, headLean;
    static readonly int CrouchId = Animator.StringToHash("Crouch");
    readonly List<GameObject> held = new List<GameObject>();

    /// <summary>True while a move is using the hands, so nothing else should.</summary>
    public bool Busy => move != null;
    public string Current => move?.name;
    /// <summary>Every sound that plays, for tools.</summary>
    public event Action<AudioClip, float> SoundPlayed;

    void Awake()
    {
        Instance = this;
        GameObject p = GameObject.FindGameObjectWithTag("Player");
        weapon = FindAnyObjectByType<Weapon>();
        if (p == null || weapon == null) { enabled = false; return; }
        player = p.transform;
        animator = p.GetComponentInChildren<Animator>();
        interactor = p.GetComponent<Interactor>();
        input = p.GetComponent<PlayerInputReader>();
        body = p.GetComponent<SurvivorAnimator>();
        feet = p.GetComponent<CharacterController>();
        cam = Camera.main.transform;
        chest = animator.GetBoneTransform(HumanBodyBones.UpperChest);
        spineLow = animator.GetBoneTransform(HumanBodyBones.Spine);
        spineMid = animator.GetBoneTransform(HumanBodyBones.Chest);
        head = animator.GetBoneTransform(HumanBodyBones.Head);
        left = MakeArm(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, HumanBodyBones.LeftIndexProximal, HumanBodyBones.LeftLittleProximal, -1f);
        right = MakeArm(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, HumanBodyBones.RightIndexProximal, HumanBodyBones.RightLittleProximal, 1f);

        gunT = weapon.transform;
        hand = gunT.parent;
        gunAt = gunT.localPosition;
        gunTurn = gunT.localRotation;
        gunInHandAt = Quaternion.Inverse(hand.rotation) * (gunT.position - hand.position);
        gunInHandTurn = Quaternion.Inverse(hand.rotation) * gunT.rotation;
        foreach (Transform t in animator.GetComponentsInChildren<Transform>()) if (t.name == "Rifle on back") back = t;
        hip = new GameObject("Pistol on hip").transform;
        hip.SetParent(animator.GetBoneTransform(HumanBodyBones.Hips), false);
        hip.position = player.TransformPoint(0.2f, 0.9f, 0.03f);
        hip.rotation = player.rotation * Quaternion.LookRotation(new Vector3(0.06f, -1f, 0.05f), Vector3.forward);
    }

    Arm MakeArm(HumanBodyBones upper, HumanBodyBones lower, HumanBodyBones handBone, HumanBodyBones index, HumanBodyBones little, float side)
    {
        var a = new Arm { upper = animator.GetBoneTransform(upper), lower = animator.GetBoneTransform(lower), hand = animator.GetBoneTransform(handBone), side = side };
        Transform i = animator.GetBoneTransform(index), l = animator.GetBoneTransform(little);
        Vector3 fingers = ((i.position + l.position) * 0.5f - a.hand.position).normalized;
        Vector3 palm = Vector3.Cross(fingers, i.position - l.position).normalized * side;
        a.turnIn = Quaternion.Inverse(a.hand.rotation) * Quaternion.LookRotation(fingers, palm);
        a.gripIn = a.turnIn * new Vector3(0f, 0.03f, 0.085f);
        a.grip = new GameObject("Grip").transform; // z = fingers, y = out of the palm
        a.grip.SetParent(a.hand, false);
        a.grip.rotation = a.hand.rotation * a.turnIn;
        a.grip.position = a.hand.position + a.hand.rotation * a.gripIn;
        a.fingers = new Transform[12];
        for (int f = 0; f < 4; f++)
            for (int j = 0; j < 3; j++)
                a.fingers[f * 3 + j] = animator.GetBoneTransform(index + f * 3 + j);
        return a;
    }

    void OnEnable()
    {
        if (input != null) input.InteractPressed += OnInteract;
    }

    void OnDisable()
    {
        if (input != null) input.InteractPressed -= OnInteract;
        if (move != null) EndMove(false);
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // ---------------------------------------------------------------- playing a move

    void Play(Move m)
    {
        if (move != null) EndMove(false);
        if (weight <= 0.01f && carryWeight > 0.01f) // holding something: start from where the arms are now
        {
            Remember(left);
            Remember(right);
            weight = 1f;
        }
        if (weight > 0.01f) // flow on from the pose we are in
        {
            FlowFrom(left, m.left);
            FlowFrom(right, m.right);
        }
        move = m;
        clock = 0f;
        nextEvent = 0;
        m.events.Sort((a, b) => a.time.CompareTo(b.time));
    }

    void Remember(Arm a)
    {
        a.lastAt = ToBody(a.hand.position);
        a.lastTurn = Quaternion.Inverse(player.rotation) * a.hand.rotation;
    }

    static void FlowFrom(Arm a, List<Key> keys)
    {
        if (keys.Count == 0) return;
        if (keys[0].time < 0.02f) // the first key would be a jump
        {
            if (keys.Count > 1) keys.RemoveAt(0);
            else { Key k = keys[0]; k.time = 0.15f; keys[0] = k; }
        }
        keys.Insert(0, PoseKey(a));
    }

    static Key PoseKey(Arm a) => new Key { time = 0f, from = From.Pose, at = a.lastAt, turn = a.lastTurn, curl = a.lastCurl };

    /// <summary>Drop what you are doing. The hands go back to normal.</summary>
    public void Stop()
    {
        if (move != null) EndMove(false);
        DropHeld();
        Rearm();
    }

    void EndMove(bool finished)
    {
        Move m = move;
        move = null;
        if (finished) m.done?.Invoke(); else m.stopped?.Invoke();
    }

    void Update()
    {
        // Climbing, swimming and dying turn the weapon off and take the gun themselves
        if (!weapon.isActiveAndEnabled)
        {
            if (move != null) { EndMove(false); DropHeld(); }
            weight = carryWeight = 0f;
            gunMove = 1f;
            HideCarried();
            Holding = Carry.Gun; // whoever turned it off has the gun and puts it back in the hand
            weapon.HandsBusy = body.HandsBusy = false;
            return;
        }

        if (move == null) LookForWork();
        if (move != null)
        {
            if (move.keepGoing != null && !move.keepGoing()) Stop();
            else
            {
                clock += Time.deltaTime * move.speed;
                Move m = move;
                while (move == m && nextEvent < m.events.Count && m.events[nextEvent].time <= clock) m.events[nextEvent++].what();
                if (move == m && clock >= m.length && !m.stay) EndMove(true);
            }
        }
        weight = Mathf.MoveTowards(weight, move != null ? 1f : 0f, Time.deltaTime / (move != null ? 0.16f : 0.24f));
        weapon.HandsBusy = body.HandsBusy = move != null || gunT.parent != hand || !belt.Armed;
        UpdateCarry();
        Vector3 going = feet.velocity; going.y = 0f;
        if (move != null && kneel && going.sqrMagnitude < 0.3f) animator.SetBool(CrouchId, true); // the controller sets it back every frame
        MoveGun();
    }

    // ---------------------------------------------------------------- the gun: in the hand, on the back, on the hip

    void GunTo(Transform place)
    {
        if (gunT.parent == place) return;
        gunT.SetParent(place, true);
        gunGoing = place;
        gunMove = 0f;
    }

    Transform Holster => belt.Current == GunBelt.Pistol ? hip : back;

    void MoveGun()
    {
        if (gunMove >= 1f || gunT.parent != gunGoing) return;
        gunMove = Mathf.Min(1f, gunMove + Time.deltaTime / 0.14f);
        bool inHand = gunGoing == hand;
        gunT.localPosition = Vector3.Lerp(gunT.localPosition, inHand ? gunAt : Vector3.zero, gunMove);
        gunT.localRotation = Quaternion.Slerp(gunT.localRotation, inHand ? gunTurn : Quaternion.identity, gunMove);
    }

    // ---------------------------------------------------------------- posing

    void LateUpdate()
    {
        float w = Mathf.SmoothStep(0f, 1f, weight);
        Vector3 spine = Vector3.zero, look = Vector3.zero;
        if (move != null) ReadLeans(out spine, out look);
        float ease = 1f - Mathf.Exp(-11f * Time.deltaTime);
        spineLean = Vector3.Lerp(spineLean, spine, ease);
        headLean = Vector3.Lerp(headLean, look, ease);
        MoveParts();
        if (w <= 0f && carryWeight <= 0f && spineLean.sqrMagnitude < 0.01f && headLean.sqrMagnitude < 0.01f) return;

        Turn(spineLow, spineLean / 3f);
        Turn(spineMid, spineLean / 3f);
        Turn(chest, spineLean / 3f);
        Turn(head, headLean);
        if (w <= 0f && carryWeight <= 0f) return;
        if (move != null && aimPoint is Vector3 thing) // as far as the arm goes, now that the body has leaned over
            target = left.upper.position + Vector3.ClampMagnitude(thing - left.upper.position, 0.56f);

        if (move != null)
        {
            Arm first = move.leftFirst ? left : right, second = move.leftFirst ? right : left;
            Aim(first, first == left ? move.left : move.right);
            Apply(first, w);
            Aim(second, second == left ? move.left : move.right);
            Apply(second, w);
            tick?.Invoke();
            return;
        }
        if (carried != null) HoldCarried();
        else Fade(right, w); // easing out: hold the last pose and let go of it
        if (w > 0f) Fade(left, w);
    }

    void Fade(Arm a, float w)
    {
        a.wrist = FromBody(a.lastAt);
        a.turn = player.rotation * a.lastTurn;
        a.curl = a.lastCurl;
        Apply(a, w);
    }

    void Turn(Transform bone, Vector3 degrees) =>
        bone.rotation = Quaternion.AngleAxis(degrees.y, Vector3.up) * Quaternion.AngleAxis(degrees.x, player.right) * Quaternion.AngleAxis(-degrees.z, player.forward) * bone.rotation;

    void ReadLeans(out Vector3 spine, out Vector3 look)
    {
        spine = look = Vector3.zero;
        List<Lean> k = move.leans;
        if (k.Count == 0) return;
        int i = 0;
        while (i < k.Count - 1 && k[i + 1].time <= clock) i++;
        Lean a = k[i], b = k[Mathf.Min(i + 1, k.Count - 1)];
        float t = b.time > a.time ? Mathf.SmoothStep(0f, 1f, (clock - a.time) / (b.time - a.time)) : 0f;
        spine = Vector3.Lerp(a.spine, b.spine, t);
        look = Vector3.Lerp(a.head, b.head, t);
    }

    static readonly Vector3 ChestStanding = new Vector3(0f, 1.289f, 0.01f);
    Vector3 FromBody(Vector3 p) => chest.position + player.rotation * (p - ChestStanding);
    Vector3 ToBody(Vector3 world) => Quaternion.Inverse(player.rotation) * (world - chest.position) + ChestStanding;

    // Where a key puts the wrist right now
    void Place(Arm a, in Key k, out Vector3 at, out Quaternion turn)
    {
        if (k.from == From.Pose) { at = FromBody(k.at); turn = player.rotation * k.turn; return; }
        if (k.gun)
        {
            turn = player.rotation * Quaternion.LookRotation(k.fingers, k.palm) * Quaternion.Inverse(gunInHandTurn);
            at = FromBody(k.at) - turn * gunInHandAt;
            return;
        }
        Vector3 palm;
        Quaternion frame;
        switch (k.from)
        {
            case From.Gun: frame = gunT.rotation; palm = gunT.position + frame * k.at; break;
            case From.RightHand: frame = right.grip.rotation; palm = right.grip.position + frame * k.at; break;
            case From.LeftArm: // z = from the elbow to the wrist, y = up
                frame = Quaternion.LookRotation(left.hand.position - left.lower.position, Vector3.up);
                palm = left.lower.position + frame * k.at;
                break;
            case From.Target: // z = the way the player faces
                frame = player.rotation;
                palm = target + frame * k.at;
                break;
            default: frame = player.rotation; palm = FromBody(k.at); break;
        }
        turn = frame * Quaternion.LookRotation(k.fingers, k.palm) * Quaternion.Inverse(a.turnIn);
        at = palm - turn * a.gripIn;
    }

    void Aim(Arm a, List<Key> keys)
    {
        if (keys.Count == 0) // this hand is free: leave it to the normal animation
        {
            a.wrist = a.hand.position;
            a.turn = a.hand.rotation;
            a.curl = -1f;
            return;
        }
        int i = 0;
        while (i < keys.Count - 1 && keys[i + 1].time <= clock) i++;
        Key k1 = keys[i];
        Place(a, k1, out Vector3 p1, out Quaternion q1);
        if (move.stay && clock > move.length) p1 += Tremble(a.side);
        if (i == keys.Count - 1 || clock <= k1.time) { a.wrist = p1; a.turn = q1; a.curl = k1.curl; return; }

        Key k2 = keys[i + 1];
        Place(a, k2, out Vector3 p2, out Quaternion q2);
        float gap = Mathf.Max(0.001f, k2.time - k1.time), t = Mathf.Clamp01((clock - k1.time) / gap);
        Vector3 v1 = Vector3.zero, v2 = Vector3.zero, along = (p2 - p1) / gap;
        if (i > 0 && !k1.stop)
        {
            Place(a, keys[i - 1], out Vector3 p0, out _);
            v1 = Through((p1 - p0) / Mathf.Max(0.001f, k1.time - keys[i - 1].time), along);
        }
        if (i + 2 < keys.Count && !k2.stop)
        {
            Place(a, keys[i + 2], out Vector3 p3, out _);
            v2 = Through(along, (p3 - p2) / Mathf.Max(0.001f, keys[i + 2].time - k2.time));
        }
        float t2 = t * t, t3 = t2 * t, s = Mathf.SmoothStep(0f, 1f, t);
        a.wrist = (2f * t3 - 3f * t2 + 1f) * p1 + (t3 - 2f * t2 + t) * gap * v1 + (3f * t2 - 2f * t3) * p2 + (t3 - t2) * gap * v2;
        a.turn = Quaternion.Slerp(q1, q2, s);
        a.curl = k1.curl < 0f || k2.curl < 0f ? (t < 0.5f ? k1.curl : k2.curl) : Mathf.Lerp(k1.curl, k2.curl, s);
    }

    // Nobody holds perfectly still. shake makes it worse, for a grenade that is about to go off
    float shake = 1f;
    Vector3 Tremble(float seed)
    {
        float t = Time.time * (1f + shake * 0.6f);
        return player.rotation * new Vector3(Mathf.PerlinNoise(t, seed * 7f) - 0.5f, Mathf.PerlinNoise(t, 20f + seed * 7f) - 0.5f, Mathf.PerlinNoise(t, 40f + seed * 7f) - 0.5f) * (0.022f * shake);
    }

    // Speed when passing through a key: smooth, but never overshooting
    static Vector3 Through(Vector3 before, Vector3 after) =>
        Vector3.Dot(before, after) <= 0f ? Vector3.zero : Vector3.ClampMagnitude((before + after) * 0.5f, 2f * Mathf.Min(before.magnitude, after.magnitude));

    void Apply(Arm a, float w, bool remember = true)
    {
        if (remember)
        {
            a.lastAt = ToBody(a.wrist);
            a.lastTurn = Quaternion.Inverse(player.rotation) * a.turn;
            a.lastCurl = a.curl;
        }
        Quaternion u = a.upper.localRotation, l = a.lower.localRotation, h = a.hand.localRotation;

        // Two bones and a target make a triangle: find where the elbow goes, then point each bone
        Vector3 shoulder = a.upper.position;
        float upper = Vector3.Distance(shoulder, a.lower.position), lower = Vector3.Distance(a.lower.position, a.hand.position);
        Vector3 line = a.wrist - shoulder;
        float reach = Mathf.Clamp(line.magnitude, Mathf.Abs(upper - lower) + 0.03f, (upper + lower) * 0.995f);
        line = line.sqrMagnitude < 0.0001f ? player.forward : line.normalized;
        float along = (upper * upper - lower * lower + reach * reach) / (2f * reach);
        // The elbow hangs down and out. With the hand above the shoulder it swings out to the side
        float raised = Mathf.InverseLerp(-0.1f, 0.45f, line.y);
        Vector3 hint = Vector3.Lerp(Vector3.down + player.right * (a.side * 0.55f) - player.forward * 0.25f,
                                    player.right * a.side - player.forward * 0.15f + Vector3.down * 0.2f, raised);
        Vector3 elbow = shoulder + line * along + Vector3.ProjectOnPlane(hint, line).normalized * Mathf.Sqrt(Mathf.Max(0f, upper * upper - along * along));
        a.upper.rotation = Quaternion.FromToRotation(a.lower.position - shoulder, elbow - shoulder) * a.upper.rotation;
        a.lower.rotation = Quaternion.FromToRotation(a.hand.position - a.lower.position, shoulder + line * reach - a.lower.position) * a.lower.rotation;

        // A wrist only turns so far: the forearm takes half of the twist
        Vector3 bone = (a.hand.position - a.lower.position).normalized;
        Quaternion extra = a.turn * Quaternion.Inverse(a.hand.rotation);
        float twist = 2f * Mathf.Atan2(Vector3.Dot(new Vector3(extra.x, extra.y, extra.z), bone), extra.w) * Mathf.Rad2Deg;
        a.lower.rotation = Quaternion.AngleAxis(Mathf.DeltaAngle(0f, twist) * 0.5f, bone) * a.lower.rotation;
        a.hand.rotation = a.turn;

        if (w < 1f)
        {
            a.upper.localRotation = Quaternion.Slerp(u, a.upper.localRotation, w);
            a.lower.localRotation = Quaternion.Slerp(l, a.lower.localRotation, w);
            a.hand.localRotation = Quaternion.Slerp(h, a.hand.localRotation, w);
        }
        if (a.curl < 0f) return;
        for (int i = 0; i < a.fingers.Length; i++)
        {
            if (a.fingers[i] == null) continue;
            float bend = i % 3 == 0 ? 62f : i % 3 == 1 ? 80f : 55f;
            Vector3 e = a.fingers[i].localEulerAngles;
            Quaternion goal = Quaternion.Euler(-Mathf.Lerp(6f, bend, a.curl), e.y, e.z);
            a.fingers[i].localRotation = Quaternion.Slerp(a.fingers[i].localRotation, goal, w);
        }
    }

    // ---------------------------------------------------------------- things in the hands

    GameObject Hold(Arm a, GameObject what, Vector3 at, Quaternion turn, float size = 1f)
    {
        GameObject g = Instantiate(what);
        foreach (MonoBehaviour b in g.GetComponentsInChildren<MonoBehaviour>()) Destroy(b);
        foreach (Collider c in g.GetComponentsInChildren<Collider>()) Destroy(c);
        foreach (Light l in g.GetComponentsInChildren<Light>()) Destroy(l);
        g.transform.localScale *= size;
        g.transform.SetPositionAndRotation(a.grip.position + a.grip.rotation * at, a.grip.rotation * turn);
        g.transform.SetParent(a.grip, true);
        held.Add(g);
        return g;
    }

    void PutAway(GameObject g)
    {
        held.Remove(g);
        if (g != null) Destroy(g);
    }

    void DropHeld()
    {
        foreach (GameObject g in held) if (g != null) Destroy(g);
        held.Clear();
        ShowGunParts();
    }

    /// <summary>Let something fall to the ground. It lies there for a while.</summary>
    void LetGo(GameObject g, Vector3 push, float lifetime = 20f)
    {
        if (g == null) return;
        held.Remove(g);
        g.transform.SetParent(null, true);
        g.layer = player.gameObject.layer; // bullets and the camera ignore it
        BoxCollider box = g.AddComponent<BoxCollider>();
        Physics.IgnoreCollision(box, feet);
        Rigidbody rb = g.AddComponent<Rigidbody>();
        rb.mass = 0.3f;
        rb.linearVelocity = feet.velocity + push;
        rb.angularVelocity = UnityEngine.Random.insideUnitSphere * 5f;
        Destroy(g, lifetime);
    }

    void Sound(string clip, float volume = 1f)
    {
        foreach (AudioClip c in sounds)
        {
            if (c == null || c.name != clip) continue;
            voice.transform.position = chest.position;
            voice.PlayOneShot(c, volume);
            SoundPlayed?.Invoke(c, volume);
            return;
        }
    }
}
