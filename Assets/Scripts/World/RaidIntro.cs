using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// The trip from the safe house into the forest: the flight over the town, and the drop-off at the campsite.
/// The whole thing plays the first time, later raids get only the landing. Space skips it. Only plays when you come from the safe house.
/// </summary>
[DefaultExecutionOrder(300)] // after the camera and after the input has switched itself on
public class RaidIntro : MonoBehaviour
{
    const string SeenKey = "DarkForest.SeenIntro";

    /// <summary>Set by the safe house when you walk out of the door.</summary>
    public static bool FromHome;

    /// <summary>The next raid shows the whole flight again.</summary>
    public static void StartOver() => PlayerPrefs.DeleteKey(SeenKey);

    [SerializeField] TMP_FontAsset font;
    [SerializeField] string place = "Dark Forest";

    [Header("Where")]
    [Tooltip("Where the helicopter lands. The height is found by itself.")]
    [SerializeField] Vector3 landing = new Vector3(-62.4f, 0f, -76.2f);
    [SerializeField] float parkedYaw = 270f;
    [SerializeField] Vector3 comesFrom = new Vector3(-34f, 30f, 42f);
    [Tooltip("The camera next to the campfire that watches it land.")]
    [SerializeField] Vector3 watcher = new Vector3(-68.2f, 1.5f, -63.6f);

    static readonly Color Ink = new Color(0.914f, 0.894f, 0.839f), Accent = new Color(0.91f, 0.545f, 0.208f);

    EvacHelicopter heli;
    Transform dust;
    Camera cam;
    ThirdPersonCamera orbit;
    PlayerInputReader input;
    Transform player;
    Renderer[] hidden;
    Canvas hud;
    GameObject actor;
    CanvasGroup black, title, skipHint;
    Vector3 eyeFrom;
    Quaternion lookFrom;
    float settle = -1f;
    bool playing, handedOver;
    HudScreens screens;
    Vector3 flyOff;

    IEnumerator Start()
    {
        if (!FromHome) yield break;
        FromHome = false;
        GameObject found = GameObject.FindGameObjectWithTag("Player");
        var original = FindAnyObjectByType<EvacHelicopter>();
        if (found == null || original == null) yield break;

        playing = true;
        player = found.transform;
        input = found.GetComponent<PlayerInputReader>();
        cam = Camera.main;
        orbit = cam.GetComponent<ThirdPersonCamera>();
        GameHUD screen = FindAnyObjectByType<GameHUD>();
        hud = screen != null ? screen.GetComponent<Canvas>() : null;
        screens = FindAnyObjectByType<HudScreens>();
        BuildScreen();
        Freeze();
        yield return null; // everything else has started now
        Freeze();

        landing.y = GroundAt(landing);
        heli = Instantiate(original, comesFrom, Quaternion.identity);
        heli.Hide();
        dust = Instantiate(heli.Dust.gameObject, landing + Vector3.up * 0.15f, heli.Dust.transform.rotation).transform;
        MakeActor();
        orbit.enabled = false;

        bool first = PlayerPrefs.GetInt(SeenKey) == 0;
        StartCoroutine(first ? Whole() : Landing(0.45f));
        while (playing)
        {
            if (!handedOver && Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame) { StopAllCoroutines(); Finish(); }
            yield return null;
        }
    }

    void Freeze()
    {
        input.SetGameplayEnabled(false);
        input.enabled = false; // Tab would still open the backpack
        if (screens != null) screens.enabled = false;
        Cursor.visible = false;
        Cursor.lockState = CursorLockMode.Locked;
        if (hud != null) hud.enabled = false;
    }

    // ---------------------------------------------------------------- the shots

