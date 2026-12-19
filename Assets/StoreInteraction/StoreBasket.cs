using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(100)]
public sealed class StoreBasket : MonoBehaviour
{
    [SerializeField] private BoxCollider storageZone;
    [SerializeField] private Transform contents;
    [SerializeField] private string placementSound = "basket";
    private readonly HashSet<StoreProduct> products = new HashSet<StoreProduct>();
    private readonly HashSet<StoreProduct> candidates = new HashSet<StoreProduct>();
    private readonly List<StoreProduct> candidateBuffer = new List<StoreProduct>();
    [SerializeField, Min(.1f)] private float settleDuration = .35f;
    [SerializeField, Min(.001f)] private float settleSpeed = .025f;
    [SerializeField, Min(1f)] private float settleAngularSpeed = 8f;
    private readonly Dictionary<StoreProduct, SettleState> settling = new();
    private Collider[] basketColliders;
    private StoreGrabbable grab;

    private struct SettleState
    {
        public Vector3 position;
        public Quaternion rotation;
        public float stillTime;
        public float sampleTime;
    }
    public event System.Action ContentsChanged;
    public void CopyProducts(List<StoreProduct> destination)
    {
        destination.Clear();
        foreach (var product in products) if (product != null) destination.Add(product);
    }
    public Transform Contents => contents;
    public int Count => products.Count;
    public bool IsHeld => grab != null && grab.isSelected;
    public int UnpaidCount
    {
        get
        {
            int count = 0;
            foreach (var product in products)
                if (product != null && !product.IsPaid) count++;
            return count;
        }
    }

    private void Awake()
    {
        basketColliders = GetComponentsInChildren<Collider>();
        grab = GetComponent<StoreGrabbable>();
    }

    public void CopyUnpaidProducts(List<StoreProduct> destination)
    {
        destination.Clear();
        foreach (var product in products)
            if (product != null && !product.IsPaid) destination.Add(product);
    }

    public void Track(Collider other)
    {
        if (other.attachedRigidbody == null) return;
        var product = other.attachedRigidbody.GetComponent<StoreProduct>();
        if (product == null || product.Basket != null ||
            (!product.Grab.isSelected && product.Body.isKinematic)) return;
        candidates.Add(product);
        // After release, packages must physically land on existing contents.
        SetContentsCollisions(product, product.Grab.isSelected);
    }

    public void Untrack(Collider other)
    {
        if (other.attachedRigidbody == null) return;
        var product = other.attachedRigidbody.GetComponent<StoreProduct>();
        if (product != null && product.Basket != this && !OverlapsZone(product)) ForgetCandidate(product);
    }

    private void LateUpdate()
    {
        foreach (var product in products)
            if (product != null) product.SyncStoredPose();
    }

    private void FixedUpdate()
    {
        candidateBuffer.Clear();
        candidateBuffer.AddRange(candidates);
        foreach (var product in candidateBuffer)
        {
            if (product == null) { candidates.Remove(product); settling.Remove(product); continue; }
            if (product.Basket == this) { candidates.Remove(product); settling.Remove(product); continue; }
            SetContentsCollisions(product, product.Grab.isSelected);
            if (!OverlapsZone(product)) { ForgetCandidate(product); continue; }
            TryStore(product);
        }
    }

