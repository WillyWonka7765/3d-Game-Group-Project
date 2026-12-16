
using UnityEngine;
 
/// <summary>
/// Camera shake (gunshots, explosions, taking damage) and head bob (walking, sprinting).
/// </summary>
[DefaultExecutionOrder(100)]
[RequireComponent(typeof(Camera))]
public class CameraEffects : MonoBehaviour
{
    [Header("Head bob")]
    [SerializeField] bool bobEnabled = true;
    [SerializeField] float bobHeight = 0.03f;     // metres up and down
    [SerializeField] float bobSide = 0.02f;       // metres left and right
    [SerializeField] float bobSpeed = 2.2f;       // higher = faster steps
    [SerializeField] float aimBobMultiplier = 0.3f;
 
    [Header("Shake")]
    [SerializeField] bool shakeEnabled = true;
    [SerializeField] float maxOffset = 0.15f;     // metres at full shake
    [SerializeField] float maxAngle = 2.5f;       // degrees at full shake
    [SerializeField] float shakeFrequency = 22f;
    [SerializeField] float decayPerSecond = 1.6f;
 
    [Header("What causes shake (0 to 1)")]
    [SerializeField] float gunShotShake = 0.10f;
    [SerializeField] float damageShake = 0.45f;
    [SerializeField] float explosionShake = 0.8f;
    [SerializeField] float explosionShakeRange = 25f;
    [Tooltip("Noise radii in this range count as the player's gunshots. Looting noises are smaller.")]
    [SerializeField] float gunNoiseMin = 25f;
    [SerializeField] float gunNoiseMax = 49f;
 
    ThirdPersonController controller;
    Health playerHealth;
    float trauma, bobPhase, bobAmount;
 
    public void AddShake(float amount) => trauma = Mathf.Min(1f, trauma + amount);
 
    void OnEnable()  => NoiseSystem.NoiseMade += OnNoise;
 
    void OnDisable()
    {
        NoiseSystem.NoiseMade -= OnNoise;
        if (playerHealth != null) playerHealth.Damaged -= OnDamaged;
    }
 
    void Start()
    {
        GameObject p = GameObject.FindGameObjectWithTag("Player");
        if (p == null) return;
        controller = p.GetComponent<ThirdPersonController>();
        playerHealth = p.GetComponent<Health>();
        if (playerHealth != null) playerHealth.Damaged += OnDamaged;
    }
 
    void OnDamaged(GameObject source) => AddShake(damageShake);
 
    void OnNoise(Vector3 position, float radius, GameObject source)
    {
        if (radius > gunNoiseMax)
        {
            // Explosion: stronger the closer it is
            float falloff = 1f - Mathf.Clamp01(Vector3.Distance(position, transform.position) / explosionShakeRange);
            if (falloff > 0f) AddShake(explosionShake * falloff);
        }
        else if (radius >= gunNoiseMin && source != null && source.CompareTag("Player"))
        {
            AddShake(gunShotShake);
        }
    }
 
    void LateUpdate()
    {
        Vector3 offset = Vector3.zero;
        Quaternion extraRotation = Quaternion.identity;
 
        if (bobEnabled && controller != null)
        {
            float speed = controller.CurrentSpeed;
            float target = Mathf.Clamp01(speed / 6f);
            if (controller.IsAiming) target *= aimBobMultiplier;
            bobAmount = Mathf.MoveTowards(bobAmount, target, 6f * Time.deltaTime);
 
            bobPhase += speed * bobSpeed * Time.deltaTime;
            float up = Mathf.Sin(bobPhase * 2f) * bobHeight * bobAmount;
            float side = Mathf.Cos(bobPhase) * bobSide * bobAmount;
            offset += transform.up * up + transform.right * side;
        }
 
        if (shakeEnabled && trauma > 0f)
        {
            float strength = trauma * trauma;
            float t = Time.time * shakeFrequency;
            float x = Mathf.PerlinNoise(t, 0f) - 0.5f;
            float y = Mathf.PerlinNoise(0f, t) - 0.5f;
            float r = Mathf.PerlinNoise(t, t) - 0.5f;
            offset += (transform.right * x + transform.up * y) * 2f * maxOffset * strength;
            extraRotation = Quaternion.Euler(y * 2f * maxAngle * strength, x * 2f * maxAngle * strength, r * 2f * maxAngle * strength);
            trauma = Mathf.MoveTowards(trauma, 0f, decayPerSecond * Time.deltaTime);
        }
 
        transform.position += offset;
        transform.rotation *= extraRotation;
    }
}