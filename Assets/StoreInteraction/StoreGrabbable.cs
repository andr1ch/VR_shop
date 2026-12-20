using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Transformers;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;

// Shelf objects sleep until their first grab, then behave as throwable rigidbodies.
public sealed class StoreGrabbable : XRGrabInteractable
{
    public bool IsShelfPickup { get; private set; }
    private Rigidbody body;
    private DesktopRotation desktopRotation;
    private StoreGrabObstacleConstraint obstacleConstraint;
    private Transform savedPredictedVisuals;

    protected override void Awake()
    {
        base.Awake();
        body = GetComponent<Rigidbody>();
    }

    protected override void OnSelectEntering(SelectEnterEventArgs args)
    {
        var product = GetComponent<StoreProduct>();
        IsShelfPickup = product != null && product.Basket == null && body.isKinematic;
        if (product != null)
        {
            product.RemoveFromBasket();
            body.interpolation = product.FreeInterpolation;
        }
        // XRI records this state during Grab(), and restores it on release.
        body.isKinematic = false;
        body.useGravity = true;
        movementType = MovementType.Kinematic;
        smoothPosition = false;
        smoothRotation = false;
        attachEaseInTime = 0f;
        // The visual must follow the constrained body, without extrapolating
        // beyond its contact pose into a wall.
        savedPredictedVisuals = predictedVisualsTransform;
        predictedVisualsTransform = null;
        base.OnSelectEntering(args);
    }

    protected override void OnSelectEntered(SelectEnterEventArgs args)
    {
        base.OnSelectEntered(args);
        var simulator = Object.FindFirstObjectByType<XRInteractionSimulator>();
        if (simulator != null && !simulator.TryGetComponent<StoreSimulatorRotationLock>(out _))
            simulator.gameObject.AddComponent<StoreSimulatorRotationLock>();
        // Register after XRI's normal transformer so movement still follows the hand.
        if (simulator != null && desktopRotation == null)
        {
            desktopRotation = new DesktopRotation();
            AddSingleGrabTransformer(desktopRotation);
        }
        desktopRotation?.Reset();
        // Always apply collision constraints last, including after desktop rotation.
        if (obstacleConstraint == null)
        {
            obstacleConstraint = new StoreGrabObstacleConstraint(this);
            AddSingleGrabTransformer(obstacleConstraint);
        }
        obstacleConstraint.OnGrab(this);
    }

    protected override void OnSelectExited(SelectExitEventArgs args)
    {
        base.OnSelectExited(args);
        if (!isSelected) predictedVisualsTransform = savedPredictedVisuals;
    }

    private sealed class DesktopRotation : IXRGrabTransformer
    {
        private Quaternion offset = Quaternion.identity;
        private int inputFrame = -1;
        private Rigidbody body;
        public bool canProcess => true;
        public void Reset() { offset = Quaternion.identity; inputFrame = -1; }
        public void OnLink(XRGrabInteractable item) => body = item.GetComponent<Rigidbody>();
        public void OnUnlink(XRGrabInteractable item) { }
        public void OnGrab(XRGrabInteractable item) => Reset();
        public void OnGrabCountChanged(XRGrabInteractable item, Pose pose, Vector3 scale) { }

        public void Process(XRGrabInteractable item, XRInteractionUpdateOrder.UpdatePhase phase,
            ref Pose targetPose, ref Vector3 localScale)
        {
            // XRI processes several phases per frame; consume mouse movement only once.
            if (phase == XRInteractionUpdateOrder.UpdatePhase.Dynamic && inputFrame != Time.frameCount)
            {
                inputFrame = Time.frameCount;
                var keyboard = Keyboard.current;
                var mouse = Mouse.current;
                if (keyboard != null && mouse != null &&
                    (keyboard.leftAltKey.isPressed || keyboard.rightAltKey.isPressed))
                {
                    Vector2 delta = mouse.delta.ReadValue();
                    float roll = mouse.scroll.ReadValue().y * .15f;
                    offset = Quaternion.Euler(-delta.y * .35f, delta.x * .35f, -roll) * offset;
                }
            }
            // Rotate about the item's centre rather than an imported mesh's distant pivot.
            Vector3 centre = body.centerOfMass;
            Vector3 scaledCentre = Vector3.Scale(centre, item.transform.lossyScale);
            Quaternion rotation = targetPose.rotation * offset;
            targetPose.position += targetPose.rotation * scaledCentre - rotation * scaledCentre;
            targetPose.rotation = rotation;
        }
    }
}
