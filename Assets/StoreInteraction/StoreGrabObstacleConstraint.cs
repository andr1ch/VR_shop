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
    private readonly HashSet<Collider> initialContacts = new();
    private readonly List<Collider> clearedContacts = new();
    private Rigidbody body;
    private Transform root;
    private Pose safePose;
    private float rotationStep;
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
        initialContacts.Clear();
        safePose = new Pose(body.position, body.rotation);
        Quaternion inverse = Quaternion.Inverse(body.rotation);
        float radius = .01f;
        float thickness = .025f;
        foreach (var collider in item.GetComponentsInChildren<Collider>())
        {
            if (!collider.enabled || collider.isTrigger) continue;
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
                offset = inverse * (collider.transform.position - body.position),
                rotation = inverse * collider.transform.rotation,
                centre = inverse * (collider.transform.TransformPoint(bounds.center) - body.position),
                halfSize = Vector3.Scale(bounds.extents, scale)
            };
            shapes.Add(shape);
            radius = Mathf.Max(radius, shape.centre.magnitude + shape.halfSize.magnitude);
            thickness = Mathf.Min(thickness, Mathf.Min(shape.halfSize.x, Mathf.Min(shape.halfSize.y, shape.halfSize.z)));
        }
        // Small angular increments keep thin basket walls from rotating through
        // another collider between otherwise clear start and end orientations.
        rotationStep = Mathf.Clamp(Mathf.Max(.001f, thickness * .5f) / radius * Mathf.Rad2Deg, .1f, 4f);
        // Shelf stock can start touching or slightly intersecting the shelf and
        // adjacent packages. Do not imprison it in those existing contacts.
        foreach (var shape in shapes)
        {
            int count = Physics.OverlapBoxNonAlloc(safePose.position + safePose.rotation * shape.centre,
                shape.halfSize + Vector3.one * (Skin * 2f), overlaps,
                safePose.rotation * shape.rotation, Physics.AllLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (Blocks(shape.collider, overlaps[i])) initialContacts.Add(overlaps[i]);
        }
    }

    public void Process(XRGrabInteractable item, XRInteractionUpdateOrder.UpdatePhase phase,
        ref Pose targetPose, ref Vector3 localScale)
    {
        if (shapes.Count == 0) return;
        RefreshInitialContacts();
        RecoverContact();
        Vector3 movement = targetPose.position - safePose.position;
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
        targetPose = safePose;
    }

    private void RefreshInitialContacts()
    {
        clearedContacts.Clear();
        foreach (var contact in initialContacts)
        {
            bool stillTouching = false;
            if (contact != null && contact.enabled)
                foreach (var shape in shapes)
                {
                    if (shape.collider == null || !shape.collider.enabled) continue;
                    int count = Physics.OverlapBoxNonAlloc(safePose.position + safePose.rotation * shape.centre,
                        shape.halfSize + Vector3.one * (Skin * 2f), overlaps,
                        safePose.rotation * shape.rotation, Physics.AllLayers, QueryTriggerInteraction.Ignore);
                    if (count == overlaps.Length) { stillTouching = true; break; }
                    for (int i = 0; i < count; i++)
                        if (overlaps[i] == contact) { stillTouching = true; break; }
                    if (stillTouching) break;
                }
            if (!stillTouching) clearedContacts.Add(contact);
        }
        foreach (var contact in clearedContacts) initialContacts.Remove(contact);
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
            // A saturated query cannot guarantee that the closest hit was returned.
            if (count == hits.Length) return 0f;
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (!Blocks(shape.collider, hit.collider)) continue;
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
            if (count == overlaps.Length) blocked = true;
            for (int i = 0; i < count; i++)
            {
                var other = overlaps[i];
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
        if (initialContacts.Contains(other)) return false;
        if (Physics.GetIgnoreLayerCollision(own.gameObject.layer, other.gameObject.layer)) return false;
        return !Physics.GetIgnoreCollision(own, other);
    }
}
