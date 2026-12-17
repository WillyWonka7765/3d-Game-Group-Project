using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>Everything evac shows on screen: the countdown, the fade, the win screen and "seconds from escape".</summary>
public class EvacScreen : MonoBehaviour
{
    [Header("Countdown")]
    [SerializeField] GameObject hold;
    [SerializeField] TMP_Text title;
    [SerializeField] TMP_Text timer;
    [SerializeField] TMP_Text status;
    [SerializeField] Color calm = new Color(0.914f, 0.894f, 0.839f);
    [SerializeField] Color danger = new Color(0.851f, 0.282f, 0.184f);
    [SerializeField] Color ready = new Color(0.45f, 0.82f, 0.45f);

    [Header("Ending")]
    [SerializeField] CanvasGroup fade;
    [SerializeField] TMP_Text nearMiss;
    [SerializeField] GameObject winPanel;
    [SerializeField] TMP_Text results;
    [SerializeField] Button againButton;
    [SerializeField] Button menuButton;

    bool won, loading;

    void Awake()
    {
        hold.SetActive(false);
        winPanel.SetActive(false);
        nearMiss.gameObject.SetActive(false);
        fade.alpha = 0f;
        againButton.GetComponentInChildren<TMP_Text>(true).text = "Go home";
        againButton.onClick.AddListener(() => Load(SceneUtility.GetBuildIndexByScenePath(SafeHouse.ScenePath)));
        menuButton.onClick.AddListener(() => Load(SceneUtility.GetBuildIndexByScenePath("Assets/Scenes/MainMenu.unity")));
    }

    public void ShowHold() => hold.SetActive(true);
    public void HideHold() => hold.SetActive(false);

    public void UpdateHold(float left, bool helicopterInSight)
    {
        bool last = left <= 10f;
        timer.text = Clock(left);
        timer.color = last ? danger : calm;
        timer.transform.localScale = Vector3.one * (last ? 1f + 0.12f * (left - Mathf.Floor(left)) : 1f);
        title.text = "STAY ALIVE";
        title.color = calm;
        status.text = left > 36f ? "They heard that"
                    : helicopterInSight ? "Helicopter in sight"
                    : left <= 30f ? "Helicopter on the way" : "";
    }

    public void ShowGetIn()
    {
        timer.text = "GET IN";
        timer.color = ready;
        timer.transform.localScale = Vector3.one;
        title.text = "THE HELICOPTER IS HERE";
        title.color = calm;
        status.text = "Get to the pad and press E at the door";
    }

    /// <summary>Shown over the death screen when you die during the holdout.</summary>
    public void ShowNearMiss(float left)
    {
        hold.SetActive(false);
        nearMiss.text = left > 0f ? $"{Clock(left)} from escape" : "Steps from escape";
        nearMiss.gameObject.SetActive(true);
    }

    public void Fade(float amount) => fade.alpha = amount;

    public void SetResults(int items, int value, float time, int kills, int health)
    {
        string unit = items == 1 ? "item" : "items";
        results.text = $"You got out with {items} {unit} worth ${value:N0}\n<size=80%>{Clock(time)}    |    {kills} kills    |    {health} HP</size>";
    }

    public void ShowWin()
    {
        won = true;
        fade.alpha = 1f;
        winPanel.SetActive(true);
        Time.timeScale = 0f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        againButton.Select();
    }

    static string Clock(float seconds)
    {
        int s = Mathf.CeilToInt(seconds);
        return $"{s / 60}:{s % 60:00}";
    }

    void Load(int scene)
    {
        if (!won || loading || scene < 0) return;
        loading = true;
        Time.timeScale = 1f;
        SceneManager.LoadSceneAsync(scene);
    }

    void OnDestroy()
    {
        if (won) Time.timeScale = 1f;
    }
}
