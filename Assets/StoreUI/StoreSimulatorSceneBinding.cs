using UnityEngine;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR.Interaction.Toolkit.Inputs;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;

// The simulator survives scene changes, but the camera and controller objects do not.
public static class StoreSimulatorSceneBinding
{
    public static void Bind()
    {
        var simulator = Object.FindFirstObjectByType<XRInteractionSimulator>();
        if (simulator == null) return;
        var modality = Object.FindFirstObjectByType<XRInputModalityManager>();
        if (modality == null) return;

        if (Camera.main != null) simulator.cameraTransform = Camera.main.transform;
        simulator.leftControllerTransform = PoseTransform(modality.leftController);
        simulator.rightControllerTransform = PoseTransform(modality.rightController);
    }

    private static Transform PoseTransform(GameObject controller)
    {
        if (controller == null) return null;
        var driver = controller.GetComponentInChildren<TrackedPoseDriver>(true);
        return driver != null ? driver.transform : controller.transform;
    }
}
