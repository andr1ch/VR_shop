using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public sealed class FPSCounter : MonoBehaviour
{
    [SerializeField] private Text label;
    [SerializeField] private GameObject display;
    [SerializeField, Min(.2f)] private float interval = .5f;
    private int frames;
    private float elapsed;
    public float CurrentFPS { get; private set; }
    public bool IsVisible => display != null && display.activeSelf;
    private void Start() { if (display != null) display.SetActive(false); }
    private void Update()
    {
        if (Keyboard.current != null && Keyboard.current.f3Key.wasPressedThisFrame && display != null)
            display.SetActive(!display.activeSelf);
        frames++;
        elapsed += Time.unscaledDeltaTime;
        if (elapsed < interval) return;
        CurrentFPS = frames / elapsed;
        if (label != null && IsVisible) label.text = $"{CurrentFPS:0} FPS\n{elapsed * 1000 / frames:0.0} мс";
        frames = 0;
        elapsed = 0;
    }
}
