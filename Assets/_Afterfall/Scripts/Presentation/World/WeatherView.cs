using System.Collections.Generic;
using Afterfall.Domain.Weather;
using UnityEngine;
using UnityEngine.Rendering;

namespace Afterfall.Presentation
{
    /// <summary>
    /// Draws the weather the simulation decides: falling rain around the camera, lightning bolts at the
    /// points the <see cref="WeatherSystem"/> strikes, and the flash that lights the sky (read by
    /// <see cref="DayNightCycle"/>). The sky, fog and sounds follow the same <see cref="WeatherReadout"/>.
    /// </summary>
    [DefaultExecutionOrder(-50)] // before DayNightCycle, so a flash lights the sky on the frame after the strike
    public sealed class WeatherView : MonoBehaviour
    {
        /// <summary>Rain tiles are this wide and tall; nine columns of two layers surround the camera.</summary>
        private const float Tile = 16f;

        private const int StreaksPerTile = 800;
        private const float FallSpeed = 11f;
        private const float Slant = 0.12f;

        /// <summary>Brightness (0–1) of the current lightning flash.</summary>
        public static float Flash { get; private set; }

        private static readonly int TintId = Shader.PropertyToID("_Tint"), StreakId = Shader.PropertyToID("_Streak");

        private GameController _gc;
        private Mesh _rain;
        private Material _rainMat;
        private float _rainAlpha;
        private Lightning _lightning;
        private readonly List<System.IDisposable> _subs = new List<System.IDisposable>();
        private float _flashPeak, _flashAge = 10f;

        public void Initialize(GameController gc)
        {
            _gc = gc;
            _rain = BuildRainMesh();
            _rainMat = new Material(Resources.Load<Shader>("Rain")) { name = "Rain" };
            _rainMat.SetTexture(StreakId, StreakTexture());
            _lightning = new Lightning(transform);
            _subs.Add(gc.Session.Events.Subscribe<LightningStruck>(OnStrike));
        }

        private void OnDestroy()
        {
            foreach (System.IDisposable s in _subs) s.Dispose();
            _subs.Clear();
            _lightning?.Dispose();
            Flash = 0f;
        }

        private void Update()
        {
            if (_gc?.Session == null || _gc.CameraRig == null) return;
            float dt = Time.deltaTime;
            WeatherReadout w = _gc.Session.WeatherNow;
            Camera cam = _gc.CameraRig.Camera;
            // Under a roof one sees it through the windows: it falls only where the roof map is open. Where the map does not have the roof
            // over the survivor it would fall in the room, and a car's roof is in none.
            bool indoors = _gc.Session.Player.Sheltered && !_gc.CameraRig.TacticalActive && !_gc.Departing;
            bool dry = indoors && (_gc.Player.Vehicle != null || _gc.Wet == null || !_gc.Wet.KnowsTheRoofOver(_gc.Player.transform.position.ToWorld()));
            float target = dry ? 0f : w.Rain > 0.02f ? 0.35f + 0.45f * w.Rain : 0f;
            // The moment the map is lost there is no telling where the room ends.
            _rainAlpha = dry && _gc.Player.Vehicle == null ? 0f : Mathf.MoveTowards(_rainAlpha, target, dt * 0.6f);
            if (_rainAlpha > 0.005f && cam != null) DrawRain(cam.transform.position, w.Storm);

            _flashAge += dt;
            Flash = _flashAge > 1.2f ? 0f : _flashPeak * Lightning.Pulse(_flashAge);
            _lightning.Update(dt);
        }

        // ------------------------------------------------------------ rain

        private void DrawRain(Vector3 camPos, float storm)
        {
            // It has no light of its own: after dark it takes the little there is.
            float light = Mathf.Lerp(0.55f, 1f, _gc.Session.World.Clock.Daylight01);
            _rainMat.SetColor(TintId, new Color(0.86f * light, 0.9f * light, 0.97f * light, _rainAlpha));
            float fall = Mathf.Repeat(Time.time * FallSpeed * (1f + 0.3f * storm), Tile);
            float drift = Mathf.Repeat(fall * Slant, Tile);
            // Tiles are anchored to the world so the rain does not travel with the camera.
            float ox = Mathf.Floor((camPos.x - drift) / Tile) * Tile + drift;
            float oz = Mathf.Floor(camPos.z / Tile) * Tile;
            float oy = Mathf.Floor((camPos.y - 6f + fall) / Tile) * Tile - fall;
            var rp = new RenderParams(_rainMat) { shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false, layer = gameObject.layer };
            for (int i = -1; i <= 1; i++)
                for (int j = -1; j <= 1; j++)
                    for (int k = 0; k < 2; k++)
                        Graphics.RenderMesh(rp, _rain, 0, Matrix4x4.Translate(new Vector3(ox + i * Tile, oy + k * Tile, oz + j * Tile)));
        }

