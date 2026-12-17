using UnityEngine;

/// <summary>Something you use at home: the stash, the radio, the pickup crate, the workbench or the way out. Needs a collider on the Interactable layer.</summary>
public class HomeStation : MonoBehaviour, IInteractable
{
    public enum Kind { Stash, Buy, Door, Sell, Craft }

    [SerializeField] Kind kind;
    [SerializeField] string prompt = "Open";

    public string GetPrompt() => $"[E] {prompt}";

    public void Interact(Interactor interactor)
    {
        if (SafeHouse.Current != null) SafeHouse.Current.Use(kind);
    }
}
