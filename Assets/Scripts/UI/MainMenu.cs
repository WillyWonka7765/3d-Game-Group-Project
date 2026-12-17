using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Start screen: Play, Controls, Settings, Quit. Controls and Settings open next to the list.
/// Fades in on load and to black before the game starts. The camp behind it is MenuCamp.
/// </summary>
public class MainMenu : MonoBehaviour
{
    const string VolumeKey = "MasterVolume";
    const string MouseKey = "MouseSpeed";

    /// <summary>How much faster or slower than normal the mouse turns the camera. 1 in the middle of the slider.</summary>
    public static float MouseSpeed => Mathf.Pow(3f, PlayerPrefs.GetFloat(MouseKey, 0.5f) * 2f - 1f);

    [Tooltip("Scene loaded by Play. It must be in the Build Profiles scene list.")]
    [SerializeField] string gameScene = "SampleScene_Survivor";
    [SerializeField] float fadeTime = 1f;

    [Header("Pages")]
    [SerializeField] GameObject controlsPanel;
    [SerializeField] GameObject settingsPanel;

    [Tooltip("Darkens the camp while a page is open.")]
    [SerializeField] GameObject shade;
    [SerializeField] GameObject playButton;
    [SerializeField] MenuChoice controlsChoice, settingsChoice;

    [Header("Settings")]
    [SerializeField] Slider volumeSlider;
    [SerializeField] TMP_Text volumeText;
    [SerializeField] Slider mouseSlider;
    [SerializeField] TMP_Text mouseText;
    [SerializeField] TMP_Text fullscreenText;

    [Header("Start over")]
    [SerializeField] GameObject startOverButton;
    [SerializeField] GameObject areYouSure, keepButton;
    [SerializeField] TMP_Text startOverText;
    [SerializeField] string startOverInfo = "Deletes your money, backpack, stash and upgrades.";
    [SerializeField] string startOverDone = "Done. You are starting fresh.";

    [Tooltip("Full-screen black image on top of everything.")]
    [SerializeField] CanvasGroup fade;

    bool loading;
    bool fullscreen;

    void Start()
    {
        // The game locks the cursor, so free it when coming back here
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        Time.timeScale = 1f;

        float volume = PlayerPrefs.GetFloat(VolumeKey, 1f);
        volumeSlider.SetValueWithoutNotify(volume);
        ApplyVolume(volume);

        float mouse = PlayerPrefs.GetFloat(MouseKey, 0.5f);
        mouseSlider.SetValueWithoutNotify(mouse);
        mouseText.text = Percent(mouse);

        fullscreen = Screen.fullScreen;
        ShowFullscreen();

        Show(null);
        EventSystem.current.SetSelectedGameObject(playButton);
        StartCoroutine(Fade(1f, 0f));
    }

    void Update()
    {
        if (loading || !shade.activeSelf) return;
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) ClosePage();
    }

    // Clicking the open page again closes it
    public void ShowControls() => Show(controlsPanel.activeSelf ? null : controlsPanel);
    public void ShowSettings() => Show(settingsPanel.activeSelf ? null : settingsPanel);

    void ClosePage()
    {
        GameObject back = controlsPanel.activeSelf ? controlsChoice.gameObject : settingsChoice.gameObject;
        Show(null);
        EventSystem.current.SetSelectedGameObject(back);
    }

    void Show(GameObject page)
    {
        controlsPanel.SetActive(page == controlsPanel);
        settingsPanel.SetActive(page == settingsPanel);
        controlsChoice.KeepOpen(page == controlsPanel);
        settingsChoice.KeepOpen(page == settingsPanel);
        shade.SetActive(page != null);
        AskStartOver(false);
        startOverText.text = startOverInfo;
    }

    public void Play()
    {
        if (loading) return;
        if (!Application.CanStreamedLevelBeLoaded(gameScene))
        {
            Debug.LogError($"MainMenu: add '{gameScene}' to the scene list in File > Build Profiles.", this);
            return;
        }
        loading = true;
        StartCoroutine(LoadGame());
    }

    IEnumerator LoadGame()
    {
        yield return Fade(fade.alpha, 1f);
        SceneManager.LoadScene(gameScene);
    }

    public void SetVolume(float value)
    {
        PlayerPrefs.SetFloat(VolumeKey, value);
        ApplyVolume(value);
    }

    void ApplyVolume(float value)
    {
        AudioListener.volume = value;
        volumeText.text = Percent(value);
    }

    public void SetMouseSpeed(float value)
    {
        PlayerPrefs.SetFloat(MouseKey, value);
        mouseText.text = Percent(value);
    }

    static string Percent(float value) => $"{Mathf.RoundToInt(value * 100f)}%";

    public void StartOver() => AskStartOver(true);
    public void KeepProgress() => AskStartOver(false);

    void AskStartOver(bool ask)
    {
        bool wasAsking = areYouSure.activeSelf;
        areYouSure.SetActive(ask);
        startOverButton.SetActive(!ask);
        if (ask) EventSystem.current.SetSelectedGameObject(keepButton); // so Enter twice does not delete everything
        else if (wasAsking && settingsPanel.activeSelf) EventSystem.current.SetSelectedGameObject(startOverButton);
    }

    public void DeleteProgress()
    {
        HomeSave.StartOver();
        AskStartOver(false);
        startOverText.text = startOverDone;
    }

    public void ToggleFullscreen()
    {
        fullscreen = !fullscreen;
        Screen.fullScreen = fullscreen;
        ShowFullscreen();
    }

    void ShowFullscreen() => fullscreenText.text = fullscreen ? "On" : "Off";

    public void Quit()
    {
        PlayerPrefs.Save();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.ExitPlaymode();
#else
        Application.Quit();
#endif
    }

    IEnumerator Fade(float from, float to)
    {
        fade.blocksRaycasts = to > 0.5f;
        for (float t = 0f; t < fadeTime; t += Time.unscaledDeltaTime)
        {
            fade.alpha = Mathf.Lerp(from, to, t / fadeTime);
            yield return null;
        }
        fade.alpha = to;
    }
}