    public bool TryStore(StoreProduct product)
    {
        if (product == null) return false;
        if (product.Grab.isSelected || product.Basket != null || product.Body.isKinematic || !IsInsideBasket(product))
        {
            settling.Remove(product);
            return false;
        }

        // Measure motion relative to the basket, so carrying it does not prevent settling.
        Vector3 position = storageZone.transform.InverseTransformPoint(product.Body.position);
        Quaternion rotation = Quaternion.Inverse(storageZone.transform.rotation) * product.Body.rotation;
        float now = Time.fixedTime;
        if (!settling.TryGetValue(product, out var state))
        {
            settling[product] = new SettleState { position = position, rotation = rotation, sampleTime = now };
            return false;
        }
        float elapsed = now - state.sampleTime;
        if (elapsed <= 0f) return false;
        float speed = storageZone.transform.TransformVector(position - state.position).magnitude / elapsed;
        float angularSpeed = Quaternion.Angle(rotation, state.rotation) / elapsed;
        state.stillTime = speed <= settleSpeed && angularSpeed <= settleAngularSpeed
            ? state.stillTime + elapsed : 0f;
        state.position = position;
        state.rotation = rotation;
        state.sampleTime = now;
        settling[product] = state;
        if (state.stillTime < settleDuration) return false;

        // Preserve the exact resting pose. No translation, packing or auto-rotation.
        product.StoreIn(this, product.Body.position, product.Body.rotation);
        SetBasketCollisions(product, true);
        SetContentsCollisions(product, true);
        products.Add(product);
        candidates.Remove(product);
        settling.Remove(product);
        ContentsChanged?.Invoke();
        if (AudioManager.Instance != null)
            AudioManager.Instance.PlayAtPosition(placementSound, product.transform.position);
        return true;
    }

    private bool IsInsideBasket(StoreProduct product)
    {
        if (!OverlapsZone(product)) return false;
        Vector3 centre = storageZone.transform.InverseTransformPoint(product.Body.worldCenterOfMass);
        // The trigger extends above the rim for tracking, but must not latch
        // packages resting on the floor alongside or below the basket.
        return Mathf.Abs(centre.x) <= .145f && Mathf.Abs(centre.z) <= .22f &&
            centre.y >= -.095f && centre.y <= .19f;
    }

    public void Remove(StoreProduct product)
    {
        settling.Remove(product);
        bool removed = products.Remove(product);
        if (removed) ContentsChanged?.Invoke();
        if (product == null) return;
        SetBasketCollisions(product, false);
        if (OverlapsZone(product))
        {
            candidates.Add(product);
            SetContentsCollisions(product, true);
        }
        else ForgetCandidate(product);
    }

    private bool OverlapsZone(StoreProduct product)
    {
        return LocalBounds(product).Intersects(new Bounds(storageZone.center, storageZone.size));
    }

    private void ForgetCandidate(StoreProduct product)
    {
        candidates.Remove(product);
        settling.Remove(product);
        SetContentsCollisions(product, false);
        foreach (var incoming in candidates) SetPairCollisions(product, incoming, false);
    }

    private void SetContentsCollisions(StoreProduct product, bool ignore)
    {
        foreach (var stored in products) SetPairCollisions(product, stored, ignore);
    }

    private static void SetPairCollisions(StoreProduct first, StoreProduct second, bool ignore)
    {
        if (first == null || second == null || first == second) return;
        foreach (var a in first.Colliders)
            foreach (var b in second.Colliders)
                if (a != null && b != null && !a.isTrigger && !b.isTrigger) Physics.IgnoreCollision(a, b, ignore);
    }

    private void SetBasketCollisions(StoreProduct product, bool ignore)
    {
        foreach (var productCollider in product.Colliders)
            foreach (var basketCollider in basketColliders)
                if (productCollider != null && basketCollider != null && !basketCollider.isTrigger)
                    Physics.IgnoreCollision(productCollider, basketCollider, ignore);
    }

    private Bounds LocalBounds(StoreProduct product)
    {
        Renderer visual = product.GetComponent<Renderer>();
        Bounds mesh = visual.localBounds;
        Transform space = storageZone.transform;
        Bounds result = default;
        for (int i = 0; i < 8; i++)
        {
            Vector3 corner = new Vector3((i & 1) == 0 ? mesh.min.x : mesh.max.x,
                (i & 2) == 0 ? mesh.min.y : mesh.max.y, (i & 4) == 0 ? mesh.min.z : mesh.max.z);
            Vector3 world = visual.transform.TransformPoint(corner);
            Vector3 local = space.InverseTransformPoint(world);
            if (i == 0) result = new Bounds(local, Vector3.zero);
            else result.Encapsulate(local);
        }
        return result;
    }
}
