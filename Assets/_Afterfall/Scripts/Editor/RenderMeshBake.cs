using System;
using System.Diagnostics;
using System.IO;
using Afterfall.Presentation;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Afterfall.EditorTools
{
    /// <summary>Offline glTF preprocessing of shared static render geometry. The player loads native Mesh assets.</summary>
    public static class RenderMeshBake
    {
        [Serializable]
        private sealed class Geometry
        {
            public Vector3[] vertices, normals;
            public Vector2[] uv;
            public Color[] colors;
            public int[] indices;
        }

        [MenuItem("Afterfall/World/Bake shared render meshes")]
        public static void Run()
        {
            string pack = Environment.GetEnvironmentVariable("GLTFPACK") ?? "gltfpack";
            const string dest = "Assets/_Afterfall/Resources/MeshLOD";
            Directory.CreateDirectory(dest);
            for (int i = 0; i < 4; i++)
            {
                Bake(MeshFactory.NaturePine(i)[1], "PineCrown" + i, pack, dest);
                Bake(MeshFactory.NatureBirch(i)[1], "BirchCrown" + i, pack, dest);
            }
            Bake(MeshFactory.Vehicle("sedan", Color.white, 0.34f).WheelRim, "SedanRim", pack, "Logs/mesh-bake");
            Bake(MeshFactory.GableRoof(), "Gable", pack, "Logs/mesh-bake");
            AssetDatabase.SaveAssets();
        }

        private static void Bake(Mesh source, string name, string pack, string dest)
        {
            string directory = Path.GetFullPath(Path.Combine("Logs/mesh-bake", name));
            Directory.CreateDirectory(directory);
            var input = new Geometry { vertices = source.vertices, normals = source.normals, colors = source.colors,
                uv = source.uv, indices = source.triangles };
            File.WriteAllText(Path.Combine(directory, "source.json"), JsonUtility.ToJson(input));
            var start = new ProcessStartInfo("python3") { UseShellExecute = false };
            // File paths can include spaces on either desktop platform.
            start.Arguments = $"\"tools/mesh/pack.py\" \"{directory}\" \"{pack}\" 0.4";
            using (var process = Process.Start(start))
            {
                process.WaitForExit();
                if (process.ExitCode != 0) throw new InvalidOperationException("gltfpack failed for " + name);
            }
            var lod = JsonUtility.FromJson<Geometry>(File.ReadAllText(Path.Combine(directory, "result.json")));
            if (lod.vertices.Length == 0 || lod.indices.Length == 0 || lod.indices.Length > input.indices.Length)
                throw new InvalidDataException("Invalid output for " + name);
            Debug.Log($"[Mesh bake] {name}: {source.vertexCount} -> {lod.vertices.Length} vertices, {input.indices.Length / 3} -> {lod.indices.Length / 3} triangles");
            if (!dest.StartsWith("Assets/", StringComparison.Ordinal)) return;
            string path = dest + "/" + name + ".asset";
            Mesh baked = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool fresh = baked == null;
            if (fresh) baked = new Mesh { name = name };
            else baked.Clear();
            baked.vertices = lod.vertices;
            baked.normals = lod.normals;
            baked.colors = lod.colors;
            baked.uv = lod.uv;
            baked.triangles = lod.indices;
            baked.RecalculateBounds();
            if ((baked.bounds.center - source.bounds.center).magnitude > source.bounds.size.magnitude * 0.03f)
                throw new InvalidDataException("LOD pivot or bounds changed for " + name);
            if (fresh) AssetDatabase.CreateAsset(baked, path);
            else EditorUtility.SetDirty(baked);
        }
    }
}
