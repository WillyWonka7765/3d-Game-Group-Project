using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// The way out of a raid. Light the flare, stay near the pad while zombies cross the bridge,
/// then get in the helicopter. Works from outside: no other script has to know about it.
/// </summary>
[DefaultExecutionOrder(200)] // after EnemyAI, which changes its own speed
public class EvacHoldout : MonoBehaviour
{
    public enum Phase { Waiting, Holding, Landed, Boarding, Escaped, Failed }

    [Serializable]
    public class Wave
    {
        [Tooltip("Seconds after the flare.")]
        public float time;
        public GameObject zombie;
        public int count = 1;
        public Transform from;
        [Tooltip("How fast it runs at you. Use the Chase Speed of that zombie.")]
        public float speed = 3.4f;
    }

    [Header("Rules")]
    [SerializeField] float holdTime = 45f;
    [Tooltip("The clock only runs while you are this close to this object.")]
    [SerializeField] float holdRadius = 12f;
    [Tooltip("Standing higher than this above the pad pauses the clock.")]
    [SerializeField] float maxHeight = 1.3f;
    [Tooltip("Half width and half length of the spot that has to stay clear for the helicopter.")]
    [SerializeField] Vector2 landingSpot = new Vector2(2.6f, 6.5f);

    [Header("Zombies")]
    [SerializeField] Wave[] waves;
    [Tooltip("No more appear while this many are alive on the whole map.")]
    [SerializeField] int maxAlive = 16;
    [Tooltip("If you leave the pad and drag it out, this wave keeps repeating.")]
    [SerializeField] Wave extraWave;
    [SerializeField] float extraEvery = 8f;
    [Tooltip("One last rush, sent the moment the helicopter lands.")]
    [SerializeField] Wave lastRush;
    [Tooltip("When the flare goes up, zombies you can't see and further than this are removed to make room.")]
    [SerializeField] float clearDistance = 25f;
    [Tooltip("Ambush spawners this close are switched off, so the fight starts with the flare.")]
    [SerializeField] float quietRadius = 30f;

    [Header("Parts")]
    [SerializeField] EvacHelicopter helicopter;
    [SerializeField] EvacScreen screen;
    [SerializeField] GameObject flareButton;
    [SerializeField] GameObject doorButton;
    [Tooltip("Switched on by the flare: flare, smoke, red lights.")]
    [SerializeField] GameObject alarmEffects;
    [Tooltip("Switched on when the helicopter lands: green lights and boarding steps.")]
    [SerializeField] GameObject readyLight;
    [SerializeField] Light[] flashingLights;
    [SerializeField] AudioSource alarm;
    [Tooltip("The parked helicopter and its lights, hidden when the raid starts so the pad is empty.")]
    [SerializeField] GameObject[] hideAtStart;

    public Phase State { get; private set; } = Phase.Waiting;
    public float TimeLeft => Mathf.Max(0f, holdTime - clock);

    class Runner { public EnemyAI ai; public NavMeshAgent agent; public Health health; public Animator animator; public float speed; }

    readonly List<Runner> runners = new List<Runner>();
    Transform player;
    Health playerHealth;
    Camera cam;
    float clock, waveClock, nextNoise, nextExtra, startedAt, flashBrightness;
    int nextWave, kills;

    void Start()
    {
        GameObject found = GameObject.FindGameObjectWithTag("Player");
        if (found == null) { enabled = false; return; }
        player = found.transform;
        playerHealth = found.GetComponent<Health>();
        cam = Camera.main;
        startedAt = Time.time;
        playerHealth.Died += OnPlayerDied;
        ZombieSounds.HitByPlayer += OnZombieHit;

        foreach (FixedEnemySpawner ambush in FindObjectsByType<FixedEnemySpawner>(FindObjectsInactive.Exclude))
            if (Vector3.Distance(ambush.transform.position, transform.position) < quietRadius)
                ambush.gameObject.SetActive(false);

        if (flashingLights.Length > 0) flashBrightness = flashingLights[0].intensity;
        doorButton.SetActive(false);
        alarmEffects.SetActive(false);
        readyLight.SetActive(false);
        helicopter.Hide();
        foreach (GameObject parked in hideAtStart) if (parked != null) parked.SetActive(false);
    }

    void OnDestroy()
    {
        if (playerHealth != null) playerHealth.Died -= OnPlayerDied;
        ZombieSounds.HitByPlayer -= OnZombieHit;
    }

    void OnZombieHit(bool killed) { if (killed) kills++; }

