using System.Collections.Generic;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.World;
using UnityEngine;

namespace Afterfall.Presentation
{
    internal sealed partial class CityEventViews
    {
        private readonly List<CityBlaze> _blazes = new List<CityBlaze>();

        /// <summary>Houses drawn burning, for the tour.</summary>
        internal int Burning => _blazes.Count;

        private void Fires(double now, Vector3 eye, float view)
        {
            List<CityFire> fires = _gc.Session.World.CityEvents.Fires;
            for (int i = _blazes.Count - 1; i >= 0; i--)
            {
                if (fires.Contains(_blazes[i].Fire)) continue;
                _blazes[i].Remove();
                _blazes.RemoveAt(i);
            }
            foreach (CityFire f in fires)
            {
                CityBlaze blaze = _blazes.Find(b => b.Fire == f);
                // Its smoke is seen from far beyond the loaded streets. Which windows it burns in is known once its own is there.
                if (blaze != null && blaze.Unplaced && StreetOf(f) != null)
                {
                    blaze.Remove();
                    _blazes.Remove(blaze);
                    blaze = null;
                }
                if (blaze == null)
                {
                    ChunkContent street = StreetOf(f);
                    blaze = CityBlaze.Create(_gc, transform, f, street != null ? Bays(f, street) : null, street == null);
                    if (blaze == null) return;
                    _blazes.Add(blaze);
                }
                blaze.Show(now, eye, view);
            }
            BlazeField.Update(_gc, eye);
        }

        /// <summary>The part of the city the burning house stands in; null while it is not loaded.</summary>
        private ChunkContent StreetOf(CityFire f) => _gc.Session.World.Layout.GetChunk(WorldLayout.ChunkOf(f.At.X), WorldLayout.ChunkOf(f.At.Z));

        /// <summary>Where the front of the burning house has its windows.</summary>
        private static List<float> Bays(CityFire f, ChunkContent street)
        {
            foreach (PropPlacement b in street.Blocks)
                if (Afterfall.Core.Vec3.DistanceXZ(b.Position, f.At) < .5f && BuildingPlans.IsCityBlock(b.Kind)) return BuildingPlans.FrontOf(b).Bays;
            return null;
        }
    }

    /// <summary>A house on fire: flames in the windows of its upper floors, smoke from them and from the roof, a light on the street.</summary>
    internal sealed class CityBlaze
    {
        /// <summary>It takes hold within a minute and dies down in the last of its hours.</summary>
        private const double Takes = 50, Dies = 100;

        private const float LightReach = 140f;

        /// <summary>
        /// The real light, for the front that burns and whoever stands right below it. It casts no shadow, so it must not reach the houses
        /// across the street: the rest of the street has its light from <see cref="BlazeField"/>, which knows the buildings.
        /// </summary>
        private const float FrontReach = 12f, FrontLight = 34f;

        /// <summary>Where the windows of the upper storeys begin and end above their floor (AfterfallFacade.hlsl), half as wide as they are, and from how far their inside is seen (m).</summary>
        internal const float WindowSill = 1.05f, WindowHead = 2.45f, WindowHalf = .8f, InsideSeen = 320f;

        private static Material _embers;

        /// <summary>The burning room: its own light in every hour, unlike a lamp's (AfterfallSurface.shader).</summary>
        private static Material Embers
        {
            get
            {
                if (_embers != null) return _embers;
                _embers = new Material(CityLights.CarLamp) { name = "burning room" };
                _embers.SetFloat("_ObjectSpace", 7.25f);
                return _embers;
            }
        }

        public readonly CityFire Fire;

        /// <summary>Its street was not loaded when it was made: it burns in the middle of the front until it is made again.</summary>
        public readonly bool Unplaced;

        private CitySmoke _smoke;
        private Light _light;
        private readonly Glint _glint = new Glint();
        private BlazeField.Blaze _blaze;
        private GameObject _openings;
        private Mesh _ownOpenings;
        private Vector3 _front, _over;
        private float _nextSparks;

        private CityBlaze(CityFire fire, bool unplaced)
        {
            Fire = fire;
            Unplaced = unplaced;
        }

