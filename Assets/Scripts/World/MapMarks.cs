using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// Marks on the full map (M): every locked place and the key it needs. It turns green once you carry that key
/// and disappears when it is open. The supply crate is marked too.
/// </summary>
public class MapMarks : MonoBehaviour
{
    [SerializeField] TMP_FontAsset font;
    [SerializeField] Color locked = new Color(0.93f, 0.71f, 0.35f), ready = new Color(0.45f, 0.85f, 0.45f), supplies = new Color(1f, 0.35f, 0.25f);

    readonly Dictionary<KeyLock, TMP_Text> marks = new Dictionary<KeyLock, TMP_Text>();
    TMP_Text crate;
    Inventory bag;
    [SerializeField] Material textStyle;

    RectTransform fullPicture;
    float worldSize;

    void Start()
    {
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player != null) bag = player.GetComponent<Inventory>();
        MapUI map = FindAnyObjectByType<MapUI>(FindObjectsInactive.Include);
        if (map == null) return;
        fullPicture = map.FullPicture;
        worldSize = map.WorldSize;
    }

    void LateUpdate()
    {
        if (bag == null || fullPicture == null || !fullPicture.gameObject.activeInHierarchy) return;
        foreach (KeyLock place in KeyLock.All)
        {
            if (!marks.TryGetValue(place, out TMP_Text mark)) marks[place] = mark = Make(place.transform.position);
            mark.gameObject.SetActive(place.Locked);
            mark.text = "• " + place.Key.displayName;
            mark.color = bag.Count(place.Key) > 0 ? ready : locked;
        }
        if (SupplyDrop.Active == null) return;
        if (crate == null) crate = Make(SupplyDrop.Active.transform.position);
        crate.text = "• Supply Crate";
        crate.color = supplies;
    }

    TMP_Text Make(Vector3 world)
    {
        var t = new GameObject("Mark", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        t.transform.SetParent(fullPicture, false);
        if (font != null) t.font = font;
        if (textStyle != null) t.fontSharedMaterial = textStyle;
        t.fontSize = 24f;
        t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.alignment = TextAlignmentOptions.Left;
        RectTransform r = t.rectTransform;
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
        r.pivot = new Vector2(0.03f, 0.5f);
        r.sizeDelta = new Vector2(200f, 28f);
        Vector2 at = new Vector2(world.x, world.z) / worldSize * fullPicture.sizeDelta.x;
        foreach (TMP_Text other in marks.Values) // two labels on one building: put this one underneath
        {
            if (other == null) continue;
            Vector2 gap = at - other.rectTransform.anchoredPosition;
            if (Mathf.Abs(gap.x) < 130f && Mathf.Abs(gap.y) < 26f) at.y = other.rectTransform.anchoredPosition.y - 27f;
        }
        r.anchoredPosition = at;
        return t;
    }
}
