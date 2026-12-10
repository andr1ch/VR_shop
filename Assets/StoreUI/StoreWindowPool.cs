using UnityEngine;

// The reusable window is authored in the scene, not constructed at runtime.
public sealed class StoreWindowPool : MonoBehaviour
{
    [SerializeField] private StoreUIWindow window;
    private bool initialized;
    public bool IsRented { get; private set; }
    public StoreUIWindow Window => window;
    private void Awake() => Initialize();
    private void Initialize()
    {
        if (initialized || window == null) return;
        initialized = true;
        window.Bind(this);
        window.gameObject.SetActive(false);
    }
    public StoreUIWindow GetWindow()
    {
        Initialize();
        if (window == null) return null;
        if (!IsRented) { IsRented = true; window.Open(); }
        return window;
    }
    public void ReturnWindow(StoreUIWindow instance)
    {
        if (!IsRented || instance != window) return;
        IsRented = false;
        window.gameObject.SetActive(false);
    }
}
