using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>Small list beside the crosshair showing what you have uncovered in the container you are looking at.</summary>
public class LootWindow : MonoBehaviour
{
    [SerializeField] TMP_FontAsset font;
    [Header("Sounds (better loot = better sound)")]
    [SerializeField] AudioClip rummage;
    [SerializeField] AudioClip common;
    [SerializeField] AudioClip rare;
    [SerializeField] AudioClip epic;

    class Row { public GameObject go; public Image back, icon; public TMP_Text name, worth; }

    readonly List<Row> rows = new List<Row>();
    CanvasGroup group;
    RectTransform panel;
    TMP_Text title, foot;
    Interactor player;
    PlayerInputReader input;
    AudioSource once, loop;

    void Awake()
    {
        once = gameObject.AddComponent<AudioSource>();
        loop = gameObject.AddComponent<AudioSource>();
        loop.clip = rummage; loop.loop = true; loop.volume = 0f; loop.playOnAwake = false;

        var canvas = new GameObject("Loot Window", typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
        canvas.transform.SetParent(transform, false);
        canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.GetComponent<Canvas>().sortingOrder = -1; // under the pause, backpack and end screens
        var scaler = canvas.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 1f;
        group = canvas.GetComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;

        panel = Box(canvas.transform, new Color(0.05f, 0.07f, 0.08f, 0.86f)).rectTransform;
        panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f);
        panel.pivot = new Vector2(0f, 1f);
        panel.anchoredPosition = new Vector2(230f, 150f);
        title = Label(panel, 26f, new Vector2(18f, -12f), 384f, TextAlignmentOptions.Left);
        foot = Label(panel, 20f, Vector2.zero, 384f, TextAlignmentOptions.Left);
        foot.color = new Color(0.7f, 0.74f, 0.74f);
        for (int i = 0; i < 4; i++)
        {
            var r = new Row { back = Box(panel, Color.white) };
            r.go = r.back.gameObject;
            Place(r.back.rectTransform, new Vector2(8f, -52f - i * 62f), new Vector2(404f, 58f));
            r.icon = Box(r.back.transform, Color.white);
            r.icon.preserveAspect = true;
            Place(r.icon.rectTransform, new Vector2(8f, -5f), new Vector2(48f, 48f));
            r.name = Label(r.back.transform, 25f, new Vector2(66f, -4f), 250f, TextAlignmentOptions.Left);
            r.worth = Label(r.back.transform, 25f, new Vector2(300f, -13f), 92f, TextAlignmentOptions.Right);
            rows.Add(r);
        }
    }

    void OnEnable() => SearchSpot.Revealed += OnRevealed;
    void OnDisable() => SearchSpot.Revealed -= OnRevealed;

    void OnRevealed(ItemData item)
    {
        AudioClip clip = item.rarity >= Rarity.Epic ? epic : item.rarity == Rarity.Rare ? rare : common;
        if (clip != null) once.PlayOneShot(clip, item.rarity >= Rarity.Rare ? 0.7f : 0.45f);
    }

    void Update()
    {
        if (player == null)
        {
            player = FindAnyObjectByType<Interactor>();
            if (player == null) return;
            input = player.GetComponent<PlayerInputReader>();
        }

        var spot = player.isActiveAndEnabled ? player.Current as SearchSpot : null;
        bool playing = input != null && input.GameplayEnabled && Time.timeScale > 0f;
        bool show = playing && spot != null && spot.Started && (spot.Found.Count > 0 || spot.Searching);

        bool busy = playing && spot != null && spot.Searching;
        loop.volume = Mathf.MoveTowards(loop.volume, busy ? 0.4f : 0f, Time.unscaledDeltaTime * 3f);
        if (busy && !loop.isPlaying) loop.Play();
        else if (!busy && loop.volume <= 0f && loop.isPlaying) loop.Stop();

        group.alpha = Mathf.MoveTowards(group.alpha, show ? 1f : 0f, Time.unscaledDeltaTime * 8f);
        if (!show) return;

        float wheel = Mouse.current != null ? Mouse.current.scroll.ReadValue().y : 0f;
        if (wheel != 0f) spot.MoveChoice(wheel > 0f ? -1 : 1);
        Draw(spot);
    }

    void Draw(SearchSpot spot)
    {
        title.text = spot.SpotName;
        int line = 0;
        for (; line < rows.Count && line < spot.Found.Count; line++)
        {
            Row r = rows[line];
            ItemStack s = spot.Found[line];
            Rarity rarity = s.item.rarity;
            Color c = rarity.Color();
            bool chosen = line == spot.Choice;
            r.go.SetActive(true);
            r.back.color = new Color(c.r, c.g, c.b, chosen ? 0.24f : 0.07f);
            r.icon.enabled = s.item.icon != null;
            r.icon.sprite = s.item.icon;
            r.name.text = $"{rarity.Paint(s.item.displayName)}{(s.amount > 1 ? " x" + s.amount : "")}\n<size=20>{rarity.Paint(rarity.Dots())}{s.item.SizeHint}</size>";
            r.worth.text = s.item.type == ItemType.Valuable ? $"${s.item.value * s.amount}" : "";
        }
        if (spot.HiddenCount > 0 && line < rows.Count)
        {
            Row r = rows[line++];
            r.go.SetActive(true);
            r.back.color = new Color(1f, 1f, 1f, 0.05f);
            r.icon.enabled = false;
            r.name.text = spot.Searching ? "Searching" + new string('.', 1 + (int)(Time.time * 3f) % 3) : "More inside";
            r.worth.text = "";
        }
        for (int i = line; i < rows.Count; i++) rows[i].go.SetActive(false);

        foot.text = !spot.Searching && spot.HiddenCount > 0 ? "[E] Keep searching" : spot.Found.Count > 1 ? "[E] Take    Scroll to choose" : spot.Found.Count == 1 ? "[E] Take" : "Hold still";
        foot.rectTransform.anchoredPosition = new Vector2(18f, -56f - line * 62f);
        panel.sizeDelta = new Vector2(420f, 98f + line * 62f);
    }

    static Image Box(Transform parent, Color color)
    {
        var image = new GameObject("Box", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        image.transform.SetParent(parent, false);
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    static void Place(RectTransform r, Vector2 at, Vector2 size)
    {
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(0f, 1f);
        r.anchoredPosition = at;
        r.sizeDelta = size;
    }

    TMP_Text Label(Transform parent, float size, Vector2 at, float width, TextAlignmentOptions align)
    {
        var t = new GameObject("Text", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        t.transform.SetParent(parent, false);
        if (font != null) t.font = font;
        t.fontSize = size;
        t.alignment = align;
        t.raycastTarget = false;
        t.lineSpacing = -18f;
        Place(t.rectTransform, at, new Vector2(width, 50f));
        t.verticalAlignment = VerticalAlignmentOptions.Top;
        return t;
    }
}
