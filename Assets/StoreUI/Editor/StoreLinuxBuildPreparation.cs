using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine.XR.OpenXR;

// OpenXR's helper preloads settings even on Linux, where its native loader is absent.
// Those settings also reference Android-only features with incompatible player layouts.
public sealed class StoreLinuxBuildPreparation : IPreprocessBuildWithReport
{
    public int callbackOrder => 1000;

    public void OnPreprocessBuild(BuildReport report)
    {
        if (report.summary.platform != BuildTarget.StandaloneLinux64) return;
        var assets = PlayerSettings.GetPreloadedAssets();
        PlayerSettings.SetPreloadedAssets(assets.Where(asset => !(asset is OpenXRSettings)).ToArray());
    }
}
