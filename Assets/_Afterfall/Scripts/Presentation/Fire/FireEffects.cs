using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// All that burns, smokes and blows up in the running game: the lights, puffs and marks its fires share. It is
    /// everything's one owner, so nothing is made while the game runs and nothing is left behind.
    /// </summary>
    internal sealed partial class FireEffects : MonoBehaviour
    {
        private GameController _gc;
        private float _follows;

        /// <summary>The one of the running game; null in the menus and the model gallery.</summary>
        internal static FireEffects Here { get; private set; }

        internal FireLights Lights { get; private set; }

        internal Puffs Puffs { get; private set; }

        internal Scorches Scorches { get; private set; }

        internal SmokeClouds Clouds { get; private set; }

        internal Sparks Sparks { get; private set; }

        internal Clods Clods { get; private set; }

        /// <summary>The soot under the cars that burnt out in the fall.</summary>
        internal WreckSoot Soot { get; private set; }

        /// <summary>The walls and ceilings that hold smoke in.</summary>
        internal SmokeSpace Space { get; private set; }

        /// <summary>Where the player looks from.</summary>
        internal Vector3 Eye { get; private set; }

        internal static FireEffects Create(GameController gc)
        {
            var go = new GameObject("Fire and smoke");
            go.transform.SetParent(gc.WorldRoot, false);
            var f = go.AddComponent<FireEffects>();
            f._gc = gc;
            f.Lights = new FireLights(go.transform);
            f.Puffs = Puffs.Create(go.transform);
            f.Scorches = new Scorches(go.transform);
            f.Soot = new WreckSoot(gc, go.transform);
            f.Eye = gc.CameraRig.Camera.transform.position;
            f.Clouds = new SmokeClouds(go.transform);
            f.Sparks = Sparks.Create(go.transform);
            f.Clods = new Clods(go.transform);
            f.Space = new SmokeSpace(gc);
            gc.Session.Devices.Space = f.Space;
            Here = f;
            return f;
        }

        /// <summary>Every frame, after the simulation.</summary>
        internal void Tick(float dt)
        {
            Eye = _gc.CameraRig.Camera.transform.position;
            var weather = _gc.Session.WeatherNow;
            Wind.Blow(weather.Cloud, weather.Rain, weather.Storm, Time.time);
            FireMaterials.Publish(SkyRig.Exposure, SkyRig.Saturation);
            bool above = _gc.CameraRig.TacticalActive;
            Lights.Update(Eye, above ? _gc.CameraRig.Tactical.LooksAt : Eye, above, dt);
            Scorches.Update(Eye, dt);
            Soot.Update(Eye, dt);
            TickPatches();
            TickSmoulder();
            Clods.Update(dt);
            Follow(dt);
            Clouds.Update(_gc.CameraRig.Camera, dt);
        }

        /// <summary>The smoke round the survivor is drawn for the camera that hangs behind them, and for no other.</summary>
        private void Follow(float dt)
        {
            VehicleView at = _gc.Player.Vehicle;
            Transform who = at != null ? at.transform : _gc.Player.transform;
            float clear = at != null ? Mathf.Abs(at.Def.WheelFrontZ - at.Def.WheelRearZ) * 0.5f + 0.9f : 0.5f, away = Vector3.Distance(who.position, Eye);
            float follows = _gc.CameraRig.FollowsSurvivor ? 1f - Mathf.InverseLerp(12f, 16f, away - clear * 2f) : 0f;
            _follows = Mathf.MoveTowards(_follows, follows, dt * 3f);
            Clouds.Follow(who.position, clear, _follows);
        }

        private void OnDestroy()
        {
            Scorches?.Dispose();
            Soot?.Dispose();
            Clouds?.Dispose();
            if (Here == this) Here = null;
            SkyRig.Firelight = 0f;
        }
    }
}
