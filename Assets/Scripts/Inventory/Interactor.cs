using System;
using UnityEngine;

public interface IInteractable
{
    string GetPrompt();               // e.g. "Pick up Bandage x2"
    void Interact(Interactor interactor);
}

/// <summary>
/// On the player. Finds the nearby interactable you're facing and uses it when E is pressed.
/// </summary>
public class Interactor : MonoBehaviour
{
    [SerializeField] PlayerInputReader input;
    [SerializeField] Transform cameraTransform;
    [SerializeField] float radius = 2.2f;
    [Tooltip("Put pickups and loot containers on an 'Interactable' layer and select it here.")]
    [SerializeField] LayerMask interactMask = ~0;

    public Inventory Inventory;

    public IInteractable Current { get; private set; }
    public event Action<string> PromptChanged; // null/empty = hide prompt

    string lastPrompt;

    void Awake()
    {
        if (cameraTransform == null && Camera.main != null) cameraTransform = Camera.main.transform;
        if (Inventory == null) Inventory = GetComponent<Inventory>();
    }

    void OnEnable()  => input.InteractPressed += Interact;
    void OnDisable() => input.InteractPressed -= Interact;

    void Update()
    {
        Current = FindBest();
        string prompt = Current != null ? Current.GetPrompt() : null;
        if (prompt != lastPrompt)
        {
            lastPrompt = prompt;
            PromptChanged?.Invoke(prompt);
        }
    }

    IInteractable FindBest()
    {
        Vector3 forward = cameraTransform.forward; forward.y = 0f; forward.Normalize();
        IInteractable best = null;
        float bestScore = -0.2f; // must be roughly in front of you

        foreach (Collider col in Physics.OverlapSphere(transform.position, radius, interactMask, QueryTriggerInteraction.Collide))
        {
            IInteractable candidate = col.GetComponentInParent<IInteractable>();
            if (candidate == null) continue;

            Vector3 to = col.bounds.center - transform.position; to.y = 0f;
            float score = to.sqrMagnitude < 0.01f ? 1f : Vector3.Dot(forward, to.normalized);
            if (score > bestScore)
            {
                bestScore = score;
                best = candidate;
            }
        }
        return best;
    }

    void Interact()
    {
        // Unity objects can be destroyed between frames
        if (Current is UnityEngine.Object obj && obj == null) return;
        Current?.Interact(this);
    }
}
