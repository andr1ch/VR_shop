using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Transformers;

// Constrain the requested grab pose before XRI moves the body. Contact does not
// become a spring pulling the body through the wall toward the controller.
public sealed class StoreGrabObstacleConstraint : IXRGrabTransformer
{
    private const float Skin = .002f;
    private readonly List<Shape> shapes = new();
    private readonly RaycastHit[] hits = new RaycastHit[128];
    private readonly Collider[] overlaps = new Collider[128];
    private Rigidbody body;
    private Transform root;
    private Pose safePose;
    private float rotationStep;
    private Vector3 pivotOffset;
    private bool shelfExtraction;
    public bool canProcess => shapes.Count > 0;

    public StoreGrabObstacleConstraint(XRGrabInteractable item) => OnLink(item);

    private struct Shape
    {
        public Collider collider;
        public Vector3 offset;
        public Quaternion rotation;
        public Vector3 centre;
        public Vector3 halfSize;
    }

    public void OnLink(XRGrabInteractable item)
    {
        root = item.transform;
        body = item.GetComponent<Rigidbody>();
    }

    public void OnUnlink(XRGrabInteractable item) { }
    public void OnGrabCountChanged(XRGrabInteractable item, Pose pose, Vector3 scale) { }

    public void OnGrab(XRGrabInteractable item)
    {
        shapes.Clear();
        Quaternion inverse = Quaternion.Inverse(body.rotation);
        // Imported meshes can have a pivot far outside the package. Constrain
        // translation and rotation around its physical centre, then convert back.
        pivotOffset = inverse * (body.worldCenterOfMass - body.position);
        safePose = new Pose(body.worldCenterOfMass, body.rotation);
        shelfExtraction = item is StoreGrabbable grab && grab.IsShelfPickup;
        float radius = .01f;
        float thickness = .025f;
        foreach (var collider in item.GetComponentsInChildren<Collider>())
        {
            if (!collider.enabled || collider.isTrigger || collider.attachedRigidbody != body) continue;
            Bounds bounds;
            if (collider is BoxCollider box) bounds = new Bounds(box.center, box.size);
            else if (collider is MeshCollider mesh && mesh.convex && mesh.sharedMesh != null)
                bounds = mesh.sharedMesh.bounds;
            else if (collider is SphereCollider sphere)
                bounds = new Bounds(sphere.center, Vector3.one * sphere.radius * 2f);
            else if (collider is CapsuleCollider capsule)
            {
                Vector3 size = Vector3.one * capsule.radius * 2f;
                size[capsule.direction] = Mathf.Max(capsule.height, size[capsule.direction]);
                bounds = new Bounds(capsule.center, size);
            }
            else continue;

            Vector3 scale = collider.transform.lossyScale;
            scale = new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
            var shape = new Shape
            {
                collider = collider,
                offset = inverse * (collider.transform.position - safePose.position),
                rotation = inverse * collider.transform.rotation,
                centre = inverse * (collider.transform.TransformPoint(bounds.center) - safePose.position),
                halfSize = Vector3.Scale(bounds.extents, scale)
            };
            shapes.Add(shape);
            radius = Mathf.Max(radius, shape.centre.magnitude + shape.halfSize.magnitude);
            thickness = Mathf.Min(thickness, Mathf.Min(shape.halfSize.x, Mathf.Min(shape.halfSize.y, shape.halfSize.z)));
        }
        // Small angular increments keep thin basket walls from rotating through
        // another collider between otherwise clear start and end orientations.
        rotationStep = Mathf.Clamp(Mathf.Max(.001f, thickness * .5f) / radius * Mathf.Rad2Deg, .1f, 4f);
    }

    public void Process(XRGrabInteractable item, XRInteractionUpdateOrder.UpdatePhase phase,
        ref Pose targetPose, ref Vector3 localScale)
    {
        if (shapes.Count == 0) return;
        RecoverContact();
        Vector3 movement = targetPose.position + targetPose.rotation * pivotOffset - safePose.position;
        // Stop at a surface and use only the remaining tangential movement.
        for (int slide = 0; slide < 3 && movement.sqrMagnitude > .00000001f; slide++)
        {
            float distance = movement.magnitude;
            Vector3 direction = movement / distance;
            float allowed = Sweep(direction, distance, out Vector3 normal);
            safePose.position += direction * allowed;
            if (allowed >= distance) break;
            movement = Vector3.ProjectOnPlane(movement - direction * allowed, normal);
        }

        for (int step = 0; step < 64; step++)
        {
            if (Quaternion.Angle(safePose.rotation, targetPose.rotation) < .001f) break;
            Quaternion next = Quaternion.RotateTowards(safePose.rotation, targetPose.rotation, rotationStep);
            if (Penetration(new Pose(safePose.position, next), out _)) break;
            safePose.rotation = next;
        }
        targetPose = new Pose(safePose.position - safePose.rotation * pivotOffset, safePose.rotation);
    }

