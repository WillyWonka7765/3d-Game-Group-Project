using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The camp behind the main menu. The fire dies down now and then, and when it comes back the zombies have moved closer, or are gone.
/// </summary>
public class MenuCamp : MonoBehaviour
{
    [Header("Fire")]
    [SerializeField] Light[] fireLights;
    [SerializeField] Transform flames;
    [SerializeField] Light moon;
    [SerializeField] Renderer[] mist;
    [SerializeField] RawImage title;

    [Header("Zombies")]
    [Tooltip("Standing between the trees.")]
    [SerializeField] GameObject far;
    [Tooltip("Standing around the camp.")]
    [SerializeField] GameObject near;
    [SerializeField] Animator survivor;
    [SerializeField] AudioSource groan;

    [Header("Seconds between scares, shortest and longest")]
    [SerializeField] Vector2 firstScare = new Vector2(10f, 15f);
    [SerializeField] Vector2 beforeTheyComeClose = new Vector2(15f, 30f);
    [SerializeField] Vector2 closeFor = new Vector2(3f, 5f);
    [SerializeField] Vector2 goneFor = new Vector2(10f, 18f);

    float[] fireStart;
    float moonStart, dip;
    Vector3 flamesStart, cameraStart;
    Color mistStart, titleStart;
    Material mistMaterial;
    Transform cam;

    void Start()
    {
        fireStart = System.Array.ConvertAll(fireLights, l => l.intensity);
        flamesStart = flames.localScale;
        moonStart = moon.intensity;
        titleStart = title.color;
        cam = Camera.main.transform;
        cameraStart = cam.position;
        mistMaterial = new Material(mist[0].sharedMaterial);
        mistStart = mistMaterial.color;
        foreach (Renderer m in mist) m.sharedMaterial = mistMaterial;
        survivor.SetBool("Grounded", true);
        StartCoroutine(Scares());
    }

    void OnDestroy() => Destroy(mistMaterial);

    IEnumerator Scares()
    {
        Show(far);
        yield return Wait(firstScare);
        while (true)
        {
            yield return Dip(0.97f, 1.3f, () => { Show(near); groan.Play(); });
            yield return Wait(closeFor);
            yield return Dip(0.97f, 1.2f, () => Show(null));
            yield return Wait(goneFor);
            yield return Dip(0.8f, 0.8f, () => Show(far));
            yield return Wait(beforeTheyComeClose);
        }
    }

    static WaitForSeconds Wait(Vector2 range) => new WaitForSeconds(Random.Range(range.x, range.y));

    /// <summary>The fire goes down, something happens in the dark, and it comes back.</summary>
    IEnumerator Dip(float depth, float seconds, System.Action inTheDark)
    {
        for (float t = 0f; t < 0.3f; t += Time.deltaTime) { dip = depth * Mathf.SmoothStep(0f, 1f, t / 0.3f); yield return null; }
        dip = depth;
        yield return new WaitForSeconds(seconds * 0.5f);
        inTheDark();
        yield return new WaitForSeconds(seconds * 0.3f);
        for (float t = 0f; t < 0.35f; t += Time.deltaTime) { dip = depth * (1f - Mathf.SmoothStep(0f, 1f, t / 0.35f)); yield return null; }
        dip = 0f;
    }

    void Show(GameObject group)
    {
        far.SetActive(group == far);
        near.SetActive(group == near);
        if (group == null) return;
        foreach (Animator a in group.GetComponentsInChildren<Animator>()) a.Play(0, 0, Random.value); // not all swaying together
    }

    void Update()
    {
        float t = Time.time, flicker = Mathf.PerlinNoise(t * 5f, 1f) - 0.5f;
        float fire = (0.9f + 0.28f * flicker) * (1f - dip);

        for (int i = 0; i < fireLights.Length; i++) fireLights[i].intensity = fireStart[i] * fire;
        float height = Mathf.Lerp(0.22f, 1f, fire) * (0.9f + 0.2f * Mathf.PerlinNoise(t * 6f, 4f)), width = Mathf.Lerp(0.6f, 1f, fire);
        flames.localScale = Vector3.Scale(flamesStart, new Vector3(width, height, width));
        flames.localRotation = Quaternion.Euler(flicker * 8f, Mathf.Sin(t * 2f) * 12f, 0f);

        moon.intensity = moonStart * (0.45f + 0.55f * fire);
        mistMaterial.color = new Color(mistStart.r, mistStart.g, mistStart.b, mistStart.a * (0.5f + 0.5f * fire));
        title.color = new Color(titleStart.r, titleStart.g, titleStart.b, titleStart.a * Mathf.Lerp(0.45f, 1f, 1f - dip));

        for (int i = 0; i < mist.Length; i++) mist[i].transform.position += Vector3.right * (Mathf.Sin(t * 0.05f + i) * 0.3f * Time.deltaTime);
        cam.position = cameraStart + new Vector3(Mathf.Sin(t * 0.4f) * 0.06f, Mathf.Sin(t * 0.6f) * 0.03f, 0f);
    }
}
