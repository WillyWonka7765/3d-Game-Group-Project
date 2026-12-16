using UnityEngine;

/// <summary>
/// Footsteps, getting hurt, picking things up, dying, and the forest in the background.
/// Part of the GameSounds prefab. It finds the player by itself.
/// </summary>
public class PlayerSounds : MonoBehaviour
{
    [Header("Speakers")]
    [SerializeField] AudioSource feet;
    [SerializeField] AudioSource voice;
    [SerializeField] AudioSource items;
    [SerializeField] AudioSource forest;

    [Header("Footsteps")]
    [SerializeField] SoundSet grassSteps;
    [SerializeField] SoundSet hardSteps;
    [Tooltip("Metres between steps when walking.")]
    [SerializeField] float stride = 1.6f;
    [SerializeField] LayerMask ground = 1;
    [Tooltip("Ground with one of these words in its name uses the grass footsteps. Everything else is hard.")]
    [SerializeField] string[] softGround;

    [Header("Player")]
    [SerializeField] SoundSet hit;
    [SerializeField] SoundSet hurtVoice;
    [SerializeField] SoundSet death;

    [Header("Items")]
    [SerializeField] ItemData ammoItem;
    [SerializeField] SoundSet pickUp;
    [SerializeField] SoundSet pickUpAmmo;

    Transform player;
    CharacterController body;
    ThirdPersonController controller;
    Swimmer swimmer;
    LadderClimber climber;
    Health health;
    Inventory inventory;
    Vector3 lastPosition;
    float walked, nextHit, nextVoice, nextPickUp, forestVolume;
    int ammo, others;

    void Start()
    {
        GameObject found = GameObject.FindGameObjectWithTag("Player");
        if (found == null) { enabled = false; return; }

        player = found.transform;
        body = found.GetComponent<CharacterController>();
        controller = found.GetComponent<ThirdPersonController>();
        swimmer = found.GetComponent<Swimmer>();
        climber = found.GetComponent<LadderClimber>();
        health = found.GetComponent<Health>();
        inventory = found.GetComponentInChildren<Inventory>(true);
        lastPosition = player.position;
        if (forest != null) forestVolume = forest.volume;

        CountItems(out ammo, out others);
        health.Damaged += OnDamaged;
        health.Died += OnDied;
        inventory.Changed += OnInventoryChanged;
    }

    void OnDestroy()
    {
        if (health != null) { health.Damaged -= OnDamaged; health.Died -= OnDied; }
        if (inventory != null) inventory.Changed -= OnInventoryChanged;
    }

    void Update()
    {
        if (forest != null && health.IsDead)
            forest.volume = Mathf.MoveTowards(forest.volume, forestVolume * 0.35f, Time.unscaledDeltaTime * 0.3f);

        Vector3 moved = player.position - lastPosition;
        lastPosition = player.position;
        moved.y = 0f;

        bool onFoot = body.enabled && body.isGrounded && !health.IsDead
                   && (swimmer == null || !swimmer.IsSwimming) && (climber == null || !climber.IsClimbing);
        if (!onFoot || moved.magnitude > 2f) return; // in the air, in water, or just teleported

        if (moved.sqrMagnitude < 0.000001f) { walked = Mathf.Min(walked, stride * 0.5f); return; }

        walked += moved.magnitude;
        bool running = controller.IsSprinting, sneaking = controller.IsCrouching;
        if (walked < stride * (running ? 1.35f : sneaking ? 0.75f : 1f)) return;
        walked = 0f;
        (OnHardGround() ? hardSteps : grassSteps).Play(feet, running ? 1f : sneaking ? 0.25f : 0.6f);
    }

    bool OnHardGround()
    {
        if (!Physics.Raycast(player.position + Vector3.up * 0.3f, Vector3.down, out RaycastHit hit, 1f, ground, QueryTriggerInteraction.Ignore))
            return false;
        foreach (string word in softGround)
            if (hit.collider.name.IndexOf(word, System.StringComparison.OrdinalIgnoreCase) >= 0) return false;
        return true;
    }

    void OnDamaged(GameObject source)
    {
        if (Time.time >= nextHit) // a shotgun blast is one hit, not one per pellet
        {
            nextHit = Time.time + 0.08f;
            hit.Play(voice);
        }
        if (health.Current <= 0f || Time.time < nextVoice) return; // a burst of bullets is one cry, not ten
        nextVoice = Time.time + 0.6f;
        hurtVoice.Play(voice);
    }

    void OnDied() => death.Play(items);

    void OnInventoryChanged()
    {
        CountItems(out int newAmmo, out int newOthers);
        bool more = newOthers > others || newAmmo > ammo;
        if (more && Time.time >= nextPickUp) // a crate full of loot is one sound, not five on top of each other
        {
            nextPickUp = Time.time + 0.15f;
            (newOthers > others ? pickUp : pickUpAmmo).Play(items);
        }
        ammo = newAmmo;
        others = newOthers;
    }

    void CountItems(out int ammoCount, out int otherCount)
    {
        ammoCount = otherCount = 0;
        foreach (ItemStack s in inventory.Slots)
        {
            if (s.IsEmpty) continue;
            if (s.item == ammoItem) ammoCount += s.amount;
            else otherCount += s.amount;
        }
    }
}
