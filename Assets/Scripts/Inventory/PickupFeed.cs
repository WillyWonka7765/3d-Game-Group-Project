using System.Collections.Generic;
using TMPro;
using UnityEngine;

public class PickupFeed : MonoBehaviour
{
    [SerializeField] Inventory inventory;
    [Tooltip("A TMP text inside this object that each line is copied from. Can be left disabled.")]
    [SerializeField] TMP_Text lineTemplate;
    [SerializeField] float showTime = 2.5f;
    [SerializeField] float fadeTime = 0.5f;
    [SerializeField, Min(1)] int maxLines = 5;
    [SerializeField] Color fullColor = new Color(1f, 0.45f, 0.45f);

    class Line
    {
        public TMP_Text text;
        public ItemData item;
        public int amount;
        public bool full;
        public float shownAt;
    }

    readonly List<Line> lines = new List<Line>();

    void Awake()
    {
        if (inventory == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) inventory = p.GetComponent<Inventory>();
        }
        lineTemplate.gameObject.SetActive(false);
    }

    void OnEnable()
    {
        if (inventory == null) return;
        inventory.ItemAdded += OnItemAdded;
        inventory.InventoryFull += OnInventoryFull;
    }

    void OnDisable()
    {
        if (inventory == null) return;
        inventory.ItemAdded -= OnItemAdded;
        inventory.InventoryFull -= OnInventoryFull;
    }

    void OnItemAdded(ItemData item, int amount)
    {
        // Same item picked up again while its line is still showing: add to that line
        foreach (Line l in lines)
        {
            if (l.full || l.item != item) continue;
            l.amount += amount;
            Refresh(l);
            return;
        }
        Show(new Line { item = item, amount = amount });
    }

    void OnInventoryFull(ItemData item)
    {
        foreach (Line l in lines)
        {
            if (!l.full || l.item != item) continue;
            Refresh(l);
            return;
        }
        Show(new Line { item = item, full = true });
    }

    void Show(Line line)
    {
        if (lines.Count >= maxLines)
        {
            Destroy(lines[0].text.gameObject);
            lines.RemoveAt(0);
        }

        line.text = Instantiate(lineTemplate, lineTemplate.transform.parent);
        line.text.gameObject.SetActive(true);
        line.text.color = line.full ? fullColor : lineTemplate.color;
        lines.Add(line);
        Refresh(line);
    }

    void Refresh(Line line)
    {
        line.text.text = line.full
            ? $"No room for {line.item.displayName}{line.item.SizeHint}"
            : $"+{line.amount} {line.item.rarity.Paint(line.item.displayName)}";
        line.shownAt = Time.time;
        line.text.alpha = 1f;
    }

    void Update()
    {
        for (int i = lines.Count - 1; i >= 0; i--)
        {
            Line l = lines[i];
            float age = Time.time - l.shownAt;
            if (age >= showTime + fadeTime)
            {
                Destroy(l.text.gameObject);
                lines.RemoveAt(i);
            }
            else if (age > showTime)
            {
                l.text.alpha = 1f - (age - showTime) / fadeTime;
            }
        }
    }
}
