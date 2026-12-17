using UnityEngine;

/// <summary>
/// Something that takes a few seconds: press E and stand still. Moving, aiming, firing or getting hit stops it.
/// Zombies hear it. Locks, the generator and the radio are all built on this.
/// </summary>
public abstract class SlowTask : MonoBehaviour, IInteractable
{
    [Header("Sound of the work")]
    [SerializeField] protected AudioSource voice;
    [SerializeField] AudioClip[] workSounds;
    [SerializeField] float soundEvery = 0.9f;

    Interactor worker;
    PlayerInputReader input;
    Health health;
    Vector3 startedAt;
    float length, done, noise, nextSound;

    public bool Working => worker != null;
    /// <summary>0-1 for the work going on now.</summary>
    protected float Progress => length <= 0f ? 0f : Mathf.Clamp01(done / length);

    public abstract string GetPrompt();
    public abstract void Interact(Interactor player);
    protected virtual bool FacedBy(Interactor player) => ReferenceEquals(player.Current, this);
    protected abstract void Finish(Interactor player);

    protected void Begin(Interactor player, float seconds, float noiseRadius)
    {
        if (Working) return;
        worker = player;
        input = player.GetComponent<PlayerInputReader>();
        health = player.GetComponent<Health>();
        if (health != null) health.Damaged += OnHurt;
        startedAt = player.transform.position;
        length = seconds;
        noise = noiseRadius;
        done = nextSound = 0f;
    }

    protected virtual void Update()
    {
        if (!Working) return;
        if (!worker.isActiveAndEnabled || !FacedBy(worker) || input == null || !input.GameplayEnabled
            || input.FireHeld || input.AimHeld || (worker.transform.position - startedAt).sqrMagnitude > 0.35f * 0.35f)
        {
            Stop();
            return;
        }

        done += Time.deltaTime;
        if (done >= nextSound)
        {
            nextSound = done + soundEvery;
            if (workSounds.Length > 0) Play(workSounds[Random.Range(0, workSounds.Length)], 0.8f);
            if (noise > 0f) NoiseSystem.Emit(transform.position, noise, worker.gameObject);
        }
        if (done < length) return;
        Interactor player = worker;
        Stop();
        Finish(player);
    }

    protected void Play(AudioClip clip, float volume = 1f)
    {
        if (voice != null && clip != null) voice.PlayOneShot(clip, volume);
    }

    void OnHurt(GameObject source) => Stop();
    protected virtual void OnDisable() => Stop();

    void Stop()
    {
        if (health != null) health.Damaged -= OnHurt;
        worker = null;
        health = null;
    }
}
