using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Outbreak;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The fall written in the sky: a column of smoke over every place that burns, red from below at night, and a brown haze in
    /// the streets of the one the survivor is in. All of it is read from the outbreak's clock.
    /// </summary>
    internal sealed class FallenSky
    {
        /// <summary>Columns are drawn between these distances (m): nearer, the smoke is the haze in the streets.</summary>
        private const float Farthest = 4800f, Whole = 520f, Gone = 260f;

        /// <summary>At most this many columns at once, the nearest ones.</summary>
        private const int Most = 6;

        /// <summary>The haze is full within the first distance of a place's middle and gone beyond the second (m).</summary>
        private const float HazeFull = 450f, HazeEnds = 950f;

        private readonly GameController _gc;
        private readonly Transform _parent;
        private readonly Dictionary<string, CitySmoke> _columns = new Dictionary<string, CitySmoke>();
        private readonly List<(OutbreakTimeline.Place Place, float Far, float Smoke)> _near = new List<(OutbreakTimeline.Place, float, float)>();
        private Mesh _mesh;
        private float _look, _haze;

        public FallenSky(GameController gc, Transform parent)
        {
            _gc = gc;
            _parent = parent;
        }

        /// <summary>How thick the smoke of the streets around the camera is, 0 to 1; 0 outside a game with an outbreak.</summary>
        public static float Haze { get; private set; }

        /// <summary>Columns drawn now, for the tour.</summary>
        internal int Columns { get; private set; }

        public void Update(double now, Vector3 eye, float view)
        {
            OutbreakTimeline outbreak = _gc.Session.Outbreak;
            if (outbreak == null) return;
            if (Time.time >= _look || Time.time < _look - 2f)
            {
                _look = Time.time + 1f;
                bool first = _mesh == null;
                Choose(outbreak, now, eye.ToWorld());
                if (first) Haze = _haze;
            }
            Haze = Mathf.MoveTowards(Haze, _haze, Time.deltaTime * .12f);
            int drawn = 0;
            foreach ((OutbreakTimeline.Place place, float _, float smoke) in _near)
            {
                CitySmoke column = Column(place);
                if (column == null) return;
                Vector3 way = Conversions.FromWorld(column.World) - eye;
                float far = new Vector2(way.x, way.z).magnitude;
                // A district burns along many streets: from the next town its smoke is one tall column.
                column.Scale = (2.6f + (place.Index % 3) * .3f) * Mathf.Lerp(1f, 2.5f, Mathf.InverseLerp(700f, 3000f, far));
                column.Show(eye, view, smoke * Mathf.InverseLerp(Gone, Whole, far));
                if (column.Visible) drawn++;
            }
            Columns = drawn;
        }

        private void Choose(OutbreakTimeline outbreak, double now, Vector3 eye)
        {
            foreach ((OutbreakTimeline.Place place, float _, float _) in _near)
                if (_columns.TryGetValue(place.Id, out CitySmoke old)) old.Hide();
            _near.Clear();
            _haze = 0f;
            foreach (OutbreakTimeline.Place place in outbreak.Places)
            {
                float smoke = outbreak.SmokeOver(place, now);
                if (smoke <= 0f) continue;
                float far = Vec3.DistanceXZ(place.Center, new Vec3(eye.x, 0f, eye.z));
                _haze = Mathf.Max(_haze, smoke * Mathf.InverseLerp(HazeEnds, HazeFull, far));
                if (far < Farthest) _near.Add((place, far, smoke));
            }
            _near.Sort((a, b) => a.Far.CompareTo(b.Far));
            if (_near.Count > Most) _near.RemoveRange(Most, _near.Count - Most);
        }

        private CitySmoke Column(OutbreakTimeline.Place place)
        {
            if (_columns.TryGetValue(place.Id, out CitySmoke column)) return column;
            if (_mesh == null)
            {
                // Three fires of different size, some streets apart (metres before the column is scaled up).
                var b = new MeshFactory.SmokeBuilder(41);
                b.Smoke(new Vector3(0f, 3f, 0f), 34, 6f, 1.5f, .85f);
                b.Smoke(new Vector3(-34f, 3f, 12f), 22, 4f, 1.05f, .7f);
                b.Smoke(new Vector3(27f, 3f, -20f), 24, 4.5f, 1.2f, .75f);
                // The shine of it all on the smoke, seen over the roofs of the next town at night.
                b.Glow(new Vector3(0f, 26f, 0f), 120f, .5f);
                b.Glow(new Vector3(0f, 7f, 0f), 44f, .5f);
                b.Glow(new Vector3(-34f, 5f, 12f), 27f, .4f);
                b.Glow(new Vector3(27f, 5f, -20f), 30f, .45f);
                _mesh = b.Build("Smoke over a fallen place");
            }
            column = CitySmoke.Create(_parent, _mesh, false);
            if (column == null) return null;
            Vec3 at = place.Center;
            column.World = new Vector3(at.X, _gc.Session.World.Layout.CoarseHeightAt(at.X, at.Z), at.Z);
            column.Haze = .12f;
            return _columns[place.Id] = column;
        }

        public void Remove()
        {
            foreach (CitySmoke column in _columns.Values) column.Remove();
            _columns.Clear();
            if (_mesh != null) Object.Destroy(_mesh);
            Haze = 0f;
        }

        /// <summary>Smoke in the air: less far to see, everything browner by day, and a red shine on it by night.</summary>
        internal static void Tint(ref SkyLook look)
        {
            float k = Haze;
            if (k <= .001f) return;
            float night = CityLights.Night;
            look.FogDensity *= 1f + Mathf.Lerp(1.7f, .8f, night) * k;
            Color smoke = Color.Lerp(new Color(.47f, .41f, .34f), new Color(.17f, .075f, .03f), night);
            // By day it takes the brightness of the hour and keeps the colour of the smoke.
            float light = Mathf.Lerp(Mathf.Max(look.Horizon.r, look.Horizon.g, look.Horizon.b) / .47f, 1f, night);
            look.Horizon = Color.Lerp(look.Horizon, smoke * light, .78f * k);
            look.Zenith = Color.Lerp(look.Zenith, smoke * light * .72f, .34f * k * (1f - .6f * night));
            look.CloudLit = Color.Lerp(look.CloudLit, smoke * light * 1.35f, .45f * k * (1f - night));
            look.Horizon.a = 1f;
            look.HorizonGlow = Color.Lerp(look.HorizonGlow, new Color(.55f, .19f, .05f), .6f * k * night);
            look.SunLight = Color.Lerp(look.SunLight, new Color(1f, .72f, .45f), .42f * k);
            look.SunIntensity *= 1f - .18f * k;
        }
    }
}
