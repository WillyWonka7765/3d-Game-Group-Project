using UnityEngine;

/// <summary>
/// Camera shake for getting hurt, sprinting, walking, shooting, jumping and landing.
/// </summary>
[DefaultExecutionOrder(200)] // after the camera, the swimmer and the gun have finished moving
[DisallowMultipleComponent]
[RequireComponent(typeof(Camera))]
public class CameraEffects : MonoBehaviour
{
    [Tooltip("Turns every effect up or down together. 0 = off.")]
    [SerializeField, Range(0f, 2f)] float strength = 1f;
    [Tooltip("How much of the effects is left while aiming.")]
    [SerializeField, Range(0f, 1f)] float whileAiming = 0.5f;

    [Header("Walking and sprinting")]
    [Tooltip("Add camera sway, bounce and roll to footsteps. Off keeps the horizon steady.")]
    [SerializeField] bool footstepBob = true;
    [Tooltip("Metres: x = side to side, y = up and down.")]
    [SerializeField] Vector2 walkBob = new Vector2(0.008f, 0.012f);
    [SerializeField] float walkRoll = 0.12f; // degrees

    [Header("Sprinting")]
    [SerializeField] Vector2 sprintBob = new Vector2(0.035f, 0.025f);
    [SerializeField] float sprintRoll = 0.65f;
    [SerializeField] float sprintPitch = 0.1f;

    [Header("Steps (same lengths as PlayerSounds)")]
    [SerializeField] float walkStride = 1.6f;
    [SerializeField] float sprintStride = 2.16f;

    [Header("Shooting (very subtle)")]
    [Tooltip("Degrees the view kicks up with each shot.")]
    [SerializeField] float shotKick = 0.22f;
    [SerializeField] float shotRoll = 0.12f;
    [Tooltip("Metres the view is pushed back with each shot.")]
    [SerializeField] float shotPush = 0.012f;

    [Header("Jumping")]
    [SerializeField] float jumpDip = 0.05f;   // metres
    [SerializeField] float jumpTilt = 0.6f;   // degrees
    [Tooltip("For landing a normal jump. Longer falls hit harder.")]
    [SerializeField] float landDip = 0.09f;
    [SerializeField] float landTilt = 1.3f;

    [Header("Taking damage")]
    [Tooltip("Most the view can turn, in degrees: x = up/down, y = left/right, z = roll.")]
    [SerializeField] Vector3 hurtTurn = new Vector3(4.5f, 4.5f, 6f);
    [SerializeField] float hurtMove = 0.1f;
    [SerializeField] float hurtSpeed = 18f;
    [Tooltip("How fast the shake dies down. Higher = shorter.")]
    [SerializeField] float hurtFade = 1.4f;

    const float MaxMove = 0.15f;      // less than the camera's collision radius, so it can't go through walls
    const float NormalJumpDrop = 1.1f; // metres fallen when landing a normal jump

    Camera cam;
    Transform player;
    CharacterController body;
    ThirdPersonController controller;
    PlayerJump jump;
    Swimmer swimmer;
    LadderClimber climber;
    Health health;
    Weapon weapon;

    Spring shotTurn, shotMove, jumpTurn, jumpMove;
    Vector3 lastPosition;
    float lastHealth, hurt, seed;
    float stepPhase, walkAmount, sprintAmount, aimScale = 1f;
    float highest;
    int ammo;
    bool inAir;

    void Awake()
    {
        cam = GetComponent<Camera>();
        seed = Random.value * 100f;
    }

    void Start()
    {
        GameObject found = GameObject.FindGameObjectWithTag("Player");
        if (found == null) { enabled = false; return; }

        player = found.transform;
        body = found.GetComponent<CharacterController>();
        controller = found.GetComponent<ThirdPersonController>();
        jump = found.GetComponent<PlayerJump>();
        swimmer = found.GetComponent<Swimmer>();
        climber = found.GetComponent<LadderClimber>();
        health = found.GetComponent<Health>();
        weapon = found.GetComponentInChildren<Weapon>(true);
        if (body == null || controller == null) { enabled = false; return; }

        lastPosition = player.position;
        if (health != null) { lastHealth = health.Current; health.Changed += OnHealthChanged; }
        if (weapon != null) { ammo = weapon.AmmoInMag; weapon.AmmoChanged += OnAmmoChanged; }
        if (jump != null) jump.Jumped += OnJumped;
    }

    void OnDestroy()
    {
        if (health != null) health.Changed -= OnHealthChanged;
        if (weapon != null) weapon.AmmoChanged -= OnAmmoChanged;
        if (jump != null) jump.Jumped -= OnJumped;
    }

    void OnDisable()
    {
        if (cam != null) cam.ResetWorldToCameraMatrix();
    }

    void OnHealthChanged(float current, float max)
    {
        float lost = lastHealth - current;
        lastHealth = current;
        if (lost > 0f) hurt = Mathf.Min(1f, hurt + 0.45f + 2f * lost / max); // bigger hits shake more
    }

    void OnAmmoChanged()
    {
        if (weapon.AmmoInMag < ammo && !weapon.Switching) // less in the gun = it fired. More = it reloaded
        {
            shotTurn.Kick(new Vector3(-shotKick, 0f, Random.Range(-shotRoll, shotRoll)), 22f);
            shotMove.Kick(Vector3.back * shotPush, 22f);
        }
        ammo = weapon.AmmoInMag;
    }

    void OnJumped()
    {
        jumpMove.Kick(Vector3.down * jumpDip, 12f);
        jumpTurn.Kick(Vector3.right * jumpTilt, 12f);
    }

