using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Collections;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// One-time authoring operation. The generated meshes and individual products are saved in the project.
public static class StoreProductMeshSplitter
{
    private const string Folder = "Assets/Models/Products/Separated";
    private const string UndoName = "Separate product packages";

    private sealed class UVChannel
    {
        public int Channel;
        public int Dimension;
        public Vector4[] Values;
    }

    private sealed class Geometry
    {
        public Vector3[] Positions;
        public Vector3[] Normals;
        public Vector4[] Tangents;
        public Color[] Colors;
        public bool ByteColors;
        public readonly List<UVChannel> UV = new List<UVChannel>();
        public int[][] Triangles;
    }

    private sealed class Piece
    {
        public int[] Vertices;
        public Bounds Bounds;
    }

    public sealed class SplitResult
    {
        public int Groups;
        public int Products;
        public string[] Assets;
    }

    [MenuItem("Tools/FreshCart/Split Selected Product Groups")]
    private static void SplitSelection()
    {
        var result = Split(Selection.gameObjects);
        Debug.Log($"Separated {result.Groups} product groups into {result.Products} packages.");
    }

    [MenuItem("Tools/FreshCart/Split Selected Product Groups", true)]
    private static bool CanSplitSelection()
        => !EditorApplication.isPlayingOrWillChangePlaymode && Selection.gameObjects.Any(g => g.GetComponent<StoreProduct>() != null);

    public static SplitResult Split(GameObject[] selected)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Separate products outside Play Mode.");

        var sources = selected.Distinct().Where(g => g != null && g.GetComponent<StoreProduct>() != null).ToArray();
        var prepared = new List<(GameObject source, Geometry geometry, List<Piece> pieces)>();
        foreach (var source in sources)
        {
            if (!source.scene.IsValid() || source.transform.childCount != 0)
                throw new InvalidOperationException($"Select a leaf product in a scene: {source.name}");
            if (source.GetComponent<MeshFilter>() == null || source.GetComponent<MeshRenderer>() == null ||
                source.GetComponent<BoxCollider>() == null || source.GetComponent<Rigidbody>() == null ||
                source.GetComponent<StoreGrabbable>() == null || source.GetComponent<StoreInteractionFeedback>() == null)
                throw new InvalidOperationException($"Incomplete product components: {source.name}");
            if (source.GetComponents<Collider>().Length != 1)
                throw new InvalidOperationException($"Expected one box collider: {source.name}");
            var mesh = source.GetComponent<MeshFilter>().sharedMesh;
            if (mesh == null || mesh.blendShapeCount != 0 || mesh.HasVertexAttribute(VertexAttribute.BlendWeight))
                throw new InvalidOperationException($"Expected a rigid product mesh: {source.name}");
            var geometry = Read(mesh);
            var pieces = FindPieces(geometry, mesh.bounds);
            if (pieces.Count > 1) prepared.Add((source, geometry, pieces));
        }

