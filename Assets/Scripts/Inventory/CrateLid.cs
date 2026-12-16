using System.Collections;
using UnityEngine;

/// <summary>Swings a loot crate's lid open the first time the player searches it (E).</summary>
[RequireComponent(typeof(LootContainer))]
public class CrateLid : MonoBehaviour
{
    [SerializeField] Transform lid;
    [SerializeField] float openAngle = 105f;
    [SerializeField] float openTime = 0.7f;

    public bool IsOpen { get; private set; }

    LootContainer container;
    Interactor player;
    PlayerInputReader input;

    void Start()
    {
        container = GetComponent<LootContainer>();
        player = FindAnyObjectByType<Interactor>();
        if (player == null) return;
        input = player.GetComponent<PlayerInputReader>();
        if (input != null) input.InteractPressed += OnInteract;
    }

    void OnDestroy()
    {
        if (input != null) input.InteractPressed -= OnInteract;
    }

    void OnInteract()
    {
        if (IsOpen || !ReferenceEquals(player.Current, container)) return;
        IsOpen = true;
        StartCoroutine(Open());
    }

    IEnumerator Open()
    {
        Quaternion closed = lid.localRotation;
        for (float t = 0f; t < 1f; t += Time.deltaTime / openTime)
        {
            // Ease out, going slightly past the end and settling back
            float u = t - 1f;
            float swing = 1f + 2.2f * u * u * u + 1.2f * u * u;
            lid.localRotation = closed * Quaternion.Euler(-openAngle * swing, 0f, 0f);
            yield return null;
        }
        lid.localRotation = closed * Quaternion.Euler(-openAngle, 0f, 0f);
    }
}
