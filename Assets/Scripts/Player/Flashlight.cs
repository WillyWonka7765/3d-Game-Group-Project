using UnityEngine;

/// <summary>
/// Toggleable battery flashlight that points where the camera looks.
/// Enemies can spot the player from much farther while it's on (see EnemyAI).
/// </summary>
public class Flashlight : MonoBehaviour
{
    [SerializeField] PlayerInputReader input;
    [SerializeField] Light spotLight;
    [Tooltip("Usually the Main Camera, so the beam follows your aim.")]
    [SerializeField] Transform aimSource;

    [SerializeField] float maxBattery = 180f;    // seconds of use
    [SerializeField] float lowBatteryPercent = 0.15f;

    public bool IsOn => spotLight != null && spotLight.enabled;
    public float Battery { get; private set; }
    public float Battery01 => Battery / maxBattery;

    float baseIntensity;

    void Awake()
    {
        Battery = maxBattery;
        baseIntensity = spotLight.intensity;
        spotLight.enabled = false;
    }

    void OnEnable()  => input.FlashlightPressed += Toggle;
    void OnDisable() => input.FlashlightPressed -= Toggle;

    void Toggle()
    {
        if (!IsOn && Battery <= 0f) return;
        spotLight.enabled = !spotLight.enabled;
    }

    void LateUpdate()
    {
        if (aimSource != null)
            transform.rotation = Quaternion.LookRotation(aimSource.forward);

        if (!IsOn) return;

        Battery -= Time.deltaTime;
        if (Battery <= 0f)
        {
            Battery = 0f;
            spotLight.enabled = false;
            return;
        }

        // Flicker when low
        spotLight.intensity = Battery01 < lowBatteryPercent
            ? baseIntensity * Mathf.Lerp(0.3f, 1f, Mathf.PerlinNoise(Time.time * 12f, 0f))
            : baseIntensity;
    }

    public void AddBattery(float seconds) => Battery = Mathf.Min(maxBattery, Battery + seconds);
}
