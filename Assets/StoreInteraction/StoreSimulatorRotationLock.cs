using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;

// Keep aiming independent of mouse motion consumed by object rotation.
[DefaultExecutionOrder(XRInteractionUpdateOrder.k_InteractionSimulator - 1)]
[RequireComponent(typeof(XRInteractionSimulator))]
public sealed class StoreSimulatorRotationLock : MonoBehaviour, IXRInputValueReader<Vector2>
{
    private XRInputValueReader<Vector2> pointInput;
    private IXRInputValueReader<Vector2> previousBypass;
    private Vector2 aimPosition;
    private Vector2 previousMousePosition;
    private bool initialized;
    private bool rotatingLastFrame;
    private CursorLockMode savedCursorLock;
    private bool savedCursorVisible;
    private bool skipWarpFrame;

    private void OnEnable()
    {
        var simulator = GetComponent<XRInteractionSimulator>();
        // Never switch out of point-and-click: the simulator's other mode keeps
        // a separate controller rotation and can snap back to that stale pose.
        simulator.usePointAndClick = true;
        pointInput = simulator.mousePointInput;
        if (pointInput == null) return;
        previousBypass = pointInput.bypass;
        aimPosition = pointInput.ReadValue();
        if (Mouse.current != null)
        {
            previousMousePosition = Mouse.current.position.ReadValue();
            aimPosition = previousMousePosition;
            initialized = true;
        }
        pointInput.bypass = this;
    }

    private void Update()
    {
        var mouse = Mouse.current;
        if (mouse == null || pointInput == null) return;
        Vector2 position = mouse.position.ReadValue();
        if (!initialized)
        {
            previousMousePosition = aimPosition = position;
            initialized = true;
        }
        var keyboard = Keyboard.current;
        bool rotating = keyboard != null &&
            (keyboard.leftAltKey.isPressed || keyboard.rightAltKey.isPressed);
        if (rotating && !rotatingLastFrame)
        {
            savedCursorLock = Cursor.lockState;
            savedCursorVisible = Cursor.visible;
            // Relative motion keeps working even after a long rotation.
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
        else if (!rotating && rotatingLastFrame)
        {
            RestoreCursor();
            rotatingLastFrame = false;
            previousMousePosition = aimPosition;
            skipWarpFrame = true;
            return;
        }
        rotatingLastFrame = rotating;
        if (!rotating)
        {
            // A warp is applied by the input backend on its next update.
            // Do not feed that synthetic displacement back into the aim.
            if (skipWarpFrame) skipWarpFrame = false;
            else aimPosition += position - previousMousePosition;
            aimPosition.x = Mathf.Clamp(aimPosition.x, 0f, Screen.width);
            aimPosition.y = Mathf.Clamp(aimPosition.y, 0f, Screen.height);
        }
        previousMousePosition = position;
    }

    private void RestoreCursor()
    {
        Cursor.lockState = savedCursorLock;
        Cursor.visible = savedCursorVisible;
        if (savedCursorLock == CursorLockMode.None && Mouse.current != null)
            Mouse.current.WarpCursorPosition(aimPosition);
    }

    public Vector2 ReadValue() => aimPosition;
    public bool TryReadValue(out Vector2 value) { value = aimPosition; return initialized; }

    private void OnDisable()
    {
        if (rotatingLastFrame) RestoreCursor();
        rotatingLastFrame = false;
        skipWarpFrame = false;
        if (pointInput != null && ReferenceEquals(pointInput.bypass, this))
            pointInput.bypass = previousBypass;
        initialized = false;
    }
}
