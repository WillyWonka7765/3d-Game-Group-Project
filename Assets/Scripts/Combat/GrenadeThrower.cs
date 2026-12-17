using UnityEngine;

/// <summary>
/// With a grenade in the hand (see Hotbar): hold the mouse button to pull the pin and aim, let go to throw it. A short click throws as soon as it is ready.
/// The fuse burns from the moment the lever flies off, so holding on makes it explode sooner after the throw.
/// Hold it too long and it goes off in your hand. Each one uses a grenade item from the Inventory.
/// </summary>
public class GrenadeThrower : MonoBehaviour
{
    [SerializeField] PlayerInputReader input;
    [SerializeField] Inventory inventory;
    [SerializeField] ItemData grenadeItem;
    [SerializeField] Grenade grenadePrefab;
    [SerializeField] Transform throwPoint;   // e.g. right hand / shoulder
    [SerializeField] Camera cam;

    [SerializeField] float throwForce = 14f;
    [SerializeField] float upwardForce = 4f;
    [SerializeField] float cooldown = 1f;
    [Tooltip("Seconds from the lever flying off to the explosion.")]
    [SerializeField] float fuse = 4f;

    float nextThrowTime;
    bool drawing, armed, thrown;
    SurvivorAnimator body;

    /// <summary>The pin is out and the fuse is burning.</summary>
    public bool Armed => armed && !thrown;
    public float FuseLeft { get; private set; }
    public float FuseLength => fuse;
    public Vector3 From => throwPoint.root.TransformPoint(0.2f, 1.72f, 0.45f);
    public Vector3 Velocity => cam.transform.forward * throwForce + Vector3.up * upwardForce;

    void Awake()
    {
        if (cam == null) cam = Camera.main;
        body = GetComponent<SurvivorAnimator>();
    }

    void OnEnable()  => input.GrenadePressed += OnKey;

    void OnDisable()
    {
        input.GrenadePressed -= OnKey;
        if (Armed) Drop();
        Finish();
    }

    // Scenes without a hotbar throw straight away
    void OnKey() { if (Hotbar.Current == null) Begin(); }

    public void Begin()
    {
        if (drawing || Time.time < nextThrowTime || inventory.Count(grenadeItem) == 0) return;
        HandMoves hands = HandMoves.Instance;
        if (hands == null) // no animations in this scene: throw right away
        {
            inventory.Remove(grenadeItem, 1);
            nextThrowTime = Time.time + cooldown;
            Spawn(throwPoint.position, Velocity, fuse);
            return;
        }
        thrown = armed = false;
        drawing = hands.DrawGrenade(() => inventory.Remove(grenadeItem, 1), () => { armed = true; FuseLeft = fuse; }, () => { if (Armed) Drop(); Finish(); });
        if (body != null) body.FaceCamera = drawing;
    }

    void Update()
    {
        if (!armed) return;
        FuseLeft -= Time.deltaTime;
        if (thrown) return;
        if (FuseLeft <= 0f) // held on too long
        {
            thrown = true;
            Spawn(HandMoves.Instance.GrenadeAt, Vector3.zero, 0f);
            HandMoves.Instance.LoseGrenade();
            Finish();
            if (TryGetComponent(out Health health)) health.TakeDamage(1000f, transform.position, gameObject); // nobody survives this
        }
        else if (!input.GrenadeHeld && !input.FireHeld && !input.AimHeld)
        {
            thrown = true;
            HandMoves.Instance.ThrowGrenade(() =>
            {
                // Not through a wall you are standing against
                Vector3 chest = transform.position + Vector3.up * 1.4f, from = From;
                if (Physics.Linecast(chest, from, out RaycastHit wall, ~(1 << gameObject.layer), QueryTriggerInteraction.Ignore)) from = wall.point - (from - chest).normalized * 0.15f;
                Spawn(from, Velocity, Mathf.Max(0.05f, FuseLeft));
                Finish();
            });
        }
    }

    void Drop()
    {
        thrown = true;
        Spawn(transform.position + Vector3.up + transform.forward * 0.4f, transform.forward, Mathf.Max(0.05f, FuseLeft));
    }

    void Finish()
    {
        if (drawing) nextThrowTime = Time.time + cooldown;
        drawing = armed = false;
        if (body != null) body.FaceCamera = false;
    }

    void Spawn(Vector3 at, Vector3 velocity, float fuseLeft)
    {
        Grenade g = Instantiate(grenadePrefab, at, Random.rotation);
        g.Owner = transform.root.gameObject;
        g.Fuse = fuseLeft;
        Rigidbody rb = g.GetComponent<Rigidbody>();
        rb.AddForce(velocity, ForceMode.VelocityChange);
        rb.AddTorque(Random.insideUnitSphere * 3f, ForceMode.VelocityChange);
    }
}
