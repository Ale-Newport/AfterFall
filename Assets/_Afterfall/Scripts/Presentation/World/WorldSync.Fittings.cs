using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.World;
using Afterfall.Services;
using UnityEngine;
using UnityEngine.Rendering;

namespace Afterfall.Presentation
{
    // The doors and furniture of the city's buildings are drawn only where somebody can see them. They stay in the simulation
    // long after the survivor walked past (CityInteriors.KeepRadius), but the storeys they stand on are taken down 22 m away; and
    // from the street only the rooms behind the windows on this side can be seen (RoomSight). Each of them costs a draw call
    // per pass and shadow cascade, so what no sun can reach casts no shadow either, unless the survivor carries a light or a fire
    // or a blast near it throws shadows: its light would go through a shut door.
    // Their colliders, contents and NavMesh obstacles stay as they are.
    public sealed partial class WorldSync
    {
        private sealed class Fitting
        {
            public StructureView View;
            public Renderer[] Casting; // what casts a shadow when it is drawn
            public int Floor = -1, Sides = RoomSight.All;
            public bool Placed, IsDoor, Shown = true, Casts = true; // IsDoor: one between two rooms
        }

        private sealed class FittedBuilding
        {
            public string Id;
            public readonly List<Fitting> Fittings = new List<Fitting>();
            public readonly Dictionary<int, RoomSight> Storeys = new Dictionary<int, RoomSight>();
            public bool Changed = true;
            public int Seen; // from where it was last looked at, and which sides the sun was on
            public float Wait;
        }

        private readonly Dictionary<string, FittedBuilding> _fittings = new Dictionary<string, FittedBuilding>(System.StringComparer.Ordinal);
        private readonly List<string> _emptied = new List<string>();
        private readonly Dictionary<int, int> _shut = new Dictionary<int, int>();
        private static readonly List<Renderer> Parts = new List<Renderer>();

        // The fire or blast that throws shadows, how far it reaches (0: there is none), and how often it has been another one or moved.
        private Vector3 _glow;
        private float _glows;
        private int _glowed;

        /// <summary>Draws all of them all the time, for the tour to measure what that costs.</summary>
        internal bool DrawAllFittings { get; set; }

        /// <summary>The storeys of a city building changed: which of its doors and furniture to draw is worked out again before the next picture.</summary>
        internal void ShowFittings(string building)
        {
            if (_fittings.TryGetValue(building, out FittedBuilding b)) b.Changed = true;
        }

        private void AddFitting(Structure s, StructureView view)
        {
            if (s.PlayerBuilt || _gc.CityBuildings == null || !CityInteriors.BuildingOf(s.SeedKey, out string building)) return;
            if (!_fittings.TryGetValue(building, out FittedBuilding b)) _fittings[building] = b = new FittedBuilding { Id = building };
            view.GetComponentsInChildren(true, Parts);
            Parts.RemoveAll(r => r.shadowCastingMode == ShadowCastingMode.Off);
            b.Fittings.Add(new Fitting { View = view, Casting = Parts.ToArray() });
            b.Changed = true;
        }

        // Once a frame, for the place the picture was taken from last. Nearly always nothing has changed.
        private void WatchFittings(Vector3 eye, float dt)
        {
            if (_fittings.Count == 0) return;
            Vec3 at = eye.ToSim();
            Light sun = DayNightCycle.Shining;
            Vector3 up = sun != null ? -sun.transform.forward : Vector3.zero;
            bool shadows = sun != null && sun.shadowStrength > 0.3f; // behind the clouds of a storm the sun draws none in a room that one could see
            WatchGlow();
            Vec3 glow = _glow.ToSim();
            bool everything = _gc.CameraRig != null && _gc.CameraRig.TacticalActive, lamp = _gc.CarriedLight != null && _gc.CarriedLight.Active;
            foreach (FittedBuilding b in _fittings.Values)
            {
                PlacedPlan placed = _gc.CityBuildings.Building(b.Id);
                int seen = (lamp ? 1 : 0) + (DrawAllFittings ? 2 : 0), sunny = 0;
                float x = 0f, z = 0f;
                if (placed != null)
                {
                    placed.ToPlan(at, out x, out z, out _);
                    Vec3 light = WorldGenerator.Rotate(new Vec3(up.x, 0f, up.z), -placed.Yaw);
                    if (shadows) sunny = RoomSight.Lit(light.X, light.Z);
                    seen = seen * 33 + sunny;
                    if (_glows > 0f)
                    {
                        placed.ToPlan(glow, out float gx, out float gz, out _);
                        float dx = Mathf.Max(0f, Mathf.Abs(gx) - placed.Plan.Width * 0.5f), dz = Mathf.Max(0f, Mathf.Abs(gz) - placed.Plan.Depth * 0.5f);
                        if (dx * dx + dz * dz < _glows * _glows) seen = seen * 33 + _glowed;
                    }
                    foreach (RoomSight storey in b.Storeys.Values) seen = seen * 33 + (everything ? RoomSight.All : storey.From(x, z));
                }
                b.Wait -= dt;
                if (!b.Changed && seen == b.Seen && (placed == null || b.Wait > 0f)) continue;
                b.Changed = false;
                b.Seen = seen;
                b.Wait = 0.5f; // doors open and shut
                Show(b, placed, x, z, everything, lamp ? RoomSight.All : sunny);
                if (b.Fittings.Count == 0) _emptied.Add(b.Id);
            }
            foreach (string id in _emptied) _fittings.Remove(id);
            _emptied.Clear();
        }