    /// <summary>The player lit the flare.</summary>
    public void Call()
    {
        if (State != Phase.Waiting || playerHealth.IsDead) return;
        State = Phase.Holding;

        flareButton.SetActive(false);
        alarmEffects.SetActive(true);
        alarm.Play();
        MakeRoom();
        screen.ShowHold();
    }

    void MakeRoom()
    {
        foreach (EnemySpawner s in FindObjectsByType<EnemySpawner>(FindObjectsInactive.Exclude)) s.gameObject.SetActive(false);
        foreach (FixedEnemySpawner s in FindObjectsByType<FixedEnemySpawner>(FindObjectsInactive.Exclude)) s.gameObject.SetActive(false);

        foreach (EnemyAI zombie in FindObjectsByType<EnemyAI>(FindObjectsInactive.Exclude))
        {
            Vector3 view = cam.WorldToViewportPoint(zombie.transform.position);
            bool onScreen = view.z > 0f && view.x > -0.1f && view.x < 1.1f && view.y > -0.1f && view.y < 1.1f;
            if (!onScreen && Vector3.Distance(zombie.transform.position, player.position) > clearDistance)
                Destroy(zombie.gameObject);
        }
    }

    void Update()
    {
        if (State != Phase.Holding && State != Phase.Landed) return;

        waveClock += Time.deltaTime;
        if (State == Phase.Holding) SendWaves();
        CallZombies();
        Flash();

        if (State == Phase.Landed) return;

        string problem = WhyPaused();
        if (problem == null) clock += Time.deltaTime;
        helicopter.Approach(TimeLeft, problem != null);
        screen.UpdateHold(TimeLeft, problem, helicopter.Visible);
        alarm.pitch = TimeLeft < 10f ? 1.15f : 1f;

        if (clock >= holdTime) Land();
    }

    /// <summary>Null while the clock may run, otherwise what to tell the player.</summary>
    string WhyPaused()
    {
        Vector3 offset = player.position - transform.position;
        if (new Vector2(offset.x, offset.z).magnitude > holdRadius) return "RETURN TO THE PAD";
        if (offset.y > maxHeight) return "GET DOWN";
        return InLandingSpot(player.position) ? "CLEAR THE LANDING SPOT" : null;
    }

    bool InLandingSpot(Vector3 position)
    {
        Vector3 local = helicopter.LandingPoint.InverseTransformPoint(position);
        return Mathf.Abs(local.x) < landingSpot.x && Mathf.Abs(local.z) < landingSpot.y;
    }

    void SendWaves()
    {
        while (nextWave < waves.Length && waveClock >= waves[nextWave].time)
        {
            StartCoroutine(Send(waves[nextWave++]));
            nextExtra = waveClock + extraEvery + 4f;
        }
        if (nextWave >= waves.Length && waveClock >= nextExtra)
        {
            nextExtra = waveClock + extraEvery;
            StartCoroutine(Send(extraWave));
        }
    }

    IEnumerator Send(Wave wave)
    {
        for (int i = 0; i < wave.count; i++)
        {
            while (ZombieBody.Alive >= maxAlive) yield return new WaitForSeconds(0.5f);
            if (State != Phase.Holding && State != Phase.Landed) yield break;

            Vector2 spread = UnityEngine.Random.insideUnitCircle * 3f;
            Vector3 spot = wave.from.position + new Vector3(spread.x, 0f, spread.y);
            if (NavMesh.SamplePosition(spot, out NavMeshHit hit, 6f, NavMesh.AllAreas)) spot = hit.position;

            float feet = wave.zombie.GetComponent<NavMeshAgent>().baseOffset;
            Vector3 toPad = transform.position - spot; toPad.y = 0f;
            GameObject made = Instantiate(wave.zombie, spot + Vector3.up * feet, Quaternion.LookRotation(toPad));
            runners.Add(Track(made.GetComponent<EnemyAI>(), wave.speed));
            yield return new WaitForSeconds(0.6f);
        }
    }

    static Runner Track(EnemyAI ai, float speed) => new Runner
    {
        ai = ai, speed = speed,
        agent = ai.GetComponent<NavMeshAgent>(),
        health = ai.GetComponent<Health>(),
        animator = ai.GetComponentInChildren<Animator>()
    };

    // Zombies stroll toward a noise and soon give up. So keep telling them where you are, and keep ours running.
    void CallZombies()
    {
        if (Time.time >= nextNoise)
        {
            nextNoise = Time.time + 1f;
            NoiseSystem.Emit(player.position, 90f, gameObject);
        }
        foreach (Runner r in runners)
            if (r.ai != null && !r.health.IsDead) r.agent.speed = r.speed;
    }

