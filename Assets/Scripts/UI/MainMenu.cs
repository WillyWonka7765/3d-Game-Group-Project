using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>Start screen: Play, Controls, Settings, Quit. Fades in on load and to black before the game starts.</summary>
public class MainMenu : MonoBehaviour
{
    const string VolumeKey = "MasterVolume";

    [Tooltip("Scene loaded by Play. It must be in the Build Profiles scene list.")]
    [SerializeField] string gameScene = "SampleScene_Survivor";
    [SerializeField] float fadeTime = 1f;

    [Header("Panels")]
    [SerializeField] GameObject mainPanel;
    [SerializeField] GameObject controlsPanel;
    [SerializeField] GameObject settingsPanel;

    [Header("Selected first in each panel")]
    [SerializeField] GameObject mainFirst;
    [SerializeField] GameObject controlsFirst;
    [SerializeField] GameObject settingsFirst;

    [Header("Settings")]
    [SerializeField] Slider volumeSlider;
    [SerializeField] TMP_Text volumeText;
    [SerializeField] TMP_Text fullscreenText;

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

        fullscreen = Screen.fullScreen;
        ShowFullscreen();

        ShowMain();
        StartCoroutine(Fade(1f, 0f));
    }

    void Update()
    {
        if (loading || mainPanel.activeSelf) return;
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) ShowMain();
    }

    public void ShowMain()     => Show(mainPanel, mainFirst);
    public void ShowControls() => Show(controlsPanel, controlsFirst);
    public void ShowSettings() => Show(settingsPanel, settingsFirst);

    void Show(GameObject panel, GameObject first)
    {
        mainPanel.SetActive(panel == mainPanel);
        controlsPanel.SetActive(panel == controlsPanel);
        settingsPanel.SetActive(panel == settingsPanel);
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(first);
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
        volumeText.text = $"VOLUME  {Mathf.RoundToInt(value * 100f)}%";
    }

    public void ToggleFullscreen()
    {
        fullscreen = !fullscreen;
        Screen.fullScreen = fullscreen;
        ShowFullscreen();
    }

    void ShowFullscreen() => fullscreenText.text = fullscreen ? "FULLSCREEN  ON" : "FULLSCREEN  OFF";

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
