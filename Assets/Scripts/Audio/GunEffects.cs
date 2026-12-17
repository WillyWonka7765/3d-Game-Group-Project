using System.Collections;
using UnityEngine;

/// <summary>
/// Makes the player's gun look and sound like it fires: shot sound, flash, a streak for each bullet
/// and empty shells. Watches Weapon from outside, so Weapon stays as it is.
/// Part of the GameSounds prefab.
/// </summary>
[DefaultExecutionOrder(100)] // after Weapon and the camera have moved
public class GunEffects : MonoBehaviour
{
    [SerializeField] Weapon weapon;
    [SerializeField] Transform muzzle;

    [Header("Sound")]
    [SerializeField] AudioSource gun;
    [SerializeField] AudioSource shells;
    [SerializeField] SoundSet shot;
    [SerializeField] SoundSet shellLanding;

    [Header("Flash")]
    [SerializeField] GameObject flash;
    [SerializeField] Light flashLight;
    [SerializeField] float flashTime = 0.04f;

    [Header("Bullet streak")]
    [SerializeField] LineRenderer streak;
    [SerializeField] float streakSpeed = 260f;
    [SerializeField] float streakLength = 9f;
    [SerializeField] float range = 100f;

    [Header("Particles")]
    [SerializeField] ParticleSystem shellParticles;
    [SerializeField] ParticleSystem smoke;
    [Tooltip("Where shells come out, measured back from the muzzle.")]
    [SerializeField] float shellOffset = 0.45f;

    Camera cam;
    LineRenderer[] streaks;
    int nextStreak, ammo, shotFrame = -1;
    float nextShellSound;

    void Awake()
    {
        cam = Camera.main;
        streaks = new LineRenderer[6];
        for (int i = 0; i < streaks.Length; i++)
        {
            streaks[i] = i == 0 ? streak : Instantiate(streak, streak.transform.parent);
            streaks[i].enabled = false;
        }
        flash.SetActive(false);
        flashLight.enabled = false;
    }

    void Start()
    {
        if (weapon == null || muzzle == null) { enabled = false; return; }
        ammo = weapon.AmmoInMag;
        weapon.AmmoChanged += OnAmmoChanged;
    }

    void OnDestroy()
    {
        if (weapon != null) weapon.AmmoChanged -= OnAmmoChanged;
    }

    void OnAmmoChanged()
    {
        if (weapon.AmmoInMag < ammo && !weapon.Switching) shotFrame = Time.frameCount; // less in the gun = it fired. More = it reloaded
        ammo = weapon.AmmoInMag;
    }

    void LateUpdate()
    {
        if (shotFrame != Time.frameCount) return;

        Vector3 from = muzzle.position;
        Vector3 to = BulletImpact.LastFrame == Time.frameCount
            ? BulletImpact.LastPoint
            : cam.transform.position + cam.transform.forward * range;
        Vector3 aim = (to - from).normalized;

        gun.transform.position = from;
        (weapon.Gun != null && !weapon.Gun.shot.IsEmpty ? weapon.Gun.shot : shot).Play(gun);

        StartCoroutine(Flash(from, aim));
        StartCoroutine(Fly(streaks[nextStreak], from, to));
        nextStreak = (nextStreak + 1) % streaks.Length;

        Vector3 side = Vector3.Cross(Vector3.up, aim).normalized;
        shellParticles.transform.SetPositionAndRotation(from - aim * shellOffset, Quaternion.LookRotation(side + Vector3.up * 0.6f));
        shellParticles.Emit(1);
        smoke.transform.SetPositionAndRotation(from, Quaternion.LookRotation(aim));
        smoke.Emit(1);

        if (Time.time >= nextShellSound)
        {
            nextShellSound = Time.time + 0.2f;
            StartCoroutine(ShellLands(from - aim * shellOffset));
        }
    }

    IEnumerator Flash(Vector3 at, Vector3 aim)
    {
        flash.transform.SetPositionAndRotation(at, Quaternion.LookRotation(aim) * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f)));
        flashLight.transform.position = at + aim * 0.5f; // ahead of the gun, so it lights what you shoot at
        flash.SetActive(true);
        flashLight.enabled = true;
        for (float t = 0f; t < flashTime; t += Time.deltaTime)
        {
            flash.transform.position = muzzle.position;
            flashLight.transform.position = muzzle.position + aim * 0.5f;
            yield return null;
        }
        flash.SetActive(false);
        flashLight.enabled = false;
    }

    IEnumerator Fly(LineRenderer line, Vector3 from, Vector3 to)
    {
        float distance = Vector3.Distance(from, to);
        Vector3 dir = (to - from) / Mathf.Max(distance, 0.01f);
        line.enabled = true;
        float front = Mathf.Min(distance, streakLength); // seen from the very first frame
        while (front - streakLength < distance)
        {
            line.SetPosition(0, from + dir * Mathf.Clamp(front - streakLength, 0f, distance));
            line.SetPosition(1, from + dir * Mathf.Min(front, distance));
            yield return null;
            front += streakSpeed * Time.deltaTime;
        }
        line.enabled = false;
    }

    IEnumerator ShellLands(Vector3 at)
    {
        yield return new WaitForSeconds(Random.Range(0.4f, 0.55f));
        shells.transform.position = at + Vector3.down;
        shellLanding.Play(shells);
    }
}
