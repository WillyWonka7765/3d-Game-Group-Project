using UnityEngine;

/// <summary>Something at the evac zone you press E on: the flare, or the helicopter door.</summary>
public class EvacButton : MonoBehaviour, IInteractable
{
    public enum Kind { Flare, Helicopter }

    [SerializeField] EvacHoldout evac;
    [SerializeField] Kind kind;

    public string GetPrompt() => kind == Kind.Flare ? "[E] Light the flare (wakes the dead)" : "[E] Get in";

    public void Interact(Interactor interactor)
    {
        if (kind == Kind.Flare) evac.Call();
        else evac.Board();
    }
}
