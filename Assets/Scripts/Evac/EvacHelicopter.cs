using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// The rescue helicopter: flies in as the evac clock runs down, lands, and takes the player away.
/// EvacHoldout tells it how much time is left.
/// </summary>
public class EvacHelicopter : MonoBehaviour
{
    [SerializeField] Transform landingPoint;
    [SerializeField] GameObject body;
    [SerializeField] Transform mainRotor;
    [SerializeField] Transform tailRotor;
    [SerializeField] Collider[] solidWhenLanded;

    [Header("Flying in")]
    [Tooltip("Heard when this many seconds are left.")]
    [SerializeField] float heardAt = 30f;
    [Tooltip("Seen when this many seconds are left.")]
    [SerializeField] float seenAt = 17f;
    [Tooltip("Where it comes from, measured from the landing point.")]
    [SerializeField] Vector3 comesFrom = new Vector3(-95f, 38f, -95f);
    [SerializeField] float hoverHeight = 15f;

    [Header("Light, dust and sound")]
    [SerializeField] Light searchlight;
    [SerializeField] Transform searchTarget;
    [SerializeField] ParticleSystem dust;
    [SerializeField] AudioSource rotorSound;
    [SerializeField] float loudness = 0.8f;

    public Transform LandingPoint => landingPoint;
    public bool Visible => body.activeSelf;
    // For RaidIntro, which flies a copy of it
    public GameObject Body => body;
    public Light Searchlight => searchlight;
    public ParticleSystem Dust => dust;
    public AudioSource RotorSound => rotorSound;

    bool skip;

    void Update()
    {
        if (!Visible) return;
        mainRotor.Rotate(0f, 1300f * Time.deltaTime, 0f, Space.Self);
        tailRotor.Rotate(1900f * Time.deltaTime, 0f, 0f, Space.Self);
    }

    public void Hide()
    {
        body.SetActive(false);
        SetSolid(false);
    }

    void SetSolid(bool solid) { foreach (Collider c in solidWhenLanded) c.enabled = solid; }

