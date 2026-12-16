using System;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// A zombie's voice and gunshots. Sits on the model next to ZombieBody,
/// because AttackHit and Shoot are called by the animation clips.
/// </summary>
public class ZombieSounds : MonoBehaviour
{
    [SerializeField] AudioSource voice;
    [SerializeField] AudioSource gun;
    [Tooltip("Higher for small zombies, lower for big ones.")]
    [SerializeField] float voicePitch = 1f;
    [SerializeField] SoundSet groan;
    [SerializeField] SoundSet attack;
    [SerializeField] SoundSet die;
    [SerializeField] SoundSet shot;
    [SerializeField] Vector2 groanEvery = new Vector2(6f, 14f);
    [Tooltip("Moving faster than this means it is chasing. Every zombie searches slower and chases faster.")]
    [SerializeField] float chaseSpeedAbove = 2.1f;

    /// <summary>The player shot a zombie. True if that killed it.</summary>
    public static event Action<bool> HitByPlayer;
    public static int LastHitFrame { get; private set; } = -1;

    static float nextGroanAnywhere; // so a crowd doesn't all groan at once

    Health health;
    NavMeshAgent agent;
    float nextGroan, nextShout, nextSpot;
    bool chasing;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetShared()
    {
        HitByPlayer = null;
        LastHitFrame = -1;
        nextGroanAnywhere = 0f;
    }

    void Awake()
    {
        health = GetComponentInParent<Health>();
        agent = GetComponentInParent<NavMeshAgent>();
    }

    void OnEnable()
    {
        health.Damaged += OnDamaged;
        health.Died += OnDied;
        nextGroan = Time.time + UnityEngine.Random.Range(1f, groanEvery.y);
    }

    void OnDisable()
    {
        health.Damaged -= OnDamaged;
        health.Died -= OnDied;
    }

    void Update()
    {
        if (health.IsDead) return;

        bool nowChasing = agent.enabled && agent.hasPath && agent.speed > chaseSpeedAbove;
        if (nowChasing && !chasing && Time.time >= nextSpot)
        {
            nextSpot = Time.time + 8f; // not again every time you step out of reach
            Shout();
        }
        chasing = nowChasing;

        if (Time.time < nextGroan || Time.time < nextGroanAnywhere) return;
        nextGroan = Time.time + UnityEngine.Random.Range(groanEvery.x, groanEvery.y) * (chasing ? 0.5f : 1f);
        nextGroanAnywhere = Time.time + 0.7f;
        groan.Play(voice, 1f, voicePitch);
    }

    void Shout()
    {
        if (Time.time < nextShout) return;
        nextShout = Time.time + 1f;
        nextGroan = Time.time + UnityEngine.Random.Range(2.5f, 5f);
        attack.Play(voice, 1f, voicePitch);
    }

    /// <summary>Called by the claw animations when the swing lands.</summary>
    public void AttackHit()
    {
        if (!health.IsDead) Shout();
    }

    /// <summary>Called by the shooting animations for every shot.</summary>
    public void Shoot()
    {
        if (!health.IsDead && gun != null) shot.Play(gun);
    }

    void OnDamaged(GameObject source)
    {
        if (source == null || !source.CompareTag("Player")) return;
        LastHitFrame = Time.frameCount;
        HitByPlayer?.Invoke(health.Current <= 0f);
    }

    void OnDied()
    {
        voice.Stop();
        die.Play(voice, 1f, voicePitch);
    }
}
