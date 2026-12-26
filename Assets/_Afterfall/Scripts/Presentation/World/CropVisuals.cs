using System.Collections.Generic;
using Afterfall.Domain.Construction;
using Afterfall.Presentation.Art;
using UnityEngine;
using UnityEngine.Rendering;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The plants of beds, fields and pots: one part for every form a crop can have (<c>SeedStats.Form</c>), of which the
    /// view shows the one that was sown and stretches it as it grows. Every plot of a size shares its meshes, which wear
    /// the leaves of the forest.
    /// </summary>
    public static class CropVisuals
    {
        /// <summary>The names of the parts in the order of <see cref="CropKind"/>.</summary>
        private static readonly string[] Parts = { "Crops", "CropsGrain", "CropsTall", "CropsVine", "CropsFlower" };

        /// <summary>How far a ripe crop is stretched upwards by the view.</summary>
        private const float Stretch = 1.6f;

        private static readonly Dictionary<(CropKind, float, float), Mesh> Meshes = new Dictionary<(CropKind, float, float), Mesh>();

        public static void Build(Transform root, BuildingDefinition def)
        {
            if (!Soil(def, out float height, out float width, out float depth)) return;
            // One group for all of them on a part that is never scaled: the plants grow from 0.4 to 1.6 of their size, and a
            // group that shrank with them would let a sown field vanish within sight of the farm.
            Transform bed = new GameObject("Plants").transform;
            bed.SetParent(root, false);
            bed.localPosition = new Vector3(0f, height, 0f);
            var all = new Renderer[Parts.Length];
            for (int i = 0; i < Parts.Length; i++)
            {
                GameObject part = Shapes.Mesh(bed, Parts[i], Mesh((CropKind)i, width, depth), WoodsKit.Crown, Vector3.zero);
                all[i] = part.GetComponent<MeshRenderer>();
                all[i].lightProbeUsage = LightProbeUsage.Off;
                part.SetActive(i == 0);
            }
            var group = bed.gameObject.AddComponent<LODGroup>();
            group.SetLODs(new[] { new LOD(Smallest, all) });
            group.localReferencePoint = new Vector3(0f, 0.4f, 0f);
            group.size = Mathf.Max(1f, width);
        }

        /// <summary>The share of the picture's height at which a plot is no longer drawn: a field of two metres some two hundred metres away on Low, seen from the strategic view.</summary>
        private const float Smallest = 0.008f;

        /// <summary>Where the soil of a plot ends and how much of it can be planted.</summary>
        private static bool Soil(BuildingDefinition def, out float height, out float width, out float depth)
        {
            width = def.SizeX - 0.1f;
            depth = def.SizeZ - 0.1f;
            height = 0f;
            switch (def.Visual)
            {
                case "planter": height = 0.355f; return true;
                case "planter_soil": height = def.SizeY - 0.01f; return true;
                case "field": height = 0.08f; return true;
                case "pot_planter": height = def.SizeY - 0.07f; return true;
                default: return false;
            }
        }

        private static Mesh Mesh(CropKind kind, float width, float depth)
        {
            var key = (kind, width, depth);
            if (Meshes.TryGetValue(key, out Mesh mesh) && mesh != null) return mesh;
            return Meshes[key] = WoodsKit.Upload("Crop " + kind, TreeForge.Grow(kind, width, depth, Stretch));
        }
    }
}
