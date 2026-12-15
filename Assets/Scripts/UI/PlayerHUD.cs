using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Simple HUD: health, ammo, grenades, flashlight battery, interact prompt.</summary>
public class PlayerHUD : MonoBehaviour
{
    [SerializeField] Health health;
    [SerializeField] Weapon weapon;
    [SerializeField] Inventory inventory;
    [SerializeField] ItemData grenadeItem;
    [SerializeField] Flashlight flashlight;
    [SerializeField] Interactor interactor;

    [SerializeField] TMP_Text healthText;
    [SerializeField] TMP_Text ammoText;
    [SerializeField] TMP_Text grenadeText;
    [SerializeField] Image batteryFill;   // Image Type = Filled
    [SerializeField] TMP_Text promptText;

    void OnEnable()  => interactor.PromptChanged += ShowPrompt;
    void OnDisable() => interactor.PromptChanged -= ShowPrompt;

    void Start() => ShowPrompt(null);

    void Update()
    {
        healthText.text = $"HP {Mathf.CeilToInt(health.Current)}";
        ammoText.text = weapon.IsReloading ? "Reloading..." : $"{weapon.AmmoInMag} / {weapon.ReserveAmmo}";
        grenadeText.text = $"Grenades {inventory.Count(grenadeItem)}";
        batteryFill.fillAmount = flashlight.Battery01;
    }

    void ShowPrompt(string prompt)
    {
        promptText.gameObject.SetActive(!string.IsNullOrEmpty(prompt));
        promptText.text = prompt ?? "";
    }
}
