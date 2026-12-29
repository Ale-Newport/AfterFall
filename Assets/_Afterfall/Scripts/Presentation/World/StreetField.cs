using System.Collections.Generic;
using System.Threading.Tasks;
using Afterfall.Domain.World;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The map of the lamps' soft light around the camera (<see cref="StreetLightMap"/>) for the shaders of everything solid
    /// (AfterfallStreetLight.hlsl). Worked out on a worker from the lamps of the chunks that stand (<see cref="LampField"/>) and the footprints
    /// of their buildings, again when the camera has gone some way or more lamps have come. The same place always gets the same light,
    /// so nothing shows when one map takes the place of another.
    /// </summary>
    internal sealed class StreetField
    {
        private const float Again = 110f, Look = 0.25f, Patience = 3f;

        private static readonly int MapId = Shader.PropertyToID("_AfterfallStreetMap"), FromId = Shader.PropertyToID("_AfterfallStreetFrom"),
            AreaId = Shader.PropertyToID("_AfterfallStreetArea"), BurningId = Shader.PropertyToID("_AfterfallStreetBurning"),
            PostId = Shader.PropertyToID("_AfterfallStreetPost"), HueId = Shader.PropertyToID("_AfterfallStreetHue");

        // Linear light, stronger in colour than the lamps look: the night's cold, pale grade takes much of it away again.
        private static readonly Color Post = new Color(1f, 0.53f, 0.2f);

        /// <summary>Light of a street lamp, of two bays of a shop, of a stall and of a lit sign on the pavement before it, and how far any of it gets.</summary>
        private const float PostLight = 0.6f, PostReach = 40f, ShopLight = 0.38f, ShopReach = 24f, StallLight = 0.2f, StallReach = 12f, SignLight = 0.2f, SignReach = 15f;

        /// <summary>Without real lamps (the lowest quality) the soft light has to do.</summary>
        private const float Alone = 1.5f;

        private sealed class Job
        {
            public readonly StreetLightMap Map = new StreetLightMap();
            public readonly ushort[] From = new ushort[StreetLightMap.Coarse * StreetLightMap.Coarse * 4];
            public readonly List<StreetSource> Lamps = new List<StreetSource>();
            public readonly List<ChunkContent> Chunks = new List<ChunkContent>();
        }

        private static Texture2D _light, _from, _hue;

        private readonly GameController _gc;
        private readonly WorldLayout _layout;
        private readonly StreetLight _worker = new StreetLight();
        private readonly List<Footprint> _houses = new List<Footprint>();
        private Job _shown, _next = new Job();
        private Task _work;
        private long _have, _wanted;
        private float _wait, _missing, _fade;
        private Vector4 _burning;

        internal StreetField(GameController gc)
        {
            _gc = gc;
            _layout = gc.Session.World.Layout;
        }

        /// <summary>The map in use, null while there is none.</summary>
        internal StreetLightMap Map => _shown?.Map;

        /// <summary>As in a game that begins here: no map yet (the tour).</summary>
        internal void Forget()
        {
            if (_work != null || _shown == null) return;
            _next = _shown;
            _shown = null;
            _fade = 0f;
            _have = 0;
            Shader.SetGlobalVector(AreaId, Vector4.zero);
        }

        internal bool Settled => _work == null && _shown != null && _have == _wanted;

        /// <summary>
        /// The light lies in the streets within so many metres of a place in the world as it will stay: worked out for the lamps of every
        /// chunk that stands there, and faded in. Those farther out may still come. At once where none burn.
        /// </summary>
        internal bool LiesAround(Vector3 world, float metres)
        {
            if (CityLights.Grid <= 0f) return true;
            foreach (LampField field in LampField.Loaded)
            {
                if (field.Lamps == null || !Near(field, world, metres + PostReach + WorldLayout.ChunkSize * 0.5f)) continue;
                ChunkContent content = Of(field);
                if (_shown == null || _fade < 1f || content != null && !_shown.Chunks.Contains(content)) return false;
            }
            return true;
        }

        internal static void Clear()
        {
            Shader.SetGlobalVector(AreaId, Vector4.zero);
            Shader.SetGlobalVector(BurningId, Vector4.zero);
        }

        internal void Update(Vector3 eye, float dt)
        {
            // Kesselmouth's lamps have not burnt for years.
            if (CityLights.Grid <= 0f)
            {
                if (_burning != Vector4.zero) Clear();
                _burning = Vector4.zero;
                return;
            }
            if (_work != null && _work.IsCompleted) Finish();
            _wait -= dt;
            if (_work == null && _wait <= 0f)
            {
                _wait = Look;
                Consider(eye.ToWorld());
            }
            _fade = Mathf.MoveTowards(_fade, _shown != null ? 1f : 0f, dt * 1.5f);
            Publish();
        }

        private void Publish()
        {
            // The foot of a far front is lit by the hour alone, wherever the survivor has been: only the map itself fades in.
            float night = CityNight.Shown ? CityLights.Night : 0f, hour = CityLights.Hour;
            _burning = new Vector4(NightStreets.Burning(LampHours.Night, hour), NightStreets.Burning(LampHours.Evening, hour), NightStreets.Burning(LampHours.ShopHours, hour), NightStreets.Burning(LampHours.AllNight, hour)) * night;
            float strength = StreetLightMap.Full * (QualitySettings.GetQualityLevel() <= 0 ? Alone : 1f);
            Shader.SetGlobalVector(BurningId, _burning * strength);
            Shader.SetGlobalVector(PostId, Post);
            if (_shown != null) Shader.SetGlobalVector(AreaId, new Vector4(_shown.Map.CornerX, _shown.Map.CornerZ, 1f / StreetLightMap.Metres, _fade));
        }

        // Which chunks have lamps now. One that is being drawn again has none for a moment: only what stays away is taken out.
        private void Consider(Vector3 world)
        {
            const float half = StreetLightMap.Metres * 0.5f, chunk = WorldLayout.ChunkSize;
            _wanted = 0;
            int more = 0;
            foreach (LampField field in LampField.Loaded)
            {
                if (field.Lamps == null || !Near(field, world, half + chunk)) continue;
                Vector3 at = field.transform.position.ToWorld();
                more++;
                unchecked
                {
                    _wanted += (Mathf.RoundToInt(at.x / chunk) * 73856093L ^ Mathf.RoundToInt(at.z / chunk) * 19349663L) * 31L + field.Lamps.Length;
                }
            }
            bool moved = _shown != null && (Mathf.Abs(world.x - _shown.Map.CornerX - half) > Again || Mathf.Abs(world.z - _shown.Map.CornerZ - half) > Again);
            if (_shown == null)
            {
                if (more == 0) return;
            }
            else if (_wanted == _have)
            {
                _missing = 0f;
                if (!moved) return;
            }
            else if (more < _shown.Chunks.Count && _missing < Patience)
            {
                _missing += Look;
                if (!moved || _missing < Patience * 0.5f) return;
            }
            Start(world);
        }

        private ChunkContent Of(LampField field)
        {
            Vector3 at = field.transform.position.ToWorld();
            const float half = WorldLayout.ChunkSize * 0.5f;
            return _layout.GetChunk(WorldLayout.ChunkOf(at.x + half), WorldLayout.ChunkOf(at.z + half));
        }

        private static bool Near(LampField field, Vector3 world, float within)
        {
            Vector3 at = field.transform.position.ToWorld();
            const float half = WorldLayout.ChunkSize * 0.5f;
            return Mathf.Abs(at.x + half - world.x) < within && Mathf.Abs(at.z + half - world.z) < within;
        }

        private void Start(Vector3 world)
        {
            const float half = StreetLightMap.Metres * 0.5f, chunk = WorldLayout.ChunkSize;
            _missing = 0f;
            _have = _wanted;
            Job job = _next;
            job.Lamps.Clear();
            job.Chunks.Clear();
            // Whole cells, so that every map has the same ones.
            float cornerX = Mathf.Floor((world.x - half) / 4f) * 4f, cornerZ = Mathf.Floor((world.z - half) / 4f) * 4f;
            foreach (LampField field in LampField.Loaded)
            {
                if (field.Lamps == null || !Near(field, world, half + chunk)) continue;
                Vector3 at = field.transform.position.ToWorld();
                ChunkContent content = Of(field);
                if (content != null) job.Chunks.Add(content);
                foreach (StreetLamp lamp in field.Lamps)
                    if (Source(lamp, at, out StreetSource source)) job.Lamps.Add(source);
            }
            _work = _gc.PrepareScenery(() =>
            {
                _houses.Clear();
                foreach (ChunkContent c in job.Chunks)
                    foreach (PropPlacement b in c.Blocks)
                        if (BuildingPlans.IsCityBlock(b.Kind)) _houses.Add(Footprint.Of(b));
                _worker.Build(job.Map, cornerX, cornerZ, job.Lamps, _houses);
                float[] from = job.Map.From;
                for (int i = 0; i < from.Length / 3; i++)
                {
                    job.From[i * 4] = Mathf.FloatToHalf(from[i * 3]);
                    job.From[i * 4 + 1] = Mathf.FloatToHalf(from[i * 3 + 1]);
                    job.From[i * 4 + 2] = Mathf.FloatToHalf(from[i * 3 + 2]);
                    job.From[i * 4 + 3] = Mathf.FloatToHalf(job.Map.Sky[i]);
                }
                return true;
            });
        }

        private static bool Source(in StreetLamp lamp, Vector3 chunk, out StreetSource source)
        {
            source = default;
            // The dead give none, and one that stutters keeps to its own halo.
            if (lamp.Code < 0.45f) return false;
            Vector3 at = chunk + lamp.Position;
            source.Hours = lamp.Code < 0.55f ? LampHours.Evening : lamp.Code < 0.65f ? LampHours.ShopHours : lamp.Kind == LampKind.Post ? LampHours.Night : LampHours.AllNight;
            switch (lamp.Kind)
            {
                case LampKind.Shop:
                    // Its real lamp hangs 2.3 m behind the glass; the light that counts for the street starts right before it.
                    at += lamp.Towards * 2.9f;
                    source.Strength = ShopLight;
                    source.Reach = ShopReach;
                    source.TowardsX = lamp.Towards.x;
                    source.TowardsZ = lamp.Towards.z;
                    source.Ground = at.y - 2.95f;
                    break;
                case LampKind.Sign:
                    at += lamp.Towards * 1.2f;
                    source.Strength = SignLight;
                    source.Reach = SignReach;
                    source.TowardsX = lamp.Towards.x;
                    source.TowardsZ = lamp.Towards.z;
                    source.Ground = at.y - Shopfront.SignHeight;
                    break;
                case LampKind.Stall:
                    source.Strength = StallLight;
                    source.Reach = StallReach;
                    source.Ground = at.y - 2.3f;
                    break;
                default:
                    source.Strength = PostLight * lamp.Code;
                    source.Reach = PostReach;
                    source.Ground = at.y - 6f;
                    break;
            }
            source.X = at.x;
            source.Z = at.z;
            Color hue = lamp.Colour.linear;
            source.Red = hue.r;
            source.Green = hue.g;
            source.Blue = hue.b;
            return true;
        }

        private void Finish()
        {
            Task work = _work;
            _work = null;
            if (work.IsFaulted)
            {
                Debug.LogException(work.Exception);
                _wait = 5f;
                return;
            }
            if (_light == null)
            {
                _light = new Texture2D(StreetLightMap.Size, StreetLightMap.Size, TextureFormat.RGBA32, false, true) { name = "Street light", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
                _hue = new Texture2D(StreetLightMap.Coarse, StreetLightMap.Coarse, TextureFormat.RGBA32, false, true) { name = "Street light colours", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
                _from = new Texture2D(StreetLightMap.Coarse, StreetLightMap.Coarse, TextureFormat.RGBAHalf, false, true) { name = "Street light sides", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            }
            Job done = _next;
            _light.SetPixelData(done.Map.Light, 0);
            _light.Apply(false);
            _from.SetPixelData(done.From, 0);
            _from.Apply(false);
            _hue.SetPixelData(done.Map.Hue, 0);
            _hue.Apply(false);
            Shader.SetGlobalTexture(MapId, _light);
            Shader.SetGlobalTexture(HueId, _hue);
            Shader.SetGlobalTexture(FromId, _from);
            _next = _shown ?? new Job();
            _shown = done;
        }

        // ------------------------------------------------------------------ for the eye and the mirrors

        /// <summary>The lamps' light at a place in the world, as the shaders have it on level ground.</summary>
        internal float At(Vector3 world)
        {
            if (_shown == null || _burning.x <= 0f) return 0f;
            float light = _shown.Map.At(world.x, world.z, _burning.x, _burning.y, _burning.z, _burning.w);
            if (light <= 0f) return 0f;
            // From a window high up the street is below, not around.
            float height = world.y - Street(world);
            return light * _fade * CityLights.Power(world) * (height < 5f ? 1f : Mathf.Exp(-(height - 5f) * (height - 5f) * 0.012f));
        }

        /// <summary>The height of the street a place belongs to.</summary>
        private float Street(Vector3 world)
        {
            StreetLightMap map = _shown.Map;
            int i = (int)((world.x - map.CornerX) / (StreetLightMap.Cell * 2f)), j = (int)((world.z - map.CornerZ) / (StreetLightMap.Cell * 2f));
            return (uint)i < StreetLightMap.Coarse && (uint)j < StreetLightMap.Coarse ? map.From[(j * StreetLightMap.Coarse + i) * 3 + 2] : world.y;
        }

        /// <summary>How much lamplight there is in the streets within 60 m, 0 to 1: 0 in the country, and where the power has gone.</summary>
        internal float Around(Vector3 world)
        {
            float sum = 0f;
            for (int z = -2; z <= 2; z++)
                for (int x = -2; x <= 2; x++) sum += At(world + new Vector3(x * 24f, 0f, z * 24f));
            return Mathf.Clamp01(sum / 25f / 0.03f);
        }

        /// <summary>Whether a lamp can be seen from the camera past the buildings. From within one, or from high up, every one counts.</summary>
        internal bool Sees(Vector3 eye, Vector3 lamp)
        {
            if (_shown == null || eye.y - Street(eye) > 9f || _shown.Map.Inside(eye.x, eye.z)) return true;
            return _shown.Map.Open(eye.x, eye.z, lamp.x, lamp.z);
        }
    }
}
