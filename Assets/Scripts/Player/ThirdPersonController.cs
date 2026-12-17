using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class ThirdPersonController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] PlayerInputReader input;
    [SerializeField] Transform cameraTransform;
    [SerializeField] Animator animator; // optional: float "Speed", bool "Crouch", bool "Aim"

    [Header("Speeds")]
    [SerializeField] float walkSpeed = 3.5f;
    [SerializeField] float sprintSpeed = 6f;
    [SerializeField] float aimSpeed = 2.5f;
    [SerializeField] float crouchSpeed = 1.8f;
    [SerializeField] float acceleration = 12f;
    [SerializeField] float rotationSpeed = 12f;

    [Header("Crouch")]
    [SerializeField] float standHeight = 1.8f;
    [SerializeField] float crouchHeight = 1.1f;

    [Header("Shooting")]
    [Tooltip("How long the player keeps facing the crosshair after letting go of Fire.")]
    [SerializeField] float faceAfterShotTime = 0.5f;

    [SerializeField] float gravity = -20f;

    public bool IsSprinting { get; private set; }
    public bool IsCrouching { get; private set; }
    public bool IsAiming { get; private set; }
    public float CurrentSpeed => horizontalVelocity.magnitude;

    // The Survivor locomotion tree reaches the pure run clip at Speed 6.
    const float SprintClipSpeed = 6f;
    const float DirectionChangeGrace = 0.08f;
    float lastMoveTime;

    CharacterController cc;
    Vector3 horizontalVelocity;
    float verticalVelocity;
    float faceCameraUntil;

    void Awake()
    {
        cc = GetComponent<CharacterController>();
        if (cameraTransform == null && Camera.main != null) cameraTransform = Camera.main.transform;
        SetHeight(standHeight);
    }

    void OnEnable()  => input.CrouchPressed += ToggleCrouch;
    void OnDisable() => input.CrouchPressed -= ToggleCrouch;

    void Update()
    {
        Vector2 move = input.Move;
        IsAiming = input.AimHeld && !Hotbar.HoldingItem;
        // Holding Fire cancels sprint so you can shoot, and keeps you facing the crosshair
        if (input.FireHeld) faceCameraUntil = Time.time + faceAfterShotTime;
        bool faceCamera = IsAiming || Time.time < faceCameraUntil;

        // Switching keys can produce a few neutral frames, especially on A/D reversals.
        bool moving = move.sqrMagnitude > 0.01f;
        if (moving) lastMoveTime = Time.time;
        bool changingDirection = IsSprinting && Time.time - lastMoveTime <= DirectionChangeGrace;
        IsSprinting = input.SprintHeld && !faceCamera && !IsCrouching && (moving || changingDirection);

        // Camera-relative direction on the ground plane
        Vector3 camForward = cameraTransform.forward; camForward.y = 0f; camForward.Normalize();
        Vector3 camRight = cameraTransform.right;     camRight.y = 0f;   camRight.Normalize();
        Vector3 moveDir = Vector3.ClampMagnitude(camForward * move.y + camRight * move.x, 1f);

        float targetSpeed = IsCrouching ? crouchSpeed
                          : IsAiming    ? aimSpeed
                          : IsSprinting ? sprintSpeed
                          : walkSpeed;

        horizontalVelocity = Vector3.MoveTowards(horizontalVelocity, moveDir * targetSpeed, acceleration * Time.deltaTime);

        // Rotation: face the crosshair while aiming or shooting, otherwise face the movement direction
        Vector3 faceDir = faceCamera ? camForward : moveDir;
        if (faceDir.sqrMagnitude > 0.01f)
        {
            Quaternion target = Quaternion.LookRotation(faceDir);
            float turn = faceCamera ? rotationSpeed * 2f : rotationSpeed; // snap faster when shooting
            transform.rotation = Quaternion.Slerp(transform.rotation, target, turn * Time.deltaTime);
        }

        // Gravity
        if (cc.isGrounded && verticalVelocity < 0f) verticalVelocity = -2f;
        verticalVelocity += gravity * Time.deltaTime;

        cc.Move((horizontalVelocity + Vector3.up * verticalVelocity) * Time.deltaTime);

        if (animator != null)
        {
            // Turning changes velocity magnitude even while the sprint input stays active.
            animator.SetFloat("Speed", IsSprinting ? SprintClipSpeed : CurrentSpeed);
            animator.SetBool("Crouch", IsCrouching);
            animator.SetBool("Aim", IsAiming);
        }
    }

    void ToggleCrouch()
    {
        if (IsCrouching)
        {
            // Only stand up if there's room above
            float castDist = standHeight - crouchHeight;
            Vector3 top = transform.position + Vector3.up * (crouchHeight - cc.radius);
            if (Physics.SphereCast(top, cc.radius * 0.95f, Vector3.up, out _, castDist, ~0, QueryTriggerInteraction.Ignore))
                return;
            IsCrouching = false;
            SetHeight(standHeight);
        }
        else
        {
            IsCrouching = true;
            SetHeight(crouchHeight);
        }
    }

    void SetHeight(float h)
    {
        cc.height = h;
        cc.center = new Vector3(0f, h * 0.5f, 0f);
    }
}
