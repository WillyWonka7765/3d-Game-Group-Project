using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// Pause screen that shows the objective, rules and controls.
/// Esc (or P) pauses the game and shows it; Esc (or P) again resumes. It never appears on its own.
/// Also keeps a small objective line on the HUD that other scripts can change with SetObjective().
/// </summary>
public class PauseScreen : MonoBehaviour
{
    [Header("References")]
    [Tooltip("Leave empty to find it automatically.")]
    [SerializeField] PlayerInputReader input;
    [SerializeField] GameObject panel;
    [SerializeField] TMP_Text titleText;
    [SerializeField] TMP_Text bodyText;
    [Tooltip("Optional: a small HUD text that always shows the current objective.")]
    [SerializeField] TMP_Text objectiveHud;
    [Tooltip("Name of the title screen scene, for a Main Menu button.")]
    [SerializeField] string menuSceneName = "MainMenu";

    [Header("Text")]
    [SerializeField] string title = "PAUSED";
    [SerializeField] string objective = "Survive until you reach the evacuation zone.\nTime is running out...";
    [SerializeField, TextArea(6, 40)] string rules =
        "<b>OBJECTIVE</b>\n" +
        "Search the forest for loot and stay alive until you reach the evacuation zone. The longer you stay, the more dangerous it becomes.\n\n" +
        "<b>RULES</b>\n" +
        "• Gunshots and grenades are loud, so zombies will come to investigate the noise.\n" +
        "• Beware of ambushes, if you get too close a horde will break out.\n" +
        "• Aim for the head.\n" +
        "• The dark keeps you hidden, but your flashlight gives you away: zombies may see the beam.\n" +
        "• Your flashlight battery runs out. Loot batteries to recharge it.\n\n" +
        "• Dont get eaten.\n" +
        "<b>CONTROLS</b>\n" +
        "WASD Move · Shift Sprint · Ctrl Crouch · LMB Shoot\n" +
        "RMB Aim · M Map · R Reload · G Grenade\n" +
        "E Loot / Pick up · Tab Inventory · F Flashlight · H Heal\n\n" +
        "<color=#9A9A9A>Press Esc to resume</color>";

    public bool IsOpen => panel != null && panel.activeSelf;

    float previousTimeScale = 1f;

    void Start()
    {
        if (input == null) input = FindFirstObjectByType<PlayerInputReader>();

        if (titleText != null) titleText.text = title;
        if (bodyText != null) bodyText.text = rules;
        SetObjective(objective);

        panel.SetActive(false);
    }

    void Update()
    {
        Keyboard kb = Keyboard.current;
        if (kb == null) return;

        bool pausePressed = kb.escapeKey.wasPressedThisFrame || kb.pKey.wasPressedThisFrame;
        if (!pausePressed) return;

        if (IsOpen) Close();
        else if (input == null || input.GameplayEnabled) Open(); // only from gameplay, not on top of the inventory
    }

    public void Open()
    {
        panel.SetActive(true);
        if (input != null) input.SetGameplayEnabled(false);
        previousTimeScale = Time.timeScale;
        Time.timeScale = 0f; // freezes enemies, spawn timers, everything
    }

    public void Close()
    {
        panel.SetActive(false);
        if (input != null) input.SetGameplayEnabled(true);
        Time.timeScale = previousTimeScale;
    }

    /// <summary>For a Main Menu button on the pause screen.</summary>
    public void QuitToMenu()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(menuSceneName);
    }

    /// <summary>Change the objective shown on the HUD, e.g. "Reach the extraction point".</summary>
    public void SetObjective(string text)
    {
        objective = text;
        if (objectiveHud != null) objectiveHud.text = $"Objective: {text}";
    }
}