    void Flash()
    {
        float beat = Mathf.Pow(Mathf.Abs(Mathf.Sin(Time.time * (TimeLeft < 10f ? 5f : 2.5f))), 3f);
        foreach (Light l in flashingLights) l.intensity = flashBrightness * beat;
    }

    void Land()
    {
        State = Phase.Landed;
        if (InLandingSpot(player.position)) MovePlayerAside();
        helicopter.Touchdown();
        alarm.Stop();
        doorButton.SetActive(true);
        readyLight.SetActive(true);
        foreach (Light l in flashingLights) l.enabled = false;
        screen.ShowGetIn();
        StartCoroutine(Send(lastRush));
    }

    void MovePlayerAside()
    {
        Transform spot = helicopter.LandingPoint;
        float side = spot.InverseTransformPoint(player.position).x < 0f ? -1f : 1f;
        CharacterController body = player.GetComponent<CharacterController>();
        body.enabled = false;
        Vector3 local = spot.InverseTransformPoint(player.position);
        player.position = spot.TransformPoint(new Vector3(side * (landingSpot.x + 0.8f), local.y, local.z));
        body.enabled = true;
    }

    /// <summary>The player pressed E at the door. From here on nothing can hurt them.</summary>
    public void Board()
    {
        if (State != Phase.Landed || playerHealth.IsDead) return;
        State = Phase.Boarding;
        doorButton.SetActive(false);

        // Winning switches the death screen off, so both can never show
        foreach (RaidDeathScreen death in FindObjectsByType<RaidDeathScreen>(FindObjectsInactive.Include)) death.enabled = false;

        Inventory bag = player.GetComponent<Inventory>();
        int items = 0;
        foreach (ItemStack s in bag.Slots) if (!s.IsEmpty) items += s.amount;
        // Boarding is the one-way transition to safety, even during the departure cutscene.
        int value = bag.TotalValue();
        RaidProgress.Deposit(value);
        screen.SetResults(items, value, Time.time - startedAt, kills, Mathf.CeilToInt(playerHealth.Current));

        StartCoroutine(Leave());
    }

    IEnumerator Leave()
    {
        screen.HideHold();

        Animator model = player.GetComponentInChildren<Animator>();
        Vector3 feet = player.position;
        model.gameObject.SetActive(false);
        GameObject actor = Instantiate(model.gameObject, model.transform.position, model.transform.rotation);
        foreach (MonoBehaviour script in actor.GetComponentsInChildren<MonoBehaviour>(true)) Destroy(script);
        yield return null; // the scripts are gone before the copy wakes up

        player.GetComponent<PlayerInputReader>().SetGameplayEnabled(false);
        Cursor.visible = false;
        if (cam.TryGetComponent(out ThirdPersonCamera orbit)) orbit.enabled = false;
        player.gameObject.SetActive(false);
        actor.SetActive(true);
        actor.GetComponent<Animator>().applyRootMotion = false;

        // The zombies run for the helicopter but there is nobody left to bite
        runners.Clear();
        foreach (EnemyAI ai in FindObjectsByType<EnemyAI>(FindObjectsInactive.Exclude))
        {
            Runner r = Track(ai, 3.6f);
            if (r.health.IsDead) continue;
            ai.enabled = false;
            r.agent.isStopped = false;
            r.agent.speed = r.speed;
            r.agent.SetDestination(helicopter.LandingPoint.position);
            runners.Add(r);
        }
        StartCoroutine(AnimateRunners());

        yield return helicopter.TakeOff(actor.GetComponent<Animator>(), feet, cam, screen);

        State = Phase.Escaped;
        screen.ShowWin();
    }

    IEnumerator AnimateRunners()
    {
        while (true)
        {
            foreach (Runner r in runners)
                if (r.animator != null && r.agent.enabled) r.animator.SetFloat("Speed", r.agent.velocity.magnitude);
            yield return null;
        }
    }

    void OnPlayerDied()
    {
        if (State == Phase.Boarding || State == Phase.Escaped) return; // already safe
        if (State == Phase.Holding || State == Phase.Landed)
        {
            alarm.Stop();
            helicopter.Silence();
            screen.ShowNearMiss(TimeLeft);
        }
        State = Phase.Failed;
        StopAllCoroutines();
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(transform.position, holdRadius);
        if (helicopter == null || helicopter.LandingPoint == null) return;
        Gizmos.color = Color.red;
        Gizmos.matrix = helicopter.LandingPoint.localToWorldMatrix;
        Gizmos.DrawWireCube(Vector3.up, new Vector3(landingSpot.x * 2f, 2f, landingSpot.y * 2f));
    }
}