    private float Sweep(Vector3 direction, float distance, out Vector3 normal)
    {
        normal = -direction;
        float allowed = distance;
        foreach (var shape in shapes)
        {
            if (shape.collider == null || !shape.collider.enabled) continue;
            Vector3 centre = safePose.position + safePose.rotation * shape.centre;
            int count = Physics.BoxCastNonAlloc(centre, shape.halfSize, direction, hits,
                safePose.rotation * shape.rotation, distance + Skin, Physics.AllLayers, QueryTriggerInteraction.Ignore);
            // Dense shelves can fill the reusable buffer with neighbouring stock.
            // Retry without truncation instead of inventing a blocking surface.
            var results = hits;
            if (count == hits.Length)
            {
                results = Physics.BoxCastAll(centre, shape.halfSize, direction,
                    safePose.rotation * shape.rotation, distance + Skin,
                    Physics.AllLayers, QueryTriggerInteraction.Ignore);
                count = results.Length;
            }
            for (int i = 0; i < count; i++)
            {
                var hit = results[i];
                if (!Blocks(shape.collider, hit.collider)) continue;
                // PhysX reports distance zero and normal = -castDirection when a cast
                // starts overlapping. That synthetic normal must not trap an item
                // which is moving away from a shelf or lifting off the floor.
                if (hit.distance <= .00001f)
                {
                    if (!Physics.ComputePenetration(shape.collider,
                        safePose.position + safePose.rotation * shape.offset,
                        safePose.rotation * shape.rotation, hit.collider,
                        hit.collider.transform.position, hit.collider.transform.rotation,
                        out Vector3 separation, out float depth) || depth <= .0001f)
                        continue;
                    if (Vector3.Dot(direction, separation) >= -.0001f) continue;
                    if (allowed > 0f) { allowed = 0f; normal = separation; }
                    continue;
                }
                if (Vector3.Dot(direction, hit.normal) >= -.0001f) continue;
                float travel = Mathf.Max(0f, hit.distance - Skin);
                if (travel < allowed) { allowed = travel; normal = hit.normal; }
            }
        }
        return allowed;
    }

    private void RecoverContact()
    {
        // Resolve small initial overlaps from a shelf contact or an obstacle
        // moving into the held item. Normally sweeps keep this branch idle.
        for (int i = 0; i < 6; i++)
        {
            if (!Penetration(safePose, out Vector3 correction)) return;
            if (correction.sqrMagnitude < .00000001f) return;
            safePose.position += correction;
        }
    }

    private bool Penetration(Pose pose, out Vector3 correction)
    {
        correction = Vector3.zero;
        float deepest = 0f;
        bool blocked = false;
        foreach (var shape in shapes)
        {
            if (shape.collider == null || !shape.collider.enabled) continue;
            Vector3 centre = pose.position + pose.rotation * shape.centre;
            Quaternion rotation = pose.rotation * shape.rotation;
            int count = Physics.OverlapBoxNonAlloc(centre, shape.halfSize + Vector3.one * Skin,
                overlaps, rotation, Physics.AllLayers, QueryTriggerInteraction.Ignore);
            var results = overlaps;
            if (count == overlaps.Length)
            {
                results = Physics.OverlapBox(centre, shape.halfSize + Vector3.one * Skin,
                    rotation, Physics.AllLayers, QueryTriggerInteraction.Ignore);
                count = results.Length;
            }
            for (int i = 0; i < count; i++)
            {
                var other = results[i];
                if (!Blocks(shape.collider, other)) continue;
                if (!Physics.ComputePenetration(shape.collider, pose.position + pose.rotation * shape.offset,
                    rotation, other, other.transform.position, other.transform.rotation,
                    out Vector3 direction, out float depth) || depth <= .0001f) continue;
                blocked = true;
                if (depth > deepest)
                {
                    deepest = depth;
                    correction = direction * (depth + Skin);
                }
            }
        }
        return blocked;
    }

    private bool Blocks(Collider own, Collider other)
    {
        if (other == null || !other.enabled || other.isTrigger || other.transform.IsChildOf(root)) return false;
        // Packed shelf stock is kinematic: it cannot move aside when pulled
        // against. It must not pin the selected package between its neighbours.
        // Floors, shelving, basket contents and already released items still block.
        if (shelfExtraction && other.attachedRigidbody != null && other.attachedRigidbody.isKinematic &&
            other.attachedRigidbody.TryGetComponent<StoreProduct>(out var stock) &&
            stock.Basket == null && !stock.Grab.isSelected) return false;
        if (Physics.GetIgnoreLayerCollision(own.gameObject.layer, other.gameObject.layer)) return false;
        return !Physics.GetIgnoreCollision(own, other);
    }
}
