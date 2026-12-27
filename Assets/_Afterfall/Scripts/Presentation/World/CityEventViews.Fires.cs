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

        public readonly CityFire Fire;

        /// <summary>Its street was not loaded when it was made: it burns in the middle of the front until it is made again.</summary>
        public readonly bool Unplaced;

        private CitySmoke _smoke;
        private Light _light;
        private readonly Glint _glint = new Glint();
        private BlazeField.Blaze _blaze;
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
            float front = size.z * .5f + .3f, storey = BuildingPlans.CityFloorHeight;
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
                    float y = .15f + floor * storey + 1.55f;
                    b.Flames(new Vector3(x, y - .35f, front), 5, 1f, 1.05f);
                    b.Smoke(new Vector3(x, y + 1f, front), 7, 1.1f, .5f, .75f);
                    b.Glow(new Vector3(x, y, front), 4.2f, .5f);
                }
            }
            float middle = Bay(from + 1);
            // The roof has gone above them.
            b.Flames(new Vector3(middle, size.y + .2f, 0f), 9, 5f, 1.9f);
            b.Smoke(new Vector3(middle, size.y + .6f, 0f), 30, 3f, 1.35f, .95f);
            b.Glow(new Vector3(middle, size.y + 2f, 0f), 15f, .55f);
            blaze._smoke = CitySmoke.Create(parent, b.Build("Burning house"), true);
            if (blaze._smoke == null) return null;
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
        }
    }
}
