using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>One of the Hotbar slots on the left of the backpack screen. Drag things in, out, or on to each other.</summary>
public class LoadoutSlot : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    static readonly Color InHand = new Color(0.212f, 0.29f, 0.38f, 0.94f), Normal = new Color(0.133f, 0.188f, 0.247f, 0.88f),
                          Welcome = new Color(0.91f, 0.545f, 0.208f, 0.9f);

    Image back, icon;
    GameObject line;
    TMP_Text title, count;
    BackpackUI ui;
    bool hovered;
    float pop;

    /// <summary>Which Hotbar slot this is.</summary>
    public int Slot { get; private set; }
    public Sprite Picture => icon.sprite;

    /// <summary>Uses a copy of the big weapon box in the GameHUD prefab.</summary>
    public void Setup(BackpackUI owner, int slot, Vector2 at, Vector2 size)
    {
        ui = owner;
        Slot = slot;
        name = "Loadout " + (slot + 1);
        bool small = size.x < 300f;
        var r = (RectTransform)transform;
        r.anchoredPosition = at;
        r.sizeDelta = size;
        back = GetComponent<Image>();
        back.raycastTarget = true;
        line = transform.Find("Selected line").gameObject;
        ((RectTransform)line.transform).sizeDelta = new Vector2(size.x - 9f, 3f);
        icon = transform.Find("Rifle").GetComponent<Image>();
        icon.preserveAspect = true;
        icon.color = Color.white;
        icon.rectTransform.anchorMin = icon.rectTransform.anchorMax = icon.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        icon.rectTransform.anchoredPosition = new Vector2(0f, small ? 12f : 6f);
        icon.rectTransform.sizeDelta = small ? new Vector2(84f, 54f) : new Vector2(100f, 100f);
        transform.Find("Key").GetComponent<TMP_Text>().text = (slot + 1).ToString();
        title = Text("Name", 12f, small ? size.x - 60f : 190f, small ? 18f : 22f, size.y, TextAlignmentOptions.Left);
        count = Text("Ammo", size.x - (small ? 62f : 172f), small ? 50f : 160f, small ? 20f : 22f, size.y, TextAlignmentOptions.Right);
    }

    TMP_Text Text(string child, float x, float width, float font, float height, TextAlignmentOptions align)
    {
        var t = transform.Find(child).GetComponent<TMP_Text>();
        t.rectTransform.anchoredPosition = new Vector2(x, 36f - height);
        t.rectTransform.sizeDelta = new Vector2(width, 32f);
        t.fontSize = font;
        t.alignment = align;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Ellipsis;
        return t;
    }

    void Update()
    {
        Hotbar bar = Hotbar.Current;
        ItemStack atHome = bar == null ? ui.WornAtHome(Slot) : null;
        bool empty = bar != null ? bar.IsEmpty(Slot) : atHome == null, held = bar != null && bar.Selected == Slot, lifted = ui.Lifted(Slot);
        icon.enabled = !empty;
        if (!empty) icon.sprite = bar != null ? bar.Icon(Slot) : atHome.item.icon;
        icon.color = new Color(1f, 1f, 1f, lifted ? 0.25f : 1f);
        title.text = empty ? Slot > Hotbar.Melee ? "Equipment" : "Weapon" : bar != null ? bar.NameOf(Slot) : atHome.item.displayName;
        title.alpha = empty ? 0.4f : 1f;
        count.text = empty ? "" : Slot > Hotbar.Melee ? "x" + (bar != null ? bar.AmountInSlot(Slot) : atHome.amount) : bar != null ? bar.AmmoText(Slot) : "";
        line.SetActive(held && !empty);

        Color c = held && !empty ? InHand : Normal;
        if (ui.Accepts(Slot)) c = Color.Lerp(c, Welcome, hovered ? 0.6f : 0.16f + 0.08f * Mathf.Sin(Time.unscaledTime * 6f));
        else if (hovered && !ui.Dragging && !empty) c = Color.Lerp(c, Color.white, 0.08f);
        back.color = c;
        pop = Mathf.MoveTowards(pop, 0f, Time.unscaledDeltaTime * 5f);
        icon.transform.localScale = Vector3.one * (1f + 0.25f * pop);
    }

    /// <summary>A little jump when something lands in here.</summary>
    public void Pop() => pop = 1f;

    public void OnPointerClick(PointerEventData data)
    {
        if (data.dragging) return;
        if (data.button == PointerEventData.InputButton.Right) ui.PutAway(Slot);
        else if (data.button == PointerEventData.InputButton.Left)
        {
            ui.Show(Slot);
            if (data.clickCount == 2 && Hotbar.Current != null && !Hotbar.Current.IsEmpty(Slot)) Hotbar.Current.Select(Slot);
        }
    }

    public void OnPointerEnter(PointerEventData data) => hovered = true;
    public void OnPointerExit(PointerEventData data) => hovered = false;
    public void OnBeginDrag(PointerEventData data) => ui.BeginDrag(this, data);
    public void OnDrag(PointerEventData data) => ui.Drag(data);
    public void OnEndDrag(PointerEventData data) => ui.EndDrag(data);
    void OnDisable() { hovered = false; pop = 0f; }
}
