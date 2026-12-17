using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Dragging with the mouse: backpack to a slot, slot to slot, slot back to the backpack, or around inside the backpack.
public partial class BackpackUI
{
    LoadoutSlot[] loadout;
    ItemData dragged;
    int fromStack = -1, fromSlot = -1;
    Image ghost;
    Vector3 home, flyFrom;
    float flyBack;

    public bool Dragging => dragged != null;
    /// <summary>This slot is the one being dragged from, so its picture is drawn faint.</summary>
    public bool Lifted(int slot) => Dragging && fromSlot == slot;

    // The two boxes from the prefab become two for guns and two for equipment
    void BuildLoadout()
    {
        Transform big = weaponText.transform.parent;
        Transform old = big.parent.Find("Weapon 2");
        loadout = new LoadoutSlot[4];
        for (int i = 0; i < loadout.Length; i++)
        {
            loadout[i] = Instantiate(big.gameObject, big.parent).AddComponent<LoadoutSlot>();
            loadout[i].transform.SetSiblingIndex(big.GetSiblingIndex() + 1 + i);
            if (i < 2) loadout[i].Setup(this, i, new Vector2(0f, -68f - 118f * i), new Vector2(380f, 110f));
            else loadout[i].Setup(this, i + 1, new Vector2(194f * (i - 2), -304f), new Vector2(186f, 90f));
        }
        big.gameObject.SetActive(false);
        if (old != null) old.gameObject.SetActive(false);

        ghost = new GameObject("Dragged item", typeof(RectTransform)).AddComponent<Image>();
        ghost.transform.SetParent(transform, false);
        ghost.rectTransform.sizeDelta = new Vector2(120f, 96f);
        ghost.raycastTarget = false;
        ghost.preserveAspect = true;
        ghost.gameObject.SetActive(false);
    }

    /// <summary>Could what is being dragged go in this slot?</summary>
    public bool Accepts(int slot) => Dragging && slot != fromSlot && Hotbar.Takes(dragged, slot);

    public void BeginDrag(BackpackSlot cell, PointerEventData data)
    {
        int stack = stackAtCell[cell.Index];
        if (data.button != PointerEventData.InputButton.Left || Hotbar.Current == null || stack < 0) return;
        fromStack = stack;
        Lift(hud.Inventory.GetSlot(stack).item, cell.transform, data);
        selected = stack;
        Refresh();
    }

    public void BeginDrag(LoadoutSlot slot, PointerEventData data)
    {
        if (data.button != PointerEventData.InputButton.Left || Hotbar.Current == null || Hotbar.Current.IsEmpty(slot.Slot)) return;
        fromSlot = slot.Slot;
        Lift(Hotbar.Current.ItemAt(slot.Slot), slot.transform, data);
    }

    void Lift(ItemData item, Transform from, PointerEventData data)
    {
        dragged = item;
        var r = (RectTransform)from;
        home = r.TransformPoint(r.rect.center);
        flyBack = 0f;
        ghost.sprite = item.icon;
        ghost.color = Color.white;
        ghost.transform.SetAsLastSibling();
        ghost.transform.localScale = Vector3.one * 1.1f;
        ghost.gameObject.SetActive(item.icon != null);
        Drag(data);
    }

    public void Drag(PointerEventData data)
    {
        if (Dragging && RectTransformUtility.ScreenPointToWorldPointInRectangle((RectTransform)transform, data.position, data.pressEventCamera, out Vector3 at))
            ghost.transform.position = at;
    }

    public void EndDrag(PointerEventData data)
    {
        if (!Dragging) return;
        bool ok = Drop(data);
        StopDrag();
        if (ok) ghost.gameObject.SetActive(false);
        else // glide back to where it came from
        {
            flyFrom = ghost.transform.position;
            flyBack = 1f;
        }
        Refresh();
    }

    bool Drop(PointerEventData data)
    {
        Hotbar bar = Hotbar.Current;
        if (bar == null) return false;
        if (fromStack >= 0 && hud.Inventory.GetSlot(fromStack).item != dragged) return false; // used up meanwhile
        if (fromSlot >= 0 && bar.ItemAt(fromSlot) != dragged) return false;

        LoadoutSlot slot = loadout.FirstOrDefault(s => Over(s.transform, data));
        if (slot != null)
        {
            if (!Accepts(slot.Slot)) return false;
            bool done = fromSlot >= 0 ? bar.Trade(fromSlot, slot.Slot) : bar.Assign(dragged, slot.Slot);
            if (done) slot.Pop();
            return done;
        }
        if (!Over(slotGrid, data)) return false;
        if (fromSlot >= 0) return bar.PutAway(fromSlot);

        BackpackSlot cell = slots.FirstOrDefault(s => Over(s.transform, data));
        if (cell == null) return false;
        int to = stackAtCell[cell.Index];
        if (to == fromStack) return false;
        selected = to >= 0 ? to : hud.Inventory.LastUsed;
        if (to >= 0) hud.Inventory.Swap(fromStack, to);
        else hud.Inventory.MoveToEnd(fromStack);
        return true;
    }

    static bool Over(Transform t, PointerEventData data) =>
        RectTransformUtility.RectangleContainsScreenPoint((RectTransform)t, data.position, data.pressEventCamera);

    void StopDrag()
    {
        dragged = null;
        fromStack = fromSlot = -1;
    }

    void UpdateGhost()
    {
        if (flyBack <= 0f || Dragging) return;
        flyBack -= Time.unscaledDeltaTime / 0.16f;
        ghost.transform.position = Vector3.Lerp(home, flyFrom, flyBack * flyBack);
        if (flyBack <= 0f) ghost.gameObject.SetActive(false);
    }

    /// <summary>Takes it out of the slot. It goes in the backpack, if there is room.</summary>
    public void PutAway(int slot)
    {
        if (Dragging || Hotbar.Current == null || Hotbar.Current.IsEmpty(slot)) return;
        Hotbar.Current.PutAway(slot);
        Refresh();
    }

    /// <summary>Clicked a slot: show the item on the right.</summary>
    public void Show(int slot)
    {
        int worn = WornIndex(slot);
        if (worn < 0) return;
        selected = worn;
        Refresh();
    }

    int WornIndex(int slot) => Hotbar.Current != null ? hud.Inventory.WornIndex(Hotbar.Current.ItemAt(slot)) : hud.Inventory.WornIndex(slot);

    /// <summary>What is in this slot at home, where there is no Hotbar. Null when it is empty.</summary>
    public ItemStack WornAtHome(int slot)
    {
        int worn = WornIndex(slot);
        return worn < 0 ? null : hud.Inventory.GetSlot(worn);
    }
}
