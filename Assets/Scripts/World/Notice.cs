using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// One short line near the top of the screen. Notice.Show("...") works from anywhere.
/// Also says what a key is for the first time you pick it up.
/// </summary>
public class Notice : MonoBehaviour
{
    [SerializeField] TMP_FontAsset font;
    [SerializeField] float showTime = 5f;

    static Notice current;
    readonly Queue<string> waiting = new Queue<string>();
    readonly HashSet<ItemData> seen = new HashSet<ItemData>();
    CanvasGroup group;
    TMP_Text label;
    Inventory bag;
    float left;

    public static void Show(string text)
    {
        if (current != null) current.waiting.Enqueue(text);
    }

    void Awake()
    {
        current = this;
        var canvas = new GameObject("Notice", typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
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

        var back = new GameObject("Back", typeof(RectTransform)).AddComponent<Image>();
        back.transform.SetParent(canvas.transform, false);
        back.color = new Color(0.05f, 0.07f, 0.08f, 0.8f);
        back.raycastTarget = false;
        RectTransform r = back.rectTransform;
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 1f);
        r.pivot = new Vector2(0.5f, 1f);
        r.anchoredPosition = new Vector2(0f, -150f);
        r.sizeDelta = new Vector2(880f, 62f);

        label = new GameObject("Text", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        label.transform.SetParent(back.transform, false);
        if (font != null) label.font = font;
        label.enableAutoSizing = true;
        label.fontSizeMin = 18f;
        label.fontSizeMax = 28f;
        label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false;
        label.rectTransform.anchorMin = Vector2.zero;
        label.rectTransform.anchorMax = Vector2.one;
        label.rectTransform.offsetMin = new Vector2(20f, 6f);
        label.rectTransform.offsetMax = new Vector2(-20f, -6f);
    }

    void Start()
    {
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player == null || !player.TryGetComponent(out bag)) return;
        bag.ItemAdded += OnItemAdded;
    }

    void OnDestroy()
    {
        if (bag != null) bag.ItemAdded -= OnItemAdded;
        if (current == this) current = null;
    }

    void OnItemAdded(ItemData item, int amount)
    {
        if ((item.type == ItemType.Key || item.type == ItemType.Gun) && seen.Add(item))
            Show($"{item.rarity.Paint(item.displayName)}: {item.description}");
    }

    void Update()
    {
        if (left > 0f) left -= Time.deltaTime;
        else if (waiting.Count > 0 && group.alpha <= 0f)
        {
            label.text = waiting.Dequeue();
            left = showTime;
        }
        group.alpha = Mathf.MoveTowards(group.alpha, left > 0f ? 1f : 0f, Time.deltaTime * 4f);
    }
}
