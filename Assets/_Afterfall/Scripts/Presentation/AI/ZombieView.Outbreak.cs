using Afterfall.Domain.AI;
using UnityEngine;

namespace Afterfall.Presentation
{
    public sealed partial class ZombieView
    {
        /// <summary>One of the usual infected, or someone from the street in the clothes they were caught in.</summary>
        private static HumanoidRig.Palette LookOf(ZombieState z)
        {
            HumanoidRig.Palette usual = PaletteFor((int)(z.Id.Value % 3));
            if (string.IsNullOrEmpty(z.Look)) return usual;
            HumanoidRig.Palette p = TransitFleet.StreetLook(z.Look);
            p.Skin = Color.Lerp(p.Skin, usual.Skin, .7f);
            return p;
        }
    }
}
