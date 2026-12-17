using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// Pause screen that shows the objective, tips and controls.
/// Esc (or P) pauses the game and shows it; Esc (or P) again resumes. It never appears on its own.
/// Also keeps a small objective in the corner that other scripts can change with SetObjective().
/// The look and the texts are in Resources/PauseMenu.prefab.
/// </summary>
public class PauseScreen : MonoBehaviour
{
    [Header("References")]
    [Tooltip("Leave empty to find it automatically.")]
    [SerializeField] PlayerInputReader input;
    [Tooltip("The old pause panel. Hidden, because PauseMenu.prefab replaces it.")]
    [SerializeField] GameObject panel;
    [Tooltip("The old objective line. Hidden, because PauseMenu.prefab replaces it.")]
    [SerializeField] TMP_Text objectiveHud;
    [Tooltip("Name of the title screen scene, for the Main Menu button.")]
    [SerializeField] string menuSceneName = "MainMenu";

    [Header("Objective at the start")]
    [SerializeField] string goal = "Reach the evac zone";
    [SerializeField] string goalHint = "Search for loot on the way";
    [Tooltip("Shown in the pause menu, where there is more room.")]
    [SerializeField] string goalDetails = "Find loot, stay alive, light the flare and get out.";

    PauseMenu menu;
    float previousTimeScale = 1f;

    public bool IsOpen { get; private set; }

    void Awake()
    {
        if (panel != null) panel.SetActive(false);
        if (objectiveHud != null) objectiveHud.gameObject.SetActive(false);
        menu = Instantiate(Resources.Load<PauseMenu>("PauseMenu"), transform, false);
        menu.Resume.onClick.AddListener(Close);
        menu.MainMenu.onClick.AddListener(QuitToMenu);
        menu.Open(false);
        SetObjective(goal, goalHint, goalDetails);
    }

    void Start()
    {
        if (input == null) input = FindAnyObjectByType<PlayerInputReader>();
    }

    void Update()
    {
        // Out of the way while the backpack, the map or another screen is open
        menu.ShowCorner(!IsOpen && (input == null || input.GameplayEnabled && input.isActiveAndEnabled));

        Keyboard kb = Keyboard.current;
        if (kb == null) return;

        bool pausePressed = kb.escapeKey.wasPressedThisFrame || kb.pKey.wasPressedThisFrame;
        if (!pausePressed) return;

        if (IsOpen) Close();
        else if (input == null || input.GameplayEnabled) Open(); // only from gameplay, not on top of the inventory
    }

    public void Open()
    {
        if (IsOpen) return;
        IsOpen = true;
        menu.Open(true);
        menu.ShowCorner(false);
        if (input != null) input.SetGameplayEnabled(false);
        previousTimeScale = Time.timeScale;
        Time.timeScale = 0f; // freezes enemies, spawn timers, everything
    }

    public void Close()
    {
        if (!IsOpen) return;
        IsOpen = false;
        menu.Open(false);
        if (input != null) input.SetGameplayEnabled(true);
        Time.timeScale = previousTimeScale;
    }

    /// <summary>For the Main Menu button on the pause screen.</summary>
    public void QuitToMenu()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(menuSceneName);
    }

    /// <summary>Change the objective, e.g. "Reach the evac zone". The hint is a smaller line below it, details replace it in the pause menu.</summary>
    public void SetObjective(string text, string hint = "", string details = "") => menu.SetObjective(text, hint, details);
}
