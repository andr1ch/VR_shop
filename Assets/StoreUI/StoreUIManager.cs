using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR;

public sealed class StoreUIManager : MonoBehaviour
{
    [SerializeField] private StoreWindowPool settingsPool;
    [SerializeField] private StoreWindowPool informationPool;
    [SerializeField] private Button startButton;
    [SerializeField] private Button settingsButton;
    [SerializeField] private Button informationButton;
    [SerializeField] private Button exitButton;
    [SerializeField] private Button menuButton;
    [SerializeField] private Text loadingText;
    [SerializeField] private bool mainMenu;
    [SerializeField] private Transform windowAnchor;
    [SerializeField] private Transform viewer;
    private bool loading;
    private InputAction menuAction;
    private void OnEnable()
    {
        menuAction = new InputAction("Store settings", InputActionType.Button, "<XRController>{RightHand}/secondaryButton");
        menuAction.Enable();
    }
    private void OnDisable() { menuAction?.Dispose(); menuAction = null; }
    public bool IsLoading => loading;
    private void Awake()
    {
        AudioListener.volume = PlayerPrefs.GetFloat("FreshCart.MasterVolume", 1f);
        if (startButton != null) startButton.onClick.AddListener(StartShopping);
        if (settingsButton != null) settingsButton.onClick.AddListener(OpenSettings);
        if (informationButton != null) informationButton.onClick.AddListener(OpenInformation);
        if (exitButton != null) exitButton.onClick.AddListener(ExitApplication);
        if (menuButton != null) menuButton.onClick.AddListener(ReturnToMenu);
    }
    private void Start() => StoreSimulatorSceneBinding.Bind();
    private void Update()
    {
        var keyboard = Keyboard.current;
        if ((keyboard != null && keyboard.escapeKey.wasPressedThisFrame) || (menuAction != null && menuAction.WasPressedThisFrame()))
        {
            if (settingsPool != null && settingsPool.IsRented) settingsPool.ReturnWindow(settingsPool.Window);
            else if (informationPool != null && informationPool.IsRented) informationPool.ReturnWindow(informationPool.Window);
            else if (!mainMenu) OpenSettings();
        }
    }
    public void OpenSettings()
    {
        if (loading || settingsPool == null) return;
        if (!mainMenu && !settingsPool.IsRented && windowAnchor != null && viewer != null)
        {
            Vector3 forward = Vector3.ProjectOnPlane(viewer.forward, Vector3.up).normalized;
            if (forward.sqrMagnitude < .1f) forward = Vector3.forward;
            windowAnchor.position = viewer.position + forward * 1.4f;
            windowAnchor.rotation = Quaternion.LookRotation(forward, Vector3.up);
        }
        settingsPool.GetWindow();
    }
    public void OpenInformation() { if (!loading && informationPool != null) informationPool.GetWindow(); }
    public void StartShopping() => Load("SampleScene");
    public void ReturnToMenu() => Load("MainMenu");
    private void Load(string scene)
    {
        if (loading) return;
        loading = true;
        StartCoroutine(LoadRoutine(scene));
    }
    private IEnumerator LoadRoutine(string scene)
    {
        if (loadingText != null) loadingText.text = "Загрузка...";
        var operation = SceneManager.LoadSceneAsync(scene);
        while (!operation.isDone) yield return null;
    }
    public void ExitApplication()
    {
        PlayerPrefs.Save();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
