using UnityEngine;

/// <summary>
/// Appears where a bullet lands: blood on zombies, sparks on metal, dust on everything else.
/// Goes in the Impact Prefab slot of Weapon, which places it and removes it.
/// </summary>
public class BulletImpact : MonoBehaviour
{
    [SerializeField] AudioSource source;
    [SerializeField] ParticleSystem dust, sparks, blood;
    [SerializeField] SoundSet zombieHit;
    [SerializeField] SoundSet metalHit;
    [SerializeField] SoundSet groundHit;
    [Tooltip("Things with one of these words in their name count as metal.")]
    [SerializeField] string[] metalWords;

    public static Vector3 LastPoint { get; private set; }
    public static int LastFrame { get; private set; } = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetLast() => LastFrame = -1;

    void Awake()
    {
        LastPoint = transform.position;
        LastFrame = Time.frameCount;

        if (ZombieSounds.LastHitFrame == Time.frameCount)
        {
            blood.Play();
            zombieHit.Play(source);
        }
        else if (HitMetal())
        {
            sparks.Play();
            metalHit.Play(source);
        }
        else
        {
            dust.Play();
            groundHit.Play(source);
        }
    }

    bool HitMetal()
    {
        Vector3 outward = transform.forward;
        if (!Physics.Raycast(transform.position + outward * 0.1f, -outward, out RaycastHit hit, 0.3f, ~0, QueryTriggerInteraction.Ignore))
            return false;
        foreach (string word in metalWords)
            if (hit.collider.name.IndexOf(word, System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
        return false;
    }
}
