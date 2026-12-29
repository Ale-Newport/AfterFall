using System;
using System.Collections.Generic;
using Afterfall.Domain.Construction;
using Afterfall.Presentation.Art;
using UnityEngine;
using UnityEngine.Rendering;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The plants of beds, fields and pots. Every plot of a size shares its meshes: one for each form a crop can have, for
    /// each of its stages from the first leaves to the harvest, and for near and far. They wear the leaves of the forest.
    /// </summary>
    public static class CropVisuals
    {
        private static readonly Dictionary<(CropKind, CropStage, int, float, float), Mesh> Meshes = new Dictionary<(CropKind, CropStage, int, float, float), Mesh>();

        public static void Build(Transform root, BuildingDefinition def)
        {
            if (!Soil(def, out float height, out float width, out float depth)) return;
            var bed = new GameObject("Plants");
            bed.transform.SetParent(root, false);
            bed.transform.localPosition = new Vector3(0f, height, 0f);
            bed.AddComponent<CropPlants>().Prepare(width, depth);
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

        internal static Mesh Mesh(CropKind kind, CropStage stage, int level, float width, float depth)
        {
            var key = (kind, stage, level, width, depth);
            if (Meshes.TryGetValue(key, out Mesh mesh) && mesh != null) return mesh;
            return Meshes[key] = WoodsKit.Upload($"Crop {kind} {stage}", TreeForge.Grow(kind, width, depth, stage, level));
        }
    }

    /// <summary>What stands on one plot: the crop that was sown, at the stage it has reached, a little taller every day.</summary>
    public sealed class CropPlants : MonoBehaviour
    {
        /// <summary>The names of the forms (<c>SeedStats.Form</c>) in the order of <see cref="CropKind"/>.</summary>
        private static readonly string[] Forms = { "leafy", "grain", "tall", "vine", "flower" };

        /// <summary>
        /// The shares of the picture's height at which the near plants give way to the far ones, and at which a plot is no
        /// longer drawn: a field of two metres some two hundred metres away on Low, seen from the strategic view.
        /// </summary>
        private const float Near = 0.14f, Smallest = 0.008f;

        /// <summary>The growth at which the first leaves break the ground; until then there is only the bed.</summary>
        public const float Up = 0.04f;

        private readonly MeshFilter[] _meshes = new MeshFilter[TreeForge.CropLevels];
        private readonly MeshRenderer[] _drawn = new MeshRenderer[TreeForge.CropLevels];
        private Transform _plants;
        private float _width, _depth;
        private int _form = -1, _stage = -1;

        /// <summary>The stage shown; null while nothing is planted.</summary>
        public CropStage? Stage => _plants != null && _plants.gameObject.activeSelf && _stage >= 0 ? (CropStage?)_stage : null;

        internal void Prepare(float width, float depth)
        {
            _width = width;
            _depth = depth;
            _plants = new GameObject("Crops").transform;
            _plants.SetParent(transform, false);
            var levels = new LOD[TreeForge.CropLevels];
            for (int i = 0; i < levels.Length; i++)
            {
                GameObject part = Shapes.Mesh(_plants, i == 0 ? "Near" : "Far", null, WoodsKit.Crown, Vector3.zero);
                var r = part.GetComponent<MeshRenderer>();
                r.lightProbeUsage = LightProbeUsage.Off;
                _meshes[i] = part.GetComponent<MeshFilter>();
                _drawn[i] = r;
                levels[i] = new LOD(i == 0 ? Near : Smallest, new Renderer[] { r });
            }
            // The group sits on this object, which never grows: one that did would let a sown field vanish within sight of the farm.
            var group = gameObject.AddComponent<LODGroup>();
            group.SetLODs(levels);
            group.localReferencePoint = new Vector3(0f, 0.4f, 0f);
            group.size = Mathf.Max(1f, width);
            _plants.gameObject.SetActive(false);
        }

        /// <summary>What is ready looks ready: only a crop that can be harvested is golden, orange or in full bloom.</summary>
        public static CropStage StageOf(float growth) =>
            growth >= 1f ? CropStage.Ripe : growth >= 0.78f ? CropStage.Turning : growth >= 0.5f ? CropStage.Green : growth >= 0.18f ? CropStage.Young : CropStage.Sprout;

        // The colour of a bed full of first leaves, for each form: what the eye makes of them where it can no longer tell them apart.
        private static readonly Color[] FirstLeaves =
        {
            new Color(0.32f, 0.47f, 0.2f), new Color(0.5f, 0.58f, 0.26f), new Color(0.38f, 0.55f, 0.2f), new Color(0.25f, 0.44f, 0.24f), new Color(0.44f, 0.54f, 0.34f)
        };

        /// <summary>
        /// The colour of the bed they stand in, seen from <paramref name="away"/> metres. Near by it is the earth; from across
        /// the farm and from the strategic view the first leaves are smaller than a pixel, and it takes on their green, so that
        /// a sown plot can be told from bare earth: a trace of it until they are up, more as they spread. Once the crop
        /// covers the bed its own leaves do that.
        /// </summary>
        public Color Bed(Color earth, float growth, float away)
        {
            if (Stage == null) return earth;
            float green = Mathf.Lerp(0.08f, 0.55f, Mathf.InverseLerp(Up, 0.32f, growth));
            return Color.Lerp(earth, FirstLeaves[_form], green * Mathf.InverseLerp(10f, 26f, away) * (1f - Mathf.InverseLerp(0.5f, 0.8f, growth)));
        }

        /// <summary>Shows a crop of a form at its growth (0 to 1); without a name the form stays the one shown.</summary>
        public void Show(bool planted, string form, float growth)
        {
            if (_plants.gameObject.activeSelf != planted) _plants.gameObject.SetActive(planted);
            if (!planted) return;
            int kind = form == null && _form >= 0 ? _form : Math.Max(0, Array.IndexOf(Forms, form ?? Forms[0])), stage = (int)StageOf(growth);
            if (kind != _form || stage != _stage)
            {
                _form = kind;
                _stage = stage;
                for (int i = 0; i < _meshes.Length; i++) _meshes[i].sharedMesh = CropVisuals.Mesh((CropKind)kind, (CropStage)stage, i, _width, _depth);
            }
            // Seed lies in the ground: whoever has just sown sees bare earth, and a while later the first tips.
            bool up = growth >= Up;
            foreach (MeshRenderer r in _drawn)
                if (r.enabled != up) r.enabled = up;
            // Within a stage it gains the height the next one begins with.
            float tall = stage == (int)CropStage.Sprout ? Mathf.Lerp(0.2f, 1.35f, Mathf.InverseLerp(Up, 0.18f, growth))
                : stage == (int)CropStage.Young ? Mathf.Lerp(0.6f, 1.2f, Mathf.InverseLerp(0.18f, 0.5f, growth))
                : stage == (int)CropStage.Green ? Mathf.Lerp(0.72f, 1f, Mathf.InverseLerp(0.5f, 0.78f, growth)) : 1f;
            tall = Mathf.Round(tall * 50f) / 50f;
            if (_plants.localScale.y != tall) _plants.localScale = new Vector3(1f, tall, 1f);
        }
    }
}