        public static CityBlaze Create(GameController gc, Transform parent, CityFire fire, List<float> windows, bool unplaced)
        {
            var blaze = new CityBlaze(fire, unplaced);
            Vector3 size = fire.Size.ToOffset();
            var b = new MeshFactory.SmokeBuilder((int)(fire.At.X * 7f) ^ (int)(fire.At.Z * 13f));
            // The flames stand on the sills and lick out of the openings; the smoke rolls out over them.
            float wall = size.z * .5f, front = wall + .3f, storey = BuildingPlans.CityFloorHeight;
            var openings = new MeshBuilder();
            int floors = Mathf.Max(1, Mathf.RoundToInt((size.y - .6f) / storey));
            // Three windows beside each other.
            int bays = windows != null && windows.Count > 0 ? windows.Count : 1;
            int from = Mathf.Abs((int)(fire.At.X + fire.At.Z)) % Mathf.Max(1, bays - 2);
            float Bay(int i) => windows != null && windows.Count > 0 ? windows[Mathf.Min(i, windows.Count - 1)] : 0f;
            for (int k = 0; k < Mathf.Min(3, bays); k++)
            {
                float x = Bay(from + k);
                for (int floor = Mathf.Max(0, floors - 2); floor < floors; floor++)
                {
                    if (floor < floors - 1 && k == 1) continue;
                    float sill = floor * storey + WindowSill, head = floor * storey + WindowHead;
                    BurntOut(openings, x, sill, head, wall + .02f, k * 7 + floor);
                    b.Flames(new Vector3(x, sill, wall + .1f), 6, 1.05f, 1.05f);
                    b.Smoke(new Vector3(x, head - .1f, front), 7, 1.1f, .5f, .75f);
                    b.Glow(new Vector3(x, (sill + head) * .5f, front), 4.2f, .5f);
                }
            }
            float middle = Bay(from + 1);
            // The roof has gone above them.
            b.Flames(new Vector3(middle, size.y + .2f, 0f), 9, 5f, 1.9f);
            b.Smoke(new Vector3(middle, size.y + .6f, 0f), 30, 3f, 1.35f, .95f);
            b.Glow(new Vector3(middle, size.y + 2f, 0f), 15f, .55f);
            blaze._smoke = CitySmoke.Create(parent, b.Build("Burning house"), true);
            if (blaze._smoke == null) return null;
            blaze._ownOpenings = openings.Build("Burning windows");
            blaze._openings = Shapes.Mesh(parent, "Burning windows", blaze._ownOpenings, Embers, Vector3.zero, Quaternion.Euler(0f, fire.Yaw, 0f), false);
            blaze._openings.SetActive(false);
            blaze._smoke.World = new Vector3(fire.At.X, fire.At.Y, fire.At.Z);
            blaze._smoke.Yaw = fire.Yaw;
            Quaternion turn = Quaternion.Euler(0f, fire.Yaw, 0f);
            blaze._front = blaze._smoke.World + turn * new Vector3(middle, size.y - storey * .5f, front + 2.2f);
            blaze._over = blaze._smoke.World + turn * new Vector3(middle, size.y - storey * .7f, front + 4f);
            var lamp = new GameObject("Fire light").AddComponent<Light>();
            lamp.transform.SetParent(parent, false);
            lamp.type = LightType.Point;
            lamp.range = FrontReach;
            lamp.shadows = LightShadows.None;
            lamp.enabled = false;
            blaze._light = lamp;
            blaze._glint.World = blaze._front;
            WetMirrors.Others.Add(blaze._glint);
            if (!unplaced)
                blaze._blaze = BlazeField.Light(gc, blaze._front, blaze._smoke.World + turn * new Vector3(middle, 0f, front + 1.2f), turn * Vector3.right * (bays > 2 ? BuildingPlans.CityBay : 1f));
            return blaze;
        }

        /// <summary>
        /// The room behind a window whose glass and curtains have burnt: embers and fire low down, black under the ceiling, no two
        /// panes of it alike.
        /// </summary>
        private static void BurntOut(MeshBuilder m, float x, float sill, float head, float z, int salt)
        {
            const int across = 5, up = 4;
            for (int r = 0; r < up; r++)
                for (int c = 0; c < across; c++)
                {
                    int first = m.VertexCount;
                    for (int i = 0; i < 4; i++)
                    {
                        int column = c + (i == 1 || i == 2 ? 1 : 0), row = r + (i > 1 ? 1 : 0);
                        float high = row / (float)up, wild = MeshFactory.Hash(salt, new Vector3(column, row, 3f));
                        float hot = Mathf.Clamp01(1.15f - high * 1.25f) * (.45f + .8f * wild);
                        m.Vertex(new Vector3(x + WindowHalf * (2f * column / across - 1f), Mathf.Lerp(sill, head, high), z), Vector3.forward,
                            new Color(.02f + .85f * hot, .012f + .3f * hot * hot, .008f + .05f * hot * hot, .9f));
                    }
                    m.Triangle(first, first + 1, first + 2);
                    m.Triangle(first, first + 2, first + 3);
                }
        }

        /// <summary>How strongly it burns now, 0 to 1.</summary>
        public static float Strength(CityFire fire, double now) =>
            Mathf.Clamp01((float)((now - fire.Start) / Takes) + .12f) * Mathf.Clamp01((float)((fire.Until - now) / Dies));

        public void Show(double now, Vector3 eye, float view)
        {
            float strength = Strength(Fire, now);
            _smoke.Show(eye, view, strength);
            float flicker = .8f + .2f * Mathf.PerlinNoise(Time.time * 6f, Fire.At.X);
            if (_blaze != null) _blaze.Strength = strength * flicker;
            Vector3 at = Conversions.FromWorld(_front);
            float d = Vector3.Distance(at, eye);
            // Once it has burnt through the glass; the hole stays black and red until the last of it is out.
            bool open = d < InsideSeen && strength > .2f;
            if (_openings.activeSelf != open) _openings.SetActive(open);
            if (open) _openings.transform.position = Conversions.FromWorld(_smoke.World);
            bool lit = d < LightReach;
            if (_light.enabled != lit) _light.enabled = lit;
            _glint.Light = Color.clear;
            if (!lit) return;
            _light.transform.position = Conversions.FromWorld(_over);
            float burning = (.06f + CityLights.Night) * strength * flicker * Mathf.Clamp01((LightReach - d) / 40f);
            _light.intensity = FrontLight * burning;
            _light.color = FireMaterials.Warm;
            _glint.Light = new Color(1f, .3f, .06f) * (55f * burning);
            if (Time.time < _nextSparks) return;
            _nextSparks = Time.time + .9f;
            WorldEffects.Sparks(at, eye);
        }

        public void Remove()
        {
            _smoke?.Remove();
            WetMirrors.Others.Remove(_glint);
            if (_blaze != null) BlazeField.Out(_blaze);
            if (_light != null) Object.Destroy(_light.gameObject);
            if (_openings != null) Object.Destroy(_openings);
            if (_ownOpenings != null) Object.Destroy(_ownOpenings);
        }
    }
}
