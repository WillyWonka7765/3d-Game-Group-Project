using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Each visible cell maps to its stack. Bulky loot is one wide tile over several cells.
/// What is in a weapon or equipment slot is only shown on the left, because it takes no space in here.
/// </summary>
public partial class BackpackUI : MonoBehaviour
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

    BackpackSlot[] slots = new BackpackSlot[0];
    int[] stackAtCell;
    int columns = 4;
    int selected = -1;
    float healthWidth, batteryWidth;

    void Awake()
    {
        healthWidth = healthFill.sizeDelta.x;
        batteryWidth = batteryFill.sizeDelta.x;

        MakeCells();
        useButton.onClick.AddListener(UseSelected);
        dropButton.onClick.AddListener(DropSelected);
        itemDescription.fontSizeMax = itemDescription.fontSize; // long texts shrink instead of running into the next line
        itemDescription.fontSizeMin = 13f;
        itemDescription.enableAutoSizing = true;
        BuildLoadout();
    }

    void MakeCells()
    {
        foreach (BackpackSlot old in slots) Destroy(old.gameObject);
        slots = new BackpackSlot[hud.Inventory.SlotCount];
        stackAtCell = new int[slots.Length];
        columns = slots.Length <= 16 ? 4 : 5;
        var grid = slotGrid.GetComponent<GridLayoutGroup>();
        grid.constraintCount = columns;
        grid.childAlignment = TextAnchor.UpperCenter;
        for (int i = 0; i < slots.Length; i++)
        {
            slots[i] = Instantiate(slotPrefab, slotGrid);
            slots[i].Setup(i, Select, UseSelected, grid.cellSize.x, grid.spacing.x, this);
        }
    }

    void OnEnable()
    {
        if (slots.Length != hud.Inventory.SlotCount) MakeCells(); // bought a bigger one at home
        hud.Inventory.Changed += Refresh;
        if (Hotbar.Current != null) Hotbar.Current.Changed += Refresh;
        if (selected < 0) SelectFirstItem();
        Refresh();
    }

    void OnDisable()
    {
        if (hud.Inventory != null) hud.Inventory.Changed -= Refresh;
        if (Hotbar.Current != null) Hotbar.Current.Changed -= Refresh;
        StopDrag();
        flyBack = 0f;
        if (ghost != null) ghost.gameObject.SetActive(false);
    }

    // Health and battery can change while the bag is open, because the game keeps running
    void Update()
    {
        float health01 = hud.Health.Current / hud.Health.Max;
        healthFill.sizeDelta = new Vector2(healthWidth * health01, healthFill.sizeDelta.y);
        healthText.text = Mathf.CeilToInt(hud.Health.Current).ToString();
        if (hud.Flashlight != null)
            batteryFill.sizeDelta = new Vector2(batteryWidth * hud.Flashlight.Battery01, batteryFill.sizeDelta.y);
        weaponText.text = hud.WeaponName; // it can change while the bag is open
        if (hud.Weapon != null)
            ammoText.text = Hotbar.HoldingItem ? "" : $"{hud.Weapon.AmmoInMag} / {hud.Weapon.ReserveAmmo}";
        useButton.interactable = CanUseSelected();
        ChooseSlot();
        UpdateGhost();
    }

    // 1-5 puts the selected item in that slot
    void ChooseSlot()
    {
        Keyboard kb = Keyboard.current;
        if (kb == null || !CanEquip) return;
        for (int i = 0; i < Hotbar.Count; i++)
            if (kb[Key.Digit1 + i].wasPressedThisFrame && Hotbar.Current.Equip(hud.Inventory.GetSlot(selected).item, i)) Refresh();
    }

    // A spare stack of something that is already in a slot stays where it is
    bool CanEquip
    {
        get
        {
            if (Hotbar.Current == null || selected < 0) return false;
            ItemStack s = hud.Inventory.GetSlot(selected);
            return Hotbar.Fits(s.item) && (s.worn || Hotbar.Current.SlotOf(s.item) < 0);
        }
    }

    void Select(int index)
    {
        selected = stackAtCell[index];
        Refresh();
    }

    void SelectFirstItem()
    {
        for (int i = 0; i < hud.Inventory.StackCount && selected < 0; i++)
            if (!hud.Inventory.GetSlot(i).IsEmpty && !hud.Inventory.GetSlot(i).worn) selected = i;
    }

    void Refresh()
    {
        if (selected >= 0 && hud.Inventory.GetSlot(selected).IsEmpty) selected = -1;

        BackpackGrid.Draw(hud.Inventory, slots, stackAtCell, slots.Length, columns, selected, fromStack);

        slotsUsedText.text = $"{hud.Inventory.UsedSlots} / {slots.Length}";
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
        useButton.gameObject.SetActive(CanEquip || s.item.type == ItemType.Medical || s.item.type == ItemType.Battery);
        useButton.GetComponentInChildren<TMP_Text>(true).text = !CanEquip ? "Use" : s.worn ? "Put away" : "Equip";
        useButton.interactable = CanUseSelected();
        dropButton.interactable = s.item.worldPrefab != null;
    }

    bool CanUseSelected()
    {
        if (selected < 0) return false;
        ItemStack s = hud.Inventory.GetSlot(selected);
        if (s.IsEmpty) return false;
        if (CanEquip) return true;
        if (s.item.type == ItemType.Medical) return hud.Health.Current < hud.Health.Max;
        if (s.item.type == ItemType.Battery) return hud.Flashlight != null && hud.Flashlight.Battery01 < 0.999f;
        return false;
    }

    void UseSelected()
    {
        if (!CanUseSelected()) return;
        if (CanEquip)
        {
            ItemData item = hud.Inventory.GetSlot(selected).item;
            int now = Hotbar.Current.SlotOf(item), to = now >= 0 ? now : Hotbar.Current.BestSlot(item);
            if (now >= 0) Hotbar.Current.PutAway(now);
            else if (Hotbar.Current.Assign(item, to)) loadout[to > Hotbar.Melee ? to - 1 : to].Pop();
            Refresh();
        }
        else hud.ItemUser.Use(hud.Inventory.GetSlot(selected).item);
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
