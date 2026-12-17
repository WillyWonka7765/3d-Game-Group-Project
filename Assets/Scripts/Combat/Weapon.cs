using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Hitscan gun: hold Fire to shoot, R to reload. Reserve ammo is pulled from the Inventory.
/// Aims through the screen center, then fires from the muzzle so walls in front of you block shots.
/// </summary>
[DefaultExecutionOrder(230)] // Resolve hits after the camera, rifle pose and hands have moved.
public class Weapon : MonoBehaviour
{
    [Header("References")]
    [SerializeField] PlayerInputReader input;
    [SerializeField] ThirdPersonController controller;
    [SerializeField] Camera cam;
    [SerializeField] Inventory inventory;
    [SerializeField] ItemData ammoItem;
    [SerializeField] Transform muzzle;

    [Header("Stats")]
    [SerializeField] float damage = 25f;
    [SerializeField] float fireRate = 8f;          // shots per second
    [SerializeField] float range = 100f;
    [SerializeField] int magazineSize = 30;
    [SerializeField] float reloadTime = 1.8f;
    [SerializeField] float hipSpread = 2.5f;       // degrees
    [SerializeField] float aimSpread = 0.4f;
    [SerializeField] float impactForce = 4f;
    [SerializeField] float noiseRadius = 35f;      // how far enemies hear the shot

    [Header("Hit detection")]
    [Tooltip("Everything bullets can hit. Exclude the Player layer.")]
    [SerializeField] LayerMask hitMask = ~0;

    [Header("Feedback")]
    [SerializeField] ParticleSystem muzzleFlash;
    [SerializeField] GameObject impactPrefab;
    [SerializeField] AudioSource audioSource;
    [SerializeField] AudioClip fireClip, reloadClip, emptyClip;

    public int AmmoInMag { get; private set; }
    public int ReserveAmmo => inventory != null && ammoItem != null ? inventory.Count(ammoItem) : 0;
    public bool IsReloading { get; private set; }
    public int MagazineSize => magazineSize;
    public float ReloadTime => reloadTime;
    /// <summary>True when AmmoChanged is about another gun and not about a shot or a reload.</summary>
    public bool Switching { get; private set; }
    /// <summary>Set by HandMoves while the hands are doing something else: no shooting or reloading.</summary>
    public bool HandsBusy { get; set; }
    /// <summary>Guns loaded shell by shell take this long before the first and after the last one.</summary>
    public const float ShellStart = 0.45f, ShellEnd = 0.55f;
    /// <summary>The gun in hand. Null until GunBelt sets one, which means the numbers above.</summary>
    public GunData Gun { get; private set; }
    public event Action AmmoChanged;
    public event Action Fired;
    public event Action<Vector3, Vector3> ShotPath;
    public Transform Barrel { get; set; }
    public Vector3 ShotOrigin => Barrel != null ? Barrel.position : muzzle != null ? muzzle.position : transform.position;
    bool pendingShot;

    int pellets = 1;
    float nextFireTime;
    GameObject owner;

    void Awake()
    {
        AmmoInMag = magazineSize;
        owner = transform.root.gameObject;
        hitMask &= ~(1 << owner.layer); // your own bullets go past you
        if (cam == null) cam = Camera.main;
    }

    void OnEnable()  => input.ReloadPressed += StartReload;
    void OnDisable()
    {
        input.ReloadPressed -= StartReload;
        pendingShot = false;
    }

    void Update()
    {
        if (!input.FireHeld || IsReloading || HandsBusy || controller.IsSprinting) return;
        if (Time.time < nextFireTime) return;

        if (AmmoInMag <= 0)
        {
            Play(emptyClip);
            nextFireTime = Time.time + 0.3f;
            StartReload();
            return;
        }

        Fire();
    }

    void Fire()
    {
        nextFireTime = Time.time + 1f / fireRate;
        AmmoInMag--;
        pendingShot = true;
        Fired?.Invoke();
        Play(fireClip);
        AmmoChanged?.Invoke();
    }

    void LateUpdate()
    {
        if (!pendingShot) return;
        pendingShot = false;
        Vector3 origin = ShotOrigin;
        // The old chest marker guards against firing through cover when the barrel clips it.
        RaycastHit obstruction = default;
        bool blocked = Barrel != null && muzzle != null &&
            Physics.Linecast(muzzle.position, origin, out obstruction, hitMask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < pellets; i++)
        {
            Vector3 end = FireBullet(origin, blocked, obstruction);
            if (i == 0) ShotPath?.Invoke(origin, end);
        }
        if (muzzleFlash != null) muzzleFlash.Play();
        NoiseSystem.Emit(origin, noiseRadius, owner);
    }

