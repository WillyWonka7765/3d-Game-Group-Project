using UnityEngine;

/// <summary>
/// Lets the player climb a Ladder: W/S up and down, Shift faster, E to let go.
/// While climbing, the normal movement, jumping and shooting scripts are switched off and the rifle hangs on the back.
/// </summary>
[DefaultExecutionOrder(60)] // after movement and jumping
[RequireComponent(typeof(CharacterController), typeof(ThirdPersonController))]
public class LadderClimber : MonoBehaviour
{
    [SerializeField] Animator animator;
    [SerializeField] Transform gun;
    [Tooltip("Where the rifle hangs while climbing (a child of the chest bone).")]
    [SerializeField] Transform gunOnBack;

    [SerializeField] float climbSpeed = 1.5f;
    [SerializeField] float fastClimbSpeed = 2.2f;

    // These match how the two climbing animations were made
    const float CycleHeight = 0.6f;    // one full left + right step
    const float TopPartHeight = 2.15f; // the last bit, which has its own animation
    const float TopPartTime = 2.4f;
    const float TopPartSpeed = 1.5f;
    const float StepOffStart = 1f / 2.4f;
    const float StepOffHeight = 1.5f;  // climbed during the top part before stepping off
    const float StepOffForward = 1.37f;

    static readonly int ClimbTimeId = Animator.StringToHash("ClimbTime");
    static readonly int SpeedId = Animator.StringToHash("Speed");
    static readonly int ClimbId = Animator.StringToHash("Climb");
    static readonly int ClimbTopId = Animator.StringToHash("ClimbTop");
    static readonly int LocomotionId = Animator.StringToHash("Locomotion");

    public Ladder Current { get; private set; }
    public bool IsClimbing => Current != null;
    /// <summary>On the rungs, so the player can stop or let go (not while stepping on or off).</summary>
    public bool OnRungs => IsClimbing && approach >= 1f && top < StepOffStart;

    CharacterController cc;
    ThirdPersonController controller;
    PlayerInputReader input;
    Health health;
    Behaviour[] paused;
    Transform hand;
    Vector3 gunPosition, startPosition;
    Quaternion gunRotation, modelRotation, startRotation;
    float climbed, top;   // metres climbed on the rungs, then 0-1 through the top part
    float approach, approachTime, gunBlend = 1f;
    bool playingTop, goingUp;

    void Awake()
    {
        cc = GetComponent<CharacterController>();
        controller = GetComponent<ThirdPersonController>();
        input = GetComponent<PlayerInputReader>();
        health = GetComponent<Health>();
        hand = gun.parent;
        gunPosition = gun.localPosition;
        gunRotation = gun.localRotation;
        modelRotation = animator.transform.localRotation;
        paused = new Behaviour[]
        {
            controller, GetComponent<PlayerJump>(), GetComponent<SurvivorAnimator>(),
            GetComponent<GrenadeThrower>(), gun.GetComponent<Weapon>()
        };
    }

    public void Climb(Ladder ladder)
    {
        if (IsClimbing || controller.IsCrouching || controller.IsAiming) return;

        Current = ladder;
        goingUp = !ladder.IsAtTop(transform.position);
        climbed = goingUp ? Mathf.Clamp(transform.position.y - ladder.transform.position.y, 0f, RungsHeight) : RungsHeight;
        top = goingUp ? 0f : 1f;
        startPosition = transform.position;
        startRotation = transform.rotation;
        approach = 0f;
        approachTime = Mathf.Clamp(Vector3.Distance(startPosition, Target()) / 3f, 0.2f, 0.7f);

        SetPaused(true);
        HoldGun(gunOnBack);
        animator.SetLayerWeight(1, 0f);
        animator.SetFloat(SpeedId, 0f);
        animator.transform.localRotation = modelRotation;
        PlayClip(!goingUp, approachTime);
    }

    /// <summary>Drops off the ladder from wherever the player is.</summary>
    public void LetGo()
    {
        if (OnRungs) Finish();
    }

    float RungsHeight => Current.Height - TopPartHeight;

