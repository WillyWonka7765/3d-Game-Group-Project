using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Each visible cell maps to its stack, including extra space used by bulky loot.</summary>
public class BackpackUI : MonoBehaviour
{
    [SerializeField] GameHUD hud;

    [Header("Items")]
    [SerializeField] Transform slotGrid;
    [SerializeField] BackpackSlot slotPrefab;
    [SerializeField] TMP_Text slotsUsedText;
    [SerializeField] TMP_Text lootValueText;

    [Header("Selected item")]
    [SerializeField] GameObject details;
    [SerializeField] GameObject nothingSelected;
    [SerializeField] Image itemIcon;
    [SerializeField] TMP_Text itemName, itemAmount, itemDescription, itemValue;
    [SerializeField] Button useButton, dropButton;

    [Header("Left side")]
    [SerializeField] TMP_Text weaponText;
    [SerializeField] TMP_Text ammoText;
    [SerializeField] RectTransform healthFill, batteryFill;
    [SerializeField] TMP_Text healthText;

    BackpackSlot[] slots;
    int[] stackAtCell;
    int selected = -1;
    float healthWidth, batteryWidth;

    void Awake()
    {
        healthWidth = healthFill.sizeDelta.x;
        batteryWidth = batteryFill.sizeDelta.x;

        slots = new BackpackSlot[hud.Inventory.SlotCount];
        stackAtCell = new int[slots.Length];
        if (slotGrid.TryGetComponent(out GridLayoutGroup grid))
        {
            grid.constraintCount = slots.Length <= 16 ? 4 : 5;
            grid.childAlignment = TextAnchor.UpperCenter;
        }
        for (int i = 0; i < slots.Length; i++)
        {
            slots[i] = Instantiate(slotPrefab, slotGrid);
            slots[i].Setup(i, Select, UseSelected);
        }
        useButton.onClick.AddListener(UseSelected);
        dropButton.onClick.AddListener(DropSelected);
    }

    void OnEnable()
    {
        hud.Inventory.Changed += Refresh;
        if (selected < 0) SelectFirstItem();
        Refresh();
    }

    void OnDisable()
    {
        if (hud.Inventory != null) hud.Inventory.Changed -= Refresh;
    }

    // Health and battery can change while the bag is open, because the game keeps running
    void Update()
    {
        float health01 = hud.Health.Current / hud.Health.Max;
        healthFill.sizeDelta = new Vector2(healthWidth * health01, healthFill.sizeDelta.y);
        healthText.text = Mathf.CeilToInt(hud.Health.Current).ToString();
        if (hud.Flashlight != null)
            batteryFill.sizeDelta = new Vector2(batteryWidth * hud.Flashlight.Battery01, batteryFill.sizeDelta.y);
        if (hud.Weapon != null)
            ammoText.text = $"{hud.Weapon.AmmoInMag} / {hud.Weapon.ReserveAmmo}";
        useButton.interactable = CanUseSelected();
    }

    void Select(int index)
    {
        selected = stackAtCell[index];
        Refresh();
    }

    void SelectFirstItem()
    {
        for (int i = 0; i < hud.Inventory.SlotCount && selected < 0; i++)
            if (!hud.Inventory.GetSlot(i).IsEmpty) selected = i;
    }

    void Refresh()
    {
        if (selected >= 0 && hud.Inventory.GetSlot(selected).IsEmpty) selected = -1;

        int cell = 0;
        for (int i = 0; i < slots.Length; i++)
        {
            ItemStack stack = hud.Inventory.GetSlot(i);
            if (stack.IsEmpty) continue;
            for (int part = 1; part <= stack.item.SlotCost; part++)
            {
                stackAtCell[cell] = i;
                slots[cell++].Refresh(stack, i == selected, part);
            }
        }
        int used = cell;
        while (cell < slots.Length)
        {
            stackAtCell[cell] = -1;
            slots[cell++].Refresh(null, false);
        }

        slotsUsedText.text = $"{used} / {slots.Length}";
        lootValueText.text = $"Loot value  ${hud.Inventory.TotalValue():N0}";
        weaponText.text = hud.WeaponName;

        ItemStack s = selected >= 0 ? hud.Inventory.GetSlot(selected) : null;
        details.SetActive(s != null);
        nothingSelected.SetActive(s == null);
        if (s == null) return;

        itemIcon.sprite = s.item.icon;
        itemIcon.enabled = s.item.icon != null;
        itemName.text = s.item.rarity.Paint(s.item.displayName);
        itemAmount.text = $"x{s.amount}";
        itemDescription.text = s.item.description + s.item.SizeHint;
        itemValue.text = $"{s.item.rarity.Paint(s.item.rarity.Dots() + " " + s.item.rarity)}   Worth ${s.item.value} each";
        useButton.gameObject.SetActive(s.item.type == ItemType.Medical || s.item.type == ItemType.Battery);
        useButton.interactable = CanUseSelected();
        dropButton.interactable = s.item.worldPrefab != null;
    }

    bool CanUseSelected()
    {
        if (selected < 0) return false;
        ItemStack s = hud.Inventory.GetSlot(selected);
        if (s.IsEmpty) return false;
        if (s.item.type == ItemType.Medical) return hud.Health.Current < hud.Health.Max;
        if (s.item.type == ItemType.Battery) return hud.Flashlight != null && hud.Flashlight.Battery01 < 0.999f;
        return false;
    }

    void UseSelected()
    {
        if (CanUseSelected()) hud.ItemUser.Use(hud.Inventory.GetSlot(selected).item);
    }

    void DropSelected()
    {
        if (selected < 0) return;
        ItemStack s = hud.Inventory.GetSlot(selected);
        if (s.IsEmpty || s.item.worldPrefab == null) return;
        ItemStack dropped = hud.Inventory.RemoveFromSlot(selected, s.amount);
        Transform p = hud.Player;
        ItemPickup.Spawn(dropped.item, dropped.amount, p.position + p.forward + Vector3.up * 0.5f);
    }
}
