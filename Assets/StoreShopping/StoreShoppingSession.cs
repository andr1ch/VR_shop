using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

public sealed class StoreShoppingSession : MonoBehaviour
{
    public static StoreShoppingSession Current { get; private set; }
    [SerializeField] private StoreProductCatalog catalog;
    [SerializeField] private Text shoppingText;
    [SerializeField] private StoreBasket[] baskets;
    [SerializeField, Range(1, 10)] private int requestedItems = 5;
    private readonly List<StoreProductCatalog.Entry> selected = new();
    private readonly List<StoreProduct> products = new();
    private readonly Dictionary<StoreProductCatalog.Entry, int> collected = new();
    private readonly StringBuilder text = new(512);
    public int RequestedCount => selected.Count;
    public bool IsComplete { get; private set; }
    public StoreProductCatalog Catalog => catalog;
    public IReadOnlyList<StoreProductCatalog.Entry> Requested => selected;
    private void Awake() => Current = this;
    private void Start()
    {
        if (baskets == null || baskets.Length == 0) baskets = FindObjectsByType<StoreBasket>(FindObjectsSortMode.None);
        foreach (var basket in baskets) basket.ContentsChanged += Refresh;
        NewList();
    }
    public void NewList()
    {
        var available = new List<StoreProductCatalog.Entry>();
        // Only categories actually stocked in the current scene are offered.
        var stocked = new HashSet<StoreProductCatalog.Entry>();
        foreach (var product in FindObjectsByType<StoreProduct>(FindObjectsSortMode.None))
        {
            var entry = catalog.Find(product.ProductMaterial);
            if (entry != null) stocked.Add(entry);
        }
        foreach (var entry in catalog.Entries)
            if (entry.shoppingList && stocked.Contains(entry)) available.Add(entry);
        for (int i = available.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (available[i], available[j]) = (available[j], available[i]);
        }
        selected.Clear();
        for (int i = 0; i < Mathf.Min(requestedItems, available.Count); i++) selected.Add(available[i]);
        Refresh();
    }
    public int PriceOf(StoreProduct product)
    {
        var entry = catalog.Find(product.ProductMaterial);
        return entry != null ? entry.priceCents : 100;
    }
    public void Refresh()
    {
        collected.Clear();
        foreach (var basket in baskets)
        {
            if (basket == null) continue;
            basket.CopyProducts(products);
            foreach (var product in products)
            {
                var entry = catalog.Find(product.ProductMaterial);
                if (entry == null) continue;
                collected.TryGetValue(entry, out int count);
                collected[entry] = count + 1;
            }
        }
        text.Clear();
        text.Append("СПИСОК ПОКУПОК\n\n");
        int ready = 0;
        foreach (var entry in selected)
        {
            collected.TryGetValue(entry, out int count);
            bool done = count > 0;
            if (done) ready++;
            text.Append(done ? "[+] " : "[  ] ").Append(entry.title).Append("\n       ").Append(done ? "1 / 1" : "0 / 1").Append("\n");
        }
        IsComplete = selected.Count > 0 && ready == selected.Count;
        text.Append("Собрано: ").Append(ready).Append(" / ").Append(selected.Count);
        if (IsComplete) text.Append("\nМожно идти на кассу");
        if (shoppingText != null) shoppingText.text = text.ToString();
    }
    private void OnDestroy()
    {
        if (baskets != null) foreach (var basket in baskets) if (basket != null) basket.ContentsChanged -= Refresh;
        if (Current == this) Current = null;
    }
}