    void Update()
    {
        MoveGun();
        if (!IsClimbing) return;
        if (health != null && health.IsDead) { Finish(); return; }

        if (approach < 1f)
        {
            approach = Mathf.Min(1f, approach + Time.deltaTime / approachTime);
            float t = Mathf.SmoothStep(0f, 1f, approach);
            Place(Vector3.Lerp(startPosition, Target(), t), Quaternion.Slerp(startRotation, Facing, t));
            animator.SetFloat(ClimbTimeId, ClipTime());
            return;
        }

        float move = input.Move.y;
        if (top >= StepOffStart) move = goingUp ? 1f : -1f; // finish stepping on or off by itself
        else if (Mathf.Abs(move) < 0.1f) move = 0f;
        else goingUp = move > 0f;

        float step = move * (input.SprintHeld ? fastClimbSpeed : climbSpeed) * Time.deltaTime;
        if (top <= 0f)
        {
            climbed += step;
            if (climbed > RungsHeight) { top = (climbed - RungsHeight) / (TopPartSpeed * TopPartTime); climbed = RungsHeight; }
        }
        else
        {
            if (top >= StepOffStart) step = move * TopPartSpeed * Time.deltaTime;
            top += step / (TopPartSpeed * TopPartTime);
            if (top < 0f) { climbed = RungsHeight + top * TopPartSpeed * TopPartTime; top = 0f; }
        }

        if (top >= 1f || climbed <= 0f && move < 0f)
        {
            top = Mathf.Min(top, 1f);
            climbed = Mathf.Max(climbed, 0f);
            Place(Target(), Facing);
            Finish();
            return;
        }

        if (playingTop != top > 0f) PlayClip(top > 0f, 0f);
        animator.SetFloat(ClimbTimeId, ClipTime());
        Place(Target(), Facing);
    }

    void OnDisable()
    {
        if (IsClimbing) Finish();
    }

    void Finish()
    {
        Current = null;
        SetPaused(false);
        HoldGun(hand);
        animator.CrossFadeInFixedTime(LocomotionId, 0.2f, 0);
    }

    Quaternion Facing => Quaternion.Euler(0f, Current.transform.eulerAngles.y, 0f);

    float ClipTime() => top > 0f ? Mathf.Min(top, 0.999f) : Mathf.Repeat(climbed / CycleHeight, 1f);

    void PlayClip(bool topPart, float blend)
    {
        playingTop = topPart;
        animator.SetFloat(ClimbTimeId, ClipTime());
        animator.CrossFadeInFixedTime(topPart ? ClimbTopId : ClimbId, blend, 0);
    }

    // Where the player stands right now, following the same path as the animation
    Vector3 Target()
    {
        float up = climbed, forward = 0f;
        if (top > 0f && top <= StepOffStart) up += StepOffHeight * top / StepOffStart;
        else if (top > StepOffStart)
        {
            float t = (top - StepOffStart) / (1f - StepOffStart);
            forward = StepOffForward * (t < 0.28f ? Ease(0f, 0.10f, t / 0.28f)
                                      : t < 0.62f ? Ease(0.10f, 0.56f, (t - 0.28f) / 0.34f)
                                      : Ease(0.56f, 1f, (t - 0.62f) / 0.38f));
            up += t < 0.30f ? Ease(StepOffHeight, 1.87f, t / 0.30f)
                            : Ease(1.87f, TopPartHeight, (t - 0.30f) / 0.32f);
        }
        return Current.transform.position + Vector3.up * up + Facing * Vector3.forward * forward;
    }

    static float Ease(float a, float b, float t) => Mathf.SmoothStep(a, b, t);

    void Place(Vector3 position, Quaternion rotation)
    {
        cc.enabled = false; // a CharacterController ignores direct position changes while it is on
        transform.SetPositionAndRotation(position, rotation);
        cc.enabled = true;
    }

    void SetPaused(bool pause)
    {
        foreach (Behaviour b in paused)
            if (b != null) b.enabled = !pause;
    }

    void HoldGun(Transform parent)
    {
        gun.SetParent(parent, true);
        gunBlend = 0f;
    }

    void MoveGun()
    {
        if (gunBlend >= 1f) return;
        gunBlend = Mathf.Min(1f, gunBlend + Time.deltaTime / 0.3f);
        bool onBack = gun.parent == gunOnBack;
        gun.localPosition = Vector3.Lerp(gun.localPosition, onBack ? Vector3.zero : gunPosition, gunBlend);
        gun.localRotation = Quaternion.Slerp(gun.localRotation, onBack ? Quaternion.identity : gunRotation, gunBlend);
    }
}
