using UnityEngine;

/// <summary>On an item lying in the world: sits it on the ground instead of leaving it floating where it was dropped.</summary>
public class LootDrop : MonoBehaviour
{
    void Start()
    {
        Vector3 from = transform.position + Vector3.up * 0.4f;
        float nearest = float.MaxValue;
        foreach (RaycastHit hit in Physics.RaycastAll(from, Vector3.down, 6f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (hit.distance >= nearest || hit.transform.IsChildOf(transform)) continue;
            if (hit.collider.GetComponentInParent<Health>() != null) continue; // not on top of someone's head
            nearest = hit.distance;
        }
        if (nearest < float.MaxValue) transform.position = from + Vector3.down * nearest;
        transform.Rotate(0f, Random.Range(0f, 360f), 0f);
    }
}
