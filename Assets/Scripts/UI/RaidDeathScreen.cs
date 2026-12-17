using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class RaidDeathScreen : MonoBehaviour
{
    [Header("Existing scene objects")]
    [SerializeField] private Health playerHealth;
    [SerializeField] private PlayerHUD gameplayHud;

    [Header("Death screen")]
    [SerializeField] private GameObject deathPanel;
    [SerializeField] private TMP_Text lossText;
    [SerializeField] private Button retryButton;
    [SerializeField] private Button mainMenuButton;

    private Inventory inventory;
    private PlayerInputReader playerInput;
    private bool raidEnded;
    private bool loading;
    private float previousTimeScale;

    private void Awake()
    {
        if (playerHealth == null || gameplayHud == null || deathPanel == null ||
            lossText == null || retryButton == null || mainMenuButton == null)
        {
            Debug.LogError("Fill in all six fields on SurvivorDeathReset.", this);
            enabled = false;
            return;
        }

        inventory = playerHealth.GetComponent<Inventory>();
        playerInput = playerHealth.GetComponent<PlayerInputReader>();

        if (inventory == null || playerInput == null)
        {
            Debug.LogError("Assign the Player object that has Health, Inventory, and PlayerInputReader.", this);
            enabled = false;
            return;
        }

        deathPanel.SetActive(false);
        retryButton.onClick.AddListener(RetryRaid);
        mainMenuButton.onClick.AddListener(ReturnToMainMenu);
        retryButton.GetComponentInChildren<TMP_Text>(true).text = "Go home";
    }

    private void OnEnable()
    {
        playerHealth.Died += EndRaid;
    }

    private void OnDisable()
    {
        if (playerHealth != null)
            playerHealth.Died -= EndRaid;
    }

    private void EndRaid()
    {
        if (raidEnded) return;
        raidEnded = true;
        previousTimeScale = Time.timeScale;

        // Count the carried items and their value before clearing the pack.
        int lostValue = inventory.TotalValue();
        int lostCount = 0;

        foreach (ItemStack stack in inventory.Slots)
        {
            if (!stack.IsEmpty)
                lostCount += stack.amount;
        }

        playerInput.SetGameplayEnabled(false);
        gameplayHud.gameObject.SetActive(false);
        inventory.ClearAll();

        // Freeze the camera view and stop the player, including the gun.
        Camera cam = Camera.main;
        if (cam != null && cam.TryGetComponent(out ThirdPersonCamera orbit))
            orbit.enabled = false;

        playerHealth.gameObject.SetActive(false);
        Time.timeScale = 0f;

        string unit = lostCount == 1 ? "item" : "items";
        lossText.text = lostCount == 0
            ? "Your pack was empty."
            : $"You lost {lostCount} {unit} worth ${lostValue:N0}.\nYour stash and money are safe.";

        deathPanel.SetActive(true);
        retryButton.Select();
    }

    private void RetryRaid() // back to the safe house, to pack again
    {
        LoadScene(SafeHouse.ScenePath);
    }

    private void ReturnToMainMenu()
    {
        LoadScene("Assets/Scenes/MainMenu.unity");
    }

    private void LoadScene(string path)
    {
        if (!raidEnded || loading) return;

        int index = SceneUtility.GetBuildIndexByScenePath(path);
        if (index < 0)
        {
            lossText.text = "Could not load the scene. Check the Build Profiles scene list.";
            Debug.LogError($"Scene is missing from the build: {path}", this);
            return;
        }

        if (SceneManager.LoadSceneAsync(index, LoadSceneMode.Single) == null)
        {
            lossText.text = "Could not load the scene. Try again.";
            return;
        }

        loading = true;
        retryButton.interactable = false;
        mainMenuButton.interactable = false;
    }

    private void OnDestroy()
    {
        if (raidEnded)

            Time.timeScale = loading ? 1f : previousTimeScale;
    }
}
