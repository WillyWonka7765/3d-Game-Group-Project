using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Central place for all player controls. Other scripts read the values/events here
/// instead of polling the keyboard themselves, so rebinding later only touches this file.
/// Requires the Input System package (Unity 6 default).
/// </summary>
public class PlayerInputReader : MonoBehaviour
{
    // Continuous values
    public Vector2 Move { get; private set; }
    public Vector2 Look { get; private set; }
    public bool SprintHeld { get; private set; }
    public bool AimHeld { get; private set; }
    public bool FireHeld { get; private set; }
    public bool GrenadeHeld { get; private set; }

    // One-shot presses
    public event Action ReloadPressed;
    public event Action GrenadePressed;
    public event Action InteractPressed;
    public event Action InventoryPressed;
    public event Action FlashlightPressed;
    public event Action CrouchPressed;
    public event Action HealPressed;
    public event Action MeleePressed;
    public bool MeleeHeld => melee.IsPressed();

    /// <summary>False while a menu (inventory) is open: gameplay input is ignored and the cursor is free.</summary>
    public bool GameplayEnabled { get; private set; } = true;

    InputAction move, look, sprint, aim, fire, reload, grenade, interact, inventory, flashlight, crouch, heal, melee;
    InputAction[] all;

    void Awake()
    {
        move = new InputAction("Move", InputActionType.Value);
        move.AddCompositeBinding("2DVector")
            .With("Up", "<Keyboard>/w")
            .With("Down", "<Keyboard>/s")
            .With("Left", "<Keyboard>/a")
            .With("Right", "<Keyboard>/d");

        look       = new InputAction("Look", InputActionType.Value, "<Mouse>/delta");
        sprint     = Button("Sprint",     "<Keyboard>/leftShift");
        aim        = Button("Aim",        "<Mouse>/rightButton");
        fire       = Button("Fire",       "<Mouse>/leftButton");
        reload     = Button("Reload",     "<Keyboard>/r");
        grenade    = Button("Grenade",    "<Keyboard>/g");
        interact   = Button("Interact",   "<Keyboard>/e");
        inventory  = Button("Inventory",  "<Keyboard>/tab");
        flashlight = Button("Flashlight", "<Keyboard>/f");
        crouch     = Button("Crouch",     "<Keyboard>/leftCtrl");
        heal       = Button("Heal",       "<Keyboard>/h");
        melee      = Button("Melee",      "<Keyboard>/v");

        // Gameplay-only presses
        reload.performed     += _ => { if (GameplayEnabled) ReloadPressed?.Invoke(); };
        grenade.performed    += _ => { if (GameplayEnabled) GrenadePressed?.Invoke(); };
        interact.performed   += _ => { if (GameplayEnabled) InteractPressed?.Invoke(); };
        flashlight.performed += _ => { if (GameplayEnabled) FlashlightPressed?.Invoke(); };
        crouch.performed     += _ => { if (GameplayEnabled) CrouchPressed?.Invoke(); };
        heal.performed       += _ => { if (GameplayEnabled) HealPressed?.Invoke(); };
        melee.performed      += _ => { if (GameplayEnabled) MeleePressed?.Invoke(); };

        // Works in both modes so Tab can close the inventory too
        inventory.performed  += _ => InventoryPressed?.Invoke();

        all = new[] { move, look, sprint, aim, fire, reload, grenade, interact, inventory, flashlight, crouch, heal, melee };
    }

    static InputAction Button(string name, string binding) =>
        new InputAction(name, InputActionType.Button, binding);

    void Start() => SetGameplayEnabled(true);

    void OnEnable()  { foreach (var a in all) a.Enable(); }
    void OnDisable() { foreach (var a in all) a.Disable(); }
    void OnDestroy() { foreach (var a in all) a.Dispose(); }

    void Update()
    {
        if (!GameplayEnabled)
        {
            Move = Vector2.zero; Look = Vector2.zero;
            SprintHeld = AimHeld = FireHeld = GrenadeHeld = false;
            return;
        }

        Move = move.ReadValue<Vector2>();
        Look = look.ReadValue<Vector2>();
        SprintHeld = sprint.IsPressed();
        AimHeld = aim.IsPressed();
        FireHeld = fire.IsPressed() || fire.WasPressedThisFrame();
        GrenadeHeld = grenade.IsPressed();
    }

    public void SetGameplayEnabled(bool enabled)
    {
        GameplayEnabled = enabled;
        Cursor.lockState = enabled ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !enabled;
    }
}
