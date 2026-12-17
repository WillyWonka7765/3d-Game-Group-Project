using System;
using System.Globalization;
using TMPro;
using UnityEngine;

/// <summary>
/// The time in the forest, shown on the HUD. A raid starts at 11:40 PM and one minute on the clock is one real minute,
/// so it tells you how long you have been in there. Stops while the game is paused. Not shown in the safe house.
/// </summary>
public class RaidClock : MonoBehaviour
{
    const int StartHour = 23, StartMinute = 40;

    [SerializeField] TMP_Text text;

    static float startedAt;
    GameHUD hud;
    int shown = -1;

    /// <summary>Seconds since you got control in this raid.</summary>
    public static float Elapsed => Time.timeSinceLevelLoad - startedAt;

    /// <summary>Back to the start time. The drop-off does this when it hands over to you.</summary>
    public static void Restart() => startedAt = Time.timeSinceLevelLoad;

    /// <summary>What the clock says after this many seconds in the raid, like "11:40 PM".</summary>
    public static string At(float seconds) => new DateTime(2000, 1, 1, StartHour, StartMinute, 0)
        .AddSeconds(seconds).ToString("h:mm tt", CultureInfo.InvariantCulture);

    void Awake() => startedAt = 0f;

    void Start()
    {
        hud = GetComponentInParent<GameHUD>();
        if (SafeHouse.Current != null) gameObject.SetActive(false);
    }

    void Update()
    {
        // The death screen and the flight out switch the player off
        text.enabled = hud.Player != null && hud.Player.gameObject.activeInHierarchy;

        int minute = (int)(Elapsed / 60f);
        if (minute == shown) return;
        shown = minute;
        text.text = At(Elapsed);
    }
}
