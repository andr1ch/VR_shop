using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

public sealed class StorePhoneController : MonoBehaviour
{
    [SerializeField] private GameObject phone;
    [SerializeField] private Transform leftHand;
    [SerializeField] private Text hint;
    [SerializeField] private GameObject controllerVisual;
    private XRBaseInteractor[] interactors;
    private LineRenderer[] rays;
    private MonoBehaviour[] rayVisuals;
    private bool[] rayVisualStates;
    private bool rayStateSaved;
    private InputAction phoneButton;
    private void OnEnable()
    {
        phoneButton = new InputAction("Phone", InputActionType.Button, "<XRController>{LeftHand}/secondaryButton");
        phoneButton.Enable();
    }
    private void OnDisable() { phoneButton?.Dispose(); phoneButton = null; if (controllerVisual != null) controllerVisual.SetActive(true); RestoreRays(); if (phone != null) phone.SetActive(false); }
    private float hintUntil;
    public bool IsVisible => phone != null && phone.activeSelf;
    private void Start()
    {
        interactors = leftHand.GetComponentsInChildren<XRBaseInteractor>(true);
        rays = leftHand.GetComponentsInChildren<LineRenderer>(true);
        rayVisuals = leftHand.GetComponentsInChildren<MonoBehaviour>(true)
            .Where(b => b.GetType().Name == "CurveVisualController" || b.GetType().Name == "XRInteractorLineVisual").ToArray();
        rayVisualStates = new bool[rayVisuals.Length];
        phone.SetActive(false);
    }
    private void Update()
    {
        if ((Keyboard.current != null && Keyboard.current.pKey.wasPressedThisFrame) || (phoneButton != null && phoneButton.WasPressedThisFrame())) TogglePhone();
        if (hint != null && hintUntil > 0 && Time.unscaledTime > hintUntil) { hint.text = "P / Y — телефон    Esc / B — настройки"; hintUntil = 0; }
    }
    private void RestoreRays()
    {
        if (!rayStateSaved) return;
        rayStateSaved = false;
        if (rayVisuals != null) for (int i = 0; i < rayVisuals.Length; i++) if (rayVisuals[i] != null) rayVisuals[i].enabled = rayVisualStates[i];
    }
    private void LateUpdate()
    {
        if (IsVisible && rays != null) foreach (var ray in rays) if (ray != null) ray.enabled = false;
    }
    public void TogglePhone()
    {
        if (IsVisible) { phone.SetActive(false); if (controllerVisual != null) controllerVisual.SetActive(true); RestoreRays(); return; }
        if (interactors != null)
            foreach (var interactor in interactors)
                if (interactor != null && interactor.hasSelection)
                {
                    if (hint != null) { hint.text = "Освободите левую руку, чтобы достать телефон"; hintUntil = Time.unscaledTime + 3f; }
                    return;
                }
        if (Camera.main != null)
            phone.transform.rotation = Quaternion.LookRotation(phone.transform.position - Camera.main.transform.position, Camera.main.transform.up);
        rayStateSaved = true;
        if (rayVisuals != null)
            for (int i = 0; i < rayVisuals.Length; i++) { rayVisualStates[i] = rayVisuals[i].enabled; rayVisuals[i].enabled = false; }
        if (controllerVisual != null) controllerVisual.SetActive(false);
        phone.SetActive(true);
    }
}
