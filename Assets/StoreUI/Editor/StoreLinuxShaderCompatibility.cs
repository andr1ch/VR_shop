using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

// The Linux desktop simulator uses regular, non-stereo variants. GLCore cannot compile
// the unused stereo variants of these two built-in shaders.
public sealed class StoreLinuxShaderCompatibility : IPreprocessShaders
{
    public int callbackOrder => 1000;

    public void OnProcessShader(Shader shader, ShaderSnippetData snippet, IList<ShaderCompilerData> variants)
    {
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.StandaloneLinux64) return;
        if (shader.name != "Hidden/CoreSRP/CoreCopy" && shader.name != "Hidden/Universal/CoreBlitColorAndDepth") return;
        int removed = 0;
        for (int i = variants.Count - 1; i >= 0; i--)
            foreach (var keyword in variants[i].shaderKeywordSet.GetShaderKeywords())
                if (keyword.name == "STEREO_INSTANCING_ON")
                {
                    variants.RemoveAt(i);
                    removed++;
                    break;
                }
        if (removed > 0)
            Debug.Log($"[StoreLinux] Excluded {removed} unused stereo variants: {shader.name}/{snippet.passName}");
    }
}
