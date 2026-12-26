using System.Collections.Generic;
using Afterfall.Domain.Vehicles;
using UnityEngine;

namespace Afterfall.Presentation
{
    // What has happened to it, as it is seen: dents, smashed lamps, a broken window, a cracked windscreen, smoke from the hood;
    // and the lamps that still work (DentRules says which).
    public sealed partial class VehicleView
    {
        private const float LookEvery = 0.25f, FlashSeconds = 0.8f;

        /// <summary>How far each lens stands before the lamp under it, so that none flickers through another.</summary>
        private const float LitProud = 0.002f, SmashedProud = 0.004f, BrakeProud = 0.005f;

        private struct Sheet
        {
            public MeshFilter Filter;
            public Mesh Whole;
            public Vector3 Offset;
            public bool Painted, Door;
        }

        private static Material _headLit, _tailLit, _brakeLit, _amberLit;

        private readonly List<Mesh> _bent = new List<Mesh>();
        private readonly Renderer[] _lens = new Renderer[4], _brakeLens = new Renderer[2], _amber = new Renderer[4], _smashed = new Renderer[4];
        private List<Sheet> _sheets;
        private MeshFactory.DentMark[] _marks = System.Array.Empty<MeshFactory.DentMark>();
        private CarLamps _broken;
        private GameObject _shards, _cracks;
        private Light _blinker;
        private int _dentsShown, _crackShown;
        private float _nextLook, _nextFume;

        /// <summary>The lamps that are smashed.</summary>
        public CarLamps BrokenLamps => _broken;

        /// <summary>Panels that are bent now (the tour checks them).</summary>
        public int BentPanels => _bent.Count;

        /// <summary>The engine smokes under the hood.</summary>
        public bool Smoking { get; private set; }

