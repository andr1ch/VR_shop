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
    [SerializeField] private Slider loadingProgress;
    private AsyncOperation sceneLoad;
    private string pendingScene;
    private int loadingFrame;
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
    private void Start()
    {
        StoreSimulatorSceneBinding.Bind();
        if (loadingProgress != null) loadingProgress.gameObject.SetActive(false);
    }
    private void Update()
    {
        if (loading)
        {
            UpdateSceneLoading();
            return;
        }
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
        if (!Application.CanStreamedLevelBeLoaded(scene))
        {
            if (loadingText != null) loadingText.text = "Не удалось найти сцену магазина. Повторите запуск.";
            Debug.LogError($"Scene is not available in the build: {scene}", this);
            return;
        }
        loading = true;
        pendingScene = scene;
        loadingFrame = Time.frameCount;
        if (loadingText != null) loadingText.text = "Загрузка магазина — 0%";
        if (loadingProgress != null)
        {
            loadingProgress.value = 0f;
            loadingProgress.gameObject.SetActive(true);
        }
        SetMenuInteractable(false);
        Canvas.ForceUpdateCanvases();
    }
    private void UpdateSceneLoading()
    {
        // Give the loading UI a rendered frame before Unity starts reading the scene.
        if (Time.frameCount <= loadingFrame + 1) return;
        if (sceneLoad == null)
        {
            try
            {
                if (string.IsNullOrEmpty(pendingScene)) pendingScene = mainMenu ? "SampleScene" : "MainMenu";
                sceneLoad = SceneManager.LoadSceneAsync(pendingScene);
                if (sceneLoad == null) throw new System.InvalidOperationException("Scene loading did not start.");
                sceneLoad.allowSceneActivation = false;
            }
            catch (System.Exception exception)
            {
                loading = false;
                sceneLoad = null;
                SetMenuInteractable(true);
                if (loadingProgress != null) loadingProgress.gameObject.SetActive(false);
                if (loadingText != null) loadingText.text = "Ошибка загрузки. Нажмите кнопку ещё раз.";
                Debug.LogException(exception, this);
            }
            return;
        }
        float progress = Mathf.Clamp01(sceneLoad.progress / .9f);
        if (loadingProgress != null) loadingProgress.value = progress;
        if (loadingText != null)
            loadingText.text = progress < 1f ? $"Загрузка — {Mathf.FloorToInt(progress * 100f)}%" : "Запуск магазина…";
        if (sceneLoad.progress >= .9f) sceneLoad.allowSceneActivation = true;
    }
    private void SetMenuInteractable(bool value)
    {
        if (startButton != null) startButton.interactable = value;
        if (settingsButton != null) settingsButton.interactable = value;
        if (informationButton != null) informationButton.interactable = value;
        if (exitButton != null) exitButton.interactable = value;
        if (menuButton != null) menuButton.interactable = value;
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
