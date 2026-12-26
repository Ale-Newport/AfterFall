using System.Collections.Generic;
using System.Threading.Tasks;
using Afterfall.Core;
using Afterfall.Domain.Audio;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.Weather;
using Afterfall.Domain.World;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// What the ear needs to know of the surroundings: the room, the land, how alive the town is, and what lies under a foot
    /// or a wheel. Looked up twice a second and kept.
    /// </summary>
    internal sealed class SoundPlace
    {
        private const float Every = 0.5f, GlassReach = 1.3f;

        private readonly GameController _gc;
        private readonly List<Terrain> _terrains = new List<Terrain>();
        private readonly List<Vec3> _glass = new List<Vec3>();
        private Task<List<Vec3>> _lookForGlass;
        private long _glassChunk = long.MinValue;
        private double _glassAt = double.MinValue;
        private float _next;
        private bool _first = true;

        public SoundPlace(GameController gc) => _gc = gc;

        /// <summary>The room and the building the survivor is in, or null.</summary>
        public PlanRoom Room { get; private set; }

        public PlacedPlan Building { get; private set; }

        /// <summary>Under a roof: in a planned building or in something built.</summary>
        public bool Indoors { get; private set; }

        /// <summary>The land and the hour for the beds; <see cref="AmbienceScene.Undisturbed"/> and Cabin are filled in by who knows them.</summary>
        public AmbienceScene Scene;

        /// <summary>How closely houses stand around, 0..1.</summary>
        public float Houses { get; private set; }

        /// <summary>The strongest ground around the survivor's feet when out of doors.</summary>
        public Ground Underfoot { get; private set; } = Ground.Grass;

        /// <summary>Returns true when it has looked again.</summary>
        public bool Update(float dt)
        {
            _next -= dt;
            if (_next > 0f) return false;
            _next = Every;
            Vec3 at = _gc.Player.transform.position.ToSim();
            WorldLayout layout = _gc.Session.World.Layout;
            Room = layout.RoomAt(at + new Vec3(0f, 0.3f, 0f), out PlacedPlan building);
            Building = building;
            Indoors = Room != null || _gc.Session.Player.Sheltered;
            Houses = HousesAround(layout, at);
            Look(layout, at);
            LookForGlass(layout, at);
            _first = false;
            return true;
        }

        private static float HousesAround(WorldLayout layout, Vec3 at)
        {
            float n = 0f;
            foreach (PlacedPlan p in layout.Plans)
            {
                float d = Vec3.DistanceXZ(p.Origin, at) - Mathf.Max(p.Plan.Width, p.Plan.Depth) * 0.5f;
                if (d < 30f) n += (1f - Mathf.Max(0f, d) / 30f) * (0.6f + 0.2f * p.Plan.Floors);
            }
            return Mathf.Clamp01(n / 5f);
        }

        private void Look(WorldLayout layout, Vec3 at)
        {
            var s = new AmbienceScene();
            WeatherReadout weather = _gc.Session.WeatherNow;
            s.Rain = weather.Rain;
            s.Storm = weather.Storm;
            s.Temperature = weather.OutdoorC;
            s.Daylight = _gc.Session.World.Clock.Daylight01;
            s.Indoors = Indoors ? 1f : 0f;
            Underfoot = GroundOf(_gc.Player.transform.position, null);
            if (layout.Chunks is BasinWorld basin)
            {
                BiomeSample b = basin.Biome(at.X, at.Z);
                s.City = Mathf.Clamp01(b.City * 1.25f);
                s.Forest = b.Forest;
                s.Mountain = Mathf.Clamp01(Mathf.Max(b.Mountain, b.Snow));
                s.Marsh = Mathf.Clamp01(b.Marsh + b.Lakes * 0.35f);
                s.Dry = b.Badlands;
                s.Coast = b.Beach;
                s.Meadow = Mathf.Clamp01(1f - s.City - s.Forest * 0.8f - s.Mountain * 0.7f - s.Marsh - s.Dry - s.Coast * 0.6f);
            }
            else
            {
                // The valley and the region have no map of the land's kinds: the ground tells it.
                s.City = Houses > 0.35f ? Mathf.Clamp01(Houses * 1.3f) : 0f;
                float open = 1f - s.City;
                if (Underfoot == Ground.Leaves) s.Forest = open;
                else if (Underfoot == Ground.Snow || at.Y > layout.MaxHeight * 0.62f) s.Mountain = open;
                else if (Underfoot == Ground.Sand) s.Dry = open;
                else s.Meadow = open;
            }
            OutbreakTimeline fall = _gc.Session.Outbreak;
            if (fall != null)
            {
                DistrictStage stage = fall.StageAt(at, _gc.Session.Now);
                s.Life = stage == DistrictStage.Calm ? 1f : stage == DistrictStage.Uneasy ? 0.85f : stage == DistrictStage.Evacuation ? 0.55f : stage == DistrictStage.Falling ? 0.2f : 0f;
                s.Falling = stage == DistrictStage.Falling;
            }
            else s.Life = _gc.Session.Traffic.Districts.Count > 0 ? 1f : 0f;
            // Walking out of a wood is not the turn of a page.
            float k = _first ? 1f : 0.22f;
            Scene.Forest = Mathf.Lerp(Scene.Forest, s.Forest, k);
            Scene.Meadow = Mathf.Lerp(Scene.Meadow, s.Meadow, k);
            Scene.Marsh = Mathf.Lerp(Scene.Marsh, s.Marsh, k);
            Scene.Mountain = Mathf.Lerp(Scene.Mountain, s.Mountain, k);
            Scene.Dry = Mathf.Lerp(Scene.Dry, s.Dry, k);
            Scene.City = Mathf.Lerp(Scene.City, s.City, k);
            Scene.Coast = Mathf.Lerp(Scene.Coast, s.Coast, k);
            Scene.Life = s.Life;
            Scene.Falling = s.Falling;
            Scene.Rain = s.Rain;
            Scene.Storm = s.Storm;
            Scene.Temperature = s.Temperature;
            Scene.Daylight = s.Daylight;
            Scene.Indoors = s.Indoors;
        }

        /// <summary>What the place does to sound.</summary>
        public Acoustics Acoustics(bool cabin)
        {
            if (cabin) return RoomAcoustics.Cabin;
            if (Room != null)
                return RoomAcoustics.Room(Room.X1 - Room.X0, Room.Z1 - Room.Z0, Building.Plan.FloorHeight - 0.25f, Room.Finish, Room.Function != "circulation" && Room.Finish != "concrete");
            // Something the survivor has built: four walls of planks.
            if (Indoors) return RoomAcoustics.Room(5f, 4f, 2.8f, "planks");
            if (Houses > 0.12f) return RoomAcoustics.Street(Houses);
            if (Scene.Forest > 0.45f) return RoomAcoustics.Forest;
            return Scene.Mountain > 0.45f ? RoomAcoustics.Mountain : RoomAcoustics.Open;
        }

        // ------------------------------------------------------------------ the ground

        /// <summary>How wet hard ground is out of doors.</summary>
        public float Wet => _gc.Wet != null ? Mathf.Max(_gc.Wet.Film, _gc.Wet.Puddles) : Scene.Rain;

        /// <summary>What a foot or a wheel at a place stands on; <paramref name="on"/> is what was found there, if it is known.</summary>
        public Ground GroundOf(Vector3 at, Collider on)
        {
            WorldLayout layout = _gc.Session.World.Layout;
            if (on == null)
            {
                if (!Physics.Raycast(at + Vector3.up * 0.6f, Vector3.down, out RaycastHit hit, 2.2f, Layers.SolidMask, QueryTriggerInteraction.Ignore)) return Ground.Dirt;
                on = hit.collider;
            }
            Vec3 sim = at.ToSim();
            if (on is TerrainCollider)
            {
                if (layout.WaterAt(sim.X, sim.Z, out float level) && at.y < level - 0.03f) return Ground.Water;
                return OfTerrain(at);
            }
            PlanRoom room = Room != null && Building.ToPlan(sim + new Vec3(0f, 0.3f, 0f), out float x, out float z, out int floor) ? Building.Plan.RoomAt(floor, x, z) : null;
            if (room != null) return FootstepRules.OfFinish(room.Finish);
            return OfMaterial(on);
        }

        private static Ground OfMaterial(Collider on)
        {
            if (on.gameObject.layer == Layers.Vehicle) return Ground.Metal;
            if (!on.TryGetComponent(out Renderer r)) r = on.GetComponentInParent<Renderer>();
            if (r == null) r = on.GetComponentInChildren<Renderer>();
            Material m = r != null ? r.sharedMaterial : null;
            if (m == null) return Ground.Concrete;
            string name = m.name;
            foreach ((string part, Ground ground) in Names)
                if (name.IndexOf(part, System.StringComparison.OrdinalIgnoreCase) >= 0) return ground;
            return Ground.Concrete;
        }

        private static readonly (string, Ground)[] Names =
        {
            ("asphalt", Ground.Asphalt), ("road", Ground.Asphalt), ("tile", Ground.Tile), ("plank", Ground.Wood), ("wood", Ground.Wood), ("timber", Ground.Wood), ("grain", Ground.Wood),
            ("bark", Ground.Wood), ("metal", Ground.Metal), ("corro", Ground.Metal), ("corrugated", Ground.Metal), ("rust", Ground.Metal), ("gravel", Ground.Gravel), ("soil", Ground.Dirt),
            ("grass", Ground.Grass), ("sand", Ground.Sand), ("snow", Ground.Snow)
        };

        private Ground OfTerrain(Vector3 at)
        {
            Terrain.GetActiveTerrains(_terrains);
            foreach (Terrain t in _terrains)
            {
                TerrainData data = t.terrainData;
                Vector3 local = at - t.transform.position, size = data.size;
                if (local.x < 0f || local.z < 0f || local.x > size.x || local.z > size.z) continue;
                int maps = data.alphamapTextureCount, side = data.alphamapResolution, best = 0;
                int px = Mathf.Clamp((int)(local.x / size.x * side), 0, side - 1), pz = Mathf.Clamp((int)(local.z / size.z * side), 0, side - 1);
                float most = 0f;
                for (int i = 0; i < maps; i++)
                {
                    Color c = data.GetAlphamapTexture(i).GetPixel(px, pz);
                    for (int k = 0; k < 4; k++)
                    {
                        if (c[k] <= most) continue;
                        most = c[k];
                        best = i * 4 + k;
                    }
                }
                return FootstepRules.OfTerrain(best, true, Scene.Rain > 0.05f ? Mathf.Max(Scene.Rain, Wet) : Wet * 0.6f, 0f);
            }
            return Ground.Dirt;
        }

        // ------------------------------------------------------------------ broken glass in the streets

        /// <summary>Whether the panes of a broken window lie under a foot.</summary>
        public bool GlassAt(Vec3 at)
        {
            foreach (Vec3 g in _glass)
                if (Vec3.DistanceXZ(g, at) < GlassReach) return true;
            return false;
        }

        private void LookForGlass(WorldLayout layout, Vec3 at)
        {
            if (_lookForGlass != null)
            {
                if (!_lookForGlass.IsCompleted) return;
                _glass.Clear();
                if (_lookForGlass.Status == TaskStatus.RanToCompletion) _glass.AddRange(_lookForGlass.Result);
                _lookForGlass = null;
            }
            if (_gc.Session.Outbreak == null || Scene.City < 0.2f) return;
            int x = WorldLayout.ChunkOf(at.X), z = WorldLayout.ChunkOf(at.Z);
            long key = ChunkContent.ChunkKey(x, z);
            double now = _gc.Session.Now;
            if (key == _glassChunk && now - _glassAt < 120.0) return;
            ChunkContent chunk = layout.GetChunk(x, z);
            if (chunk == null) return;
            _glassChunk = key;
            _glassAt = now;
            StreetDecor decor = _gc.Session.StreetDecor;
            // What lies there is what the street shows, which may be behind the clock.
            double shown = _gc.Chunks != null ? _gc.Chunks.TracedAt(key) : now;
            StreetWindows windows = StreetWindows.In(_gc.Session.World, chunk);
            // Working out a chunk's traces takes some milliseconds; it reads only what never changes, and copies of the rest.
            _lookForGlass = Task.Run(() =>
            {
                var found = new List<Vec3>();
                foreach (DecorPiece p in decor.For(chunk, shown))
                    if (CityMesher.GlassLies(chunk, p, windows)) found.Add(p.At);
                return found;
            });
        }
    }
}
