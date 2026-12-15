using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Tab opens/closes the inventory. Click a slot to select it, then Use or Drop.
/// Canvas setup: Panel (inactive) > Grid (GridLayoutGroup) + Details text + Use button + Drop button.
/// </summary>
public class InventoryUI : MonoBehaviour
{
    [Header("Player")]
    [SerializeField] PlayerInputReader input;
    [SerializeField] Inventory inventory;
    [SerializeField] ItemUser itemUser;
    [SerializeField] Transform player;

    [Header("UI")]
    [SerializeField] GameObject panel;
    [SerializeField] Transform slotGrid;
    [SerializeField] InventorySlotUI slotPrefab;
    [SerializeField] TMP_Text detailsText;
    [SerializeField] Button useButton;
    [SerializeField] Button dropButton;

    InventorySlotUI[] slotUIs;
    int selected = -1;

    public bool IsOpen => panel.activeSelf;

    void Start()
    {
        slotUIs = new InventorySlotUI[inventory.SlotCount];
        for (int i = 0; i < slotUIs.Length; i++)
        {
            slotUIs[i] = Instantiate(slotPrefab, slotGrid);
            slotUIs[i].Setup(i, Select);
        }

        useButton.onClick.AddListener(UseSelected);
        dropButton.onClick.AddListener(DropSelected);
        panel.SetActive(false);
        Refresh();
    }

    void OnEnable()
    {
        input.InventoryPressed += Toggle;
        inventory.Changed += Refresh;
    }

    void OnDisable()
    {
        input.InventoryPressed -= Toggle;
        inventory.Changed -= Refresh;
    }

    void Toggle()
    {
        bool open = !IsOpen;
        panel.SetActive(open);
        input.SetGameplayEnabled(!open);
        if (open) Refresh();
    }

    void Select(int index)
    {
        selected = inventory.GetSlot(index).IsEmpty ? -1 : index;
        Refresh();
    }

    void Refresh()
    {
        if (slotUIs == null) return;

        if (selected >= 0 && inventory.GetSlot(selected).IsEmpty) selected = -1;
        for (int i = 0; i < slotUIs.Length; i++)
            slotUIs[i].Refresh(inventory.GetSlot(i), i == selected);

        ItemStack s = selected >= 0 ? inventory.GetSlot(selected) : null;
        detailsText.text = s == null
            ? $"Total value: ${inventory.TotalValue()}"
            : $"<b>{s.item.displayName}</b> x{s.amount}\n{s.item.description}\nValue: ${s.item.value} each";

        useButton.interactable = s != null && (s.item.type == ItemType.Medical || s.item.type == ItemType.Battery);
        dropButton.interactable = s != null;
    }

    void UseSelected()
    {
        if (selected < 0) return;
        itemUser.Use(inventory.GetSlot(selected).item);
    }

    void DropSelected()
    {
        if (selected < 0) return;
        ItemStack s = inventory.GetSlot(selected);
        if (s.item.worldPrefab == null) return; // can't drop items with no world model
        ItemStack dropped = inventory.RemoveFromSlot(selected, s.amount);
        ItemPickup.Spawn(dropped.item, dropped.amount, player.position + player.forward * 1f + Vector3.up * 0.5f);
    }
}
