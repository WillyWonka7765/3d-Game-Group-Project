using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>One square in the backpack, or a wide tile over several for something bulky. Click to select, double-click or right-click to equip or use, or drag it.</summary>
public class BackpackSlot : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    [SerializeField] Image background;
    [SerializeField] Image icon;
    [SerializeField] TMP_Text amountText;
    [SerializeField] GameObject selectedLine;
    [SerializeField] Color emptyColor, filledColor, hoverColor, selectedColor;

    int index;
    bool filled, isSelected, hovered;
    Rarity rarity;
    Action<int> onClick;
    Action onUse;
    BackpackUI ui;
    Image tile; // drawn instead of the background when it is wider than one square
    float width, gap;
    Vector2 iconAt, amountAt;

    public int Index => index;

    public void Setup(int slotIndex, Action<int> clicked, Action used, float cellWidth, float cellGap, BackpackUI owner = null)
    {
        width = cellWidth;
        gap = cellGap;
        iconAt = icon.rectTransform.anchoredPosition;
        amountAt = amountText.rectTransform.anchoredPosition;
        ui = owner; // only the backpack screen has dragging
        index = slotIndex;
        onClick = clicked;
        onUse = used;
    }

    /// <summary>Span is how many squares wide the tile is, 0 when the tile next to it covers this one. Part counts the squares of something that had to be split up.</summary>
    public void Refresh(ItemStack stack, bool selected, int span = 1, int part = 1, bool lifted = false)
    {
        Stretch(span);
        if (span == 0) { stack = null; selected = false; }
        icon.color = new Color(1f, 1f, 1f, lifted ? 0.25f : 1f);
        filled = stack != null && !stack.IsEmpty;
        isSelected = selected;
        rarity = filled ? stack.item.rarity : Rarity.Common;
        icon.enabled = filled && part == 1 && stack.item.icon != null;
        if (icon.enabled) icon.sprite = stack.item.icon;
        amountText.text = part > 1 ? $"{part}/{stack.item.SlotCost}"
            : filled && stack.amount > 1 ? stack.amount.ToString() : "";
        selectedLine.SetActive(selected);
        Paint();
    }

    void Stretch(int span)
    {
        if (span > 1 && tile == null)
        {
            tile = new GameObject("Tile", typeof(RectTransform)).AddComponent<Image>();
            tile.transform.SetParent(transform, false);
            tile.transform.SetAsFirstSibling();
            tile.sprite = background.sprite;
            tile.type = background.type;
            tile.pixelsPerUnitMultiplier = background.pixelsPerUnitMultiplier;
            RectTransform r = tile.rectTransform;
            r.anchorMin = Vector2.zero;
            r.anchorMax = r.pivot = new Vector2(0f, 1f);
        }
        float extra = Mathf.Max(0, span - 1) * (width + gap);
        if (tile != null)
        {
            tile.gameObject.SetActive(span > 1);
            tile.rectTransform.sizeDelta = new Vector2(width + extra, 0f);
        }
        background.enabled = span == 1;
        icon.rectTransform.anchoredPosition = iconAt + new Vector2(extra / 2f, 0f);
        amountText.rectTransform.anchoredPosition = amountAt + new Vector2(extra, 0f);
        var line = (RectTransform)selectedLine.transform;
        line.sizeDelta = new Vector2(width + extra - 9f, line.sizeDelta.y);
    }

    void Paint()
    {
        Color c = isSelected ? selectedColor : !filled ? emptyColor : hovered ? hoverColor : filledColor;
        if (rarity > Rarity.Common) // better items tint their square
        {
            float a = c.a;
            c = Color.Lerp(c, rarity.Color(), 0.35f);
            c.a = a;
        }
        background.color = c;
        if (tile != null) tile.color = c;
    }

    public void OnPointerClick(PointerEventData data)
    {
        bool right = data.button == PointerEventData.InputButton.Right && ui != null;
        if (data.dragging || data.button != PointerEventData.InputButton.Left && !right) return;
        onClick?.Invoke(index);
        if (filled && (right || data.clickCount == 2)) onUse?.Invoke();
    }

    public void OnBeginDrag(PointerEventData data) { if (ui != null) ui.BeginDrag(this, data); }
    public void OnDrag(PointerEventData data) { if (ui != null) ui.Drag(data); }
    public void OnEndDrag(PointerEventData data) { if (ui != null) ui.EndDrag(data); }

    public void OnPointerEnter(PointerEventData data) { hovered = true; Paint(); }
    public void OnPointerExit(PointerEventData data) { hovered = false; Paint(); }
    void OnDisable() => hovered = false;
}
