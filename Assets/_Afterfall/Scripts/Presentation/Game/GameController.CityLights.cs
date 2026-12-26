using Afterfall.Core;
using Afterfall.Domain.World;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>The city's lights in the running game (<see cref="CityLights"/>).</summary>
    public sealed partial class GameController
    {
        private StreetLightPool _streetLights;

        /// <summary>The light of the lamps in the streets around, in the sky and on wet ground.</summary>
        internal CityNight CityNight { get; private set; }

        /// <summary>How many street lamps and shop windows have a real light now (the tour checks that the country stays dark).</summary>
        public int StreetLightsShining => _streetLights?.Shining ?? 0;

        partial void InitializeCityLights()
        {
            CityLights.Reset();
            RoomLighting.Reset();
            // The coast's cities are lived in. Nobody has run Kesselmouth's supply for years.
            CityLights.Grid = Session.World.Layout.Chunks is BasinWorld basin && basin.IsCoast ? 1f : 0f;
            FollowMains();
            var root = new GameObject("Street lights").transform;
            root.SetParent(transform, false);
            _streetLights = new StreetLightPool(root);
            CityNight = new CityNight(this);
        }

        // In a game with an outbreak each district's lights fail with it. Otherwise they stay as Reset leaves them, on.
        private void FollowMains()
        {
            if (Session.Outbreak != null) CityLights.PowerAt = p => Session.MainsAt(new Vec3(p.x, p.y, p.z));
        }

        partial void UpdateCityLights()
        {
            Camera cam = CameraRig != null ? CameraRig.Camera : null;
            if (cam == null || _streetLights == null) return;
            Vector3 eye = cam.transform.position;
            CityLights.UpdateMains(eye.ToWorld());
            _streetLights.Update(eye, Time.unscaledDeltaTime);
            CityNight.Update(eye, cam, Time.unscaledDeltaTime);
        }
    }
}