    IEnumerator Whole()
    {
        heli.RotorSound.spatialBlend = 0f;
        heli.RotorSound.volume = 0f;
        heli.RotorSound.Play();
        yield return Do(1.4f, t => heli.RotorSound.volume = 0.35f * t); // you hear it before you see it

        // Over the town and the road, the campfire ahead
        heli.Body.SetActive(true);
        Vector3 end = landing + Vector3.up * 24f, way = end - comesFrom;
        Quaternion flying = Quaternion.LookRotation(new Vector3(way.x, 0f, way.z)) * Quaternion.Euler(13f, 0f, 0f);
        yield return Do(5f, t =>
        {
            Vector3 at = Vector3.Lerp(comesFrom, comesFrom + way * 0.72f, t);
            heli.transform.SetPositionAndRotation(at + Vector3.up * Mathf.Sin(Time.time * 1.6f) * 0.25f, flying * Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 0.9f) * 2.5f));
            Aim(heli.Searchlight, at + flying * new Vector3(Mathf.Sin(Time.time * 1.1f) * 9f, -24f, 26f));
            Quaternion turn = Quaternion.LookRotation(new Vector3(way.x, 0f, way.z));
            cam.fieldOfView = 52f;
            cam.transform.position = at + turn * Vector3.Lerp(new Vector3(12f, 5.5f, -19f), new Vector3(7f, 8f, -21f), t);
            cam.transform.rotation = Quaternion.LookRotation(at + turn * new Vector3(0f, -2f, 5f) - cam.transform.position);
            black.alpha = Mathf.Max(1f - t * 6f, Mathf.InverseLerp(0.94f, 1f, t));
        });
        yield return Landing(0f);
    }

    IEnumerator Landing(float skipTo)
    {
        heli.Body.SetActive(true);
        if (!heli.RotorSound.isPlaying) heli.RotorSound.Play();
        dust.GetComponent<ParticleSystem>().Play();
        Vector3 eye = watcher; eye.y = GroundAt(watcher) + watcher.y;
        Vector3 high = landing + new Vector3(9f, 21f, 15f);
        Quaternion parked = Quaternion.Euler(0f, parkedYaw, 0f), coming = Quaternion.Euler(-7f, 200f, 0f);

        // It comes down behind the campfire
        yield return Do(4.4f * (1f - skipTo), raw =>
        {
            float t = Mathf.Lerp(skipTo, 1f, raw);
            float down = Mathf.SmoothStep(0f, 1f, t);
            Vector3 at = Vector3.Lerp(high, landing, down);
            at.x = Mathf.Lerp(high.x, landing.x, Mathf.SmoothStep(0f, 1f, t * 1.35f));
            at.z = Mathf.Lerp(high.z, landing.z, Mathf.SmoothStep(0f, 1f, t * 1.35f));
            heli.transform.SetPositionAndRotation(at, Quaternion.Slerp(coming, parked, Mathf.SmoothStep(0f, 1f, t * 1.2f)));
            Aim(heli.Searchlight, landing);
            heli.Searchlight.gameObject.SetActive(t < 0.9f);
            heli.RotorSound.volume = Mathf.Lerp(0.35f, 0.6f, t);
            cam.fieldOfView = 50f;
            cam.transform.position = eye + Vector3.up * 0.25f * raw + Shake(t);
            cam.transform.rotation = Quaternion.LookRotation(Vector3.Lerp(at, landing, 0.35f) + Vector3.up * 1.8f - eye);
            black.alpha = 1f - raw * 7f;
        });
        black.alpha = 0f;

        // Out of the door and over to the fire
        Light cabin = new GameObject("Cabin light").AddComponent<Light>();
        cabin.color = new Color(1f, 0.78f, 0.5f);
        cabin.range = 9f;
        cabin.intensity = 9f;
        cabin.transform.SetParent(heli.transform, false);
        Vector3 side = (player.position - landing); side.y = 0f;
        float door = Vector3.Dot(side, parked * Vector3.right) < 0f ? -1f : 1f;
        Vector3 inside = landing + parked * new Vector3(door * 0.9f, 1f, 0.1f), step = landing + parked * new Vector3(door * 2.8f, 0f, 0.1f);
        step.y = GroundAt(step);
        cabin.transform.position = landing + parked * new Vector3(door * 4f, 2.9f, 1.6f);
        Vector3 goal = player.position; goal.y = GroundAt(goal);
        float feet = actor.transform.position.y - goal.y;
        Animator legs = actor.GetComponent<Animator>();
        actor.SetActive(true);
        legs.applyRootMotion = false;
        legs.SetBool("Grounded", true);
        Quaternion outward = Quaternion.LookRotation(new Vector3(step.x - inside.x, 0f, step.z - inside.z));
        Quaternion lookAt = cam.transform.rotation;
        void Film(Vector3 at)
        {
            Vector3 aim = Vector3.Lerp(at + Vector3.up, landing + Vector3.up * 2f, 0.45f);
            lookAt = Quaternion.Slerp(lookAt, Quaternion.LookRotation(aim - cam.transform.position), 5f * Time.deltaTime);
            cam.transform.rotation = lookAt;
        }
        yield return Do(0.45f, t =>
        {
            legs.SetFloat("Speed", 2f);
            Vector3 at = Vector3.Lerp(inside, step, t) + Vector3.up * Mathf.Sin(t * Mathf.PI) * 0.35f;
            actor.transform.SetPositionAndRotation(at + Vector3.up * feet, outward);
            Film(at);
        });
        Quaternion toGoal = Quaternion.LookRotation(new Vector3(goal.x - step.x, 0f, goal.z - step.z));
        yield return Do(Mathf.Max(0.5f, Vector3.Distance(step, goal) / 4.2f), t =>
        {
            legs.SetFloat("Speed", 4.5f);
            Vector3 at = Vector3.Lerp(step, goal, t);
            at.y = GroundAt(at);
            actor.transform.SetPositionAndRotation(at + Vector3.up * feet, Quaternion.Slerp(outward, toGoal, t * 5f));
            Film(at);
            Vector3 lift = landing + Vector3.up * 5f * t * t;
            heli.transform.SetPositionAndRotation(lift, parked * Quaternion.Euler(3f * t, 0f, 0f));
        });

        // You are in charge now. The helicopter flies off over your head
        PlayerPrefs.SetInt(SeenKey, 1);
        Show(true);
        cabin.enabled = false;
        eyeFrom = new Vector3(0f, 2.6f, -3.2f);
        settle = 0f;
        orbit.enabled = true;
        StartCoroutine(Title());
        Vector3 from = heli.transform.position;
        Quaternion start = heli.transform.rotation, north = Quaternion.Euler(14f, player.eulerAngles.y + 14f, 0f);
        flyOff = Quaternion.Euler(0f, player.eulerAngles.y, 0f) * Vector3.forward;
        dust.GetComponent<ParticleSystem>().Stop();
        yield return Do(6f, t =>
        {
            heli.transform.position = from + Vector3.up * (15f * Mathf.SmoothStep(0f, 1f, t * 2.2f) + 8f * t) + flyOff * 105f * t * t;
            heli.transform.rotation = Quaternion.Slerp(start, north, Mathf.SmoothStep(0f, 1f, t * 3f));
            heli.RotorSound.volume = 0.6f * (1f - t) * (1f - t);
            if (t * 6f > 1.5f) Hand();
        });
        Finish();
    }

    IEnumerator Title()
    {
        yield return Do(0.5f, t => title.alpha = t);
        yield return Do(2.6f, t => { });
        yield return Do(0.9f, t => title.alpha = 1f - t);
    }

    // Comes down behind the survivor instead of jumping there
    void LateUpdate()
    {
        if (settle < 0f) return;
        settle = Mathf.Min(1f, settle + Time.deltaTime / 1.6f);
        float left = 1f - Mathf.SmoothStep(0f, 1f, settle);
        Transform c = cam.transform;
        c.SetPositionAndRotation(c.position + Quaternion.Euler(0f, c.eulerAngles.y, 0f) * eyeFrom * left, c.rotation * Quaternion.Euler(16f * left, 0f, 0f));
        if (settle >= 1f) settle = -1f;
    }

    // ---------------------------------------------------------------- handing over

    void Show(bool real)
    {
        if (actor != null && real) Destroy(actor);
        if (hidden != null) foreach (Renderer r in hidden) if (r != null) r.forceRenderingOff = !real;
    }

    void Hand()
    {
        if (handedOver) return;
        handedOver = true;
        RaidClock.Restart();
        input.enabled = true;
        if (screens != null) screens.enabled = true;
        if (hud != null) hud.enabled = true;
        input.SetGameplayEnabled(true);
        skipHint.alpha = 0f;
    }

    void Finish()
    {
        playing = false;
        PlayerPrefs.SetInt(SeenKey, 1);
        Show(true);
        if (!orbit.enabled) orbit.enabled = true;
        Hand();
        if (heli != null) Destroy(heli.gameObject);
        if (dust != null) Destroy(dust.gameObject, 4f);
        if (dust != null) dust.GetComponent<ParticleSystem>().Stop();
        Destroy(black.transform.parent.gameObject);
        enabled = settle >= 0f;
    }

    // ---------------------------------------------------------------- parts

    void MakeActor()
    {
        Animator model = player.GetComponentInChildren<Animator>();
        model.gameObject.SetActive(false);
        actor = Instantiate(model.gameObject, model.transform.position, model.transform.rotation);
        foreach (MonoBehaviour script in actor.GetComponentsInChildren<MonoBehaviour>(true)) Destroy(script);
        model.gameObject.SetActive(true);
        hidden = player.GetComponentsInChildren<Renderer>(true);
        Show(false);
    }

    static float GroundAt(Vector3 at)
    {
        float best = float.MinValue;
        foreach (RaycastHit hit in Physics.RaycastAll(new Vector3(at.x, at.y + 6f, at.z), Vector3.down, 20f, ~0, QueryTriggerInteraction.Ignore))
            if (hit.collider.name.StartsWith("Ground") && hit.point.y > best) best = hit.point.y;
        return best > float.MinValue ? best : at.y;
    }

    static void Aim(Light light, Vector3 at) => light.transform.rotation = Quaternion.LookRotation(at - light.transform.position);

    static Vector3 Shake(float near) => near < 0.5f ? Vector3.zero
        : new Vector3(Mathf.PerlinNoise(Time.time * 14f, 0f) - 0.5f, Mathf.PerlinNoise(0f, Time.time * 14f) - 0.5f, 0f) * 0.05f * (near - 0.5f) * 2f;

    static IEnumerator Do(float seconds, Action<float> step)
    {
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            step(t / seconds);
            yield return null;
        }
        step(1f);
    }

    void BuildScreen()
    {
        var canvas = new GameObject("Raid intro", typeof(Canvas), typeof(CanvasScaler)).GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 70;
        var scaler = canvas.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);

        black = Group(canvas.transform, "Black");
        black.gameObject.AddComponent<Image>().color = Color.black;
        black.alpha = 1f;
        title = Group(canvas.transform, "Title");
        Text(title.transform, place, 84f, Ink, new Vector2(0.5f, 0.5f), new Vector2(0f, 250f), TextAlignmentOptions.Center);
        Text(title.transform, RaidClock.At(0f), 34f, Accent, new Vector2(0.5f, 0.5f), new Vector2(0f, 186f), TextAlignmentOptions.Center);
        skipHint = Group(canvas.transform, "Skip");
        Text(skipHint.transform, "Space  <color=#A3A9AD>Skip</color>", 26f, Ink, new Vector2(1f, 0f), new Vector2(-60f, 56f), TextAlignmentOptions.Right);
        skipHint.alpha = 1f;
    }

    static CanvasGroup Group(Transform parent, string name)
    {
        var g = new GameObject(name, typeof(RectTransform), typeof(CanvasGroup)).GetComponent<CanvasGroup>();
        var r = (RectTransform)g.transform;
        r.SetParent(parent, false);
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = r.offsetMax = Vector2.zero;
        g.alpha = 0f;
        g.blocksRaycasts = false;
        return g;
    }

    TMP_Text Text(Transform parent, string words, float size, Color color, Vector2 corner, Vector2 at, TextAlignmentOptions align)
    {
        var t = new GameObject("Text", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        t.transform.SetParent(parent, false);
        t.rectTransform.anchorMin = t.rectTransform.anchorMax = t.rectTransform.pivot = corner;
        t.rectTransform.anchoredPosition = at;
        t.rectTransform.sizeDelta = new Vector2(1500f, 110f);
        t.font = font;
        t.text = words;
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.raycastTarget = false;
        return t;
    }
}
