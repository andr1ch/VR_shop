using UnityEngine;
using UnityEngine.UI;

public class StoreUIWindow : MonoBehaviour
{
    [SerializeField] private Button closeButton;
    private StoreWindowPool pool;
    private void Awake() { if (closeButton != null) closeButton.onClick.AddListener(Close); }
    public void Bind(StoreWindowPool owner) => pool = owner;
    public virtual void Open() => gameObject.SetActive(true);
    public virtual void Close() { if (pool != null) pool.ReturnWindow(this); else gameObject.SetActive(false); }
}
