using System.Collections;
using UnityEngine;

/// <summary>
/// Makes the player's gun look and sound like it fires: shot sound, flash, a streak for each bullet
/// and empty shells. Sound starts on the trigger frame, visuals follow the resolved shot.
/// Part of the GameSounds prefab.
/// </summary>
[DefaultExecutionOrder(240)] // Follow the barrel after the final hand pose.
public class GunEffects : MonoBehaviour
{
    [SerializeField] Weapon weapon;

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

    [Header("Particles")]
    [SerializeField] ParticleSystem shellParticles;
    [SerializeField] ParticleSystem smoke;
    [Tooltip("Where shells come out, measured back from the muzzle.")]
    [SerializeField] float shellOffset = 0.45f;

    LineRenderer[] streaks;
    int nextStreak;
    float nextShellSound;

    void Awake()
    {
        streaks = new LineRenderer[6];
        for (int i = 0; i < streaks.Length; i++)
        {
            streaks[i] = i == 0 ? streak : Instantiate(streak, streak.transform.parent);
            streaks[i].enabled = false;
        }
        flash.SetActive(false);
        flashLight.enabled = false;
    }

    void OnEnable()
    {
        if (weapon == null) return;
        weapon.Fired += PlayShot;
        weapon.ShotPath += ShowShot;
    }

    void OnDisable()
    {
        if (weapon == null) return;
        weapon.Fired -= PlayShot;
        weapon.ShotPath -= ShowShot;
    }

    void PlayShot()
    {
        gun.transform.position = weapon.ShotOrigin;
        (weapon.Gun != null && !weapon.Gun.shot.IsEmpty ? weapon.Gun.shot : shot).Play(gun);
    }

    void LateUpdate()
    {
        if (!flash.activeSelf || weapon == null) return;
        flash.transform.position = weapon.ShotOrigin;
        flashLight.transform.position = weapon.ShotOrigin + flash.transform.forward * 0.5f;
    }

    void ShowShot(Vector3 from, Vector3 to)
    {
        Vector3 aim = (to - from).normalized;
        if (aim.sqrMagnitude < 0.01f) aim = weapon.transform.forward;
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
