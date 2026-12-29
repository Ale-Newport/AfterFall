using System;
using System.Collections.Generic;
using Afterfall.Presentation.Art;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The skinned human models in Resources/Characters, made from MakeHuman CC0 assets with MPFB
    /// (tools/characters/build_characters.py). Each model has a manifest (<c>name.json</c>) naming its
    /// mesh parts and their textures; materials are built here from three URP Lit material assets
    /// (opaque, opaque with a normal map, alpha-cut and double-sided) and shared between characters.
    /// The infected use the same pipeline with greyed, bloodless skin, grimy clothes and glowing eyes.
    /// </summary>
    public static partial class CharacterModels
    {
        [Serializable]
        public sealed class Part
        {
            public string mesh = "";
            public string kind = "";
            public string albedo = "";
            public string normal = "";

            /// <summary>The albedo on somebody who lives, where the clothes are the survivor's: those are his alone.</summary>
            public string living = "";

            /// <summary>The albedo of the other shirt, for a body that wears the suit of another one ("" where there is none).</summary>
            public string other = "";
            public int triangles;
            public int lod;
            public string[] expressions = Array.Empty<string>();

            /// <summary>For the brows: the hair that goes with them (set when the manifest is loaded).</summary>
            [NonSerialized] public string hair = "";
        }

        [Serializable]
        public sealed class Manifest
        {
            public string name = "";
            public string role = "";
            public bool female;
            public bool skirt;
            public int triangles;
            public Part[] parts = Array.Empty<Part>();
        }

        private const string Folder = "Characters/";
        // By the number they are picked by; the first of the men is the player's own (BodyCast).
        private static readonly string[] SurvivorsMale = { BodyCast.Player, BodyCast.Men[0], BodyCast.Men[1], BodyCast.Men[2] };
        private static readonly string[] SurvivorsFemale = BodyCast.Women;
        private static readonly string[][] Everybody = { SurvivorsMale, SurvivorsFemale, BodyCast.InfectedMen, BodyCast.InfectedWomen };

        /// <summary>Clothes are tinted by the instance's variant (shared materials, one per tint).</summary>
        private static readonly Color[] ClothTints =
        {
            Color.white, new Color(0.8f, 0.85f, 0.95f), new Color(0.95f, 0.88f, 0.72f), new Color(0.8f, 0.9f, 0.76f), new Color(0.9f, 0.78f, 0.74f)
        };

        /// <summary>Screen heights where a model drops to its decimated parts, and where it is no longer drawn.</summary>
        public const float Lod1Height = 0.11f, CullHeight = 0.006f;

        /// <summary>False (or <c>-afterfall-no-character-lod</c>) draws the full parts at every distance and hides the decimated ones.</summary>
        public static bool Lods = Array.IndexOf(Environment.GetCommandLineArgs(), "-afterfall-no-character-lod") < 0;

        private static readonly Dictionary<string, Manifest> Manifests = new Dictionary<string, Manifest>();
        private static readonly Dictionary<string, GameObject> Models = new Dictionary<string, GameObject>();
        private static readonly Dictionary<string, Material> Materials = new Dictionary<string, Material>();
        private static Material _opaque, _normal, _cutout;
        private static bool? _available;

        /// <summary>
        /// Set false to fall back to the procedural characters everywhere (tests, comparisons); the
        /// <c>-afterfall-procedural-characters</c> command-line flag does the same.
        /// </summary>
        public static bool Enabled = Array.IndexOf(Environment.GetCommandLineArgs(), "-afterfall-procedural-characters") < 0;

        /// <summary>True when the character assets are present in this build.</summary>
        public static bool Available
        {
            get
            {
                if (_available == null) _available = Resources.Load<TextAsset>(Folder + "survivor_m") != null;
                return _available.Value;
            }
        }

        /// <summary>
        /// Loads every model, manifest, texture and material up front (during the loading screen), so
        /// the first infected or survivor to come into view does not stall a frame.
        /// </summary>
        public static void Preload()
        {
            if (!Enabled || !Available) return;
            foreach (string[] set in Everybody)
                foreach (string name in set)
                {
                    Manifest m = Load(name);
                    if (m == null) continue;
                    if (!Models.ContainsKey(name)) Models[name] = Resources.Load<GameObject>(Folder + name);
                    bool infected = m.role == "infected";
                    foreach (Part p in m.parts)
                    {
                        MaterialFor(p, infected, 0);
                        if (!string.IsNullOrEmpty(p.other)) MaterialFor(p, infected, OtherShirt);
                    }
                }
            PreloadDyes();
        }

        /// <summary>The model for a palette: the player's look, a colonist or an infected (chosen by variant); who turned keeps the model they had.</summary>
        public static string Pick(HumanoidRig.Palette p, bool infected)
        {
            if (!string.IsNullOrEmpty(p.Model)) return p.Model;
            if (infected && !p.Turned) return BodyCast.Infected(p.Female, p.Variant);
            return p.Backpack ? p.Female ? BodyCast.Women[0] : BodyCast.Player : BodyCast.Living(p.Female, p.Variant);
        }

        /// <summary>The variant that <see cref="Pick"/> and <see cref="TintOf"/> take for this model in this tint, for somebody of the living.</summary>
        public static int VariantOf(string model, bool female, int tint)
        {
            string[] set = female ? SurvivorsFemale : SurvivorsMale;
            int v = Math.Max(female ? 0 : 1, Array.IndexOf(set, model));
            // There is no common divisor of models and tints, so every pair comes round.
            while (v % ClothTints.Length != tint) v += set.Length;
            return v;
        }

        public static Manifest Load(string name)
        {
            if (Manifests.TryGetValue(name, out Manifest m)) return m;
            var text = Resources.Load<TextAsset>(Folder + name);
            m = text != null ? JsonUtility.FromJson<Manifest>(text.text) : null;
            if (m != null) MatchBrows(m);
            Manifests[name] = m;
            return m;
        }

        /// <summary>
        /// A new instance of the model with its materials, or null when the model is missing.
        /// Renderers are returned so the rig can hide them (first person, vehicles).
        /// </summary>
        public static GameObject Instantiate(string name, Transform parent, bool infected, List<Renderer> renderers, int tint = 0)
        {
            Manifest manifest = Load(name);
            if (manifest == null) return null;
            if (!Models.TryGetValue(name, out GameObject prefab) || prefab == null)
            {
                prefab = Resources.Load<GameObject>(Folder + name);
                Models[name] = prefab;
            }
            if (prefab == null) return null;
            GameObject go = UnityEngine.Object.Instantiate(prefab, parent, false);
            go.name = "Model_" + name;
            var parts = new Dictionary<string, Part>(StringComparer.Ordinal);
            foreach (Part p in manifest.parts) parts[p.mesh] = p;
            var near = new List<Renderer>();
            var far = new List<Renderer>();
            // A survivor's body has a face of sixteen thousand triangles: on an infected only close by, for a crowd is made of them.
            bool heavy = infected && manifest.role != "infected" && Lods;
            Renderer face = null, plain = null;
            SkinnedMeshRenderer eyes = null;
            var hair = new List<SkinnedMeshRenderer>();
            foreach (SkinnedMeshRenderer r in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (!parts.TryGetValue(r.gameObject.name, out Part part) && !parts.TryGetValue(r.sharedMesh != null ? r.sharedMesh.name : "", out part))
                {
                    r.enabled = false;
                    continue;
                }
                r.sharedMaterial = MaterialFor(part, infected, tint);
                if (part.kind == "eyes" && part.lod == 0) eyes = r;
                if (part.kind == "hair") hair.Add(r);
                if (infected && part.kind == "eyes") r.sharedMesh = FrontOf(r, go.transform.forward);
                r.updateWhenOffscreen = false;
                r.skinnedMotionVectors = false;
                bool small = part.kind == "lashes" || part.kind == "eyes";
                r.shadowCastingMode = small ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.On;
                if (part.lod == 1)
                {
                    // The decimated copy casts no shadow and has no face to animate.
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    far.Add(r);
                    if (heavy && part.kind == "skin") plain = r;
                }
                else
                {
                    near.Add(r);
                    if (heavy && part.kind == "skin") face = r;
                }
                renderers?.Add(r);
            }
            if (eyes != null)
                foreach (SkinnedMeshRenderer r in hair) r.sharedMesh = ClearOfMouth(r, eyes, go.transform);
            // Distant characters draw their decimated parts (models built before LODs have none).
            if (far.Count > 0 && !Lods)
                foreach (Renderer r in far)
                {
                    r.enabled = false;
                    renderers?.Remove(r);
                }
            else if (far.Count > 0)
            {
                LODGroup group = go.AddComponent<LODGroup>();
                if (face != null && plain != null)
                {
                    var close = near.ToArray();
                    near[near.IndexOf(face)] = plain;
                    plain.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                    group.SetLODs(new[] { new LOD(FaceHeight, close), new LOD(Lod1Height, near.ToArray()), new LOD(CullHeight, far.ToArray()) });
                }
                else group.SetLODs(new[] { new LOD(Lod1Height, near.ToArray()), new LOD(CullHeight, far.ToArray()) });
                group.RecalculateBounds();
            }
            return go;
        }

        private static Material MaterialFor(Part part, bool infected, int tintIndex)
        {
            if (infected && part.kind == "eyes") return Glowing();
            int tone = infected && part.kind == "skin" ? tintIndex >> ToneShift : 0;
            bool other = (tintIndex & OtherShirt) != 0 && !string.IsNullOrEmpty(part.other);
            tintIndex = part.kind == "cloth" ? tintIndex & (OtherShirt - 1) : 0;
            // Who turned still wears what they wore: only the usual infected have dyes.
            string cloth = infected && tintIndex >= DyeTint ? part.albedo : other ? part.other : string.IsNullOrEmpty(part.living) ? part.albedo : part.living;
            string key = $"{part.kind}:{cloth}:{part.normal}:{(infected ? 1 : 0)}:{tintIndex}{(tone > 0 ? ":" + tone : "")}{part.hair}";
            if (Materials.TryGetValue(key, out Material m) && m != null) return m;
            if (part.kind == "lashes") return Materials[key] = Fine(part, infected, key);
            bool cutout = part.kind == "hair";
            bool normal = !cutout && !string.IsNullOrEmpty(part.normal);
            Material template = cutout ? Base(ref _cutout, "AfterfallCharacterCutout") : normal ? Base(ref _normal, "AfterfallCharacterNormal") : Base(ref _opaque, "AfterfallCharacter");
            m = new Material(template) { name = "Character " + key, enableInstancing = true };
            bool bitten = part.kind == "cloth" && tintIndex >= BiteTint && tintIndex < DyeTint;
            // The unmarked shoes and the army boots share plain leather on both levels of detail.
            bool boots = part.kind == "boots" || tintIndex == ArmyTint && part.albedo.IndexOf("shoes", StringComparison.Ordinal) >= 0;
            Texture2D dyed = infected || bitten || tintIndex == ArmyTint ? Dyed(part, tintIndex, other) : null, albedo = boots ? null : dyed != null ? dyed : Resources.Load<Texture2D>(Folder + cloth);
            if (albedo != null) m.SetTexture("_BaseMap", albedo);
            if (normal)
            {
                var bump = Resources.Load<Texture2D>(Folder + part.normal);
                if (bump != null) m.SetTexture("_BumpMap", bump);
            }
            Color tint = boots ? BootLeather : Color.white;
            float smooth = boots ? 0.38f : part.kind == "skin" ? 0.32f : part.kind == "eyes" ? 0.85f : part.kind == "hair" ? 0.22f : 0.12f;
            if (infected)
            {
                switch (part.kind)
                {
                    // Dark skin turns ashen instead of darker still.
                    case "skin": tint = SkinTones[tone] * (part.albedo.IndexOf("darkskinned", StringComparison.Ordinal) >= 0 ? 1.55f : 1f); smooth = 0.42f; break;
                    // Whoever has just turned has not lain in the dirt yet.
                    case "cloth": tint = bitten ? Color.white : Grime; smooth = 0.08f; break;
                    case "hair": tint = new Color(0.7f, 0.68f, 0.64f); break;
                }
            }
            // Dirt and blood are in the dyed textures already.
            m.SetColor("_BaseColor", dyed != null && !bitten ? new Color(0.94f, 0.92f, 0.89f) * (tintIndex >= UniformTint ? ClothTint(tintIndex) : Color.white) : tint * ClothTint(tintIndex));
            if (bitten && dyed != null)
            {
                // Without the blood it is the dirt that tells whoever has turned from the living.
                var stained = new BittenCloth { Material = m, Bloody = dyed, Clean = Resources.Load<Texture2D>(Folder + cloth), BloodyTint = ClothTint(tintIndex), CleanTint = (infected ? Grime : Color.white) * ClothTint(tintIndex) };
                BittenCloths.Add(stained);
                stained.Show(ShowsBites);
            }
            m.SetFloat("_Smoothness", smooth);
            Materials[key] = m;
            return m;
        }

        private static Material Base(ref Material slot, string name)
        {
            if (slot != null) return slot;
            slot = Resources.Load<Material>("Materials/" + name) ?? MaterialLibrary.Lit(Color.white);
            return slot;
        }
    }
}
