using Afterfall.Domain.Vehicles;
using Afterfall.Presentation.Art;
using UnityEngine;

namespace Afterfall.Presentation
{
    // What has happened to it, as it is seen: dents, wear and rust, smashed lamps, a broken window, a cracked windscreen, smoke from
    // the hood; and the lamps that still work (DentRules says which).
    public sealed partial class VehicleView
    {
        private const float LookEvery = 0.25f, FlashSeconds = 0.8f;

        private CarLamps _broken;
        private Light[] _blinkersFront, _blinkersRear;
        private uint _look, _ownBits, _lampBits;
        private int _dentsShown;
        private float _nextLook, _nextFume, _bodyShown = -1f;

        /// <summary>The lamps that are smashed.</summary>
        public CarLamps BrokenLamps => _broken;

        /// <summary>Panels that are bent now (the tour checks them).</summary>
        public int BentPanels => _body.BentPanels;

        /// <summary>The engine smokes under the hood.</summary>
        public bool Smoking { get; private set; }

        /// <summary>The indicators are lit at this moment (they flash with the alarm).</summary>
        public bool IndicatorsLit { get; private set; }

        private bool Works(CarLamps lamp) => (_broken & lamp) == 0;

        private void UpdateDamage(VehicleState v)
        {
            if (Time.time >= _nextLook)
            {
                _nextLook = Time.time + LookEvery;
                int stamp = v.Dents.Count;
                foreach (int dent in v.Dents) stamp = stamp * 31 + dent;
                if (stamp != _dentsShown)
                {
                    _dentsShown = stamp;
                    _body.Dent(MarksOf(v, Def));
                    _broken = DentRules.Broken(v, Def);
                }
                if (v.Body != _bodyShown)
                {
                    _bodyShown = v.Body;
                    _look = LookOf(v, Def);
                }
                int screen = v.Body < DentRules.Crazed ? 2 : v.Body < DentRules.Cracked ? 1 : 0;
                _ownBits = _look | CarBits.Broken(_broken, screen) | (v.WindowBroken ? CarBits.NoWindow : 0);
            }
            Smoking = v.EngineOn && v.Engine < DentRules.Smokes;
            if (!Smoking || Time.time < _nextFume || _gc.CameraRig == null || _gc.CameraRig.Camera == null) return;
            bool badly = v.Engine < DentRules.SmokesBadly;
            _nextFume = Time.time + (badly ? 0.16f : 0.4f);
            CarFigures f = Figures;
            Vector3 hood = transform.TransformPoint(new Vector3(Random.Range(-0.35f, 0.35f), IsAtv ? 0.7f : f.BonnetTip.Y, Mathf.Lerp(IsAtv ? 0.4f : f.BonnetBack, f.Nose, Random.Range(0.25f, 0.8f))));
            WorldEffects.Smoke(hood, _gc.CameraRig.Camera.transform.position, badly ? 1.5f : 0.85f);
        }

        /// <summary>The paint, the wear and the dirt of a vehicle (<see cref="CarBits"/>).</summary>
        private static uint LookOf(VehicleState v, VehicleDefinition def)
        {
            Color paint = Color.gray;
            if (def.Paints != null && def.Paints.Length > 0) ColorUtility.TryParseHtmlString(def.Paints[v.Paint % def.Paints.Length], out paint);
            int own = CarBits.Own(v.SeedKey ?? v.Id.ToString());
            // What has been driven or stood about for long is dirty, some more than others.
            float dirt = 0.15f + 0.5f * (own * 7 % 16) / 15f + 0.3f * (1f - v.Body / 100f);
            return CarBits.Of(paint, v.Body, dirt, own);
        }

        /// <summary>The marks of a vehicle, ready to bend its panels.</summary>
        private static CarMark[] MarksOf(VehicleState v, VehicleDefinition def)
        {
            var marks = new CarMark[v.Dents.Count];
            for (int i = 0; i < marks.Length; i++)
            {
                Afterfall.Core.Vec3 at = DentRules.At(v.Dents[i]), way = DentRules.Inward(at, def);
                float depth = DentRules.Depth(v.Dents[i]);
                marks[i] = new CarMark { At = new System.Numerics.Vector3(at.X, at.Y, at.Z), Way = new System.Numerics.Vector3(way.X, way.Y, way.Z), Depth = depth, Radius = 0.3f + depth * 1.8f };
            }
            return marks;
        }

        // ------------------------------------------------------------------ lamps

        /// <summary>
        /// The lenses glow with their lamps, by day too; the brakes shine brighter; white lamps show that it backs up; the
        /// indicators flash with the alarm. The shader leaves out what is smashed.
        /// </summary>
        private void UpdateLenses(bool running, bool lit, bool braking)
        {
            uint bits = lit ? CarBits.Lamps : 0;
            if (braking) bits |= CarBits.Brakes;
            if (running && Driven && Throttle < 0f && ForwardSpeed < 0.3f) bits |= CarBits.Reversing;
            bool flash = AlarmRinging && Mathf.Repeat(Time.time, FlashSeconds) < FlashSeconds * 0.5f;
            if (flash) bits |= CarBits.TurnLeft | CarBits.TurnRight;
            _lampBits = bits;
            IndicatorsLit = flash;
            if (_blinkersFront == null)
            {
                if (!flash) return;
                var amber = new Color(1f, 0.55f, 0.12f);
                Art.CarFigures f = Figures;
                _blinkersFront = LampLights("Indicator light", f.FrontLamps, Art.CarLight.TurnLeft, Art.CarLight.TurnRight, new Vector3(0f, 0.7f, f.Nose), amber, 1.6f);
                _blinkersRear = LampLights("Indicator light", f.RearLamps, Art.CarLight.TurnLeft, Art.CarLight.TurnRight, new Vector3(0f, 0.75f, f.Tail), amber, 1.6f);
            }
            Switch(_blinkersFront, flash, CarLamps.HeadLeft, CarLamps.HeadRight);
            Switch(_blinkersRear, flash, CarLamps.TailLeft, CarLamps.TailRight);
        }
    }
}
