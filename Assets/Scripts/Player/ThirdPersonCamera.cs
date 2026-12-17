using UnityEngine;

/// <summary>
/// Over-the-shoulder orbit camera with aim zoom and wall collision.
/// </summary>
[RequireComponent(typeof(Camera))]
public class ThirdPersonCamera : MonoBehaviour
{
    [SerializeField] PlayerInputReader input;
    [SerializeField] ThirdPersonController controller;
    [Tooltip("Empty child of the player at about head height (y ~1.6).")]
    [SerializeField] Transform pivot;

    [Header("Look")]
    [SerializeField] float sensitivity = 0.12f;
    [SerializeField] float minPitch = -35f;
    [SerializeField] float maxPitch = 70f;

    [Header("Offsets (x = shoulder, z = distance)")]
    [SerializeField] Vector3 normalOffset = new Vector3(0.6f, 0.2f, -3.5f);
    [SerializeField] Vector3 aimOffset = new Vector3(0.7f, 0.1f, -1.6f);
    [SerializeField] float normalFov = 60f;
    [SerializeField] float aimFov = 45f;
    [SerializeField] float zoomSpeed = 10f;

    [Header("Collision")]
    [Tooltip("Everything the camera should not clip through. Exclude the Player layer.")]
    [SerializeField] LayerMask collisionMask = ~0;
    [SerializeField] float collisionRadius = 0.2f;

    Camera cam;
    float yaw, pitch;
    Vector3 currentOffset;

    void Awake()
    {
        cam = GetComponent<Camera>();
        yaw = pivot.eulerAngles.y;
        sensitivity *= MainMenu.MouseSpeed; // from the settings in the main menu
        currentOffset = normalOffset;
        if (!TryGetComponent<CameraEffects>(out _)) gameObject.AddComponent<CameraEffects>(); // shake
    }

    void LateUpdate()
    {
        yaw += input.Look.x * sensitivity;
        pitch = Mathf.Clamp(pitch - input.Look.y * sensitivity, minPitch, maxPitch);
        Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);

        bool aiming = controller != null && controller.IsAiming;
        currentOffset = Vector3.Lerp(currentOffset, aiming ? aimOffset : normalOffset, zoomSpeed * Time.deltaTime);

        Vector3 desired = pivot.position + rot * currentOffset;
        Vector3 toCam = desired - pivot.position;
        float dist = toCam.magnitude;
        if (dist > 0.001f &&
            Physics.SphereCast(pivot.position, collisionRadius, toCam / dist, out RaycastHit hit, dist,
                               collisionMask, QueryTriggerInteraction.Ignore))
        {
            desired = pivot.position + toCam / dist * hit.distance;
        }

        transform.SetPositionAndRotation(desired, rot);
        cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, aiming ? aimFov : normalFov, zoomSpeed * Time.deltaTime);
    }
}