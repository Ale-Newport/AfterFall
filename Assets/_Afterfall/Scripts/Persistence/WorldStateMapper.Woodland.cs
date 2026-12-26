using System.Collections.Generic;
using Afterfall.Domain.Content;
using Afterfall.Domain.World;

namespace Afterfall.Persistence
{
    public sealed partial class WorldDto
    {
        /// <summary>Ground without woodland as x, z and radius (see WorldState.WoodlandClearings); null in saves made before there was any.</summary>
        public List<float[]> WoodlandClearings { get; set; }
    }

    public static partial class WorldStateMapper
    {
        static partial void WoodlandToDto(WorldState w, WorldDto dto)
        {
            dto.WoodlandClearings = new List<float[]>(w.WoodlandClearings.Count);
            foreach (WoodlandClearing c in w.WoodlandClearings) dto.WoodlandClearings.Add(new[] { c.X, c.Z, c.Radius });
        }

        static partial void WoodlandFromDto(WorldDto dto, WorldState w, ContentDatabase content, List<string> warnings)
        {
            if (dto.WoodlandClearings == null) w.WoodlandClearings.AddRange(WoodlandRules.ClearingsOf(w));
            else
                foreach (float[] c in dto.WoodlandClearings)
                    if (c != null && c.Length == 3) w.WoodlandClearings.Add(new WoodlandClearing { X = c[0], Z = c[1], Radius = c[2] });
            w.Layout.Woods.Clear(w.WoodlandClearings);
        }
    }
}
