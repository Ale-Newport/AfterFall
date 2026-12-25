using System;
using System.Collections.Generic;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>Which model and clothes an infected gets, and changing them on a body that is used again.</summary>
    public static partial class CharacterModels
    {
        /// <summary>Clothes soaked dark red: only the runners', so the fast ones can be told apart at a distance.</summary>
        private const int RunnerTint = 5;

        private static readonly Color SoakedCloth = new Color(0.82f, 0.4f, 0.34f);

        /// <summary>The tint of an instance's clothes: an index into the shared materials, never a material of its own.</summary>
        public static int TintOf(HumanoidRig.Palette p) => p.Runner && !p.Turned ? RunnerTint : ((p.Variant % ClothTints.Length) + ClothTints.Length) % ClothTints.Length;

        private static Color ClothTint(int index) => index == RunnerTint ? SoakedCloth : ClothTints[index];

        /// <summary>Gives the parts of an existing instance the shared materials of another tint.</summary>
        public static void Retint(List<Renderer> renderers, string model, bool infected, int tint)
        {
            Manifest manifest = string.IsNullOrEmpty(model) ? null : Load(model);
            if (manifest == null) return;
            foreach (Renderer r in renderers)
            {
                if (!(r is SkinnedMeshRenderer skinned)) continue;
                Part part = PartOf(manifest, skinned.gameObject.name) ?? PartOf(manifest, skinned.sharedMesh != null ? skinned.sharedMesh.name : "");
                if (part != null && part.kind == "cloth") skinned.sharedMaterial = MaterialFor(part, infected, tint);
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
