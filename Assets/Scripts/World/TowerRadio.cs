using UnityEngine;

/// <summary>The radio in the hut. With the generator running, it calls in one supply crate per raid.</summary>
public class TowerRadio : SlowTask
{
    [SerializeField] Generator power;
    [SerializeField] SupplyDrop drop;
    [SerializeField] float callTime = 5f;

    bool called;

    public override string GetPrompt()
    {
        if (called) return "Nobody else is answering";
        if (!power.Running) return "Radio has no power\n<size=85%>Fuel the generator outside.</size>";
        return Working ? $"Calling for supplies  {Mathf.FloorToInt(Progress * 100f)}%" : "[E] Call for supplies";
    }

    public override void Interact(Interactor player)
    {
        if (!called && power.Running) Begin(player, callTime, 15f);
    }

    protected override void Finish(Interactor player)
    {
        called = true;
        drop.Launch();
    }
}
