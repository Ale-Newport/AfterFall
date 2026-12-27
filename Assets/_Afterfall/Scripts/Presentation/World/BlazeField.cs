using System.Collections.Generic;
using System.Threading.Tasks;
using Afterfall.Domain.World;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The light of the burning houses near the camera on everything solid around them (<see cref="BlazeMap"/>), for the shaders
    /// (AfterfallBlazeLight in AfterfallStreetLight.hlsl) and for the eye. Each fire has its own map, so that no light passes through a
    /// building. Unlike the lamps it needs no mains.
    /// </summary>
    internal static class BlazeField
    {
        /// <summary>A burning house in the field: its owner sets how strongly it burns now.</summary>
        internal sealed class Blaze
        {
            /// <summary>The middle of the flames in the world.</summary>
            public Vector3 World;

            /// <summary>0 to 1, with its flicker.</summary>
            public float Strength;

            internal Vector3 Front, Along;
            internal Task<BlazeMap> Work;
            internal BlazeMap Map;
            internal int Slot = -1;

            /// <summary>The chunks whose houses its map knows: again when more of them have come.</summary>
            internal int Chunks;
        }

        private const int Most = 4; // AF_BLAZES

        /// <summary>From this far off the street around a fire is worth its light, and over the last metres it fades (m).</summary>
        private const float Near = 360f, Fades = 80f;

        /// <summary>Light on the ground right before a front in full flames, by day and what the night adds.</summary>
        private const float ByDay = 0.1f, ByNight = 1.25f;

        private static readonly int MapId = Shader.PropertyToID("_AfterfallBlazeMap"), CountId = Shader.PropertyToID("_AfterfallBlazeCount"),
            AtId = Shader.PropertyToID("_AfterfallBlazeAt"), PlaceId = Shader.PropertyToID("_AfterfallBlazePlace"), ColourId = Shader.PropertyToID("_AfterfallBlazeColour");

        // Linear: the same orange as the lamps' colours, stronger than it looks.
        private static readonly Color Colour = new Color(1f, 0.36f, 0.085f);

        private static readonly List<Blaze> Burning = new List<Blaze>();
        private static readonly Blaze[] Slots = new Blaze[Most];
        private static readonly Vector4[] At4 = new Vector4[Most], Place = new Vector4[Most];
        private static Texture2DArray _maps;
        private static bool _shown;
        private static float _look;

        /// <summary>How many fires light their street now (the tour).</summary>
        internal static int Shown { get; private set; }

        /// <summary>Forgets a finished game's fires.</summary>
        internal static void Reset()
        {
            foreach (Blaze b in Burning) b.Slot = -1;
            Burning.Clear();
            for (int i = 0; i < Most; i++) Slots[i] = null;
            Shown = 0;
            _shown = false;
            Shader.SetGlobalFloat(CountId, 0f);
        }

        /// <summary>
        /// A house that has caught fire. <paramref name="front"/> is the ground right before the middle of its flames, <paramref name="along"/>
        /// runs along the front to the last of them.
        /// </summary>
        internal static Blaze Light(GameController gc, Vector3 flames, Vector3 front, Vector3 along)
        {
            var blaze = new Blaze { World = flames, Front = front, Along = along };
            Begin(gc, blaze);
            Burning.Add(blaze);
            return blaze;
        }

        private static void Begin(GameController gc, Blaze blaze)
        {
            WorldLayout layout = gc.Session.World.Layout;
            const float half = BlazeMap.Metres * 0.5f;
            Vector3 front = blaze.Front, along = blaze.Along;
            var chunks = new List<ChunkContent>(4);
            for (int cx = WorldLayout.ChunkOf(front.x - half); cx <= WorldLayout.ChunkOf(front.x + half); cx++)
                for (int cz = WorldLayout.ChunkOf(front.z - half); cz <= WorldLayout.ChunkOf(front.z + half); cz++)
                {
                    ChunkContent c = layout.GetChunk(cx, cz);
                    if (c != null) chunks.Add(c);
                }
            if (chunks.Count <= blaze.Chunks) return;
            blaze.Chunks = chunks.Count;
            blaze.Work = gc.PrepareScenery(() =>
            {
                var houses = new List<Footprint>();
                foreach (ChunkContent c in chunks)
                    foreach (PropPlacement b in c.Blocks)
                        if (BuildingPlans.IsCityBlock(b.Kind)) houses.Add(Footprint.Of(b));
                return BlazeMap.Of(front.x, front.z, along.x, along.z, houses);
            });
        }

        internal static void Out(Blaze blaze)
        {
            Burning.Remove(blaze);
            if (blaze.Slot >= 0) Slots[blaze.Slot] = null;
            blaze.Slot = -1;
        }

        /// <summary>Hands the maps of the fires near the camera to the shaders. After their owners have set their strength.</summary>
        internal static void Update(GameController gc, Vector3 eye)
        {
            if (Burning.Count == 0 && !_shown) return;
            bool look = Time.unscaledTime >= _look;
            if (look) _look = Time.unscaledTime + 2f;
            Vector3 world = eye.ToWorld();
            float strength = ByDay + ByNight * CityLights.Night;
            foreach (Blaze b in Burning)
            {
                if (b.Work != null && b.Work.IsCompleted)
                {
                    if (b.Work.IsFaulted) Debug.LogException(b.Work.Exception);
                    else
                    {
                        b.Map = b.Work.Result;
                        if (b.Slot >= 0) Hand(b);
                    }
                    b.Work = null;
                }
                else if (look && b.Work == null) Begin(gc, b);
                float d = Flat(b.World - world);
                if (b.Slot >= 0 && d > Near)
                {
                    Slots[b.Slot] = null;
                    b.Slot = -1;
                }
                if (b.Slot >= 0 || b.Map == null || d > Near - 20f) continue;
                int free = System.Array.IndexOf(Slots, null);
                if (free < 0) continue;
                Slots[free] = b;
                b.Slot = free;
                Hand(b);
            }
            int last = 0;
            Shown = 0;
            for (int i = 0; i < Most; i++)
            {
                Blaze b = Slots[i];
                At4[i] = Place[i] = Vector4.zero;
                if (b == null) continue;
                float light = strength * b.Strength * Mathf.Clamp01((Near - Flat(b.World - world)) / Fades);
                At4[i] = new Vector4(b.World.x, b.World.y, b.World.z, light);
                Place[i] = new Vector4(b.Map.CornerX, b.Map.CornerZ, 1f / BlazeMap.Metres, 0f);
                if (light <= 0f) continue;
                last = i + 1;
                Shown++;
            }
            _shown = last > 0;
            Shader.SetGlobalFloat(CountId, last);
            Shader.SetGlobalVectorArray(AtId, At4);
            Shader.SetGlobalVectorArray(PlaceId, Place);
            Shader.SetGlobalVector(ColourId, Colour);
        }

        // The map of a fire goes to the shaders.
        private static void Hand(Blaze b)
        {
            if (_maps == null) _maps = new Texture2DArray(BlazeMap.Size, BlazeMap.Size, Most, TextureFormat.R8, false, true) { name = "Fire light", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            _maps.SetPixelData(b.Map.Light, 0, b.Slot);
            _maps.Apply(false);
            Shader.SetGlobalTexture(MapId, _maps);
        }

        private static float Flat(Vector3 way) => Mathf.Sqrt(way.x * way.x + way.z * way.z);

        /// <summary>The light of the fires at a place in the world, in the measure of <see cref="StreetField.At"/>.</summary>
        internal static float At(Vector3 world)
        {
            float sum = 0f;
            for (int i = 0; i < Most; i++)
                if (Slots[i] != null) sum += Slots[i].Map.At(world.x, world.z) * At4[i].w;
            return sum;
        }
    }
}
