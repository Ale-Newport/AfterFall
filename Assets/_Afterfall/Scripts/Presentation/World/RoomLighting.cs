using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Afterfall.Core;
using Afterfall.Domain.World;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The light in the rooms around the survivor. Daylight and lamplight of the storeys that stand are worked out from
    /// the building's plan (<see cref="RoomLight"/>, on a worker), kept in one texture array and read by the shaders of surfaces,
    /// blood and people (AfterfallRooms.hlsl) in place of the open sky's ambient light. Lamps burn in the rooms whose windows are lit
    /// from the street. The eye (<see cref="SkyRig.Adaptation"/>) asks here how light it is.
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

            /// <summary>A window was drawn or boarded up since its daylight was worked out.</summary>
            public bool Stale;
        }

        private sealed class House
        {
            public PlacedPlan Placed;
            public readonly Storey[] Storeys = { new Storey(), new Storey(), new Storey() };

            /// <summary>Worked out for a survivor who is on the way there, and not shown: each will take the place of the storey with the same remainder.</summary>
            public readonly Storey[] Next = { new Storey(), new Storey(), new Storey() };
            public float Burning;
            public bool Kept;

            /// <summary>How far its light has come up since it was worked out, 0 to 1: until then its windows are those the facade paints (HousePane.shader).</summary>
            public float Risen;

            /// <summary>Nearer buildings have taken its place among the lit ones: it keeps its light until its windows have gone back to those the facade paints.</summary>
            public bool Leaving;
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
            h.Burning = h.Risen = 0f;
            h.Leaving = false;
            foreach (Storey s in h.Storeys) Clear(s);
            foreach (Storey s in h.Next) Clear(s);
        }

        private static void Clear(Storey s)
        {
            s.Floor = -1;
            s.Shown = s.Stale = false;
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
            Vector3 eye = gc.CameraRig != null && gc.CameraRig.Camera != null ? gc.CameraRig.Camera.transform.position : gc.Player.transform.position;
            foreach (House h in Held)
            {
                h.Risen = Mathf.MoveTowards(h.Risen, h.Placed != null && !h.Leaving && Array.Exists(h.Storeys, s => s.Shown) ? 1f : 0f, dt / ComesUp);
                if (!h.Leaving || h.Risen > 0f) continue;
                Clear(h);
                _next = 0f;
            }
            Publish(eye);
            Adapt(eye, Mathf.InverseLerp(1f, 0.15f, gc.Session.World.Clock.Daylight01), dt);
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
            Publish(gc.CameraRig != null && gc.CameraRig.Camera != null ? gc.CameraRig.Camera.transform.position : gc.Player.transform.position);
        }

        // A survivor this near to a building may be in it the next moment (metres), and one that is lit already gives way only to one
        // that is nearer by this much: two that are as far off would change places at every step.
        private const float AtTheDoor = 3f, Stays = 1f;

        /// <summary>
        /// Takes the nearest buildings and has their storeys worked out (at once without a game). One that is no longer among them
        /// goes out by and by, unless the survivor is about to walk into the one that needs its place.
        /// </summary>
        internal static void Choose(List<Candidate> near, GameController gc)
        {
            for (int i = 0; i < near.Count; i++)
            {
                Candidate c = near[i];
                foreach (House h in Held)
                    if (h.Placed == c.Placed && !h.Leaving) c.Distance -= Stays;
                near[i] = c;
            }
            near.Sort(Nearest);
            foreach (House h in Held) h.Kept = false;
            for (int i = 0; i < near.Count && i < Houses; i++)
                foreach (House h in Held)
                    if (h.Placed == near[i].Placed) h.Kept = true;
            foreach (House h in Held)
            {
                h.Leaving = !h.Kept && h.Placed != null;
                if (h.Leaving && (gc == null || h.Risen <= 0f)) Clear(h);
            }
            for (int i = 0; i < near.Count && i < Houses; i++)
            {
                Candidate c = near[i];
                House house = Free(c);
                if (house == null) continue;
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

        // The place among the lit ones that a building has or can have; null while one that goes out still holds it.
        private static House Free(Candidate c)
        {
            House empty = null, leaving = null;
            foreach (House h in Held)
            {
                if (h.Placed == c.Placed) return h;
                if (h.Placed == null) empty ??= h;
                else if (h.Leaving && (leaving == null || h.Risen < leaving.Risen)) leaving = h;
            }
            if (empty != null || leaving == null || c.Distance > AtTheDoor) return empty;
            Clear(leaving);
            return leaving;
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
            else if (s.Work == null && (s.Stale || RoomLamps.Burning(plan, floor, s.Fittings, s.Strength, s.Warmth))) Start(gc, plan, s);
        }

        /// <summary>A window of a building was drawn, boarded up or freed: the daylight of its storey is worked out again.</summary>
        internal static void WindowChanged(string key)
        {
            if (PlanWindows.TryKey(key, out string plan, out int floor)) FloorChanged(plan, floor);
        }

        /// <summary>The same for all windows of a storey.</summary>
        internal static void FloorChanged(string plan, int floor)
        {
            foreach (House h in Held)
                if (h.Placed != null && h.Placed.Plan.Id == plan)
                {
                    foreach (Storey s in h.Storeys)
                        if (s.Floor == floor) s.Stale = true;
                    foreach (Storey s in h.Next)
                        if (s.Floor == floor) s.Stale = true;
                }
            _next = 0f;
        }

        // The daylight of a storey changes with its windows only; otherwise its lamps alone are worked out again. What it
        // had stays on show until the new light is ready.
        private static void Start(GameController gc, BuildingPlan plan, Storey s)
        {
            int floor = s.Floor;
            RoomLightMap day = s.Stale ? null : s.Day;
            s.Stale = false;
            Dictionary<string, WindowState> windows = gc != null && day == null ? gc.Session.World.WindowsIn(plan.Id) : null;
            List<RoomLamp> fittings = s.Fittings;
            var strength = (float[])s.Strength.Clone();
            var warmth = (float[])s.Warmth.Clone();
            Maps Work() => new Maps { Day = day ?? RoomLight.Daylight(plan, floor, windows), Lamps = RoomLight.Lamplight(plan, floor, fittings, strength, warmth) };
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

        /// <summary>Seconds in which the light of a building that was just worked out comes up in its windows.</summary>
        private const float ComesUp = 0.7f;

        /// <summary>
        /// How a room looks to an eye at a distance from its building's walls (less than nothing inside), against how it looks to one
        /// that is in it. The light of the maps is what an eye sees that got used to the room. One in the street is used to the open
        /// air: by day it finds the rooms behind the windows dim, after dark the lamps in them bright, as the facades paint both.
        /// Within the walls nothing of it is left, or a room would change as the camera behind the survivor nears one of them.
        /// </summary>
        internal static void FromOutside(float away, out float day, out float lamps)
        {
            float outside = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 3f, away)), far = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(3f, 10f, away));
            day = Mathf.Lerp(Mathf.Lerp(1f, DayAtTheWindow, outside), DayFromTheStreet, far);
            lamps = Mathf.Lerp(1f, LampsFromTheStreet, outside);
        }

        private const float DayAtTheWindow = 0.65f, DayFromTheStreet = 0.3f, LampsFromTheStreet = 2.6f;

        /// <summary>Tells the shaders where the buildings stand now, how brightly their lamps burn, and how the eye finds their rooms from where it is.</summary>
        internal static void Publish(Vector3 eye)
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
                float dx = eye.x - at.x, dz = eye.z - at.z;
                FromOutside(Mathf.Max(Mathf.Abs(dx * Place[i].z - dz * Place[i].w) - p.Width * 0.5f, Mathf.Abs(dx * Place[i].w + dz * Place[i].z) - p.Depth * 0.5f), out float day, out float lamps);
                Shape[i] = new Vector4(p.Width * 0.5f, p.Depth * 0.5f, at.y + p.GroundFloorY, p.FloorHeight);
                Floors[i] = new Vector4(Shown(h, 0), Shown(h, 1), Shown(h, 2), 1f / (RoomLight.Size * RoomLight.CellFor(p)));
                Lamps[i] = new Vector4(h.Burning * lamps, day, h.Risen, 0f);
            }
            Shader.SetGlobalInt(CountId, count);
            if (count == 0) return;
            Shader.SetGlobalVectorArray(PlaceId, Place);
            Shader.SetGlobalVectorArray(ShapeId, Shape);
            Shader.SetGlobalVectorArray(StoreysId, Floors);
            Shader.SetGlobalVectorArray(LampsId, Lamps);
        }

        private static float Shown(House h, int n) => h.Storeys[n].Shown ? h.Storeys[n].Floor : -9f;

        // ------------------------------------------------------------------ for the eye

        /// <summary>The even light at a place in a room (AfterfallRoomAmbient), without what comes from the side.</summary>
        private static bool At(Vector3 at, out Color even)
        {
            even = Color.black;
            Vec3 place = at.ToSim();
            foreach (House h in Held)
            {
                if (h.Placed == null || !h.Placed.ToStorey(place, out float x, out float z, out int floor)) continue;
                Storey s = h.Storeys[floor % Storeys];
                if (!s.Shown || s.Floor != floor) return false;
                float day = s.Day.At(x, z, out _, out _), lamps = 0f, warmth = 0f;
                if (h.Burning > 0.004f) lamps = s.Lamps.At(x, z, out _, out _, out warmth) * h.Burning;
                Color sky = Color.Lerp(RenderSettings.ambientEquatorColor.linear, RenderSettings.ambientSkyColor.linear, 0.45f) * 1.2f;
                Light main = DayNightCycle.Shining;
                if (main != null) sky += main.color.linear * (main.intensity * 0.07f);
                Color lamp = Color.Lerp(new Color(1f, 0.77f, 0.45f), new Color(1f, 0.43f, 0.11f), warmth) * 0.78f;
                even = sky * (day * 0.82f) + lamp * (lamps * 0.8f);
                return true;
            }
            return false;
        }

        /// <summary>Whether the light of a storey is worked out, on show or waiting for a survivor on the way there.</summary>
        internal static bool Ready(PlacedPlan placed, int floor)
        {
            House h = Array.Find(Held, x => x.Placed == placed);
            if (h == null) return false;
            Storey shown = h.Storeys[floor % Storeys], next = h.Next[floor % Storeys];
            Storey s = shown.Floor == floor ? shown : next;
            return s.Floor == floor && (s.Shown || s.Work != null && s.Work.IsCompleted);
        }

        /// <summary>Whether the light of the room at a place is on show (the tour asks on every frame of a ride).</summary>
        internal static bool Shows(Vector3 at) => At(at, out _);

        private static float Luminance(Color c) => c.r * 0.3f + c.g * 0.5f + c.b * 0.2f;

        // The eye opens slowly in the dark and shuts quickly in the light.
        private static void Adapt(Vector3 eye, float night, float dt)
        {
            float now = SkyRig.Adaptation, target;
            if (At(eye, out _)) target = Wanted(eye, night);
            else
            {
                // Out of doors only the lamps of a city move it, and slowly. What it opened for a dark room it closes as fast as ever.
                target = NightStreets.Eye(CityNight.Light, CityNight.Around, night, CityNight.Cloud, CityNight.High);
                if (now <= NightStreets.Opens)
                {
                    SkyRig.Adaptation = NightStreets.Settle(now, target, dt);
                    return;
                }
            }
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
            if (!At(eye, out Color even)) return 0f;
            float open = Mathf.Max(Luminance(RenderSettings.ambientSkyColor.linear), Noon * (1f - night)), inside = Luminance(even);
            return Mathf.Clamp(Mathf.Log(Mathf.Max(open, 1e-4f) / Mathf.Max(inside, 1e-5f), 2f) * Mathf.Lerp(0.58f, 0.45f, night), -0.3f, Mathf.Lerp(WideByDay, WideByNight, night));
        }
    }
}
