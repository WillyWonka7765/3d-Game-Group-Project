using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Draws the Hotbar on the HUD: two guns, the machete and two kinds of equipment. The backpack screen has its own (LoadoutSlot).
/// It reuses the slots that are already in the GameHUD prefab.
/// </summary>
public class GunSlots : MonoBehaviour
{
    [SerializeField] GunBelt belt;
    [SerializeField] Color inHand = new Color(0.212f, 0.29f, 0.38f, 0.94f), notInHand = new Color(0.133f, 0.188f, 0.247f, 0.88f);

    class Slot { public Image back, icon; public GameObject line; public CanvasGroup group; public TMP_Text count; }

    Slot[] slots;
    Hotbar bar;
    GameHUD hud;
    GameObject warning;

    void Start()
    {
        hud = FindAnyObjectByType<GameHUD>();
        bar = Hotbar.Current;
        if (hud == null || bar == null) { enabled = false; return; }
        Transform[] all = hud.GetComponentsInChildren<Transform>(true);
        var row = all.FirstOrDefault(t => t.name == "Quick slots") as RectTransform;
        if (row == null) { enabled = false; return; }

        Transform first = row.Find("Weapon 1"), second = row.Find("Weapon 2"), grenades = row.Find("Grenades"), bandages = row.Find("Bandages");
        Transform melee = Instantiate(second, row);
        melee.name = "Melee";
        melee.SetSiblingIndex(second.GetSiblingIndex() + 1);
        GameObject line = first.Find("Selected line").gameObject;
        warning = bandages.Find("Use me warning").gameObject;

        slots = new[]
        {
            Make(first, "Rifle", "1", 0f, 150f, line), Make(second, "Empty", "2", 156f, 150f, line), Make(melee, "Empty", "3", 324f, 112f, line),
            Make(grenades, "Contents/Picture", "4", 454f, 84f, line), Make(bandages, "Contents/Picture", "5", 544f, 84f, line)
        };
        row.sizeDelta = new Vector2(628f, row.sizeDelta.y);

        bar.Changed += Draw;
        hud.Health.Changed += OnHealth;
        Draw();
    }

    void OnDestroy()
    {
        if (bar != null) bar.Changed -= Draw;
        if (hud != null && hud.Health != null) hud.Health.Changed -= OnHealth;
    }

    static Slot Make(Transform t, string icon, string key, float x, float width, GameObject line)
    {
        var place = (RectTransform)t;
        place.anchoredPosition = new Vector2(x, 0f);
        place.sizeDelta = new Vector2(width, place.sizeDelta.y);
        t.GetComponentsInChildren<TMP_Text>(true).First(n => n.name == "Key").text = key;

        Transform own = t.Find(line.name);
        if (own == null) own = Instantiate(line, t).transform;
        ((RectTransform)own).sizeDelta = new Vector2(width - 9f, 3f);

        var image = t.Find(icon).GetComponent<Image>();
        image.preserveAspect = true;
        image.color = Color.white;
        RectTransform r = image.rectTransform;
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
        r.anchoredPosition = new Vector2(width > 100f ? 5f : 0f, 0f);
        r.sizeDelta = new Vector2(width > 100f ? width - 34f : 54f, 58f);
        return new Slot
        {
            back = t.GetComponent<Image>(), icon = image, line = own.gameObject,
            group = t.GetComponentInChildren<CanvasGroup>(true), count = t.GetComponentsInChildren<TMP_Text>(true).FirstOrDefault(n => n.name == "Count")
        };
    }

    void OnHealth(float now, float max) => Draw();

    void Draw()
    {
        int heal = -1;
        for (int i = 0; i < slots.Length; i++)
        {
            Slot s = slots[i];
            bool held = i == bar.Selected;
            s.back.color = held ? inHand : notInHand;
            s.line.SetActive(held);
            s.icon.enabled = !bar.IsEmpty(i);
            if (s.icon.enabled) s.icon.sprite = bar.Icon(i);
            if (s.group != null) s.group.alpha = bar.IsEmpty(i) ? 0.45f : 1f;
            if (s.count != null) s.count.text = bar.IsEmpty(i) ? "" : bar.Amount(i).ToString();
            if (heal < 0 && bar.IsHeal(i)) heal = i;
        }
        bool hurt = heal >= 0 && !hud.Health.IsDead && hud.Health.Current / hud.Health.Max <= 0.3f;
        warning.SetActive(hurt);
        if (hurt) warning.transform.SetParent(slots[heal].back.transform, false);
    }
}