        EnsureFolder(Folder);
        Undo.IncrementCurrentGroup();
        int undoGroup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName(UndoName);
        var paths = new List<string>();
        var createdMeshes = new List<Mesh>();
        int productCount = 0;
        try
        {
            foreach (var item in prepared)
            {
                var meshes = item.pieces.Select((piece, index) => CreateMesh(item.geometry, piece, item.source.name + "_" + (index + 1).ToString("00"))).ToArray();
                createdMeshes.AddRange(meshes);
                string path = AssetDatabase.GenerateUniqueAssetPath(Folder + "/" + item.source.name + ".asset");
                AssetDatabase.CreateAsset(meshes[0], path);
                paths.Add(path);
                for (int i = 1; i < meshes.Length; i++) AssetDatabase.AddObjectToAsset(meshes[i], path);

                for (int i = 0; i < meshes.Length; i++)
                {
                    CreateProduct(item.source, item.pieces[i], meshes[i]);
                    productCount++;
                }

                // Keep the original named object as a shelf container so its hierarchy and transform remain stable.
                Undo.DestroyObjectImmediate(item.source.GetComponent<StoreProduct>());
                Undo.DestroyObjectImmediate(item.source.GetComponent<StoreInteractionFeedback>());
                Undo.DestroyObjectImmediate(item.source.GetComponent<StoreGrabbable>());
                Undo.DestroyObjectImmediate(item.source.GetComponent<BoxCollider>());
                Undo.DestroyObjectImmediate(item.source.GetComponent<Rigidbody>());
                Undo.DestroyObjectImmediate(item.source.GetComponent<MeshRenderer>());
                Undo.DestroyObjectImmediate(item.source.GetComponent<MeshFilter>());
                EditorSceneManager.MarkSceneDirty(item.source.scene);
            }
            AssetDatabase.SaveAssets();
            Undo.CollapseUndoOperations(undoGroup);
            return new SplitResult { Groups = prepared.Count, Products = productCount, Assets = paths.ToArray() };
        }
        catch
        {
            Undo.RevertAllDownToGroup(undoGroup);
            foreach (string path in paths) AssetDatabase.DeleteAsset(path);
            foreach (var mesh in createdMeshes)
                if (mesh != null && !EditorUtility.IsPersistent(mesh)) UnityEngine.Object.DestroyImmediate(mesh);
            throw;
        }
    }

    private static Geometry Read(Mesh mesh)
    {
        using (var data = MeshUtility.AcquireReadOnlyMeshData(mesh))
        {
            var d = data[0];
            if (!d.HasVertexAttribute(VertexAttribute.Position))
                throw new InvalidOperationException($"Mesh positions are unavailable: {mesh.name}");
            var result = new Geometry();
            using (var values = new NativeArray<Vector3>(d.vertexCount, Allocator.Temp))
            {
                d.GetVertices(values); result.Positions = values.ToArray();
                if (d.HasVertexAttribute(VertexAttribute.Normal)) { d.GetNormals(values); result.Normals = values.ToArray(); }
            }
            if (d.HasVertexAttribute(VertexAttribute.Tangent))
                using (var values = new NativeArray<Vector4>(d.vertexCount, Allocator.Temp))
                { d.GetTangents(values); result.Tangents = values.ToArray(); }
            if (d.HasVertexAttribute(VertexAttribute.Color))
                using (var values = new NativeArray<Color>(d.vertexCount, Allocator.Temp))
                {
                    d.GetColors(values); result.Colors = values.ToArray();
                    result.ByteColors = mesh.GetVertexAttributeFormat(VertexAttribute.Color) == VertexAttributeFormat.UNorm8;
                }
            for (int channel = 0; channel < 8; channel++)
            {
                var attribute = (VertexAttribute)((int)VertexAttribute.TexCoord0 + channel);
                if (!d.HasVertexAttribute(attribute)) continue;
                int dimension = mesh.GetVertexAttributeDimension(attribute);
                if (dimension < 2 || dimension > 4) throw new InvalidOperationException("Unsupported UV channel dimension.");
                using (var values = new NativeArray<Vector4>(d.vertexCount, Allocator.Temp))
                {
                    d.GetUVs(channel, values);
                    result.UV.Add(new UVChannel { Channel = channel, Dimension = dimension, Values = values.ToArray() });
                }
            }
            result.Triangles = new int[d.subMeshCount][];
            for (int s = 0; s < d.subMeshCount; s++)
            {
                var submesh = d.GetSubMesh(s);
                if (submesh.topology != MeshTopology.Triangles) throw new InvalidOperationException("Expected triangle topology.");
                using (var indices = new NativeArray<int>(submesh.indexCount, Allocator.Temp))
                { d.GetIndices(indices, s, true); result.Triangles[s] = indices.ToArray(); }
            }
            return result;
        }
    }

    private static int Root(int[] parents, int i)
    {
        while (parents[i] != i) { parents[i] = parents[parents[i]]; i = parents[i]; }
        return i;
    }

    private static void Join(int[] parents, int a, int b)
    {
        a = Root(parents, a); b = Root(parents, b);
        if (a != b) parents[b] = a;
    }

    private static List<Piece> FindPieces(Geometry geometry, Bounds bounds)
    {
        var vertices = geometry.Positions;
        var parents = Enumerable.Range(0, vertices.Length).ToArray();
        var used = new bool[vertices.Length];
        var positions = new Dictionary<Vector3Int, int>();
        float epsilon = Mathf.Max(bounds.size.magnitude * 1e-6f, 1e-9f);
        for (int i = 0; i < vertices.Length; i++)
        {
            // Join UV/normal seams for connectivity only; retain every original vertex and its attributes in the output.
            var key = Vector3Int.RoundToInt((vertices[i] - bounds.center) / epsilon);
            if (positions.TryGetValue(key, out int other)) Join(parents, i, other);
            else positions.Add(key, i);
        }
        foreach (var triangles in geometry.Triangles)
            for (int i = 0; i < triangles.Length; i += 3)
            {
                int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
                used[a] = used[b] = used[c] = true; Join(parents, a, b); Join(parents, a, c);
            }
        var groups = new Dictionary<int, List<int>>();
        for (int i = 0; i < vertices.Length; i++) if (used[i])
        {
            int root = Root(parents, i);
            if (!groups.TryGetValue(root, out var indices)) groups.Add(root, indices = new List<int>());
            indices.Add(i);
        }
        return groups.Values.OrderBy(indices => indices[0]).Select(indices =>
        {
            var box = new Bounds(vertices[indices[0]], Vector3.zero);
            foreach (int index in indices) box.Encapsulate(vertices[index]);
            return new Piece { Vertices = indices.ToArray(), Bounds = box };
        }).ToList();
    }

    private static Mesh CreateMesh(Geometry source, Piece piece, string name)
    {
        var map = Enumerable.Repeat(-1, source.Positions.Length).ToArray();
        for (int i = 0; i < piece.Vertices.Length; i++) map[piece.Vertices[i]] = i;
        var mesh = new Mesh { name = name, indexFormat = piece.Vertices.Length > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
        mesh.vertices = piece.Vertices.Select(i => source.Positions[i] - piece.Bounds.center).ToArray();
        if (source.Normals != null) mesh.normals = piece.Vertices.Select(i => source.Normals[i]).ToArray();
        if (source.Tangents != null) mesh.tangents = piece.Vertices.Select(i => source.Tangents[i]).ToArray();
        if (source.Colors != null)
        {
            if (source.ByteColors) mesh.colors32 = piece.Vertices.Select(i => (Color32)source.Colors[i]).ToArray();
            else mesh.colors = piece.Vertices.Select(i => source.Colors[i]).ToArray();
        }
        foreach (var uv in source.UV)
        {
            if (uv.Dimension == 2) mesh.SetUVs(uv.Channel, piece.Vertices.Select(i => (Vector2)uv.Values[i]).ToList());
            else if (uv.Dimension == 3) mesh.SetUVs(uv.Channel, piece.Vertices.Select(i => (Vector3)uv.Values[i]).ToList());
            else mesh.SetUVs(uv.Channel, piece.Vertices.Select(i => uv.Values[i]).ToList());
        }
        mesh.subMeshCount = source.Triangles.Length;
        for (int s = 0; s < source.Triangles.Length; s++)
        {
            var result = new List<int>(); var triangles = source.Triangles[s];
            for (int i = 0; i < triangles.Length; i += 3)
                if (map[triangles[i]] >= 0)
                { result.Add(map[triangles[i]]); result.Add(map[triangles[i + 1]]); result.Add(map[triangles[i + 2]]); }
            mesh.SetTriangles(result, s, false);
        }
        mesh.RecalculateBounds();
        return mesh;
    }

    private static void CreateProduct(GameObject source, Piece piece, Mesh mesh)
    {
        var child = new GameObject(mesh.name) { layer = source.layer, tag = source.tag };
        Undo.RegisterCreatedObjectUndo(child, UndoName);
        Undo.SetTransformParent(child.transform, source.transform, UndoName);
        child.transform.localPosition = piece.Bounds.center;
        child.transform.localRotation = Quaternion.identity;
        child.transform.localScale = Vector3.one;
        GameObjectUtility.SetStaticEditorFlags(child, 0);

        var filter = Undo.AddComponent<MeshFilter>(child);
        var renderer = Undo.AddComponent<MeshRenderer>(child);
        var collider = Undo.AddComponent<BoxCollider>(child);
        var body = Undo.AddComponent<Rigidbody>(child);
        var grab = Undo.AddComponent<StoreGrabbable>(child);
        var product = Undo.AddComponent<StoreProduct>(child);
        var feedback = Undo.AddComponent<StoreInteractionFeedback>(child);
        var copies = new Dictionary<UnityEngine.Object, UnityEngine.Object>
        {
            [source] = child, [source.transform] = child.transform,
            [source.GetComponent<MeshFilter>()] = filter, [source.GetComponent<MeshRenderer>()] = renderer,
            [source.GetComponent<BoxCollider>()] = collider, [source.GetComponent<Rigidbody>()] = body,
            [source.GetComponent<StoreGrabbable>()] = grab, [source.GetComponent<StoreProduct>()] = product,
            [source.GetComponent<StoreInteractionFeedback>()] = feedback
        };
        foreach (var pair in copies)
            if (pair.Key is Component original && pair.Value is Component copy && !(original is Transform))
                EditorUtility.CopySerialized(original, copy);
        foreach (var component in new Component[] { renderer, collider, body, grab, product, feedback })
        {
            var serialized = new SerializedObject(component); var property = serialized.GetIterator();
            while (property.Next(true))
                if (property.propertyType == SerializedPropertyType.ObjectReference && property.objectReferenceValue != null &&
                    copies.TryGetValue(property.objectReferenceValue, out var replacement)) property.objectReferenceValue = replacement;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
        filter.sharedMesh = mesh;
        collider.center = mesh.bounds.center;
        collider.size = mesh.bounds.size;
        grab.colliders.Clear(); grab.colliders.Add(collider);
        EditorUtility.SetDirty(grab);
        child.SetActive(source.activeSelf);
    }

    private static void EnsureFolder(string path)
    {
        var parts = path.Split('/'); string current = parts[0];
        foreach (string part in parts.Skip(1))
        {
            string next = current + "/" + part;
            if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, part);
            current = next;
        }
    }
}
