using UnityEngine;

/// <summary>The radio tower generator. Pour in a fuel can and it runs for the rest of the raid: lights, radio, and a lot of noise.</summary>
public class Generator : SlowTask
{
    [SerializeField] ItemData fuel;
    [SerializeField] float pourTime = 4f;
    [SerializeField] string hint = "Look around the gas station.";
    [SerializeField] GameObject[] switchOn;
    [SerializeField] AudioSource engine;
    [Tooltip("How far zombies hear the engine.")]
    [SerializeField] float noiseRadius = 30f;
    [SerializeField] float noiseEvery = 9f;

    public bool Running { get; private set; }
    float nextNoise;

    void Awake()
    {
        foreach (GameObject o in switchOn) if (o != null) o.SetActive(false);
    }

    public override string GetPrompt()
    {
        if (Running) return "Generator is running";
        if (Working) return $"Pouring fuel  {Mathf.FloorToInt(Progress * 100f)}%";
        return $"[E] Fuel the generator\n<size=85%>Needs a {fuel.rarity.Paint(fuel.displayName)}. {hint}</size>";
    }

    public override void Interact(Interactor player)
    {
        if (Running || Working) return;
        if (player.Inventory.Count(fuel) == 0) { Notice.Show($"You need a {fuel.displayName}. {hint}"); return; }
        Begin(player, pourTime, 8f);
    }

    protected override void Finish(Interactor player)
    {
        if (player.Inventory.Remove(fuel, 1) == 0) return;
        Running = true;
        foreach (GameObject o in switchOn) if (o != null) o.SetActive(true);
        if (engine != null) engine.Play();
        Notice.Show("The tower has power. Use the radio in the hut.");
    }

    protected override void Update()
    {
        base.Update();
        if (!Running || Time.time < nextNoise) return;
        nextNoise = Time.time + noiseEvery;
        NoiseSystem.Emit(transform.position, noiseRadius, gameObject);
    }
}
