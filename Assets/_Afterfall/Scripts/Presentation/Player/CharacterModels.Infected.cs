using System;
using System.Collections.Generic;
using Afterfall.Presentation.Art;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>Which model and clothes an infected gets, and changing them on a body that is used again.</summary>
    public static partial class CharacterModels
    {
        /// <summary>
        /// The infected's outfits (tools/characters/dye_clothes.py): a suit's texture in another dye, dirtied and stained. The
        /// last, soaked dark red, is only the runners', so the fast ones can be told apart at a distance.
        /// </summary>
        private static readonly string[] Dyes = { "worn", "a", "b", "c", "soaked" };

        private const int Soaked = 4;

        /// <summary>
        /// Tints from here on are dyes; below it are <see cref="ClothTints"/>, and from <see cref="BiteTint"/> on the same ones again
        /// with the blood of a bite on the clothes (their own texture for each suit of the living, tools/characters/bites.py).
        /// </summary>
        private const int DyeTint = 16, BiteTint = 8;

        /// <summary>Added to a tint of the living for the other shirt of their body (<see cref="HumanoidRig.Palette.OtherShirt"/>).</summary>
        private const int OtherShirt = 64;

        private static readonly Color Grime = new Color(0.8f, 0.76f, 0.7f);

        /// <summary>Clothes with the blood of a bite, and what they are without it.</summary>
        private struct BittenCloth
        {
            public Material Material;
            public Texture2D Bloody, Clean;
            public Color BloodyTint, CleanTint;

            public void Show(bool blood)
            {
                Material.SetTexture("_BaseMap", blood ? Bloody : Clean);
                Material.SetColor("_BaseColor", blood ? BloodyTint : CleanTint);
            }
        }

        private static readonly List<BittenCloth> BittenCloths = new List<BittenCloth>();
        private static bool _showsBites = true;

        /// <summary>
        /// False without blood (the setting): then nobody's clothes show a bite. It goes for whoever is bitten already as well, as
        /// for the stains on the ground.
        /// </summary>
        public static bool ShowsBites
        {
            get => _showsBites;
            set
            {
                if (value == _showsBites) return;
                _showsBites = value;
                foreach (BittenCloth c in BittenCloths)
                    if (c.Material != null) c.Show(value);
            }
        }

        /// <summary>The same tint with the blood of a bite. Whoever wears a dye has blood enough on it.</summary>
        public static int Stained(int tint) => (tint & (OtherShirt - 1)) < BiteTint ? tint + BiteTint : tint;

        /// <summary>Height on the screen from which a survivor's body shows its full face on an infected (about five metres away).</summary>
        private const float FaceHeight = 0.3f;

        /// <summary>What an infected's eyes send out in the dark, and the share of it that is left by day, when it would burn them out to white.</summary>
        private static readonly Color EyeLight = new Color(1f, 0.74f, 0.2f) * 4.2f;

        private const float EyesByDay = 0.015f;

        /// <summary>Daylight at night (<see cref="Afterfall.Core.SimulationClock.Daylight01"/>).</summary>
        private const float Night = 0.15f;

        private static Material _glowing;
        private static float _eyesAt;

        /// <summary>The middles of the irises in the picture of the eyes (from its lower left corner), and the size of them and of the pupils.</summary>
        private static readonly Vector2 OneIris = new Vector2(0.705f, 0.704f), OtherIris = new Vector2(0.289f, 0.292f);

        private const float IrisRadius = 0.114f, PupilRadius = 0.036f;

        /// <summary>
        /// Which parts of an eye glow: the iris and, a little less, the white round it, but not the pupil or the rim of the iris. The
        /// picture itself will not do: its iris is so dark that nine tenths of the light were gone at night.
        /// </summary>
        private static Texture2D EyeGlow()
        {
            const int size = 128;
            var pixels = new Color32[size * size];
            for (int i = 0; i < pixels.Length; i++)
            {
                var at = new Vector2((i % size + 0.5f) / size, (i / size + 0.5f) / size);
                float r = Mathf.Min((at - OneIris).magnitude, (at - OtherIris).magnitude);
                float glow = Mathf.Lerp(0.02f, 1f, Mathf.InverseLerp(PupilRadius, PupilRadius * 1.4f, r)) * (r > IrisRadius ? 0.85f : 1f);
                glow *= Mathf.Lerp(0.4f, 1f, Mathf.Abs(r - IrisRadius) / (IrisRadius * 0.16f));
                byte v = (byte)(glow * 255f);
                pixels[i] = new Color32(v, v, v, 255);
            }
            var map = new Texture2D(size, size, TextureFormat.RGBA32, true, true) { name = "Glow of the infected's eyes" };
            map.SetPixels32(pixels);
            map.Apply(true, true);
            return map;
        }

        /// <summary>The eyes of all the infected: a person's, iris and pupil and all, yellowed and lit from within.</summary>
        private static Material Glowing()
        {
            if (_glowing != null) return _glowing;
            _glowing = MaterialLibrary.EmissiveInstance(new Color(1f, 0.86f, 0.42f), EyeLight);
            var eye = Resources.Load<Texture2D>(Folder + "Textures/brown_eye");
            if (eye != null)
            {
                _glowing.SetTexture("_BaseMap", eye);
                _glowing.SetTexture("_EmissionMap", EyeGlow());
            }
            _eyesAt = 0f;
            return _glowing;
        }

        /// <summary>Lets the infected's eyes glow as the light outside wants it: at full strength at night, faintly by day.</summary>
        public static void SetEyeLight(float daylight)
        {
            daylight = Mathf.Clamp01(daylight);
            if (_glowing == null || Mathf.Abs(daylight - _eyesAt) < (daylight == 0f || daylight == 1f ? 0.0005f : 0.01f)) return;
            _eyesAt = daylight;
            // By equal shares and not by equal steps: at dusk they are neither out nor glaring.
            MaterialLibrary.SetEmission(_glowing, EyeLight * Mathf.Pow(EyesByDay, Mathf.InverseLerp(Night, 1f, daylight)));
        }

        private static readonly Dictionary<Mesh, Mesh> Fronts = new Dictionary<Mesh, Mesh>(), Cleared = new Dictionary<Mesh, Mesh>();

        /// <summary>
        /// The front of a pair of eyeballs, shared by all that have them. The backs glow as well, and there is no palate before
        /// them: through a mouth wide open they shone.
        /// </summary>
        private static Mesh FrontOf(SkinnedMeshRenderer pair, Vector3 ahead)
        {
            Mesh eyes = pair.sharedMesh;
            if (eyes == null || !eyes.isReadable) return eyes;
            if (Fronts.TryGetValue(eyes, out Mesh front) && front != null) return front;
            // The way the face looks in the mesh's own axes: both eyes hang on the head, which is as it was bound.
            int head = eyes.boneWeights[0].boneIndex0;
            ahead = (pair.bones[head].localToWorldMatrix * eyes.bindposes[head]).inverse.MultiplyVector(ahead).normalized;
            Vector3[] points = eyes.vertices;
            int[] all = eyes.triangles;
            float back = float.MaxValue, tip = float.MinValue;
            foreach (Vector3 p in points)
            {
                float d = Vector3.Dot(p, ahead);
                back = Mathf.Min(back, d);
                tip = Mathf.Max(tip, d);
            }
            // Both are as far forward as each other: what lies behind this is never seen between the lids.
            float least = Mathf.Lerp(back, tip, 0.6f) * 3f;
            var kept = new List<int>(all.Length);
            for (int i = 0; i < all.Length; i += 3)
            {
                if (Vector3.Dot(points[all[i]] + points[all[i + 1]] + points[all[i + 2]], ahead) < least) continue;
                kept.Add(all[i]);
                kept.Add(all[i + 1]);
                kept.Add(all[i + 2]);
            }
            front = UnityEngine.Object.Instantiate(eyes);
            front.name = eyes.name;
            front.triangles = kept.ToArray();
            Fronts[eyes] = front;
            return front;
        }

        /// <summary>
        /// The hair without what hangs inside the head behind the lips, shared by all that have it: through an open mouth a strand
        /// of a bob was seen where the gums should be. Nearly all hair has nothing there and stays as it is.
        /// </summary>
        private static Mesh ClearOfMouth(SkinnedMeshRenderer hair, SkinnedMeshRenderer eyes, Transform body)
        {
            Mesh all = hair.sharedMesh;
            if (all == null || !all.isReadable || eyes.sharedMesh == null || !eyes.sharedMesh.isReadable) return all;
            if (Cleared.TryGetValue(all, out Mesh clear) && clear != null) return clear;
            int eyesHead = eyes.sharedMesh.boneWeights[0].boneIndex0, head = Array.IndexOf(hair.bones, eyes.bones[eyesHead]);
            if (head < 0) return all;
            // Both as they are bound, in metres to the right of the body, up and ahead.
            Matrix4x4 upright = body.worldToLocalMatrix * eyes.bones[eyesHead].localToWorldMatrix;
            Matrix4x4 eyeAt = upright * eyes.sharedMesh.bindposes[eyesHead], hairAt = upright * all.bindposes[head];
            Vector3 low = Vector3.positiveInfinity, high = Vector3.negativeInfinity;
            foreach (Vector3 p in eyes.sharedMesh.vertices)
            {
                low = Vector3.Min(low, eyeAt.MultiplyPoint3x4(p));
                high = Vector3.Max(high, eyeAt.MultiplyPoint3x4(p));
            }
            var mouth = new Bounds();
            float middle = (low.x + high.x) * 0.5f, level = (low.y + high.y) * 0.5f;
            mouth.SetMinMax(new Vector3(middle - 0.03f, level - 0.1f, high.z - 0.06f), new Vector3(middle + 0.03f, level - 0.03f, high.z));
            Vector3[] points = all.vertices;
            int[] corners = all.triangles;
            var kept = new List<int>(corners.Length);
            for (int i = 0; i < corners.Length; i += 3)
            {
                if (mouth.Contains(hairAt.MultiplyPoint3x4((points[corners[i]] + points[corners[i + 1]] + points[corners[i + 2]]) / 3f))) continue;
                kept.Add(corners[i]);
                kept.Add(corners[i + 1]);
                kept.Add(corners[i + 2]);
            }
            clear = all;
            if (kept.Count < corners.Length)
            {
                clear = UnityEngine.Object.Instantiate(all);
                clear.name = all.name;
                clear.triangles = kept.ToArray();
            }
            Cleared[all] = clear;
            return clear;
        }

        /// <summary>What a part is made of once the body is dead: the light goes out of an infected's eyes.</summary>
        public static Material Dulled(Material m) => m == Glowing() ? MaterialLibrary.Lit(new Color(0.42f, 0.4f, 0.33f), 0.55f) : m;

        private static readonly Color SoakedCloth = new Color(0.82f, 0.4f, 0.34f);

        /// <summary>
        /// What uniforms are dyed, after the dyes of <see cref="Dyes"/>: police, army, fire service; then the living on duty, whose
        /// clothes are neither dyed over nor dirty (a soldier's are camouflaged: a texture of its own).
        /// </summary>
        private static readonly Color[] Uniforms = { new Color(0.3f, 0.34f, 0.48f), new Color(0.62f, 0.62f, 0.42f), new Color(0.86f, 0.72f, 0.48f), Color.white, Color.white };

        /// <summary>The brown leather of a soldier's boots.</summary>
        private static readonly Color BootLeather = new Color(0.26f, 0.17f, 0.105f);

        /// <summary>The body in uniform: overalls make the best one.</summary>
        internal const string UniformBody = BodyCast.Soldier;

        private const int UniformTint = DyeTint + 5, ToneShift = 8, ArmyTint = UniformTint + (HumanoidRig.BodyKind.Guard - HumanoidRig.BodyKind.Police);

        /// <summary>The skin of the infected: grey-green and clammy; bloodless; bruised and sallow.</summary>
        private static readonly Color[] SkinTones = { new Color(0.66f, 0.72f, 0.6f), new Color(0.93f, 0.97f, 0.95f), new Color(0.63f, 0.62f, 0.4f) };

        /// <summary>
        /// The tint of an instance: an index into the shared materials, never a material of its own. The low byte is that of the
        /// clothes, the next the tone of the skin.
        /// </summary>
        public static int TintOf(HumanoidRig.Palette p) => ClothOf(p) | (p.Kind == HumanoidRig.BodyKind.Screamer ? 1 : p.Kind == HumanoidRig.BodyKind.Bloated ? 2 : 0) << ToneShift;

        private static int ClothOf(HumanoidRig.Palette p)
        {
            if (p.Kind >= HumanoidRig.BodyKind.Police) return UniformTint + (p.Kind - HumanoidRig.BodyKind.Police);
            if (!string.IsNullOrEmpty(p.Model)) return DyeTint + (p.Runner ? Soaked : ((p.Dye % Soaked) + Soaked) % Soaked);
            int own = ((p.Variant % ClothTints.Length) + ClothTints.Length) % ClothTints.Length;
            return (p.Bitten ? Stained(own) : own) | (p.OtherShirt ? OtherShirt : 0);
        }

        /// <summary>The tint of what has no dyed texture (shoes and hats of the dyed outfits too).</summary>
        private static Color ClothTint(int index) => index >= UniformTint ? Uniforms[index - UniformTint] : index == DyeTint + Soaked ? SoakedCloth : ClothTints[index % DyeTint % BiteTint % ClothTints.Length];

        /// <summary>A suit's texture in one of the dyes or with the blood of a bite, or null where there is none. Uniforms are dyed over a light one of their own.</summary>
        private static Texture2D Dyed(Part part, int tint, bool other)
        {
            const string plain = "_diffuse";
            if (tint < BiteTint || part.kind != "cloth" || !part.albedo.EndsWith(plain, StringComparison.Ordinal) || part.albedo.IndexOf("suit", StringComparison.Ordinal) < 0) return null;
            string suit = Folder + part.albedo.Substring(0, part.albedo.Length - plain.Length) + "_";
            if (tint == ArmyTint) return Resources.Load<Texture2D>(suit + "army");
            if (tint < DyeTint) return Resources.Load<Texture2D>((other ? Folder + part.other + "_" : suit) + "bitten");
            Texture2D uniform = tint >= UniformTint ? Resources.Load<Texture2D>(suit + "uniform") : null;
            return uniform != null ? uniform : Resources.Load<Texture2D>(suit + Dyes[tint >= UniformTint ? 0 : tint - DyeTint]);
        }

        /// <summary>Loads the infected's clothes in every dye, and those of the living as a bite leaves them, so none is read from the disk when one of them comes into view.</summary>
        private static void PreloadDyes()
        {
            foreach (string[] set in new[] { SurvivorsMale, SurvivorsFemale })
                for (int i = set == SurvivorsMale ? 1 : 0; i < set.Length; i++)
                    foreach (Part p in Load(set[i])?.parts ?? System.Array.Empty<Part>())
                        if (p.kind == "cloth")
                        {
                            MaterialFor(p, false, BiteTint);
                            if (!string.IsNullOrEmpty(p.other)) MaterialFor(p, false, BiteTint | OtherShirt);
                        }
            foreach (string[] set in Everybody)
                foreach (string name in set)
                {
                    Manifest m = name.StartsWith("survivor", StringComparison.Ordinal) ? null : Load(name);
                    if (m == null) continue;
                    foreach (Part p in m.parts)
                        for (int d = 0; d < (p.kind != "cloth" ? 1 : name == UniformBody ? ArmyTint - DyeTint : Dyes.Length); d++) MaterialFor(p, true, DyeTint + d);
                }
            Manifest soldier = Load(BodyCast.Soldier);
            if (soldier == null) return;
            foreach (Part p in soldier.parts) MaterialFor(p, false, ArmyTint);
        }

        /// <summary>Gives the parts of an existing instance the shared materials of another tint.</summary>
        public static void Retint(List<Renderer> renderers, string model, bool infected, int tint)
        {
            Manifest manifest = string.IsNullOrEmpty(model) ? null : Load(model);
            if (manifest == null) return;
            foreach (Renderer r in renderers)
            {
                if (!(r is SkinnedMeshRenderer skinned)) continue;
                Part part = PartOf(manifest, skinned.gameObject.name) ?? PartOf(manifest, skinned.sharedMesh != null ? skinned.sharedMesh.name : "");
                if (part != null && (part.kind == "cloth" || (infected && part.kind == "skin"))) skinned.sharedMaterial = MaterialFor(part, infected, tint);
            }
        }

        private static Part PartOf(Manifest manifest, string mesh)
        {
            foreach (Part p in manifest.parts)
                if (string.Equals(p.mesh, mesh, StringComparison.Ordinal)) return p;
            return null;
        }
    }
}
