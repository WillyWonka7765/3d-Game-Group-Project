using UnityEngine;

/// <summary>
/// Drives the Survivor's shooting, aiming, jumping and strafing animations.
/// It only listens to the existing player scripts (Weapon, ThirdPersonController, PlayerJump).
/// ThirdPersonController still sets Speed and Crouch itself.
/// </summary>
[DefaultExecutionOrder(100)] // after movement, jumping and the camera
public class SurvivorAnimator : MonoBehaviour
{
    [SerializeField] Animator animator;
    [SerializeField] Weapon weapon;
    [Tooltip("The point shots start from. Moves down when crouching.")]
    [SerializeField] Transform shotOrigin;

    [Header("Shooting")]
    [SerializeField] float keepRifleUp = 0.9f;   // seconds the rifle stays raised after a shot
    [SerializeField] float raiseSpeed = 9f;
    [SerializeField] float recoilDegrees = 1.6f;
    [SerializeField] float shotHeight = 1.4f;
    [SerializeField] float crouchShotHeight = 0.95f;

    [Header("Strafing")]
    [SerializeField] float maxLegTurn = 60f;

    static readonly int JumpId = Animator.StringToHash("Jump");
    static readonly int GroundedId = Animator.StringToHash("Grounded");
    static readonly int WalkDirId = Animator.StringToHash("WalkDir");
    static readonly int FireId = Animator.StringToHash("Fire");
    const int RifleLayer = 1;

    /// <summary>Set by HandMoves: the hands are doing something, so keep the rifle pose off.</summary>
    public bool HandsBusy { get; set; }
    /// <summary>Face where the camera looks, also without raising the rifle. For throwing.</summary>
    public bool FaceCamera { get; set; }

    ThirdPersonController controller;
    PlayerInputReader input;
    PlayerJump jump;
    CharacterController cc;
    Transform cam, gun, model;
    Transform[] spine;
    Quaternion modelRotation, facing;
    float lastShot = -99f, raised, recoil, legTurn, airTime;
    int lastAmmo;

    void Awake()
    {
        controller = GetComponent<ThirdPersonController>();
        input = GetComponent<PlayerInputReader>();
        jump = GetComponent<PlayerJump>();
        cc = GetComponent<CharacterController>();
        cam = Camera.main.transform;
        gun = weapon.transform;
        model = animator.transform;
        modelRotation = model.localRotation;
        spine = new[]
        {
            animator.GetBoneTransform(HumanBodyBones.Spine),
            animator.GetBoneTransform(HumanBodyBones.Chest),
            animator.GetBoneTransform(HumanBodyBones.UpperChest)
        };
    }

    void Start() => lastAmmo = weapon.AmmoInMag;

    void OnEnable()
    {
        weapon.AmmoChanged += OnAmmoChanged;
        if (jump != null) jump.Jumped += OnJumped;
    }

    void OnDisable()
    {
        weapon.AmmoChanged -= OnAmmoChanged;
        if (jump != null) jump.Jumped -= OnJumped;
    }

    void OnAmmoChanged()
    {
        if (weapon.AmmoInMag < lastAmmo && !weapon.Switching) // less ammo = a shot; more = a reload
        {
            if (raised < 0.05f) facing = transform.rotation;
            lastShot = Time.time;
            recoil = 1f;
            animator.Play(FireId, RifleLayer, 0f);
        }
        lastAmmo = weapon.AmmoInMag;
    }

    void OnJumped()
    {
        animator.SetBool(GroundedId, false);
        animator.SetTrigger(JumpId);
    }

    void Update()
    {
        bool shooting = Time.time < lastShot + keepRifleUp;
        bool rifleUp = (controller.IsAiming || shooting) && !controller.IsSprinting && !HandsBusy;
        bool faceCamera = rifleUp || FaceCamera;
        raised = Mathf.MoveTowards(raised, rifleUp ? 1f : 0f, raiseSpeed * Time.deltaTime);
        animator.SetLayerWeight(RifleLayer, Mathf.SmoothStep(0f, 1f, raised));
        recoil = Mathf.MoveTowards(recoil, 0f, 8f * Time.deltaTime);

        // Shooting from the hip: turn to face where the camera looks (aiming already does this)
        if (faceCamera && !controller.IsAiming)
        {
            Vector3 forward = cam.forward; forward.y = 0f;
            facing = Quaternion.Slerp(facing, Quaternion.LookRotation(forward), 15f * Time.deltaTime);
            transform.rotation = facing;
        }
        else facing = transform.rotation;

        // While facing the camera, turn the legs toward the walking direction, or walk backward
        float turn = 0f, direction = 1f;
        Vector2 move = input.Move;
        if (faceCamera && move.sqrMagnitude > 0.01f)
        {
            if (move.y < -0.1f) { direction = -1f; move = -move; }
            turn = Mathf.Clamp(Mathf.Atan2(move.x, move.y) * Mathf.Rad2Deg, -maxLegTurn, maxLegTurn);
        }
        legTurn = Mathf.Lerp(legTurn, turn, 10f * Time.deltaTime);
        model.localRotation = Quaternion.Euler(0f, legTurn, 0f) * modelRotation;
        animator.SetFloat(WalkDirId, direction);

        // Short gaps under the feet (bumps, small steps) don't count as falling
        airTime = cc.isGrounded ? 0f : airTime + Time.deltaTime;
        bool jumping = jump != null && jump.IsJumping;
        animator.SetBool(GroundedId, !jumping && airTime < 0.2f);

        if (shotOrigin != null)
        {
            Vector3 p = shotOrigin.localPosition;
            p.y = controller.IsCrouching ? crouchShotHeight : shotHeight;
            shotOrigin.localPosition = p;
        }
    }

    // Runs after the animation: bend the spine so the barrel really points at the crosshair
    void LateUpdate()
    {
        if (raised <= 0f) return;

        Vector3 target = cam.position + cam.forward * 40f - gun.position;
        target = Quaternion.AngleAxis(-recoil * recoilDegrees, cam.right) * target;
        float weight = Mathf.SmoothStep(0f, 1f, raised);
        Quaternion full = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(gun.forward, target), weight);
        Vector3 goal = full * gun.forward;

        for (int i = 0; i < spine.Length; i++)
        {
            if (spine[i] == null) continue;
            Quaternion left = Quaternion.FromToRotation(gun.forward, goal);
            spine[i].rotation = Quaternion.Slerp(Quaternion.identity, left, 1f / (spine.Length - i)) * spine[i].rotation;
        }
    }
}
