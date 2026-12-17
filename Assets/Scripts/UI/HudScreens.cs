using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

/// <summary>
/// Opens and closes the backpack (Tab) and the full map (M), one at a time. Esc closes either.
/// The game keeps running while they are open. Everything hides once the death screen switches the player off.
/// </summary>
public class HudScreens : MonoBehaviour
{
    [SerializeField] GameHUD hud;
    [SerializeField] GameObject gameplayHud;
    [SerializeField] GameObject backpack;
    [SerializeField] GameObject map;
    [SerializeField] Volume blur;

    public bool AnyOpen => backpack.activeSelf || map.activeSelf;

    void Start()
    {
        hud.Input.InventoryPressed += ToggleBackpack;
        Show(null);
    }

    void OnDestroy()
    {
        if (hud.Input != null) hud.Input.InventoryPressed -= ToggleBackpack;
    }

    void Update()
    {
        if (!hud.Player.gameObject.activeInHierarchy)
        {
            Show(null);
            gameplayHud.SetActive(false);
            enabled = false;
            return;
        }
        if (hud.Health.IsDead && AnyOpen) Close();

        Keyboard keys = Keyboard.current;
        if (keys == null) return;
        if (keys.mKey.wasPressedThisFrame && SafeHouse.Current == null) Toggle(map); // it is a map of the forest
        else if (keys.escapeKey.wasPressedThisFrame && AnyOpen) Close();
    }

    public void ToggleBackpack() => Toggle(backpack);
    public void ToggleMap() => Toggle(map);

    void Toggle(GameObject screen)
    {
        if (hud.Health.IsDead) return;
        if (screen.activeSelf) { Close(); return; }
        if (!AnyOpen && !hud.Input.GameplayEnabled) return; // another menu is already in charge

        Show(screen);
        hud.Input.SetGameplayEnabled(false);
    }

    void Close()
    {
        Show(null);
        hud.Input.SetGameplayEnabled(true);
    }

    void Show(GameObject screen)
    {
        backpack.SetActive(screen == backpack);
        map.SetActive(screen == map);
        gameplayHud.SetActive(screen == null);
        blur.enabled = screen != null;
    }
}
