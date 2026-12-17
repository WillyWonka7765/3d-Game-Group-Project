using System;
using UnityEngine;

/// <summary>Puts each key in one of a few hiding places at the start of a raid, so it can always be found but never in the same spot.</summary>
public class KeyPlacer : MonoBehaviour
{
    [Serializable]
    public struct Hidden
    {
        public ItemData item;
        public Transform[] places;
    }

    [SerializeField] Hidden[] items;

    void Start()
    {
        foreach (Hidden h in items)
        {
            if (h.item == null || h.places.Length == 0) continue;
            Transform place = h.places[UnityEngine.Random.Range(0, h.places.Length)];
            ItemPickup.Spawn(h.item, 1, place.position);
        }
    }
}