        /// <summary>The indicators are lit at this moment (they flash with the alarm).</summary>
        public bool IndicatorsLit => _blinker != null && _blinker.enabled;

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
                    Bend(v);
                }
                if (Def.Category != VehicleCategory.Atv) ShowGlass(v);
            }
            Smoking = v.EngineOn && v.Engine < DentRules.Smokes;
            if (!Smoking || Time.time < _nextFume || _gc.CameraRig == null || _gc.CameraRig.Camera == null) return;
            bool badly = v.Engine < DentRules.SmokesBadly;
            _nextFume = Time.time + (badly ? 0.16f : 0.4f);
            Vector3 hood = transform.TransformPoint(new Vector3(Random.Range(-0.35f, 0.35f), Def.Category == VehicleCategory.Atv ? 0.7f : 0.98f, Def.WheelFrontZ + Random.Range(-0.1f, 0.5f)));
            WorldEffects.Smoke(hood, _gc.CameraRig.Camera.transform.position, badly ? 1.5f : 0.85f);
        }

        /// <summary>Pushes the marks into the panels they are on, or gives the panels their shape back.</summary>
        private void Bend(VehicleState v)
        {
            if (_sheets == null)
            {
                _sheets = new List<Sheet>();
                foreach (MeshFilter f in _model.GetComponentsInChildren<MeshFilter>(true))
                {
                    string part = f.gameObject.name;
                    if (part != "Body" && part != "Trim" && part != "Glass" && part != "Panel" && part != "Window") continue;
                    Transform hinge = f.transform.parent;
                    _sheets.Add(new Sheet { Filter = f, Whole = f.sharedMesh, Offset = hinge == _model ? Vector3.zero : hinge.localPosition, Painted = part == "Body" || part == "Panel", Door = System.Array.IndexOf(_doors, hinge) >= 0 });
                }
            }
            Mesh[] old = _bent.ToArray();
            _bent.Clear();
            _marks = MeshFactory.MarksOf(v, Def);
            MeshFactory.DentMark[] doors = MeshFactory.MarksOf(v, Def, 0.8f);
            foreach (Sheet s in _sheets)
            {
                Mesh bent = _marks.Length > 0 ? MeshFactory.Dented(s.Whole, s.Offset, s.Door ? doors : _marks, s.Painted) : null;
                s.Filter.sharedMesh = bent != null ? bent : s.Whole;
                if (bent != null) _bent.Add(bent);
            }
            foreach (Mesh m in old) Destroy(m);
            _broken = DentRules.Broken(v, Def);
            for (int i = 0; i < 4; i++)
            {
                var lamp = (CarLamps)(1 << i);
                if (!Works(lamp) && _smashed[i] == null) _smashed[i] = Lens(lamp, "Smashed lamp", RubberMat, SmashedProud);
                if (_smashed[i] != null) _smashed[i].enabled = !Works(lamp);
                // The lenses sit on the metal, wherever it is now.
                SetLens(_smashed[i], LensAt(lamp, SmashedProud));
                SetLens(_lens[i], LensAt(lamp, LitProud));
                if (i >= 2) SetLens(_brakeLens[i - 2], LensAt(lamp, BrakeProud));
                SetLens(_amber[i], IndicatorAt(i));
            }
        }

        private void ForgetDents()
        {
            foreach (Mesh m in _bent) Destroy(m);
            _bent.Clear();
        }

        private void ShowGlass(VehicleState v)
        {
            if (v.WindowBroken && _shards == null && _doors.Length > 0)
            {
                Transform pane = _doors[0].Find("Window");
                if (pane != null)
                {
                    var filter = pane.GetComponent<MeshFilter>();
                    Mesh whole = filter.sharedMesh;
                    if (_sheets != null)
                        foreach (Sheet s in _sheets)
                            if (s.Filter == filter) whole = s.Whole;
                    pane.GetComponent<Renderer>().enabled = false;
                    _shards = Shapes.Mesh(_doors[0], "Shards", MeshFactory.Shards(whole), GlassMat, Vector3.zero, null, false);
                }
            }
            else if (!v.WindowBroken && _shards != null)
            {
                // New glass has been fitted.
                Destroy(_shards);
                _shards = null;
                _doors[0].Find("Window").GetComponent<Renderer>().enabled = true;
            }
            int crack = v.Body < DentRules.Crazed ? 2 : v.Body < DentRules.Cracked ? 1 : 0;
            if (crack == _crackShown) return;
            _crackShown = crack;
            if (_cracks != null) Destroy(_cracks);
            _cracks = crack == 0 ? null : Shapes.Mesh(_model, "Cracks", MeshFactory.WindscreenCracks(Def.Category == VehicleCategory.Pickup, crack == 2), TrimMat, Vector3.zero, null, false);
        }

        // ------------------------------------------------------------------ lamps

        /// <summary>Where a lens sits on the undamaged vehicle, <paramref name="proud"/> metres before the lamp.</summary>
        private Vector3 LensAt(CarLamps lamp, float proud)
        {
            Afterfall.Core.Vec3 at = DentRules.LampAt(Def, lamp);
            bool head = lamp == CarLamps.HeadLeft || lamp == CarLamps.HeadRight;
            return new Vector3(at.X, at.Y, !head ? at.Z - 0.03f - proud : (Def.Category == VehicleCategory.Atv ? at.Z : MeshFactory.CarNose + 0.046f) + proud);
        }

        /// <summary>In front the indicators sit in the bumper, behind beside the tail lamps.</summary>
        private Vector3 IndicatorAt(int i)
        {
            float side = i % 2 == 0 ? -1f : 1f;
            if (i < 2) return new Vector3(side * 0.66f, 0.45f, MeshFactory.CarNose + 0.12f);
            Afterfall.Core.Vec3 tail = DentRules.LampAt(Def, CarLamps.TailLeft);
            return new Vector3(side * 0.43f, tail.Y, tail.Z - 0.032f);
        }

        private void SetLens(Renderer lens, Vector3 at)
        {
            if (lens != null) lens.transform.localPosition = at + MeshFactory.DentPush(_marks, at, out _);
        }

        private Renderer Lens(CarLamps lamp, string name, Material mat, float proud)
        {
            bool head = lamp == CarLamps.HeadLeft || lamp == CarLamps.HeadRight, atv = Def.Category == VehicleCategory.Atv;
            Mesh mesh = head ? MeshFactory.HeadLens : MeshFactory.Box(atv ? new Vector3(0.16f, 0.07f, 0.01f) : new Vector3(0.23f, 0.12f, 0.01f), 0.003f);
            GameObject go = Shapes.Mesh(_model, name, mesh, mat, Vector3.zero, null, false);
            go.layer = Layers.Vehicle;
            var lens = go.GetComponent<Renderer>();
            SetLens(lens, LensAt(lamp, proud));
            return lens;
        }

        private static void Show(Renderer r, bool on)
        {
            if (r != null && r.enabled != on) r.enabled = on;
        }

        /// <summary>The lenses glow with their lamps, by day too; the brakes shine brighter; the indicators flash with the alarm.</summary>
        private void UpdateLenses(bool lit, bool braking)
        {
            for (int i = 0; i < 4; i++)
            {
                var lamp = (CarLamps)(1 << i);
                bool on = lit && Works(lamp);
                if (on && _lens[i] == null)
                {
                    if (_headLit == null) _headLit = MaterialLibrary.EmissiveInstance(new Color(1f, 0.97f, 0.88f), new Color(3.2f, 3f, 2.6f));
                    if (_tailLit == null) _tailLit = MaterialLibrary.EmissiveInstance(new Color(0.5f, 0.03f, 0.02f), new Color(0.6f, 0.02f, 0.01f));
                    _lens[i] = Lens(lamp, "Lit lamp", i < 2 ? _headLit : _tailLit, LitProud);
                }
                Show(_lens[i], on);
            }
            for (int i = 0; i < 2; i++)
            {
                var lamp = (CarLamps)(4 << i);
                bool on = braking && Works(lamp);
                if (on && _brakeLens[i] == null)
                {
                    if (_brakeLit == null) _brakeLit = MaterialLibrary.EmissiveInstance(new Color(0.6f, 0.015f, 0.01f), new Color(1.3f, 0.015f, 0.005f));
                    _brakeLens[i] = Lens(lamp, "Brake lamp", _brakeLit, BrakeProud);
                }
                Show(_brakeLens[i], on);
            }
            bool flash = AlarmRinging && Mathf.Repeat(Time.time, FlashSeconds) < FlashSeconds * 0.5f;
            if (flash && _blinker == null) BuildIndicators();
            if (_blinker == null || _blinker.enabled == flash) return;
            _blinker.enabled = flash;
            for (int i = 0; i < 4; i++) Show(_amber[i], flash && Works((CarLamps)(1 << i)));
        }

        private void BuildIndicators()
        {
            if (_amberLit == null) _amberLit = MaterialLibrary.EmissiveInstance(new Color(0.9f, 0.3f, 0.01f), new Color(1.4f, 0.3f, 0f));
            for (int i = 0; i < 4; i++)
            {
                GameObject go = Shapes.Mesh(_model, "Indicator", MeshFactory.Box(new Vector3(0.12f, 0.07f, 0.012f), 0.003f), _amberLit, Vector3.zero, null, false);
                go.layer = Layers.Vehicle;
                _amber[i] = go.GetComponent<Renderer>();
                _amber[i].enabled = false;
                SetLens(_amber[i], IndicatorAt(i));
            }
            _blinker = new GameObject("Indicator light").AddComponent<Light>();
            _blinker.transform.SetParent(transform, false);
            _blinker.transform.localPosition = new Vector3(0f, 1.7f, 0f);
            _blinker.type = LightType.Point;
            _blinker.range = 9f;
            _blinker.color = new Color(1f, 0.55f, 0.12f);
            _blinker.intensity = 2.2f;
            _blinker.shadows = LightShadows.None;
            _blinker.enabled = false;
        }
    }
}
