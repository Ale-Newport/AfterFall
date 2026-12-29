using System.Collections.Generic;
using Afterfall.Domain.World;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The buses, trucks and vans of the street, which keep the light of lamps and signals from the wet road behind them
    /// (<see cref="WetMirrors"/>). Whoever builds one tells of it here; it is forgotten when its body is gone. Cars are too low to count:
    /// a streak would vanish as a whole behind a sedan that covers only its foot.
    /// </summary>
    internal static class TallVehicles
    {
        /// <summary>From this height of the roof on a vehicle counts (m), those within this distance from the camera, and the nearest so many.</summary>
        internal const float Least = 1.9f, Far = 90f;
        internal const int Most = 8;

        private struct Body
        {
            public Transform Root;
            public float Half, Front, Back, Top;
        }

        private static readonly List<Body> All = new List<Body>();
        private static readonly float[] Away = new float[Most];

        /// <summary>Tells of a vehicle: half its width, its two ends and its roof, in the frame of its body.</summary>
        internal static void Add(Transform root, float half, float front, float back, float top)
        {
            if (top < Least) return;
            if ((All.Count & 31) == 31) All.RemoveAll(b => b.Root == null);
            All.Add(new Body { Root = root, Half = half, Front = front, Back = back, Top = top });
        }

        /// <summary>The nearest of them around the camera, in world coordinates; returns how many.</summary>
        internal static int Around(Vector3 eye, StreakShade.Box[] into)
        {
            int count = 0;
            for (int i = All.Count - 1; i >= 0; i--)
            {
                Body b = All[i];
                if (b.Root == null)
                {
                    All.RemoveAt(i);
                    continue;
                }
                if (!b.Root.gameObject.activeInHierarchy) continue;
                Vector3 at = b.Root.position;
                float away = (at - eye).sqrMagnitude;
                if (away > Far * Far || count == Most && away >= Away[Most - 1]) continue;
                Vector3 ahead = b.Root.forward, world = at.ToWorld();
                ahead.y = 0f;
                if (ahead.sqrMagnitude < 0.01f) continue; // on its nose
                ahead.Normalize();
                int place = count < Most ? count++ : Most - 1;
                for (; place > 0 && Away[place - 1] > away; place--)
                {
                    Away[place] = Away[place - 1];
                    into[place] = into[place - 1];
                }
                Away[place] = away;
                into[place] = new StreakShade.Box { X = world.x, Z = world.z, Foot = at.y, Top = at.y + b.Top, AheadX = ahead.x, AheadZ = ahead.z, Half = b.Half, Front = b.Front, Back = b.Back };
            }
            return count;
        }
    }
}