    void OnLanded(float drop)
    {
        float force = Mathf.Min(1.6f, Mathf.Sqrt(drop / NormalJumpDrop));
        jumpMove.Kick(Vector3.down * landDip * force, 12f);
        jumpTurn.Kick(new Vector3(landTilt, 0f, Random.Range(-0.4f, 0.4f) * landTilt) * force, 12f);
    }

    void LateUpdate()
    {
        // The death screen stops time. Keep going there so the view settles instead of freezing crooked.
        float dt = Mathf.Min(Time.timeScale > 0f ? Time.deltaTime : Time.unscaledDeltaTime, 0.1f);

        WatchPlayer(dt);

        shotTurn.Step(dt, 22f);
        shotMove.Step(dt, 22f);
        jumpTurn.Step(dt, 12f);
        jumpMove.Step(dt, 12f);
        hurt = Mathf.MoveTowards(hurt, 0f, hurtFade * dt);

        Vector3 move = shotMove.value + jumpMove.value;
        Vector3 turn = shotTurn.value + jumpTurn.value;
        if (footstepBob) AddSteps(ref move, ref turn);
        AddHurt(ref move, ref turn);

        float scale = strength * aimScale;
        Show(Vector3.ClampMagnitude(move * scale, MaxMove), turn * scale);
    }

    void WatchPlayer(float dt)
    {
        bool alive = player != null && player.gameObject.activeInHierarchy && (health == null || !health.IsDead);
        bool special = swimmer != null && swimmer.IsSwimming || climber != null && climber.IsClimbing;
        bool onLand = alive && !special && body.enabled;
        bool grounded = onLand && body.isGrounded;

        // Landing: how far did we fall from the highest point?
        if (!onLand) inAir = false;
        else if (!grounded)
        {
            float y = player.position.y;
            highest = inAir ? Mathf.Max(highest, y) : Mathf.Max(lastPosition.y, y);
            inAir = true;
        }
        else if (inAir)
        {
            inAir = false;
            float drop = highest - player.position.y;
            if (drop > 0.35f) OnLanded(drop); // ignore small bumps and steps
        }

        // Walking: go by how far the player really moved, so running into a wall doesn't bob
        Vector3 moved = alive ? player.position - lastPosition : Vector3.zero;
        if (alive) lastPosition = player.position;
        moved.y = 0f;
        float distance = moved.magnitude < 2f ? moved.magnitude : 0f; // more than that is a teleport
        float speed = dt > 0f ? distance / dt : 0f;
        bool sprinting = grounded && controller.IsSprinting && speed > 1f;

        float walkTarget = grounded && !sprinting ? Mathf.Clamp01(speed / 3.5f) : 0f;
        walkAmount = Mathf.MoveTowards(walkAmount, walkTarget, 5f * dt);
        sprintAmount = Mathf.MoveTowards(sprintAmount, sprinting ? 1f : 0f, 5f * dt);
        stepPhase = Mathf.Repeat(stepPhase + distance / Mathf.Lerp(walkStride, sprintStride, sprintAmount), 2f); // 2 = left + right

        bool aiming = onLand && controller.IsAiming;
        aimScale = Mathf.MoveTowards(aimScale, aiming ? whileAiming : 1f, 5f * dt);
    }

    void AddSteps(ref Vector3 move, ref Vector3 turn)
    {
        float sway = Mathf.Sin(stepPhase * Mathf.PI);          // once for every two steps
        float bounce = Mathf.Cos(stepPhase * Mathf.PI * 2f);   // once for every step
        Vector2 bob = walkBob * walkAmount + sprintBob * sprintAmount;
        move += new Vector3(sway * bob.x, -bounce * bob.y, 0f);
        turn.z -= sway * (walkRoll * walkAmount + sprintRoll * sprintAmount);
        turn.x += bounce * sprintPitch * sprintAmount;
    }

    void AddHurt(ref Vector3 move, ref Vector3 turn)
    {
        if (hurt <= 0f) return;
        float power = hurt * hurt; // strong at first, then fades softly
        turn += Vector3.Scale(hurtTurn, new Vector3(Noise(0f), Noise(10f), Noise(20f))) * power;
        move += new Vector3(Noise(30f), Noise(40f), 0f) * (hurtMove * power);
    }

    float Noise(float row) => Mathf.PerlinNoise(Time.unscaledTime * hurtSpeed, seed + row) * 2f - 1f;

    // Draws the picture from a slightly different spot while the transform stays where it is
    void Show(Vector3 move, Vector3 turn)
    {
        Quaternion rotation = transform.rotation;
        Matrix4x4 view = Matrix4x4.TRS(transform.position + rotation * move, rotation * Quaternion.Euler(turn), Vector3.one);
        cam.worldToCameraMatrix = Matrix4x4.Scale(new Vector3(1f, 1f, -1f)) * view.inverse; // cameras look down -Z
    }

    /// <summary>Gets knocked away from zero and bounces back.</summary>
    struct Spring
    {
        const float Damping = 0.6f;
        const float PeakPerSpeed = 0.5f; // with this damping, a push of 1 * speed peaks at about 0.5

        public Vector3 value;
        Vector3 velocity;

        /// <summary>Knocks it so it reaches about "peak" before coming back.</summary>
        public void Kick(Vector3 peak, float speed) => velocity += peak * (speed / PeakPerSpeed);

        public void Step(float dt, float speed)
        {
            int steps = Mathf.Max(1, Mathf.CeilToInt(dt * 240f)); // small steps: feels the same at any frame rate
            float h = dt / steps;
            for (int i = 0; i < steps; i++)
            {
                velocity += (-speed * speed * value - 2f * Damping * speed * velocity) * h;
                value += velocity * h;
            }
        }
    }
}
