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
            for (int i = 0; i < Parts.Length; i++)
            {
                GameObject part = Shapes.Mesh(root, Parts[i], Mesh((CropKind)i, width, depth), WoodsKit.Crown, new Vector3(0f, height, 0f));
                var r = part.GetComponent<MeshRenderer>();
                r.lightProbeUsage = LightProbeUsage.Off;
                // Too small to see beyond some eighty metres.
                part.AddComponent<LODGroup>().SetLODs(new[] { new LOD(0.022f, new Renderer[] { r }) });
                part.SetActive(i == 0);
            }
        }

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
