using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;

// Only constrains the desktop simulator. Real headset tracking remains under the XR runtime's control.
public sealed class StoreMenuSimulatorBounds : MonoBehaviour
{
    [SerializeField] private BoxCollider floor;
    [SerializeField] private Transform viewer;
    [SerializeField, Min(0f)] private float edgeInset = .55f;
    [SerializeField, Min(.1f)] private float minimumEyeHeight = .6f;
    [SerializeField, Min(.1f)] private float maximumEyeHeight = 2.5f;
    private XROrigin origin;
    private XRInteractionSimulator simulator;

    private void Start()
    {
        origin = GetComponent<XROrigin>();
        simulator = Object.FindFirstObjectByType<XRInteractionSimulator>();
    }

    private void LateUpdate()
    {
        if (simulator == null || !simulator.isActiveAndEnabled || origin == null || viewer == null || floor == null) return;
        var bounds = floor.bounds;
        var current = viewer.position;
        var limited = new Vector3(
            Mathf.Clamp(current.x, bounds.min.x + edgeInset, bounds.max.x - edgeInset),
            Mathf.Clamp(current.y, bounds.max.y + minimumEyeHeight, bounds.max.y + maximumEyeHeight),
            Mathf.Clamp(current.z, bounds.min.z + edgeInset, bounds.max.z - edgeInset));
        if ((limited - current).sqrMagnitude > .00000001f)
            origin.MoveCameraToWorldLocation(limited);
    }
}
