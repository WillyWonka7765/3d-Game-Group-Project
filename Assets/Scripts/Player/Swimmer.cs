using UnityEngine;

/// <summary>
/// Makes the player swim wherever a WaterArea is deep enough: WASD to swim, Shift faster.
/// While swimming, the normal movement, jumping and shooting scripts are switched off and the rifle hangs on the back.
/// </summary>
[DefaultExecutionOrder(65)] // after movement, jumping and climbing
[RequireComponent(typeof(CharacterController), typeof(ThirdPersonController))]
public class Swimmer : MonoBehaviour
{
    [SerializeField] Animator animator;
    [SerializeField] Transform gun;
    [Tooltip("Where the rifle hangs while swimming (a child of the chest bone).")]
    [SerializeField] Transform gunOnBack;
    [Tooltip("Optional: water drops thrown up while swimming.")]
    [SerializeField] ParticleSystem splash;

    [Header("Speeds")]
    [SerializeField] float swimSpeed = 2f;
    [SerializeField] float fastSwimSpeed = 3f;
    [SerializeField] float acceleration = 5f;
    [SerializeField] float turnSpeed = 5f;

    [Header("Depths (metres of water above the feet)")]
    [SerializeField] float startDepth = 1.15f;
    [SerializeField] float stopDepth = 0.95f;
    const float FloatDepth = 1.35f; // how the swimming animations were made

    const float CameraAbove = 0.2f;

    static readonly int SwimSpeedId = Animator.StringToHash("SwimSpeed");
    static readonly int SpeedId = Animator.StringToHash("Speed");
    static readonly int SwimId = Animator.StringToHash("Swim");
    static readonly int LocomotionId = Animator.StringToHash("Locomotion");

    public bool IsSwimming { get; private set; }

    CharacterController cc;
    ThirdPersonController controller;
    PlayerInputReader input;
    LadderClimber climber;
    Health health;
    Transform cam, hand;
    Behaviour[] paused;
    Vector3 gunPosition, velocity;
    Quaternion gunRotation, modelRotation;
    float rise, gunBlend = 1f, nextSplash;

    void Awake()
    {
        cc = GetComponent<CharacterController>();
        controller = GetComponent<ThirdPersonController>();
        input = GetComponent<PlayerInputReader>();
        climber = GetComponent<LadderClimber>();
        health = GetComponent<Health>();
        cam = Camera.main.transform;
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

    void Update()
    {
        MoveGun();
        float depth = WaterArea.DepthAt(transform.position);
        bool dead = health != null && health.IsDead;

        if (!IsSwimming)
        {
            // Holding aim keeps the player wading with the rifle up
            if (depth < startDepth || dead || controller.IsAiming || climber != null && climber.IsClimbing) return;
            StartSwimming();
        }
        else if (depth < stopDepth || dead)
        {
            StopSwimming();
            return;
        }

        Vector2 move = input.Move;
        Vector3 forward = cam.forward; forward.y = 0f; forward.Normalize();
        Vector3 right = cam.right; right.y = 0f; right.Normalize();
        Vector3 direction = Vector3.ClampMagnitude(forward * move.y + right * move.x, 1f);

        float speed = input.SprintHeld ? fastSwimSpeed : swimSpeed;
        velocity = Vector3.MoveTowards(velocity, direction * speed, acceleration * Time.deltaTime);
        if (direction.sqrMagnitude > 0.01f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(direction), turnSpeed * Time.deltaTime);

        // Bob up (or sink) to the floating height; a shallow river bed simply holds the player higher
        float y = transform.position.y;
        float step = Mathf.SmoothDamp(y, y + depth - FloatDepth, ref rise, 0.3f) - y;
        cc.Move(velocity * Time.deltaTime + Vector3.up * step);

        float pace = velocity.magnitude / swimSpeed; // 0 = treading water, 1 = swimming, above 1 = fast
        animator.SetFloat(SwimSpeedId, pace, 0.15f, Time.deltaTime);

        if (pace > 0.5f && Time.time >= nextSplash)
        {
            nextSplash = Time.time + 0.6f / pace; // one splash for each arm
            Splash(12, 0.75f);
        }
    }

    // Runs after the camera: never let it dip under the water
    void LateUpdate()
    {
        float under = WaterArea.DepthAt(cam.position + Vector3.down * CameraAbove);
        if (under > 0f) cam.position += Vector3.up * under;
    }

    void OnDisable()
    {
        if (IsSwimming) StopSwimming();
    }

    void StartSwimming()
    {
        IsSwimming = true;
        velocity = cc.velocity;
        rise = Mathf.Clamp(velocity.y, -5f, 0f);
        velocity.y = 0f;

        foreach (Behaviour b in paused)
            if (b != null) b.enabled = false;
        HoldGun(gunOnBack);
        animator.SetLayerWeight(1, 0f);
        animator.SetFloat(SpeedId, 0f);
        animator.SetFloat(SwimSpeedId, 0f);
        animator.transform.localRotation = modelRotation;
        animator.CrossFadeInFixedTime(SwimId, 0.35f, 0);
        Splash(rise < -3f ? 60 : 16, 0.2f);
    }

    void StopSwimming()
    {
        IsSwimming = false;
        foreach (Behaviour b in paused)
            if (b != null) b.enabled = true;
        HoldGun(hand);
        animator.CrossFadeInFixedTime(LocomotionId, 0.35f, 0);
    }

    void Splash(int drops, float ahead)
    {
        if (splash == null) return;
        float surface = transform.position.y + WaterArea.DepthAt(transform.position);
        Vector3 p = transform.position + transform.forward * ahead;
        splash.transform.position = new Vector3(p.x, surface, p.z);
        splash.Emit(drops);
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
