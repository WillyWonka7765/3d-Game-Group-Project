using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Main HUD: health, flashlight battery, weapon and item slots, ammo, crosshair, prompts and damage effects.
/// Drop the GameHUD prefab into any scene with the player in it. It finds the player by itself.
/// </summary>
[DefaultExecutionOrder(-50)]
public class GameHUD : MonoBehaviour
{
    [Header("Items shown in the quick slots")]
    [SerializeField] ItemData grenadeItem;
    [SerializeField] string weaponName = "Rifle";

    [Header("Health and flashlight")]
    [SerializeField] RectTransform healthFill;
    [SerializeField] TMP_Text healthText;
    [SerializeField] Image healthIcon;
    [SerializeField] RectTransform batteryFill;
    [SerializeField, Range(0f, 1f)] float lowHealth = 0.3f;

    [Header("Slots")]
    [SerializeField] TMP_Text grenadeCount;
    [SerializeField] CanvasGroup grenadeSlot;
    [SerializeField] TMP_Text bandageCount;
    [SerializeField] CanvasGroup bandageSlot;
    [SerializeField] GameObject bandageWarning;

    [Header("Ammo")]
    [SerializeField] TMP_Text ammoText;
    [SerializeField] TMP_Text reserveText;
    [SerializeField] TMP_Text weaponText;
    [SerializeField] int lowAmmo = 7;

    [Header("Middle of the screen")]
    [SerializeField] RectTransform[] crosshair; // left, right, up, down
    [SerializeField] GameObject prompt;
    [SerializeField] GameObject promptKey;
    [SerializeField] TMP_Text promptText;

    [Header("Getting hurt")]
    [SerializeField] Image vignette;
    [SerializeField] RectTransform hitMarker;
    [SerializeField] Image hitMarkerImage;

    [Header("Colours")]
    [SerializeField] Color normalColor = new Color(0.914f, 0.894f, 0.839f);
    [SerializeField] Color dangerColor = new Color(0.851f, 0.282f, 0.184f);
    [SerializeField] Color accentColor = new Color(0.91f, 0.545f, 0.208f);
    [SerializeField] Color quietColor = new Color(0.64f, 0.663f, 0.678f);

    public PlayerInputReader Input { get; private set; }
    public Health Health { get; private set; }
    public Inventory Inventory { get; private set; }
    public Weapon Weapon { get; private set; }
    public Flashlight Flashlight { get; private set; }
    public ItemUser ItemUser { get; private set; }
    public Transform Player { get; private set; }
    public string WeaponName => Hotbar.HoldingItem ? Hotbar.Current.NameOf(Hotbar.Current.Selected) : Weapon != null && Weapon.Gun != null ? Weapon.Gun.displayName : weaponName;

    ThirdPersonController controller;
    Interactor interactor;
    Camera cam;
    float healthWidth, batteryWidth;
    float flash, markerTime, gap = 8f;
    Vector3 hitFrom;
    int shownMag = -1, shownReserve = -1, shownHealth = -1;
    bool shownReloading;
    GunData shownGun;

    void Awake()
    {
        healthWidth = healthFill.sizeDelta.x;
        batteryWidth = batteryFill.sizeDelta.x;

        GameObject found = GameObject.FindGameObjectWithTag("Player");
        if (found == null)
        {
            Debug.LogError("GameHUD: no object tagged Player in this scene.", this);
            gameObject.SetActive(false);
            return;
        }

        Player = found.transform;
        Input = found.GetComponentInChildren<PlayerInputReader>(true);
        Health = found.GetComponentInChildren<Health>(true);
        Inventory = found.GetComponentInChildren<Inventory>(true);
        ItemUser = found.GetComponentInChildren<ItemUser>(true);
        interactor = found.GetComponentInChildren<Interactor>(true);
        controller = found.GetComponentInChildren<ThirdPersonController>(true);
        Weapon = FindAnyObjectByType<Weapon>(FindObjectsInactive.Include);
        Flashlight = FindAnyObjectByType<Flashlight>(FindObjectsInactive.Include);
        cam = Camera.main;
    }

    void Start()
    {
        Health.Damaged += OnDamaged;
        Inventory.Changed += RefreshSlots;
        interactor.PromptChanged += ShowPrompt;

        SetAlpha(vignette, 0f);
        SetAlpha(hitMarkerImage, 0f);
        ShowPrompt(null);
        RefreshSlots();
    }

    void OnDestroy()
    {
        if (Health != null) Health.Damaged -= OnDamaged;
        if (Inventory != null) Inventory.Changed -= RefreshSlots;
        if (interactor != null) interactor.PromptChanged -= ShowPrompt;
    }

    void Update()
    {
        UpdateHealth();
        UpdateAmmo();
        UpdateCrosshair();
        UpdateDamage();
    }

