using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>Slot prefab: Image (background) > child Image "Icon" + child TMP text "Amount".</summary>
public class InventorySlotUI : MonoBehaviour, IPointerClickHandler
{
    [SerializeField] Image icon;
    [SerializeField] TMP_Text amountText;
    [SerializeField] Image background;
    [SerializeField] Color normalColor = new Color(0f, 0f, 0f, 0.6f);
    [SerializeField] Color selectedColor = new Color(0.8f, 0.6f, 0.2f, 0.8f);

    int index;
    Action<int> onClicked;

    public void Setup(int slotIndex, Action<int> clickCallback)
    {
        index = slotIndex;
        onClicked = clickCallback;
    }

    public void Refresh(ItemStack stack, bool selected)
    {
        bool empty = stack == null || stack.IsEmpty;
        icon.enabled = !empty;
        if (!empty) icon.sprite = stack.item.icon;
        amountText.text = !empty && stack.amount > 1 ? stack.amount.ToString() : "";
        if (background != null) background.color = selected ? selectedColor : normalColor;
    }

    public void OnPointerClick(PointerEventData eventData) => onClicked?.Invoke(index);
}
