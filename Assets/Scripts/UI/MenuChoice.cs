using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>One line of the main menu. Turns orange and moves in a little while it is selected, or while its page is open.</summary>
[RequireComponent(typeof(TMP_Text))]
public class MenuChoice : MonoBehaviour, ISelectHandler, IDeselectHandler
{
    [Tooltip("The small line in front of it.")]
    [SerializeField] GameObject bar;
    [SerializeField] Color normal = new Color(0.78f, 0.79f, 0.77f), picked = new Color(0.91f, 0.545f, 0.208f);
    [SerializeField] float movesIn = 28f;

    TMP_Text label;
    bool selected, open;

    void Awake()
    {
        label = GetComponent<TMP_Text>();
        Show();
    }

    void OnDisable()
    {
        selected = false;
        Show();
    }

    public void OnSelect(BaseEventData data) { selected = true; Show(); }
    public void OnDeselect(BaseEventData data) { selected = false; Show(); }
    public void KeepOpen(bool isOpen) { open = isOpen; Show(); }

    void Show()
    {
        if (label == null) return;
        bool on = selected || open;
        bar.SetActive(on);
        label.color = on ? picked : normal;
        label.margin = new Vector4(on ? movesIn : 0f, 0f, 0f, 0f);
    }
}