    void UpdateHealth()
    {
        float health01 = Health.Current / Health.Max;
        bool low = health01 <= lowHealth;

        SetWidth(healthFill, healthWidth * health01);
        SetWidth(batteryFill, Flashlight != null ? batteryWidth * Flashlight.Battery01 : 0f);

        int shown = Mathf.CeilToInt(Health.Current);
        if (shown != shownHealth)
        {
            shownHealth = shown;
            healthText.text = shown.ToString();
            healthText.color = healthIcon.color = low ? dangerColor : normalColor;
            healthFill.GetComponent<Image>().color = low ? dangerColor : normalColor;
            RefreshSlots();
        }
    }

    void UpdateAmmo()
    {
        if (Weapon == null) return;
        if (Hotbar.HoldingItem) // no ammo, but how many are left
        {
            int left = Hotbar.Current.Amount(Hotbar.Current.Selected);
            ammoText.text = left > 0 ? left.ToString() : "";
            ammoText.color = normalColor;
            reserveText.text = "";
            weaponText.text = WeaponName;
            weaponText.color = quietColor;
            shownMag = -1;
            return;
        }

        int mag = Weapon.AmmoInMag, reserve = Weapon.ReserveAmmo;
        if (mag == shownMag && reserve == shownReserve && Weapon.IsReloading == shownReloading && Weapon.Gun == shownGun) return;
        shownGun = Weapon.Gun;
        shownMag = mag;
        shownReserve = reserve;
        shownReloading = Weapon.IsReloading;

        ammoText.text = mag.ToString();
        ammoText.color = mag <= Mathf.Min(lowAmmo, Weapon.MagazineSize / 3) ? dangerColor : normalColor;
        reserveText.text = $"/ {reserve}";
        weaponText.text = shownReloading ? "Reloading" : WeaponName;
        weaponText.color = shownReloading ? accentColor : quietColor;
    }

    void RefreshSlots()
    {
        if (Hotbar.Current != null) return; // GunSlots draws them
        int grenades = Inventory.Count(grenadeItem), bandages = 0;
        foreach (ItemStack s in Inventory.Slots)
            if (!s.IsEmpty && s.item.type == ItemType.Medical) bandages += s.amount;

        grenadeCount.text = grenades.ToString();
        grenadeSlot.alpha = grenades > 0 ? 1f : 0.35f;
        bandageCount.text = bandages.ToString();
        bandageSlot.alpha = bandages > 0 ? 1f : 0.35f;
        bandageWarning.SetActive(bandages > 0 && Health.Current / Health.Max <= lowHealth);
    }

    void UpdateCrosshair()
    {
        float target = controller != null && controller.IsAiming ? 5f : 11f;
        gap = Mathf.Lerp(gap, target, 14f * Time.deltaTime);
        crosshair[0].anchoredPosition = new Vector2(-gap, 0f);
        crosshair[1].anchoredPosition = new Vector2(gap, 0f);
        crosshair[2].anchoredPosition = new Vector2(0f, gap);
        crosshair[3].anchoredPosition = new Vector2(0f, -gap);
    }

    void ShowPrompt(string text)
    {
        bool show = !string.IsNullOrEmpty(text);
        prompt.SetActive(show);
        if (!show) return;

        // "[E] Loot Crate" shows as an E key followed by the words
        bool usesKey = text.StartsWith("[E] ");
        promptKey.SetActive(usesKey);
        promptText.text = (usesKey ? text.Substring(4) : text).Replace("(1 items)", "(1 item)");
    }

    void OnDamaged(GameObject source)
    {
        flash = 1f;
        if (source == null) return;
        hitFrom = source.transform.position;
        markerTime = 1.2f;
    }

    void UpdateDamage()
    {
        flash = Mathf.MoveTowards(flash, 0f, Time.deltaTime * 1.6f);
        markerTime = Mathf.Max(0f, markerTime - Time.deltaTime);

        // Red edges: a short flash on every hit, and a slow pulse while nearly dead
        float health01 = Health.Current / Health.Max;
        float steady = health01 <= lowHealth ? 0.42f + 0.1f * Mathf.Sin(Time.time * 3.5f) : 0f;
        SetAlpha(vignette, Mathf.Max(steady, flash * 0.55f));

        SetAlpha(hitMarkerImage, Mathf.Clamp01(markerTime * 2f) * 0.9f);
        if (markerTime > 0f && cam != null)
        {
            Vector3 to = hitFrom - Player.position;
            float angle = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg - cam.transform.eulerAngles.y;
            hitMarker.localRotation = Quaternion.Euler(0f, 0f, -angle);
        }
    }

    static void SetWidth(RectTransform bar, float width) =>
        bar.sizeDelta = new Vector2(width, bar.sizeDelta.y);

    static void SetAlpha(Graphic graphic, float alpha)
    {
        Color c = graphic.color;
        c.a = alpha;
        graphic.color = c;
    }
}
