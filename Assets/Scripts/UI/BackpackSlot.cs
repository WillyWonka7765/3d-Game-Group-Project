using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>One square in the backpack. Click to select, double-click to use.</summary>
public class BackpackSlot : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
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

    public void Setup(int slotIndex, Action<int> clicked, Action used)
    {
        index = slotIndex;
        onClick = clicked;
        onUse = used;
    }

    public void Refresh(ItemStack stack, bool selected, int part = 1)
    {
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
    }

    public void OnPointerClick(PointerEventData data)
    {
        if (data.button != PointerEventData.InputButton.Left) return;
        onClick?.Invoke(index);
        if (data.clickCount == 2) onUse?.Invoke();
    }

    public void OnPointerEnter(PointerEventData data) { hovered = true; Paint(); }
    public void OnPointerExit(PointerEventData data) { hovered = false; Paint(); }
    void OnDisable() => hovered = false;
}
