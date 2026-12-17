using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// How the pause menu and the objective in the corner look. Lives on Resources/PauseMenu.prefab, so you can move things around in there.
/// PauseScreen loads it and decides when it shows.
/// </summary>
public class PauseMenu : MonoBehaviour
{
    [Header("In the corner while playing")]
    [SerializeField] GameObject corner;
    [SerializeField] TMP_Text cornerGoal, cornerHint;

    [Header("Pause menu")]
    [SerializeField] GameObject menu;
    [SerializeField] TMP_Text place, goal, hint;
    [Tooltip("Only shown during a raid.")]
    [SerializeField] GameObject leavingWarning;
    [SerializeField] Button resume, mainMenu;

    public Button Resume => resume;
    public Button MainMenu => mainMenu;

    public void SetObjective(string what, string shortHint, string longHint)
    {
        cornerGoal.text = goal.text = what;
        cornerHint.text = shortHint;
        cornerHint.gameObject.SetActive(!string.IsNullOrEmpty(shortHint));
        hint.text = string.IsNullOrEmpty(longHint) ? shortHint : longHint;
    }

    public void Open(bool open)
    {
        menu.SetActive(open);
        if (!open) return;
        bool home = SafeHouse.Current != null;
        place.text = home ? "Safe house" : "Dark Forest";
        leavingWarning.SetActive(!home);
        resume.Select();
    }

    public void ShowCorner(bool show)
    {
        if (corner.activeSelf != show) corner.SetActive(show);
    }
}
