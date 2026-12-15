using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Adds a jump (Space) on top of ThirdPersonController without changing it.
/// The controller keeps applying gravity; this only adds the upward push after it has moved.
/// </summary>
[DefaultExecutionOrder(50)] // after ThirdPersonController
[RequireComponent(typeof(CharacterController), typeof(ThirdPersonController))]
public class PlayerJump : MonoBehaviour
{
    [SerializeField] float jumpHeight = 1.1f;
    [Tooltip("Keep this the same as Gravity on ThirdPersonController.")]
    [SerializeField] float gravity = -20f;

    public bool IsJumping { get; private set; }
    public event Action Jumped;

    const float GroundStick = 2f; // the controller's small downward push while standing

    CharacterController cc;
    ThirdPersonController controller;
    PlayerInputReader input;
    InputAction jump;
    float push, airTime;

    void Awake()
    {
        cc = GetComponent<CharacterController>();
        controller = GetComponent<ThirdPersonController>();
        input = GetComponent<PlayerInputReader>();
        jump = new InputAction("Jump", InputActionType.Button, "<Keyboard>/space");
    }

    void OnEnable() => jump.Enable();
    void OnDisable() => jump.Disable();
    void OnDestroy() => jump.Dispose();

    void Update()
    {
        if (!IsJumping)
        {
            bool allowed = input == null || input.GameplayEnabled;
            if (!allowed || !jump.WasPressedThisFrame() || !cc.isGrounded || controller.IsCrouching) return;

            IsJumping = true;
            airTime = 0f;
            push = Mathf.Sqrt(2f * -gravity * jumpHeight) + GroundStick;
            Jumped?.Invoke();
        }
        else if (airTime > 0.1f && cc.isGrounded)
        {
            IsJumping = false; // landed
            return;
        }

        airTime += Time.deltaTime;
        CollisionFlags hit = cc.Move(Vector3.up * push * Time.deltaTime);

        // Bumped our head: stop rising and fall from here
        if ((hit & CollisionFlags.Above) != 0) push = Mathf.Min(push, -gravity * airTime + GroundStick);
    }
}
