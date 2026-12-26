using System;
using System.Collections.Generic;

namespace Afterfall.Domain.World
{
    public sealed partial class BasinWorld
    {
        /// <summary>
        /// The parts of the coast that light the sky at night (<see cref="SkyGlow"/>): one for every chunk with buildings, in their
        /// middle, by the floors behind windows there. Read from the survey: no chunk is made for it. Empty in a world without the coast.
        /// </summary>
        public List<GlowSource> GlowSources()
        {
            var sources = new List<GlowSource>();
            if (!IsCoast) return sources;
            foreach (List<CoastSurvey.Lot> lots in _coast.Lots)
            {
                if (lots == null) continue;
                double x = 0, z = 0, floors = 0;
                foreach (CoastSurvey.Lot lot in lots)
                {
                    double area = (double)lot.Width * lot.Depth * Math.Max(1, lot.Floors);
                    x += lot.Centre.X * area;
                    z += lot.Centre.Z * area;
                    floors += area;
                }
                if (floors > 0) sources.Add(new GlowSource { X = (float)(x / floors), Z = (float)(z / floors), Amount = (float)Math.Min(1.5, floors / GlowSource.FullFloors) });
            }
            return sources;
        }
    }
}