        private void WatchGlow()
        {
            Light l = _gc.Fires?.Lights.Thrower;
            float reach = l != null ? l.range : 0f;
            Vector3 at = l != null ? l.transform.position : _glow;
            // Flames flicker where they are.
            if (Mathf.Abs(reach - _glows) < 0.5f && (at - _glow).sqrMagnitude < 0.25f) return;
            _glow = at;
            _glows = reach;
            _glowed++;
        }

        private void Show(FittedBuilding b, PlacedPlan placed, float x, float z, bool everything, int sunny)
        {
            _shut.Clear();
            if (placed == null) b.Storeys.Clear();
            for (int i = b.Fittings.Count - 1; i >= 0; i--)
            {
                Fitting f = b.Fittings[i];
                if (f.View == null || !_gc.Session.World.Structures.TryGetValue(f.View.Id, out Structure s))
                {
                    if (f.View == null) b.Fittings.RemoveAt(i);
                    continue;
                }
                if (placed == null) continue;
                if (!f.Placed)
                {
                    placed.ToPlan(s.Position, out float px, out float pz, out f.Floor); // the storey also of a door on the edge of the plan
                    f.Sides = StoreyOf(b, placed, f.Floor).At(px, pz);
                    f.IsDoor = StoreyOf(b, placed, f.Floor).Doors.Contains(s.SeedKey);
                    f.Placed = true;
                }
                if (f.IsDoor && !s.DoorOpen && !DoorRules.IsBroken(s, f.View.Def)) _shut[f.Floor] = (_shut.TryGetValue(f.Floor, out int n) ? n : 0) + 1;
            }
            foreach (Fitting f in b.Fittings)
            {
                if (f.View == null) continue;
                bool shown = placed != null && f.Placed && _gc.CityBuildings.Stands(b.Id, f.Floor), casts = false;
                if (shown)
                {
                    RoomSight storey = StoreyOf(b, placed, f.Floor);
                    // An open door shows the rooms behind it, and lets the sun into them.
                    int sides = (_shut.TryGetValue(f.Floor, out int n) ? n : 0) < storey.Doors.Count ? RoomSight.All : f.Sides;
                    shown = everything || (sides & storey.From(x, z)) != 0;
                    casts = (sides & sunny) != 0 || _glows > 0f && (f.View.transform.position - _glow).sqrMagnitude < (_glows + 1f) * (_glows + 1f);
                }
                Draw(f, shown || DrawAllFittings, casts || DrawAllFittings);
            }
        }

        private static RoomSight StoreyOf(FittedBuilding b, PlacedPlan placed, int floor)
        {
            if (!b.Storeys.TryGetValue(floor, out RoomSight storey)) b.Storeys[floor] = storey = new RoomSight(placed.Plan, floor);
            return storey;
        }

        private static void Draw(Fitting f, bool shown, bool casts)
        {
            if (shown != f.Shown)
            {
                f.Shown = shown;
                f.View.GetComponentsInChildren(true, Parts);
                foreach (Renderer r in Parts) r.forceRenderingOff = !shown;
            }
            if (shown && casts != f.Casts)
            {
                f.Casts = casts;
                foreach (Renderer r in f.Casting)
                    if (r != null) r.shadowCastingMode = casts ? ShadowCastingMode.On : ShadowCastingMode.Off;
            }
        }
    }
}
