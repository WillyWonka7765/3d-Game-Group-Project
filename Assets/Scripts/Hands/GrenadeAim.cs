using UnityEngine;
using UnityEngine.UI;

/// <summary>While a grenade is ready: shows where it will land, and how much of the fuse is left.</summary>
[DefaultExecutionOrder(210)]
public class GrenadeAim : MonoBehaviour
{
    [SerializeField] Material lineMaterial;
    [SerializeField] AudioSource voice;
    [SerializeField] AudioClip tick;
    [SerializeField] Color calm = new Color(1f, 0.85f, 0.5f, 0.75f), danger = new Color(1f, 0.15f, 0.1f, 0.95f);

    GrenadeThrower thrower;
    LineRenderer arc, ring;
    GameObject fuseBar;
    Image fill;
    float nextTick;
    readonly Vector3[] points = new Vector3[60];

    public event System.Action<AudioClip, float> SoundPlayed;

    void Start()
    {
        thrower = FindAnyObjectByType<GrenadeThrower>();
        if (thrower == null) { enabled = false; return; }
        arc = MakeLine("Throw arc", 0.035f);
        ring = MakeLine("Landing ring", 0.05f);
        ring.loop = true;

        var canvas = new GameObject("Fuse", typeof(Canvas), typeof(CanvasScaler));
        canvas.transform.SetParent(transform, false);
        canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.GetComponent<Canvas>().sortingOrder = -1;
        var scaler = canvas.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 1f;
        fuseBar = canvas;
        MakeBar(canvas.transform, new Vector2(226f, 14f), new Color(0.05f, 0.07f, 0.08f, 0.8f));
        fill = MakeBar(canvas.transform, new Vector2(220f, 8f), calm);
        fuseBar.SetActive(false);
    }

    LineRenderer MakeLine(string n, float width)
    {
        var line = new GameObject(n).AddComponent<LineRenderer>();
        line.transform.SetParent(transform, false);
        line.sharedMaterial = lineMaterial;
        line.widthMultiplier = width;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.enabled = false;
        return line;
    }

    static Image MakeBar(Transform parent, Vector2 size, Color color)
    {
        Image i = new GameObject("Bar", typeof(RectTransform)).AddComponent<Image>();
        i.transform.SetParent(parent, false);
        i.color = color;
        i.raycastTarget = false;
        i.rectTransform.anchoredPosition = new Vector2(0f, -70f); // just under the crosshair
        i.rectTransform.sizeDelta = size;
        return i;
    }

    void LateUpdate()
    {
        bool on = thrower.Armed;
        arc.enabled = ring.enabled = on;
        if (fuseBar.activeSelf != on) fuseBar.SetActive(on);
        if (!on) { nextTick = 0f; return; }

        float left = Mathf.Clamp01(thrower.FuseLeft / thrower.FuseLength);
        Color c = Color.Lerp(danger, calm, Mathf.InverseLerp(0.2f, 0.7f, left));
        fill.color = c;
        fill.rectTransform.sizeDelta = new Vector2(220f * left, 8f);
        if (Time.time >= nextTick) // faster and faster
        {
            nextTick = Time.time + Mathf.Lerp(0.09f, 0.5f, left);
            if (voice != null && tick != null) { voice.PlayOneShot(tick, 0.6f); SoundPlayed?.Invoke(tick, 0.6f); }
        }

        // The same path the physics will take
        Vector3 p = thrower.From, v = thrower.Velocity;
        int n = 0;
        points[n++] = p;
        RaycastHit hit = default;
        bool landed = false;
        while (n < points.Length && !landed)
        {
            const float Step = 0.05f;
            Vector3 next = p + v * Step + Physics.gravity * (0.5f * Step * Step);
            v += Physics.gravity * Step;
            landed = Physics.Linecast(p, next, out hit, ~(1 << thrower.gameObject.layer), QueryTriggerInteraction.Ignore);
            p = landed ? hit.point : next;
            points[n++] = p;
        }
        arc.positionCount = n;
        arc.SetPositions(points);
        arc.startColor = new Color(c.r, c.g, c.b, 0.1f);
        arc.endColor = c;
        ring.enabled = landed;
        if (!landed) return;
        ring.startColor = ring.endColor = c;
        ring.positionCount = 28;
        Vector3 side = Vector3.Cross(hit.normal, Mathf.Abs(hit.normal.y) > 0.9f ? Vector3.right : Vector3.up).normalized, other = Vector3.Cross(hit.normal, side);
        for (int i = 0; i < 28; i++)
        {
            float a = i / 28f * Mathf.PI * 2f;
            ring.SetPosition(i, hit.point + hit.normal * 0.04f + (side * Mathf.Cos(a) + other * Mathf.Sin(a)) * 0.45f);
        }
    }
}
