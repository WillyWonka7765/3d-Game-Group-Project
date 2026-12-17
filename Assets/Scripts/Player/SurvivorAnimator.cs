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
    [Tooltip("Degrees the muzzle points down while carrying a gun.")]
    [SerializeField, Range(0f, 45f)] float carryAngle = 24f;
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
    // Sprint uses the base run clip, so layer weight alone cannot drive the support hand.
    public float SupportWeight => sprintPose ? 1f : Mathf.SmoothStep(0f, 1f, grip);
    public float CarryWeight => carrying ? SupportWeight * (1f - Mathf.SmoothStep(0f, 1f, raised)) : 0f;
    public bool SprintPose => sprintPose;

    ThirdPersonController controller;
    PlayerInputReader input;
    PlayerJump jump;
    CharacterController cc;
    Transform cam, gun, model;
    Transform leftArm, rightArm, leftElbow, leftHand;
    Vector3 wristInGun;
    Quaternion wristTurn;
    Transform[] carryBones;
    Quaternion[] lastPose, blendFrom;
    bool carrying, sprintPose, hadPose, wasSprinting;
    float carryBlend = 1f;
    float strideSpeed;
    Transform[] spine;
    Quaternion modelRotation, facing;
    float lastShot = -99f, raised, grip, recoil, legTurn, airTime;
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
        leftArm = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
        rightArm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
        leftElbow = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
        leftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
        carryBones = new[] {
            animator.GetBoneTransform(HumanBodyBones.Spine),
            animator.GetBoneTransform(HumanBodyBones.Chest),
            animator.GetBoneTransform(HumanBodyBones.UpperChest),
            animator.GetBoneTransform(HumanBodyBones.LeftShoulder),
            animator.GetBoneTransform(HumanBodyBones.RightShoulder),
            leftArm, rightArm, leftElbow,
            animator.GetBoneTransform(HumanBodyBones.RightLowerArm),
            leftHand,
            animator.GetBoneTransform(HumanBodyBones.RightHand)
        };
        lastPose = new Quaternion[carryBones.Length];
        blendFrom = new Quaternion[carryBones.Length];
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
        hadPose = false;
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
        // Ignore brief gaps underfoot on uneven ground for both the legs and rifle grip.
        airTime = cc.isGrounded ? 0f : airTime + Time.deltaTime;
        bool grounded = (jump == null || !jump.IsJumping) && airTime < 0.2f;
        animator.SetBool(GroundedId, grounded);

        bool shooting = Time.time < lastShot + keepRifleUp;
        bool rifleUp = (controller.IsAiming || shooting) && !controller.IsSprinting && !HandsBusy;
        bool faceCamera = rifleUp || FaceCamera;
        raised = Mathf.MoveTowards(raised, rifleUp ? 1f : 0f, raiseSpeed * Time.deltaTime);
        // Use the same sprint state as the legs, including when reversing direction.
        carrying = grounded && weapon.isActiveAndEnabled && !HandsBusy && !FaceCamera;
        sprintPose = carrying && controller.IsSprinting;
        grip = Mathf.MoveTowards(grip, carrying || rifleUp ? 1f : 0f, raiseSpeed * Time.deltaTime);
        // Keep the pistol's shoulders square. Its hands lower separately for the run.
        bool pistol = weapon.Gun != null && weapon.Gun.pistolGrip;
        // Ease the pistol's forward lean without changing movement or dropping sprint on turns.
        float targetSpeed = animator.GetFloat("Speed");
        strideSpeed = pistol ? Mathf.MoveTowards(strideSpeed, targetSpeed, 16f * Time.deltaTime) : targetSpeed;
        if (pistol) animator.SetFloat("Speed", strideSpeed);
        if (sprintPose && !pistol) grip = 0f;
        else if (wasSprinting && hadPose && carrying) grip = 1f;
        animator.SetLayerWeight(RifleLayer, Mathf.SmoothStep(0f, 1f, grip));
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

        if (shotOrigin != null)
        {
            Vector3 p = shotOrigin.localPosition;
            p.y = controller.IsCrouching ? crouchShotHeight : shotHeight;
            shotOrigin.localPosition = p;
        }
    }

    // Blend directly between the two finished poses, leaving the legs on the locomotion tree.
    void BlendCarry(float dt)
    {
        if (!carrying || !animator.isActiveAndEnabled || leftArm == null || leftElbow == null || leftHand == null)
        {
            hadPose = false;
            return;
        }
        if (!hadPose) carryBlend = 1f;
        else if (wasSprinting != sprintPose)
        {
            System.Array.Copy(lastPose, blendFrom, lastPose.Length);
            carryBlend = 0f;
        }
        carryBlend = Mathf.MoveTowards(carryBlend, 1f, dt / 0.2f);
        float weight = Mathf.SmoothStep(0f, 1f, carryBlend);
        for (int i = 0; i < carryBones.Length; i++)
        {
            Transform bone = carryBones[i];
            if (bone == null) continue;
            if (carryBlend < 1f)
                bone.localRotation = Quaternion.Slerp(blendFrom[i], bone.localRotation, weight);
            lastPose[i] = bone.localRotation;
        }
        if (carryBlend < 1f) HoldForegrip();
        else
        {
            wristInGun = gun.InverseTransformPoint(leftHand.position);
            wristTurn = Quaternion.Inverse(gun.rotation) * leftHand.rotation;
        }
        wasSprinting = sprintPose;
        hadPose = true;
    }

    // Keep the support wrist fixed to the rifle while the shoulder and gun change angle.
    void HoldForegrip()
    {
        Vector3 upper = leftElbow.position - leftArm.position;
        Vector3 lower = leftHand.position - leftElbow.position;
        Vector3 target = gun.TransformPoint(wristInGun) - leftArm.position;
        Vector3 axis = target.normalized;
        float reach = Mathf.Clamp(target.magnitude, Mathf.Abs(upper.magnitude - lower.magnitude) + 0.001f,
                                  upper.magnitude + lower.magnitude - 0.001f);
        float along = (upper.sqrMagnitude - lower.sqrMagnitude + reach * reach) / (2f * reach);
        Vector3 bend = Vector3.ProjectOnPlane(upper, axis).normalized;
        Vector3 elbow = axis * along + bend * Mathf.Sqrt(Mathf.Max(0f, upper.sqrMagnitude - along * along));
        leftArm.rotation = Quaternion.FromToRotation(upper, elbow) * leftArm.rotation;
        leftElbow.rotation = Quaternion.FromToRotation(leftHand.position - leftElbow.position,
            axis * reach - elbow) * leftElbow.rotation;
        leftHand.rotation = gun.rotation * wristTurn;
    }

    void LateUpdate()
    {
        // Both pivots lie on this axis, so the hands and rifle rotate together.
        float lowered = Mathf.SmoothStep(0f, 1f, grip) - Mathf.SmoothStep(0f, 1f, raised);
        if (lowered > 0f && leftArm != null && rightArm != null && animator.isActiveAndEnabled)
        {
            Quaternion lower = Quaternion.AngleAxis(carryAngle * lowered, rightArm.position - leftArm.position);
            leftArm.rotation = lower * leftArm.rotation;
            rightArm.rotation = lower * rightArm.rotation;
        }
        BlendCarry(Time.deltaTime);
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
