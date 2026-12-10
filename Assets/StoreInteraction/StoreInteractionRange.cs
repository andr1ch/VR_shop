using System.Collections.Generic;
using Unity.Profiling;
using UnityEngine;

// Shelf visuals remain visible. Only nearby shelf interactions and physics are enabled.
public sealed class StoreInteractionRange : MonoBehaviour
{
    [SerializeField, Min(1f)] private float interactionRadius = 5f;
    [SerializeField, Min(.1f)] private float refreshInterval = .2f;
    [SerializeField, Min(5f)] private float physicsRadius = 8f;
    [SerializeField] private bool enableOptimizations = true;
    private StoreProduct[] allProducts;
    private const float CellSize = 5f;
    private readonly Dictionary<Vector2Int, List<StoreProduct>> cells = new();
    private readonly HashSet<StoreProduct> active = new();
    private readonly HashSet<StoreProduct> candidates = new();
    private readonly List<StoreProduct> nextActive = new();
    private readonly List<Vector3> movingPositions = new();
    private static readonly ProfilerMarker RefreshMarker = new("Store.Range.Refresh");
    private Transform viewer;
    private float nextRefresh;
    public int LastEvaluatedCount { get; private set; }
    public int ActivePhysicsCount { get; private set; }

    private static Vector2Int Cell(Vector3 p) => new(Mathf.FloorToInt(p.x / CellSize), Mathf.FloorToInt(p.z / CellSize));
    private void Start()
    {
        allProducts = GetComponentsInChildren<StoreProduct>();
        foreach (var product in allProducts)
        {
            var key = Cell(product.transform.position);
            if (!cells.TryGetValue(key, out var list)) cells.Add(key, list = new List<StoreProduct>());
            list.Add(product);
            if (enableOptimizations) SetActivity(product, false, false);
        }
        if (Camera.main != null) viewer = Camera.main.transform;
        Refresh();
    }
    private void Update()
    {
        if (Time.unscaledTime < nextRefresh) return;
        nextRefresh = Time.unscaledTime + refreshInterval;
        if (viewer == null && Camera.main != null) viewer = Camera.main.transform;
        Refresh();
    }
    private void Gather(Vector3 position, float radius)
    {
        var min = Cell(position - new Vector3(radius, 0, radius));
        var max = Cell(position + new Vector3(radius, 0, radius));
        for (int x = min.x; x <= max.x; x++)
            for (int z = min.y; z <= max.y; z++)
                if (cells.TryGetValue(new Vector2Int(x, z), out var list))
                    foreach (var product in list) if (product != null) candidates.Add(product);
    }
    public void Refresh()
    {
        if (viewer == null) return;
        if (!enableOptimizations)
        {
            LastEvaluatedCount = allProducts.Length;
            ActivePhysicsCount = allProducts.Length;
            foreach (var product in allProducts)
            {
                if (product == null) continue;
                bool keep = product.Grab.isSelected || product.Grab.isHovered || product.Basket != null || !product.Body.isKinematic ||
                    (product.transform.position - viewer.position).sqrMagnitude <= interactionRadius * interactionRadius;
                if (product.Grab.enabled != keep) product.Grab.enabled = keep;
            }
            return;
        }
        using (RefreshMarker.Auto())
        {
            candidates.Clear();
            movingPositions.Clear();
            foreach (var product in active)
            {
                if (product == null) continue;
                candidates.Add(product);
                if (!product.Body.isKinematic) movingPositions.Add(product.transform.position);
            }
            Gather(viewer.position, physicsRadius);
            foreach (var position in movingPositions) Gather(position, 2f);
            nextActive.Clear();
            ActivePhysicsCount = 0;
            LastEvaluatedCount = candidates.Count;
            foreach (var product in candidates)
            {
                var grab = product.Grab;
                bool moving = grab.isSelected || grab.isHovered || product.Basket != null || !product.Body.isKinematic;
                float distance = (product.transform.position - viewer.position).sqrMagnitude;
                bool physical = moving || distance <= physicsRadius * physicsRadius;
                if (!physical)
                    foreach (var position in movingPositions)
                        if ((product.transform.position - position).sqrMagnitude <= 4f) { physical = true; break; }
                bool interactable = moving || distance <= interactionRadius * interactionRadius;
                SetActivity(product, physical, interactable);
                if (physical) { nextActive.Add(product); ActivePhysicsCount++; }
            }
            active.Clear();
            foreach (var product in nextActive) active.Add(product);
        }
    }
    private static void SetActivity(StoreProduct product, bool physical, bool interactable)
    {
        if (product == null || product.Grab == null || product.Body == null) return;
        if (product.Grab.enabled != interactable) product.Grab.enabled = interactable;
        if (product.Body.detectCollisions != physical) product.Body.detectCollisions = physical;
        // Avoid interpolation work for thousands of stationary kinematic shelf bodies.
        // XRI chooses its own interpolation while held (including predicted visuals).
        if (product.Basket == null && !product.Grab.isSelected)
            product.Body.interpolation = product.Body.isKinematic
                ? RigidbodyInterpolation.None : product.FreeInterpolation;
        foreach (var collider in product.Colliders)
            if (collider != null && collider.enabled != physical) collider.enabled = physical;
    }
    private void OnDisable()
    {
        foreach (var list in cells.Values)
            foreach (var product in list)
                if (product != null) SetActivity(product, true, true);
    }
}
