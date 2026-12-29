using Afterfall.Domain.AI;
using UnityEngine;

namespace Afterfall.Presentation
{
    public sealed partial class ZombieView
    {
        /// <summary>One of the usual infected, or someone from the street: the same body in the clothes they were caught in.</summary>
        public static HumanoidRig.Palette PaletteOf(ZombieState z)
        {
            bool runner = z.Archetype == "runner";
            HumanoidRig.Palette usual = PaletteFor(InfectedLook.Of((ulong)z.Id.Value, runner), runner);
            if (string.IsNullOrEmpty(z.Look)) return AsKind(usual, z.Archetype);
            HumanoidRig.Palette p = TransitFleet.StreetLook(z.Look);
            p.Skin = Color.Lerp(p.Skin, usual.Skin, .7f);
            p.Turned = true;
            p.Bitten = true;
            p.Runner = runner;
            p.Kind = KindOf(z.Archetype);
            return p;
        }
    }
}