    Vector3 FireBullet(Vector3 origin, bool blocked, RaycastHit hit)
    {
        // 1) Find what the crosshair points at (with spread)
        float spread = controller.IsAiming ? aimSpread : hipSpread;
        Transform c = cam.transform;
        Vector3 dir = Quaternion.AngleAxis(UnityEngine.Random.Range(-spread, spread), c.up)
                    * Quaternion.AngleAxis(UnityEngine.Random.Range(-spread, spread), c.right)
                    * c.forward;
        Ray camRay = new Ray(c.position, dir);
        Vector3 aimPoint = Physics.Raycast(camRay, out RaycastHit camHit, range, hitMask, QueryTriggerInteraction.Ignore)
            ? camHit.point
            : camRay.GetPoint(range);

        // 2) Fire from the muzzle toward that point
        Vector3 shotDir = (aimPoint - origin).normalized;

        if (blocked || Physics.Raycast(origin, shotDir, out hit, range, hitMask, QueryTriggerInteraction.Ignore))
        {
            // Headshots multiply the damage
            float dealt = damage;
            IDamageable target = hit.collider.GetComponentInParent<IDamageable>();
            if (target != null && !blocked)
            {
                foreach (RaycastHit h in Physics.RaycastAll(origin, shotDir, hit.distance + 1f, hitMask, QueryTriggerInteraction.Ignore))
                {
                    if (h.collider.TryGetComponent(out Headshot headshot) &&
                        h.collider.GetComponentInParent<IDamageable>() == target)
                    {
                        dealt *= headshot.damageMultiplier;
                        break;
                    }
                }
            }
            target?.TakeDamage(dealt, hit.point, owner);
            if (hit.rigidbody != null) hit.rigidbody.AddForceAtPosition(shotDir * impactForce, hit.point, ForceMode.Impulse);
            if (impactPrefab != null)
                Destroy(Instantiate(impactPrefab, hit.point, Quaternion.LookRotation(hit.normal)), 2f);
            return hit.point;
        }
        return origin + shotDir * range;
    }

    /// <summary>Switch to another gun (see GunBelt).</summary>
    public void SetGun(GunData gun, int ammoInMag)
    {
        StopAllCoroutines();
        IsReloading = false;
        Gun = gun;
        ammoItem = gun.ammo;
        damage = gun.damage;
        fireRate = gun.fireRate;
        range = gun.range;
        pellets = gun.pellets;
        magazineSize = gun.magazineSize;
        reloadTime = gun.reloadTime;
        hipSpread = gun.hipSpread;
        aimSpread = gun.aimSpread;
        noiseRadius = gun.noiseRadius;

        // Listeners treat less ammo as a shot, so tell them this is not one
        Switching = true;
        AmmoInMag = ammoInMag;
        AmmoChanged?.Invoke();
        Switching = false;
    }

    /// <summary>The numbers set on this component, as a gun. GunBelt uses it for the rifle.</summary>
    public GunData AsGun(string displayName)
    {
        GunData g = ScriptableObject.CreateInstance<GunData>();
        g.displayName = displayName;
        g.shot = new SoundSet();
        g.ammo = ammoItem;
        g.damage = damage;
        g.fireRate = fireRate;
        g.range = range;
        g.magazineSize = magazineSize;
        g.reloadTime = reloadTime;
        g.hipSpread = hipSpread;
        g.aimSpread = aimSpread;
        g.noiseRadius = noiseRadius;
        return g;
    }

    public void StartReload()
    {
        if (IsReloading || HandsBusy || AmmoInMag >= magazineSize || ReserveAmmo <= 0) return;
        StartCoroutine(Gun != null && Gun.shellByShell ? ShellRoutine() : ReloadRoutine());
    }

    /// <summary>Stop halfway, because something else is needed more.</summary>
    public void CancelReload()
    {
        StopAllCoroutines();
        IsReloading = false;
    }

    IEnumerator ReloadRoutine()
    {
        IsReloading = true;
        Play(reloadClip);
        yield return new WaitForSeconds(reloadTime);

        int taken = inventory.Remove(ammoItem, magazineSize - AmmoInMag);
        AmmoInMag += taken;
        IsReloading = false;
        AmmoChanged?.Invoke();
    }

    // One shell at a time. Fire stops it, so you are never stuck with an empty gun
    IEnumerator ShellRoutine()
    {
        IsReloading = true;
        yield return new WaitForSeconds(ShellStart);
        bool stop = false;
        while (!stop && AmmoInMag < magazineSize && ReserveAmmo > 0)
        {
            for (float t = 0f; t < reloadTime && !stop; t += Time.deltaTime)
            {
                stop = input.FireHeld && AmmoInMag > 0;
                yield return null;
            }
            if (stop) break;
            AmmoInMag += inventory.Remove(ammoItem, 1);
            AmmoChanged?.Invoke();
        }
        if (!stop) yield return new WaitForSeconds(ShellEnd);
        IsReloading = false;
        AmmoChanged?.Invoke();
    }

    void Play(AudioClip clip)
    {
        if (audioSource != null && clip != null) audioSource.PlayOneShot(clip);
    }
}
