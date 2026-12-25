using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Afterfall.Core;
using Afterfall.Domain.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The light in the rooms around the survivor. Daylight and lamplight of the storeys that stand are worked out from
    /// the building's plan (<see cref="RoomLight"/>, on a worker), kept in one texture array and read by the surface shader
    /// (AfterfallRooms.hlsl) in place of the open sky's ambient light. Lamps burn in the rooms whose windows are lit
    /// from the street. Figures and the eye (<see cref="SkyRig.Adaptation"/>) ask here how light it is.
    /// </summary>
    internal static class RoomLighting
    {
        private const int Houses = 4, Storeys = 3;
        private const float Reach = 32f;

        private static readonly int MapsId = Shader.PropertyToID("_RoomLight"), CountId = Shader.PropertyToID("_RoomCount"), PlaceId = Shader.PropertyToID("_RoomPlace"),
            ShapeId = Shader.PropertyToID("_RoomShape"), StoreysId = Shader.PropertyToID("_RoomStoreys"), LampsId = Shader.PropertyToID("_RoomLamps");

        /// <summary>A building near the survivor and the storeys of it to light.</summary>
        internal struct Candidate
        {
            public PlacedPlan Placed;
            public LitStoreys Lit;
            public float Distance;
        }

        private sealed class Storey
        {
            public int Floor = -1;
            public bool Shown;
            public RoomLightMap Day, Lamps;
            public List<RoomLamp> Fittings;
            public float[] Strength, Warmth;
            public Task<Maps> Work;
        }

        private sealed class House
        {
            public PlacedPlan Placed;
            public readonly Storey[] Storeys = { new Storey(), new Storey(), new Storey() };

            /// <summary>Worked out for a survivor who is on the way there, and not shown: each will take the place of the storey with the same remainder.</summary>
            public readonly Storey[] Next = { new Storey(), new Storey(), new Storey() };
            public float Burning;
            public bool Kept;
        }

        private sealed class Maps
        {
            public RoomLightMap Day, Lamps;
        }

        private static readonly House[] Held = { new House(), new House(), new House(), new House() };
        private static readonly List<Candidate> Near = new List<Candidate>();
        private static readonly Vector4[] Place = new Vector4[Houses], Shape = new Vector4[Houses], Floors = new Vector4[Houses], Lamps = new Vector4[Houses];
        private static readonly Comparison<Candidate> Nearest = (a, b) => a.Distance.CompareTo(b.Distance);

        private static Texture2DArray _maps;
        private static Texture2D _sheet;
        private static float _next;

        /// <summary>Forgets a finished game's buildings.</summary>
        internal static void Reset()
        {
            foreach (House h in Held) Clear(h);
            SkyRig.Adaptation = 0f;
            _next = 0f;
            Shader.SetGlobalInt(CountId, 0);
        }

        private static void Clear(House h)
        {
            h.Placed = null;
            h.Burning = 0f;
            foreach (Storey s in h.Storeys) Clear(s);
            foreach (Storey s in h.Next) Clear(s);
        }

        private static void Clear(Storey s)
        {
            s.Floor = -1;
            s.Shown = false;
            s.Day = s.Lamps = null;
            s.Fittings = null;
            s.Work = null;
        }

        // ------------------------------------------------------------------ every frame

        internal static void Update(GameController gc, float dt)
        {
            _next -= dt;
            if (_next <= 0f) Look(gc);
            Show();
            Publish();
            Adapt(gc.CameraRig != null && gc.CameraRig.Camera != null ? gc.CameraRig.Camera.transform.position : gc.Player.transform.position, Mathf.InverseLerp(1f, 0.15f, gc.Session.World.Clock.Daylight01), dt);
        }

        /// <summary>Looks round for the storeys to light. A few times a second, and at once when a lift sets off.</summary>
        internal static void Look(GameController gc)
        {
            _next = 0.3f;
            Near.Clear();
            if (gc.CityBuildings != null) gc.CityBuildings.Lit(Near, Reach);
            RefittablePlan.Lit(Near, gc.Player.transform.position, Reach);
            Choose(Near, gc);
        }

        /// <summary>The survivor has stepped out on another storey: the light worked out for it on the way is there in the same frame.</summary>
        internal static void Arrive(GameController gc)
        {
            Look(gc);
            while (Show()) { }
            Publish();
        }

        /// <summary>Takes the nearest buildings and has their storeys worked out (at once without a game).</summary>
        internal static void Choose(List<Candidate> near, GameController gc)
        {
            near.Sort(Nearest);
            foreach (House h in Held) h.Kept = false;
            for (int i = 0; i < near.Count && i < Houses; i++)
                foreach (House h in Held)
                    if (h.Placed == near[i].Placed) h.Kept = true;
            foreach (House h in Held)
                if (!h.Kept && h.Placed != null) Clear(h);
            for (int i = 0; i < near.Count && i < Houses; i++)
            {
                Candidate c = near[i];
                House house = Array.Find(Held, h => h.Placed == c.Placed) ?? Array.Find(Held, h => h.Placed == null);
                house.Placed = c.Placed;
                for (int f = c.Lit.From; f <= c.Lit.To; f++)
                {
                    int n = f % Storeys;
                    Storey shown = house.Storeys[n], next = house.Next[n];
                    if (shown.Floor != f && next.Floor == f)
                    {
                        Clear(shown);
                        house.Storeys[n] = next;
                        house.Next[n] = shown;
                    }
                    Want(gc, c.Placed.Plan, house.Storeys[n], f);
                }
                for (int f = c.Lit.NextFrom; f <= c.Lit.NextTo; f++)
                    if (house.Storeys[f % Storeys].Floor != f) Want(gc, c.Placed.Plan, house.Next[f % Storeys], f);
            }
        }

        private static void Want(GameController gc, BuildingPlan plan, Storey s, int floor)
        {
            if (s.Floor != floor)
            {
                Clear(s);
                s.Floor = floor;
                s.Fittings = RoomLight.Lamps(plan, floor);
                s.Strength = new float[s.Fittings.Count];
                s.Warmth = new float[s.Fittings.Count];
                RoomLamps.Burning(plan, floor, s.Fittings, s.Strength, s.Warmth);
                Start(gc, plan, s);
            }
            else if (s.Work == null && RoomLamps.Burning(plan, floor, s.Fittings, s.Strength, s.Warmth)) Start(gc, plan, s);
        }

        // The daylight of a storey never changes: only its lamps are worked out again.
        private static void Start(GameController gc, BuildingPlan plan, Storey s)
        {
            int floor = s.Floor;
            RoomLightMap day = s.Day;
            List<RoomLamp> fittings = s.Fittings;
            var strength = (float[])s.Strength.Clone();
            var warmth = (float[])s.Warmth.Clone();
            Maps Work() => new Maps { Day = day ?? RoomLight.Daylight(plan, floor), Lamps = RoomLight.Lamplight(plan, floor, fittings, strength, warmth) };
            s.Work = gc != null ? gc.PrepareScenery(Work) : Task.FromResult(Work());
        }

        /// <summary>Hands one finished storey to the shaders.</summary>
        internal static bool Show()
        {
            for (int h = 0; h < Houses; h++)
                for (int n = 0; n < Storeys; n++)
                {
                    Storey s = Held[h].Storeys[n];
                    if (s.Work == null || !s.Work.IsCompleted) continue;
                    Task<Maps> done = s.Work;
                    s.Work = null;
                    if (done.IsFaulted)
                    {
                        Debug.LogException(done.Exception);
                        return true;
                    }
                    int layer = (h * Storeys + n) * 2;
                    if (s.Day != done.Result.Day) Upload(done.Result.Day, layer);
                    Upload(done.Result.Lamps, layer + 1);
                    s.Day = done.Result.Day;
                    s.Lamps = done.Result.Lamps;
                    s.Shown = true;
                    return true;
                }
            return false;
        }

        private static void Upload(RoomLightMap map, int layer)
        {
            if (_maps == null)
            {
                _maps = new Texture2DArray(RoomLight.Size, RoomLight.Size, Houses * Storeys * 2, TextureFormat.RGBA32, false, true) { name = "Room light", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
                _maps.Apply(false, true);
                _sheet = new Texture2D(RoomLight.Size, RoomLight.Size, TextureFormat.RGBA32, false, true) { name = "Room light sheet", hideFlags = HideFlags.HideAndDontSave };
                Shader.SetGlobalTexture(MapsId, _maps);
            }
            _sheet.SetPixelData(map.Data, 0);
            _sheet.Apply(false);
            Graphics.CopyTexture(_sheet, 0, 0, _maps, layer, 0);
        }

        /// <summary>Tells the shaders where the buildings stand now and how brightly their lamps burn.</summary>
        internal static void Publish()
        {
            int count = 0;
            for (int i = 0; i < Houses; i++)
            {
                House h = Held[i];
                if (h.Placed == null)
                {
                    Shape[i] = Vector4.zero;
                    Floors[i] = new Vector4(-9f, -9f, -9f, 0f);
                    continue;
                }
                count = i + 1;
                BuildingPlan p = h.Placed.Plan;
                Vec3 o = h.Placed.Origin;
                Vector3 at = o.ToUnity();
                float yaw = h.Placed.Yaw * Mathf.Deg2Rad;
                h.Burning = CityLights.Night * CityLights.Power(new Vector3(o.X, o.Y, o.Z));
                Place[i] = new Vector4(at.x, at.z, Mathf.Cos(yaw), Mathf.Sin(yaw));
                Shape[i] = new Vector4(p.Width * 0.5f, p.Depth * 0.5f, at.y + p.GroundFloorY, p.FloorHeight);
                Floors[i] = new Vector4(Shown(h, 0), Shown(h, 1), Shown(h, 2), 1f / (RoomLight.Size * RoomLight.CellFor(p)));
                Lamps[i] = new Vector4(h.Burning, 0f, 0f, 0f);
            }
            Shader.SetGlobalInt(CountId, count);
            if (count == 0) return;
            Shader.SetGlobalVectorArray(PlaceId, Place);
            Shader.SetGlobalVectorArray(ShapeId, Shape);
            Shader.SetGlobalVectorArray(StoreysId, Floors);
            Shader.SetGlobalVectorArray(LampsId, Lamps);
        }

        private static float Shown(House h, int n) => h.Storeys[n].Shown ? h.Storeys[n].Floor : -9f;

        // ------------------------------------------------------------------ for figures and the eye

        /// <summary>The light at a place in a room (AfterfallRoomAmbient): even light, and what comes from the side.</summary>
        private static bool At(Vector3 at, out Color even, out Vector3 towards, out Color sided)
        {
            even = sided = Color.black;
            towards = Vector3.up;
            Vec3 place = at.ToSim();
            foreach (House h in Held)
            {
                if (h.Placed == null || !h.Placed.ToStorey(place, out float x, out float z, out int floor)) continue;
                Storey s = h.Storeys[floor % Storeys];
                if (!s.Shown || s.Floor != floor) return false;
                float day = s.Day.At(x, z, out float dx, out float dz), lamps = 0f, lx = 0f, lz = 0f, warmth = 0f;
                if (h.Burning > 0.004f) lamps = s.Lamps.At(x, z, out lx, out lz, out warmth) * h.Burning;
                Color sky = Color.Lerp(RenderSettings.ambientEquatorColor.linear, RenderSettings.ambientSkyColor.linear, 0.45f) * 1.2f;
                Light main = DayNightCycle.Shining;
                if (main != null) sky += main.color.linear * (main.intensity * 0.07f);
                Color lamp = Color.Lerp(new Color(1f, 0.77f, 0.45f), new Color(1f, 0.43f, 0.11f), warmth) * 0.78f;
                even = sky * (day * 0.82f) + lamp * (lamps * 0.8f);
                sided = sky * (day * 0.8f) + lamp * (lamps * 0.6f);
                Vec3 from = WorldGenerator.Rotate(new Vec3(dx * day + lx * lamps, 0f, dz * day + lz * lamps), h.Placed.Yaw);
                float all = Mathf.Max(day + lamps, 0.001f);
                towards = new Vector3(from.X / all, 0f, from.Z / all);
                return true;
            }
            return false;
        }

        /// <summary>Whether the light of the room at a place is on show (the tour asks on every frame of a ride).</summary>
        internal static bool Shows(Vector3 at) => At(at, out _, out _, out _);

        private static MaterialPropertyBlock _block;
        private static readonly SphericalHarmonicsL2[] Probe = new SphericalHarmonicsL2[1];

        /// <summary>
        /// Lights a figure as the room it is in; back in the open it takes the sky's light again.
        /// Returns whether it stands in a room, to be passed in again the next time.
        /// </summary>
        internal static bool Light(List<Renderer> body, List<Renderer> held, Vector3 at, bool indoors)
        {
            bool inside = At(at + Vector3.up, out Color even, out Vector3 towards, out Color sided);
            if (!inside)
            {
                if (!indoors) return false;
                Dress(body, null, LightProbeUsage.BlendProbes);
                Dress(held, null, LightProbeUsage.BlendProbes);
                return false;
            }
            Probe[0].Clear();
            Probe[0].AddAmbientLight(even);
            float side = towards.magnitude;
            Probe[0].AddDirectionalLight(Vector3.up, even, 0.12f);
            // What the shadows of the sun or the moon let through belongs outside (AfterfallRoomAmbient).
            Light main = DayNightCycle.Shining;
            if (main != null)
            {
                float leak = main.intensity * (1f - main.shadowStrength);
                Probe[0].AddDirectionalLight(-main.transform.forward, main.color.linear, -leak);
                // A probe is too coarse for the edge of the lit side and takes up to 0.09 there that never came: without
                // this a white shirt turned blue on the shoulder in a storm, whose shadows let most of the sun through.
                Probe[0].AddAmbientLight(main.color.linear * (leak * 0.09f));
            }
            if (side > 0.02f) Probe[0].AddDirectionalLight(towards / side, sided, side);
            if (_block == null) _block = new MaterialPropertyBlock();
            _block.CopySHCoefficientArraysFrom(Probe);
            Dress(body, _block, LightProbeUsage.CustomProvided);
            Dress(held, _block, LightProbeUsage.CustomProvided);
            return true;
        }

        // Only what URP's own shader draws: the skinned bodies and glowing eyes. Packs, straps and things in the hand have the surface
        // shader, which reads the maps itself and would take this probe for the open sky.
        private static void Dress(List<Renderer> renderers, MaterialPropertyBlock block, LightProbeUsage usage)
        {
            Shader surface = MaterialLibrary.SurfaceShader;
            foreach (Renderer r in renderers)
            {
                if (r == null || r.sharedMaterial == null || r.sharedMaterial.shader == surface) continue;
                r.lightProbeUsage = usage;
                r.SetPropertyBlock(block);
            }
        }

        private static float Luminance(Color c) => c.r * 0.3f + c.g * 0.5f + c.b * 0.2f;

        // The eye opens slowly in the dark and shuts quickly in the light.
        private static void Adapt(Vector3 eye, float night, float dt)
        {
            float target = Wanted(eye, night), now = SkyRig.Adaptation;
            SkyRig.Adaptation = Mathf.Lerp(now, target, 1f - Mathf.Exp(-dt * (target > now ? 0.9f : 2.6f)));
        }

        // The sky's ambient light at noon, and how far the eye opens for a room by day and by night: a rainy day does not
        // look darker indoors than it is, and a night stays a night.
        private const float Noon = 0.34f, WideByDay = 2f, WideByNight = 1.5f;

        /// <summary>
        /// How many stops the eye opens at a place, against the open air on a clear day. <paramref name="night"/> is the
        /// hour's darkness, 0 to 1: a storm that lights the lamps at noon is still a day.
        /// </summary>
        internal static float Wanted(Vector3 eye, float night)
        {
            if (!At(eye, out Color even, out _, out _)) return 0f;
            float open = Mathf.Max(Luminance(RenderSettings.ambientSkyColor.linear), Noon * (1f - night)), inside = Luminance(even);
            return Mathf.Clamp(Mathf.Log(Mathf.Max(open, 1e-4f) / Mathf.Max(inside, 1e-5f), 2f) * Mathf.Lerp(0.58f, 0.45f, night), -0.3f, Mathf.Lerp(WideByDay, WideByNight, night));
        }
    }
}
