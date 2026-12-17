using System;
using TMPro;
using UnityEngine;

/// <summary>
/// Runs the mini map and the full map. Both use pictures traced from the Dark Forest map,
/// so if the map changes shape, the two pictures in Assets/UI/HUD need to be made again.
/// Enemies are never shown.
/// </summary>
public class MapUI : MonoBehaviour
{
    [Serializable]
    public class Place
    {
        public string name;
        public Vector2 center; // world X and Z
        public float radius;
    }

    [SerializeField] GameHUD hud;
    [Tooltip("How many metres the map pictures cover from side to side, centred on the world origin.")]
    [SerializeField] float worldSize = 204f;
    [SerializeField] Vector2 evacPosition = new Vector2(78f, 80f);
    [SerializeField] Place[] places;
    [SerializeField] string elsewhere = "Dark Forest";

    [Header("Mini map")]
    [SerializeField] RectTransform miniPicture;
    [SerializeField] RectTransform north;
    [SerializeField] RectTransform miniEvac;
    [SerializeField] float miniRadius = 92f;
    [SerializeField] TMP_Text placeText, evacText;

    [Header("Full map")]
    [SerializeField] RectTransform fullPicture;
    [SerializeField] RectTransform youMarker;
    [SerializeField] TMP_Text fullPlaceText, fullEvacText;

    public RectTransform FullPicture => fullPicture;
    public float WorldSize => worldSize;

    Camera cam;
    string shownPlace;
    int shownDistance = -1;

    void Start() => cam = Camera.main;

    void LateUpdate()
    {
        if (cam == null || hud.Player == null) return;

        Vector2 pos = new Vector2(hud.Player.position.x, hud.Player.position.z);
        float yaw = cam.transform.eulerAngles.y;

        // Mini map: you stay in the middle, the picture slides and turns underneath
        miniPicture.pivot = pos / worldSize + Vector2.one * 0.5f;
        miniPicture.anchoredPosition = Vector2.zero;
        miniPicture.localRotation = Quaternion.Euler(0f, 0f, yaw);
        north.anchoredPosition = Turn(Vector2.up, yaw) * miniRadius;

        Vector2 toEvac = evacPosition - pos;
        float pixelsPerMetre = miniPicture.sizeDelta.x / worldSize;
        Vector2 dir = Turn(toEvac.normalized, yaw);
        miniEvac.anchoredPosition = dir * Mathf.Min(toEvac.magnitude * pixelsPerMetre, miniRadius);
        miniEvac.localRotation = Quaternion.Euler(0f, 0f, Vector2.SignedAngle(Vector2.up, dir));

        // Full map: the picture stays still and you move
        youMarker.anchoredPosition = pos / worldSize * fullPicture.sizeDelta.x;
        youMarker.localRotation = Quaternion.Euler(0f, 0f, -yaw);

        string place = PlaceAt(pos);
        if (place != shownPlace)
        {
            shownPlace = place;
            placeText.text = place;
            fullPlaceText.text = $"You are in {(place == elsewhere ? "the " : "")}{place}";
        }

        int distance = Mathf.RoundToInt(toEvac.magnitude);
        if (distance != shownDistance)
        {
            shownDistance = distance;
            evacText.text = $"Evac {distance} m";
            fullEvacText.text = $"{distance} m away";
        }
    }

    string PlaceAt(Vector2 pos)
    {
        string best = elsewhere;
        float bestScore = 1f;
        foreach (Place p in places)
        {
            float score = Vector2.Distance(pos, p.center) / p.radius;
            if (score < bestScore) { bestScore = score; best = p.name; }
        }
        return best;
    }

    static Vector2 Turn(Vector2 v, float degrees)
    {
        float r = degrees * Mathf.Deg2Rad, c = Mathf.Cos(r), s = Mathf.Sin(r);
        return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
    }
}
