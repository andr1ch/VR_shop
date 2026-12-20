#if UNITY_STANDALONE && !UNITY_EDITOR
using UnityEngine;
using UnityEngine.XR.Management;

// Desktop builds use simulation when no XR device is active.
public static class StoreLinuxPlayerSimulation
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Prepare()
    {
#if UNITY_STANDALONE_LINUX
        // OpenXR 1.17 has no Linux native loader.
        foreach (var settings in Resources.FindObjectsOfTypeAll<XRGeneralSettings>())
            JsonUtility.FromJsonOverwrite("{\"m_InitManagerOnStart\":false}", settings);
#endif
        var simulator = Resources.Load<ScriptableObject>("XRDeviceSimulatorSettings");
        if (simulator != null)
            JsonUtility.FromJsonOverwrite("{\"m_AutomaticallyInstantiateSimulatorPrefab\":true,\"m_AutomaticallyInstantiateInEditorOnly\":false}", simulator);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void SelectInputMode()
    {
        var simulator = Resources.Load<ScriptableObject>("XRDeviceSimulatorSettings" );
        if (simulator != null && UnityEngine.XR.XRSettings.isDeviceActive)
            JsonUtility.FromJsonOverwrite("{\"m_AutomaticallyInstantiateSimulatorPrefab\":false}", simulator);
    }
}
#endif
