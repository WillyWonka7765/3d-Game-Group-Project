using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Hitscan gun: hold Fire to shoot, R to reload. Reserve ammo is pulled from the Inventory.
/// Aims through the screen center, then fires from the muzzle so walls in front of you block shots.
/// </summary>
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
    /// <summary>The gun in hand. Null until GunBelt sets one, which means the numbers above.</summary>
    public GunData Gun { get; private set; }
    public event Action AmmoChanged;

    int pellets = 1;
    float nextFireTime;
    GameObject owner;

    void Awake()
    {
        AmmoInMag = magazineSize;
        owner = transform.root.gameObject;
        if (cam == null) cam = Camera.main;
    }

    void OnEnable()  => input.ReloadPressed += StartReload;
    void OnDisable() => input.ReloadPressed -= StartReload;

    void Update()
    {
        if (!input.FireHeld || IsReloading || controller.IsSprinting) return;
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
        AmmoChanged?.Invoke();

        for (int i = 0; i < pellets; i++) FireBullet();

        if (muzzleFlash != null) muzzleFlash.Play();
        Play(fireClip);
        NoiseSystem.Emit(transform.position, noiseRadius, owner);
    }

    void FireBullet()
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
        Vector3 origin = muzzle != null ? muzzle.position : c.position;
        Vector3 shotDir = (aimPoint - origin).normalized;

        if (Physics.Raycast(origin, shotDir, out RaycastHit hit, range, hitMask, QueryTriggerInteraction.Ignore))
        {
            // Headshots multiply the damage
            float dealt = damage;
            IDamageable target = hit.collider.GetComponentInParent<IDamageable>();
            if (target != null)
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
        }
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

        // Listeners treat less ammo as a shot and more as a reload. Go up first, so a switch never looks like a shot.
        AmmoInMag = int.MaxValue;
        AmmoChanged?.Invoke();
        AmmoInMag = ammoInMag;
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
        if (IsReloading || AmmoInMag >= magazineSize || ReserveAmmo <= 0) return;
        StartCoroutine(ReloadRoutine());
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

    void Play(AudioClip clip)
    {
        if (audioSource != null && clip != null) audioSource.PlayOneShot(clip);
    }
}