        /// <summary>One tile of streaks: each is two crossed thin blades, slanted by the wind, fading towards its top; the shader gives them their width.</summary>
        private static Mesh BuildRainMesh()
        {
            var verts = new List<Vector3>(StreaksPerTile * 8);
            var sides = new List<Vector3>(StreaksPerTile * 8);
            var uvs = new List<Vector2>(StreaksPerTile * 8);
            var tris = new List<int>(StreaksPerTile * 12);
            var rng = new System.Random(4242);
            const float width = 0.028f;
            for (int n = 0; n < StreaksPerTile; n++)
            {
                var top = new Vector3((float)rng.NextDouble() * Tile, (float)rng.NextDouble() * Tile, (float)rng.NextDouble() * Tile);
                float len = 0.7f + (float)rng.NextDouble() * 0.6f;
                Vector3 bottom = top + new Vector3(-Slant * len, -len, 0f);
                foreach (Vector3 side in new[] { Vector3.right * width, Vector3.forward * width })
                {
                    int b = verts.Count;
                    verts.Add(top);
                    verts.Add(top);
                    verts.Add(bottom);
                    verts.Add(bottom);
                    sides.Add(-side);
                    sides.Add(side);
                    sides.Add(side);
                    sides.Add(-side);
                    uvs.Add(new Vector2(0f, 1f));
                    uvs.Add(new Vector2(1f, 1f));
                    uvs.Add(new Vector2(1f, 0f));
                    uvs.Add(new Vector2(0f, 0f));
                    tris.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3 });
                }
            }
            var mesh = new Mesh { name = "Rain tile" };
            mesh.SetVertices(verts);
            mesh.SetNormals(sides);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            // Generous bounds: the tile is drawn around the camera and must never be culled by its own box.
            mesh.bounds = new Bounds(new Vector3(Tile * 0.5f, Tile * 0.5f, Tile * 0.5f), Vector3.one * Tile * 1.5f);
            return mesh;
        }

        /// <summary>A streak: bright at the leading (lower) end, fading up its tail and towards both edges.</summary>
        private static Texture2D StreakTexture()
        {
            const int w = 4, h = 64;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "Rain streak", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = y / (float)(h - 1);
                float along = Mathf.SmoothStep(0f, 1f, 1f - v) * Mathf.SmoothStep(0f, 0.15f, v);
                for (int x = 0; x < w; x++)
                {
                    float across = x == 0 || x == w - 1 ? 0.45f : 1f;
                    px[y * w + x] = new Color32(255, 255, 255, (byte)(255 * along * across));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        // ------------------------------------------------------------ lightning

        private void OnStrike(LightningStruck e)
        {
            Vector3 ground = e.Position.ToUnity();
            Camera cam = _gc.CameraRig != null ? _gc.CameraRig.Camera : null;
            float dist = cam != null ? Vector3.Distance(cam.transform.position, ground) : 100f;
            _flashPeak = Mathf.Clamp(1.1f - dist / 320f, 0.35f, 1f);
            _flashAge = 0f;
            if (e.StructureId.IsValid && _gc.Session.World.Structures.TryGetValue(e.StructureId, out Afterfall.Domain.Construction.Structure hit))
                ground = hit.Position.ToUnity() + Vector3.up * (_gc.Session.Content.Building(hit.DefId)?.SizeY ?? 2f);
            // Out of the low clouds, not from straight above.
            Vector2 aside = UnityEngine.Random.insideUnitCircle * 70f;
            _lightning.Strike(ground + new Vector3(aside.x, UnityEngine.Random.Range(210f, 280f), aside.y), ground);
            FireEffects.Here?.Struck(ground, !e.StructureId.IsValid);
        }
    }
}
