#if UNITY_STANDALONE_LINUX && !UNITY_EDITOR
using UnityEngine;
using UnityEngine.XR.Management;

// This deliverable targets the desktop simulator: OpenXR 1.17 has no Linux native loader.
public static class StoreLinuxPlayerSimulation
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Prepare()
    {
        // These setters exist only in the Editor; update the serialized player data in memory.
        foreach (var settings in Resources.FindObjectsOfTypeAll<XRGeneralSettings>())
            JsonUtility.FromJsonOverwrite("{\"m_InitManagerOnStart\":false}", settings);
        var simulator = Resources.Load<ScriptableObject>("XRDeviceSimulatorSettings");
        if (simulator != null)
            JsonUtility.FromJsonOverwrite("{\"m_AutomaticallyInstantiateSimulatorPrefab\":true,\"m_AutomaticallyInstantiateInEditorOnly\":false}", simulator);
    }
}
#endif
