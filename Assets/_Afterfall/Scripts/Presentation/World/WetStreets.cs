using System;
using Afterfall.Core;
using Afterfall.Domain.Events;
using Afterfall.Domain.Vehicles;
using Afterfall.Domain.Weather;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// Rain on the ground: works out how wet the open world is from the weather (<see cref="GroundWetness"/>),
    /// publishes it to the shaders (AfterfallWet.hlsl), keeps everything below a roof dry (<see cref="RoofMap"/>)
    /// and lets drops splash around the camera. In dry weather the shaders skip all of it.
    /// </summary>
    public sealed class WetStreets : MonoBehaviour
    {
        private const float RecastDistance = 9f, RecastSeconds = 12f, MissedSeconds = 3f;
        private static readonly int WetId = Shader.PropertyToID("_AfterfallWet"), PuddlesId = Shader.PropertyToID("_AfterfallPuddles"), WipersId = Shader.PropertyToID("_AfterfallWipers");
        private static readonly int CabinId = Shader.PropertyToID("_AfterfallCabin"), CabinSizeId = Shader.PropertyToID("_AfterfallCabinSize");

        private readonly GroundWetness _ground = new GroundWetness();
        private GameController _gc;
        private RoofMap _roofs;
        private RainSplashes _splashes;
        private double _last;
        private float _age, _wipers;
        private bool _built, _cabin, _held;

        // The roofs are to be cast again, and are being cast since that was asked.
        private bool _asked, _casting;
        private IDisposable _raised, _razed;

        /// <summary>0 dry .. 1 soaked, as the shaders see it.</summary>
        public float Film => _ground.Film;
        public float Puddles => _ground.Puddles;

        /// <summary>
        /// Whether the shaders know the roof over somebody who stands at a world point and those around it, and so where no rain falls. A map
        /// can be older than the building: one that was cast while a game was loading, or before the last roof piece lay.
        /// </summary>
        internal bool KnowsTheRoofOver(Vector3 feet)
        {
            float far = RecastDistance * 2f;
            return _ground.Film > 0f && _roofs != null && (new Vector2(feet.x, feet.z) - _roofs.Centre).sqrMagnitude < far * far && _roofs.Over(feet) > feet.y + 1.5f;
        }

        /// <summary>
        /// More of the city stands than when the roofs were last cast: puddles would mirror the sky where there is a wall by now, and change
        /// while they are looked at.
        /// </summary>
        internal void Recast()
        {
            _asked = true;
            _casting = false;
        }

        /// <summary>The roofs are known as they stood at the last <see cref="Recast"/>. Dry ground asks for none.</summary>
        internal bool RoofsKnown => !_asked || _ground.Film <= 0f;

        public void Initialize(GameController gc)
        {
            _gc = gc;
            _roofs = new RoofMap();
            _splashes = new RainSplashes();
            _raised = gc.Session.Events.Subscribe<BuildingCompleted>(_ => _built = true);
            _razed = gc.Session.Events.Subscribe<BuildingRemoved>(_ => _built = true);
            Settle();
        }

        /// <summary>Jumps to the state the present weather leads to (loading a game, the tour).</summary>
        public void Settle()
        {
            _last = _gc.Session.World.Clock.ElapsedSeconds;
            _ground.Settle(_gc.Session.WeatherNow.Rain);
            Publish(_gc.Session.WeatherNow.Rain);
        }

        /// <summary>Keeps the ground as wet as this much rain leaves it, without any rain (the view behind the main menu).</summary>
        internal void Hold(float rain)
        {
            _held = true;
            _ground.Settle(rain);
            Publish(0f);
        }

        private void LateUpdate()
        {
            if (_gc == null || !_gc.Running || _gc.CameraRig == null || _gc.CameraRig.Camera == null) return;
            SimulationClock clock = _gc.Session.World.Clock;
            float rain = _gc.Session.WeatherNow.Rain, passed = (float)(clock.ElapsedSeconds - _last);
            _last = clock.ElapsedSeconds;
            if (!_held) _ground.Step(passed, rain, clock.Daylight01);
            // Wipers start with the rain and come to rest after it.
            _wipers = Mathf.MoveTowards(_wipers, rain > 0.05f ? 1f : 0f, Time.deltaTime * 0.9f);
            Publish(rain);
            if (_ground.Film <= 0f) return;

            Transform view = _gc.CameraRig.Camera.transform;
            Vector3 focus = view.position;
            if (_gc.CameraRig.TacticalActive && view.forward.y < -0.1f)
                focus += view.forward * Mathf.Min(150f, (view.position.y - _gc.Player.transform.position.y) / -view.forward.y);
            Vector3 world = focus.ToWorld();
            _age += Time.deltaTime;
            if (_roofs.Publish() && _casting) _asked = _casting = false;
            // NaN before the first map makes the comparison false, so the first is cast at once.
            bool near = (new Vector2(world.x, world.z) - _roofs.Centre).sqrMagnitude < RecastDistance * RecastDistance;
            bool missed = _age > MissedSeconds && _gc.Session.Player.Sheltered && _gc.Player.Vehicle == null && !KnowsTheRoofOver(_gc.Player.transform.position.ToWorld());
            if (!_roofs.Busy && (!near || _asked || _built && _age > 1f || missed || _age > RecastSeconds))
            {
                // In a pause no step of the physics has put the colliders of what was just built where it stands.
                if (_asked) Physics.SyncTransforms();
                _roofs.Cast(world);
                _casting = _asked;
                _age = 0f;
                _built = false;
            }
            Cabin();
            _splashes.Update(focus, rain, clock.Daylight01, !_gc.CameraRig.TacticalActive, Time.deltaTime, gameObject.layer);
        }

        private void Publish(float rain)
        {
            Shader.SetGlobalFloat(WetId, _ground.Film);
            Shader.SetGlobalFloat(WipersId, _wipers);
            Shader.SetGlobalVector(PuddlesId, new Vector4(_ground.Puddles, Mathf.Clamp01(rain * 1.4f), 26f, 0f));
        }

        // The inside of the car the survivor drives: vehicles move, so they are not part of the roof map.
        private void Cabin()
        {
            VehicleView v = _gc.Player != null ? _gc.Player.Vehicle : null;
            bool inside = v != null && v.Def.Category != VehicleCategory.Atv;
            if (!inside && !_cabin) return;
            _cabin = inside;
            if (!inside)
            {
                Shader.SetGlobalVector(CabinSizeId, Vector4.zero);
                return;
            }
            Transform t = v.transform;
            Vector3 low = v.Figures.CabinLow.Local(), high = v.Figures.CabinHigh.Local(), half = (high - low) * 0.5f;
            Vector3 middle = t.TransformPoint((low + high) * 0.5f), ahead = t.forward;
            float flat = Mathf.Max(0.01f, new Vector2(ahead.x, ahead.z).magnitude);
            Shader.SetGlobalVector(CabinId, new Vector4(middle.x, middle.y, middle.z, ahead.z / flat));
            Shader.SetGlobalVector(CabinSizeId, new Vector4(half.x, half.y, half.z, ahead.x / flat));
        }

        private void OnDestroy()
        {
            _raised?.Dispose();
            _razed?.Dispose();
            _roofs?.Dispose();
            _splashes?.Dispose();
            Shader.SetGlobalFloat(WetId, 0f);
            Shader.SetGlobalVector(PuddlesId, Vector4.zero);
            Shader.SetGlobalFloat(WipersId, 0f);
            Shader.SetGlobalVector(CabinSizeId, Vector4.zero);
        }
    }
}
