using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using Unity.XR.CoreUtils;
using UnityEngine.XR.Interaction.Toolkit.Inputs;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;

// The simulator survives scene changes, but the camera and controller objects do not.
public static class StoreSimulatorSceneBinding
{
    private static int lastSimulator;
    private static int lastOrigin;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetBindings() { lastSimulator = 0; lastOrigin = 0; }

    public static void Bind()
    {
        var simulator = Object.FindFirstObjectByType<XRInteractionSimulator>();
        if (simulator == null) return;
        var modality = Object.FindFirstObjectByType<XRInputModalityManager>();
        if (modality == null) return;

        if (Camera.main != null) simulator.cameraTransform = Camera.main.transform;
        simulator.leftControllerTransform = PoseTransform(modality.leftController);
        simulator.rightControllerTransform = PoseTransform(modality.rightController);

        // Keyboard simulation changes tracking-space coordinates directly. On a scene change,
        // place that tracking space at the new spawn instead of carrying the previous scene's drift.
        var origin = modality.GetComponent<XROrigin>();
        var hmd = InputSystem.GetDevice<XRSimulatedHMD>();
        if (origin != null)
        {
            if (lastSimulator == simulator.GetInstanceID() && lastOrigin != origin.GetInstanceID() &&
                hmd != null && origin.CameraFloorOffsetObject != null)
            {
                var position = hmd.centerEyePosition.ReadValue();
                origin.CameraFloorOffsetObject.transform.localPosition = new Vector3(-position.x, origin.CameraYOffset - position.y, -position.z);
            }
            lastSimulator = simulator.GetInstanceID();
            lastOrigin = origin.GetInstanceID();
        }
    }

    private static Transform PoseTransform(GameObject controller)
    {
        if (controller == null) return null;
        var driver = controller.GetComponentInChildren<TrackedPoseDriver>(true);
        return driver != null ? driver.transform : controller.transform;
    }
}
