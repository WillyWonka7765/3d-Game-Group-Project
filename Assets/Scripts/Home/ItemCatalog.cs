using System.Collections.Generic;
using UnityEngine;

/// <summary>Every item that can be saved. Lives in Resources as "ItemCatalog". Add new items here or they can't be kept between raids.</summary>
[CreateAssetMenu(menuName = "Extraction/Item Catalog", fileName = "ItemCatalog")]
public class ItemCatalog : ScriptableObject
{
    [SerializeField] List<ItemData> items = new List<ItemData>();

    static ItemCatalog loaded;

    public static ItemData Find(string assetName)
    {
        if (loaded == null) loaded = Resources.Load<ItemCatalog>("ItemCatalog");
        return loaded == null ? null : loaded.items.Find(i => i != null && i.name == assetName);
    }
}
