using System;
using System.Collections.Generic;
using Afterfall.Core;

namespace Afterfall.Domain.World
{
    public sealed partial class StreetTraffic
    {
        /// <summary>Two junctions with lights whose nearest corners are no further apart than this belong together (m): there is no room between them to stop.</summary>
        public const float OneGo = 36f;

        /// <summary>How long a light is green, and how much later the second pair of arms has its turn (s; <see cref="NorthbridgeJunction.Signal"/>).</summary>
        private const int GreenFor = 12, NextTurn = 17;

        /// <summary>
        /// Lets the lights of junctions that all but touch agree: whoever is let into the first is let out of the second as well,
        /// as far as the turns of their arms allow. Every junction goes by the ones before it in the list, and then once more by
        /// all around it for as long as that gains anything; those that stand alone keep the clock they have, and so does the
        /// middle junction of Northbridge, which has a timetable of its own.
        /// </summary>
        internal static void Agree(IReadOnlyList<District> areas)
        {
            var near = new List<(int Other, float Apart)>[areas.Count];
            for (int i = 0; i < areas.Count; i++)
                for (int j = 0; j < i; j++)
                {
                    if (!areas[i].Lit || !areas[j].Lit || Math.Abs(areas[j].A.X - areas[i].A.X) > 150f) continue;
                    float apart = Apart(areas[j], areas[i]);
                    if (apart >= OneGo) continue;
                    (near[i] ??= new List<(int, float)>()).Add((j, apart));
                    (near[j] ??= new List<(int, float)>()).Add((i, apart));
                }
            var links = new List<(int Lead, int Weight)>();
            bool gained = true;
            for (int round = 0; round < 8 && gained; round++)
            {
                gained = round == 0;
                for (int i = 0; i < areas.Count; i++)
                {
                    District area = areas[i];
                    links.Clear();
                    if (area.Lit && Math.Abs(area.A.X - NorthbridgeJunction.Centre.X) < 150f)
                    {
                        float apart = float.MaxValue;
                        foreach (Vec3 p in area.Nodes) apart = Math.Min(apart, Vec3.DistanceXZ(p, NorthbridgeJunction.Centre));
                        if (apart < OneGo) Link(Middle, 0, area, apart, links);
                    }
                    if (near[i] != null)
                        foreach ((int other, float apart) in near[i])
                            if (round > 0 || other < i) Link(areas[other].Heads, areas[other].Offset, area, apart, links);
                    if (links.Count == 0) continue;
                    int best = area.Offset, most = Together(links, best);
                    for (int offset = 0; offset < NorthbridgeJunction.Cycle; offset++)
                    {
                        int together = Together(links, offset);
                        if (together <= most) continue;
                        most = together;
                        best = offset;
                        gained = true;
                    }
                    area.Offset = best;
                }
            }
        }

        /// <summary>The lights of the middle junction of Northbridge, as those of the others are written down.</summary>
        public static readonly Signal[] Middle = Array.ConvertAll(new[] { 0, 1, 2, 3 }, arm => new Signal
        {
            Bar = NorthbridgeJunction.Point(arm, NorthbridgeJunction.Stop, -2.42f), Heading = NorthbridgeJunction.Heading(arm), Width = 11, Phase = arm % 2
        });

        /// <summary>Whether two lights stop the same direction of the same street, one behind the other.</summary>
        public static bool InLine(Signal a, Signal b)
        {
            double yaw = a.Heading * Math.PI / 180, turn = (b.Heading - a.Heading) * Math.PI / 180;
            if (Math.Cos(turn) < 0.94) return false;
            Vec3 d = b.Bar - a.Bar;
            return Math.Abs(d.X * Math.Cos(yaw) - d.Z * Math.Sin(yaw)) < 4.5;
        }

        /// <summary>The metres between the nearest nodes of two junctions.</summary>
        public static float Apart(District a, District b)
        {
            float least = float.MaxValue;
            foreach (Vec3 p in a.Nodes)
                foreach (Vec3 q in b.Nodes) least = Math.Min(least, Vec3.DistanceXZ(p, q));
            return least;
        }

        /// <summary>For every light of the second junction in line with one of the first: the offset at which they turn green together, and how much that matters.</summary>
        private static void Link(Signal[] first, int offset, District second, float apart, List<(int, int)> links)
        {
            // The nearer the two, the more it matters.
            int near = (int)(OneGo * 1.3f - apart);
            foreach (Signal a in first)
                foreach (Signal b in second.Heads)
                    if (InLine(a, b)) links.Add((offset + (b.Phase - a.Phase) * NextTurn, Math.Min(a.Width, b.Width) * near));
        }

        /// <summary>How many seconds of green the linked lights have in common at an offset, near junctions and wide streets counting for more.</summary>
        private static int Together(List<(int Lead, int Weight)> links, int offset)
        {
            int sum = 0;
            foreach ((int lead, int weight) in links)
            {
                int late = ((offset - lead) % NorthbridgeJunction.Cycle + NorthbridgeJunction.Cycle) % NorthbridgeJunction.Cycle;
                sum += weight * Math.Max(0, GreenFor - Math.Min(late, NorthbridgeJunction.Cycle - late));
            }
            return sum;
        }
    }
}
