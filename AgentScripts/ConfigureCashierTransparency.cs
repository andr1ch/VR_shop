using System;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

// Run in Edit mode through Pipeline script run. RGB textures already contain their original Opacity maps in alpha.
public static class ConfigureCashierTransparency
{
    public static object Main()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play mode first.");
        AssetDatabase.Refresh();
        const string modelPath = "Assets/Models/Characters/Cashier/Cashier.fbx";
        var importer = (ModelImporter)AssetImporter.GetAtPath(modelPath);
        foreach (var item in new[] { ("Eyebrow", "Material.006"), ("Hair", "Material.007"), ("Bang", "Material.008") })
        {
            string texturePath = "Assets/Textures/Characters/Cashier/" + item.Item1 + "_Mat_Base_Color.png";
            var textureImporter = (TextureImporter)AssetImporter.GetAtPath(texturePath);
            textureImporter.alphaSource = TextureImporterAlphaSource.FromInput;
            textureImporter.alphaIsTransparency = true;
            textureImporter.mipMapsPreserveCoverage = true;
            float cutoff = item.Item1 == "Eyebrow" ? .5f : .25f;
            textureImporter.alphaTestReferenceValue = cutoff;
            textureImporter.SaveAndReimport();
            string materialPath = "Assets/Materials/Characters/Cashier/Cashier_" + item.Item1 + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, materialPath);
            }
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath));
            material.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath));
            material.SetFloat("_Surface", 0);
            material.SetFloat("_AlphaClip", 1);
            material.SetFloat("_Cutoff", cutoff);
            material.SetFloat("_Cull", 0);
            material.SetFloat("_Smoothness", .15f);
            material.EnableKeyword("_ALPHATEST_ON");
            material.SetOverrideTag("RenderType", "TransparentCutout");
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            material.doubleSidedGI = true;
            EditorUtility.SetDirty(material);
            importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), item.Item2), material);
        }
        AssetDatabase.SaveAssets();
        importer.SaveAndReimport();
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath).GetComponentInChildren<SkinnedMeshRenderer>();
        var cashier = GameObject.Find("_NPC/Cashier");
        var renderer = cashier.GetComponentInChildren<SkinnedMeshRenderer>();
        Undo.RecordObject(renderer, "Fix cashier hair and eyebrows");
        renderer.sharedMesh = source.sharedMesh;
        renderer.sharedMaterials = source.sharedMaterials;
        PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
        EditorSceneManager.MarkSceneDirty(cashier.scene);
        EditorSceneManager.SaveScene(cashier.scene);
        return new { materials = renderer.sharedMaterials.Select(m => m.name).ToArray(), submeshes = renderer.sharedMesh.subMeshCount };
    }
}
