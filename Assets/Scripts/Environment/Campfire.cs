using UnityEngine;

/// <summary>
/// Makes a fire feel alive: the light flickers and the flames stretch and sway.
/// Put it on the fire and assign its light and flame objects.
/// </summary>
public class Campfire : MonoBehaviour
{
    [SerializeField] Light fireLight;
    [SerializeField] Transform flames;
    [SerializeField, Range(0f, 1f)] float flicker = 0.25f;
    [SerializeField] float speed = 3f;

    float baseIntensity, seed;
    Vector3 baseScale;

    void Awake()
    {
        seed = Random.value * 100f;
        if (fireLight != null) baseIntensity = fireLight.intensity;
        if (flames != null) baseScale = flames.localScale;
    }

    void Update()
    {
        float t = Time.time * speed;
        float n = Mathf.PerlinNoise(t, seed) * 2f - 1f;

        if (fireLight != null) fireLight.intensity = baseIntensity * (1f + n * flicker);
        if (flames == null) return;

        flames.localScale = Vector3.Scale(baseScale, new Vector3(1f - n * 0.08f, 1f + n * 0.3f, 1f - n * 0.08f));
        flames.localRotation = Quaternion.Euler(n * 4f, Mathf.Sin(t * 0.7f + seed) * 12f, 0f);
    }
}
