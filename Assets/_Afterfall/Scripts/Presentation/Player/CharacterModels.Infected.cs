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

        /// <summary>Tints from here on are dyes; below it are <see cref="ClothTints"/>.</summary>
        private const int DyeTint = 16;

        /// <summary>Height on the screen from which a survivor's body shows its full face on an infected (about five metres away).</summary>
        private const float FaceHeight = 0.3f;

        private static Material Glowing() => MaterialLibrary.Emissive(new Color(1f, 0.86f, 0.42f), new Color(1f, 0.74f, 0.2f) * 3.2f);

        private static readonly Dictionary<Mesh, Mesh> Fronts = new Dictionary<Mesh, Mesh>();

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

        /// <summary>What a part is made of once the body is dead: the light goes out of an infected's eyes.</summary>
        public static Material Dulled(Material m) => m == Glowing() ? MaterialLibrary.Lit(new Color(0.42f, 0.4f, 0.33f), 0.55f) : m;

        private static readonly Color SoakedCloth = new Color(0.82f, 0.4f, 0.34f);

        /// <summary>
        /// What uniforms are dyed, after the dyes of <see cref="Dyes"/>: police, army, fire service; then the living on duty, whose
        /// clothes are neither dyed over nor dirty (a soldier's are camouflaged: a texture of its own).
        /// </summary>
        private static readonly Color[] Uniforms = { new Color(0.3f, 0.34f, 0.48f), new Color(0.62f, 0.62f, 0.42f), new Color(0.86f, 0.72f, 0.48f), Color.white, Color.white };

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

        private static int ClothOf(HumanoidRig.Palette p) => p.Kind >= HumanoidRig.BodyKind.Police ? UniformTint + (p.Kind - HumanoidRig.BodyKind.Police) : string.IsNullOrEmpty(p.Model) ? ((p.Variant % ClothTints.Length) + ClothTints.Length) % ClothTints.Length
            : DyeTint + (p.Runner ? Soaked : ((p.Dye % Soaked) + Soaked) % Soaked);

        /// <summary>The tint of what has no dyed texture (shoes and hats of the dyed outfits too).</summary>
        private static Color ClothTint(int index) => index >= UniformTint ? Uniforms[index - UniformTint] : index == DyeTint + Soaked ? SoakedCloth : ClothTints[index % DyeTint % ClothTints.Length];

        /// <summary>A suit's texture in one of the dyes, or null where there is none. Uniforms are dyed over a light one of their own.</summary>
        private static Texture2D Dyed(Part part, int tint)
        {
            const string plain = "_diffuse";
            if (tint < DyeTint || part.kind != "cloth" || !part.albedo.EndsWith(plain, StringComparison.Ordinal) || part.albedo.IndexOf("suit", StringComparison.Ordinal) < 0) return null;
            string suit = Folder + part.albedo.Substring(0, part.albedo.Length - plain.Length) + "_";
            if (tint == ArmyTint) return Resources.Load<Texture2D>(suit + "army");
            Texture2D uniform = tint >= UniformTint ? Resources.Load<Texture2D>(suit + "uniform") : null;
            return uniform != null ? uniform : Resources.Load<Texture2D>(suit + Dyes[tint >= UniformTint ? 0 : tint - DyeTint]);
        }

        /// <summary>Loads the infected's clothes in every dye, so none is read from the disk when one of them comes into view.</summary>
        private static void PreloadDyes()
        {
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