    public void Approach(float timeLeft)
    {
        if (timeLeft > heardAt) return;
        if (!rotorSound.isPlaying) { rotorSound.volume = 0f; rotorSound.Play(); }
        float near = 1f - timeLeft / heardAt;
        rotorSound.volume = Mathf.MoveTowards(rotorSound.volume, loudness * near * near, Time.deltaTime);

        if (timeLeft > seenAt) { transform.position = landingPoint.position + comesFrom; return; }
        if (!Visible) body.SetActive(true);

        float p = 1f - timeLeft / seenAt;
        transform.position = PathPoint(p);

        // Face where it is going, then swing round to its parking angle over the pad
        Vector3 ahead = -comesFrom; ahead.y = 0f;
        Quaternion flying = Quaternion.LookRotation(ahead) * Quaternion.Euler(Mathf.Lerp(14f, -6f, Mathf.InverseLerp(0.2f, 0.65f, p)), 0f, 0f);
        transform.rotation = Quaternion.Slerp(flying, landingPoint.rotation, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.6f, 0.86f, p)));

        AimSearchlight(p);
        if (p > 0.66f && !dust.isPlaying) dust.Play();
    }

    /// <summary>0 = far away, 1 = on the ground. The last quarter is straight down.</summary>
    Vector3 PathPoint(float p)
    {
        Vector3 end = landingPoint.position, hover = end + Vector3.up * hoverHeight;
        float fly = Mathf.Clamp01(p / 0.72f);
        fly = 1f - (1f - fly) * (1f - fly); // fast, then slowing down
        Vector3 a = Vector3.Lerp(end + comesFrom, hover + comesFrom * 0.25f, fly);
        Vector3 at = Vector3.Lerp(a, hover, fly * fly);
        return Vector3.Lerp(at, end, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.72f, 1f, p)));
    }

    void AimSearchlight(float p)
    {
        // Sweeps along the bridge, then points down at the landing spot
        Vector3 sweep = searchTarget.position + searchTarget.forward * Mathf.Sin(Time.time * 0.9f) * 12f;
        Vector3 target = Vector3.Lerp(sweep, landingPoint.position, Mathf.InverseLerp(0.7f, 0.85f, p));
        Vector3 to = target - searchlight.transform.position;
        if (to.sqrMagnitude > 1f) searchlight.transform.rotation = Quaternion.LookRotation(to);
        searchlight.gameObject.SetActive(p < 0.93f);
    }

    public void Touchdown()
    {
        if (!Visible) body.SetActive(true);
        transform.SetPositionAndRotation(landingPoint.position, landingPoint.rotation);
        searchlight.gameObject.SetActive(false);
        SetSolid(true);
        Physics.SyncTransforms();
    }

    public void Silence()
    {
        rotorSound.Stop();
        dust.Stop();
    }

    /// <summary>The escape scene: the survivor runs to the door and climbs in, then the helicopter lifts off. Space skips it.</summary>
    public IEnumerator TakeOff(Animator actor, Vector3 feet, Camera cam, EvacScreen screen)
    {
        Transform pad = landingPoint;
        float side = pad.InverseTransformPoint(feet).x < 0f ? -1f : 1f;
        Vector3 door = pad.TransformPoint(new Vector3(side * 2.7f, 0f, 0.1f));
        Vector3 inside = pad.TransformPoint(new Vector3(side * 0.9f, 1f, 0.1f));
        door.y = feet.y;

        // Start the run no further than a few steps away, whichever side of the helicopter they were on
        Vector3 start = pad.TransformPoint(new Vector3(side * 6.5f, 0f, 2.6f));
        start.y = feet.y;
        if (Vector3.Distance(feet, door) < 5f) start = Vector3.Lerp(start, feet, 0.5f);

        // Shot 1: outside the open door
        cam.fieldOfView = 50f;
        Vector3 eye = pad.TransformPoint(new Vector3(side * 8.5f, 1.7f, -3.5f));
        cam.transform.position = eye;

        Transform body3D = actor.transform;
        Vector3 modelOffset = new Vector3(0f, body3D.position.y - feet.y, 0f);
        actor.SetBool("Grounded", true);
        yield return Move(1.25f, t =>
        {
            actor.SetFloat("Speed", 6f);
            Vector3 at = Vector3.Lerp(start, door, t);
            body3D.SetPositionAndRotation(at + modelOffset, Quaternion.LookRotation(door - start));
            Look(cam, Vector3.Lerp(at + Vector3.up, pad.position + Vector3.up * 1.8f, 0.45f));
        });
        yield return Move(0.45f, t =>
        {
            actor.SetFloat("Speed", 3f);
            Vector3 at = Vector3.Lerp(door, inside, t) + Vector3.up * Mathf.Sin(t * Mathf.PI) * 0.35f;
            Vector3 into = inside - door; into.y = 0f;
            body3D.SetPositionAndRotation(at + modelOffset, Quaternion.LookRotation(into));
            Look(cam, Vector3.Lerp(at + Vector3.up, pad.position + Vector3.up * 1.8f, 0.45f));
        });

        actor.SetFloat("Speed", 0f);
        body3D.SetParent(transform, true);
        body3D.localRotation = Quaternion.LookRotation(Vector3.right * side); // looking back out of the door
        SetSolid(false);

        // Shot 2: from the ground, as it lifts off
        Vector3 up = pad.position + Vector3.up * 9f;
        yield return Move(2.2f, t =>
        {
            transform.position = Vector3.Lerp(pad.position, up, t * t);
            transform.rotation = pad.rotation * Quaternion.Euler(4f * t, 12f * t, side * -3f * t);
            cam.transform.position = eye + Vector3.up * t * 0.6f;
            Look(cam, Vector3.Lerp(pad.position + Vector3.up * 1.8f, transform.position + Vector3.up, 0.75f));
        });

        // Shot 3: flying beside it, looking back down at the pad
        Quaternion from = transform.rotation;
        Vector3 away = transform.forward; away.y = 0f; away.Normalize();
        dust.Stop();
        yield return Move(3.4f, t =>
        {
            transform.position = up + Vector3.up * (6f * t + 16f * t * t) + away * 26f * t * t;
            transform.rotation = Quaternion.Slerp(from, Quaternion.LookRotation(away) * Quaternion.Euler(13f, 0f, 0f), t);
            cam.transform.position = transform.position + away * 7f + Vector3.up * 5.5f + Vector3.Cross(Vector3.up, away) * side * 8f;
            Look(cam, Vector3.Lerp(transform.position, pad.position, 0.3f));
            screen.Fade(Mathf.InverseLerp(0.7f, 1f, t));
            rotorSound.volume = loudness * (1f - 0.8f * Mathf.InverseLerp(0.7f, 1f, t));
        });
        rotorSound.Stop();
    }

    static void Look(Camera cam, Vector3 at) => cam.transform.rotation = Quaternion.LookRotation(at - cam.transform.position);

    IEnumerator Move(float seconds, System.Action<float> step)
    {
        for (float t = 0f; t < seconds && !skip; t += Time.deltaTime)
        {
            step(t / seconds);
            yield return null;
            Keyboard keys = Keyboard.current;
            if (keys != null && keys.spaceKey.wasPressedThisFrame) skip = true;
        }
        step(1f);
    }
}
