using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Shows which guns you carry and which one is in your hand, on the HUD slots and on the backpack screen.</summary>
public class GunSlots : MonoBehaviour
{
    [SerializeField] GunBelt belt;
    [SerializeField] Color inHand = new Color(0.212f, 0.29f, 0.38f, 0.94f), notInHand = new Color(0.133f, 0.188f, 0.247f, 0.88f);

    class Slot { public Image back, icon; public GameObject line; }

    Slot[] slots;
    Image bagPicture;
    Sprite rifle;
    TMP_Text bagOthers;
    int shown = -1;

    void Start()
    {
        GameHUD hud = FindAnyObjectByType<GameHUD>();
        if (hud == null) { enabled = false; return; }
        Transform[] all = hud.GetComponentsInChildren<Transform>(true);
        Transform first = all.FirstOrDefault(t => t.name == "Weapon 1" && t.parent.name == "Quick slots");
        Transform second = first != null ? first.parent.Find("Weapon 2") : null;
        Transform bagFirst = all.FirstOrDefault(t => t.name == "Weapon 1" && t.parent.name != "Quick slots");
        if (second == null) { enabled = false; return; }

        Transform third = Instantiate(second, second.parent);
        third.name = "Weapon 3";
        // Make room: the row stays centred
        const float Step = 120f;
        float from = ((RectTransform)second).anchoredPosition.x;
        foreach (RectTransform slot in second.parent)
        {
            bool after = slot == third || slot.anchoredPosition.x > from + 1f;
            slot.anchoredPosition += new Vector2(after ? Step / 2f : -Step / 2f, 0f);
        }
        third.SetSiblingIndex(second.GetSiblingIndex() + 1);
        third.Find("Key").GetComponent<TMP_Text>().text = "3";
        GameObject line = first.Find("Selected line").gameObject;
        slots = new[] { Make(first, "Rifle", line), Make(second, "Empty", line), Make(third, "Empty", line) };
        rifle = slots[0].icon.sprite;
        for (int i = 1; i < slots.Length; i++)
        {
            slots[i].icon.sprite = belt.Icon(i);
            slots[i].icon.preserveAspect = true;
            slots[i].icon.rectTransform.sizeDelta = new Vector2(84f, 62f);
        }
        if (bagFirst == null) return;
        bagPicture = bagFirst.Find("Rifle").GetComponent<Image>();
        bagPicture.preserveAspect = true;
        bagOthers = bagFirst.parent.Find("Weapon 2").Find("Empty").GetComponent<TMP_Text>();
    }

    static Slot Make(Transform t, string icon, GameObject line)
    {
        Transform own = t.Find(line.name);
        if (own == null)
        {
            own = Instantiate(line, t).transform;
            var r = (RectTransform)own;
            r.sizeDelta = new Vector2(((RectTransform)t).sizeDelta.x - 9f, r.sizeDelta.y);
        }
        return new Slot { back = t.GetComponent<Image>(), icon = t.Find(icon).GetComponent<Image>(), line = own.gameObject };
    }

    void LateUpdate()
    {
        int state = belt.Current;
        for (int i = 0; i < slots.Length; i++) if (belt.Has(i)) state |= 16 << i;
        if (state == shown) return;
        shown = state;

        string others = "";
        for (int i = 0; i < slots.Length; i++)
        {
            bool held = i == belt.Current, owned = belt.Has(i);
            slots[i].back.color = held ? inHand : notInHand;
            slots[i].line.SetActive(held);
            slots[i].icon.color = new Color(1f, 1f, 1f, owned ? 1f : 0.2f);
            if (owned && !held) others += (others == "" ? "" : ", ") + belt.NameOf(i);
        }
        if (bagPicture != null) bagPicture.sprite = belt.Current == 0 ? rifle : belt.Icon(belt.Current);
        if (bagOthers != null) bagOthers.text = others == "" ? "Empty" : others;
    }
}
