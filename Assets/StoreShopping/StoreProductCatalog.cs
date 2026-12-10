using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "FreshCart/Product Catalog")]
public sealed class StoreProductCatalog : ScriptableObject
{
    [Serializable]
    public sealed class Entry
    {
        public Material material;
        public string title;
        [Min(1)] public int priceCents = 100;
        public bool shoppingList;
    }
    [SerializeField] private Entry[] entries;
    private Dictionary<Material, Entry> byMaterial;
    public Entry[] Entries => entries;
    public Entry Find(Material material)
    {
        if (byMaterial == null)
        {
            byMaterial = new Dictionary<Material, Entry>();
            if (entries != null) foreach (var entry in entries)
                if (entry.material != null) byMaterial[entry.material] = entry;
        }
        return material != null && byMaterial.TryGetValue(material, out var value) ? value : null;
    }
    private void OnEnable() => byMaterial = null;
    private void OnValidate() => byMaterial = null;
}
