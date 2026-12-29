using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Afterfall.Presentation.Art;
using UnityEngine;
using UnityEngine.Rendering;

namespace Afterfall.Presentation
{
    /// <summary>
    /// What is drawn of one vehicle, parked, driven or passing by, from the meshes of its kind (<see cref="VehicleKit"/>): one mesh for
    /// each distance while everything on it is shut and its wheels stand still, its parts by themselves while something is open.
    /// Close by, simpler meshes throw the shadow. What differs from vehicle to vehicle are the bits of its renderers
    /// (<see cref="CarBits"/>) and the dents, which are bent into copies on a worker thread.
    /// </summary>
    internal sealed class Bodywork
    {
        /// <summary>Metres at which the next simpler level takes over, for a lens of 60 degrees and a level bias of 1.</summary>
        private static readonly float[] Reach = { 6.8f, 19f, 56f };

        /// <summary>Metres within which each level of a dented vehicle gets its dents, and how much further it keeps them.</summary>
        private static readonly float[] DentsWithin = { 30f, 80f, 220f };
        private const float Keep = 1.4f;

        /// <summary>The levels with parts of their own.</summary>
        private const int Parted = CarForge.Levels - 1;

        /// <summary>A door or lid: a pivot at its hinge and how far it stands open (0 to 1).</summary>
        internal sealed class Flap
        {
            public readonly string Name;
            public readonly Transform Pivot;
            public readonly Vector3 Hinge, Axis;
            public readonly float Swing;
            public float Share { get; private set; }

            internal Flap(VehicleKit.Piece piece, Transform body)
            {
                Name = piece.Name;
                Hinge = piece.Hinge;
                Axis = piece.Axis;
                Swing = piece.Swing;
                Pivot = new GameObject(piece.Name).transform;
                Pivot.SetParent(body, false);
                Pivot.localPosition = Hinge;
            }

            /// <summary>A point of the vehicle on this part, in the frame of its pivot.</summary>
            public Vector3 On(Vector3 point) => point - Hinge;

            internal void Stand(float share)
            {
                Share = share;
                Pivot.localRotation = Quaternion.AngleAxis(Swing * share, Axis);
            }
        }

        /// <summary>A level of a dented vehicle.</summary>
        private sealed class Dented
        {
            public Task<CarBlock[]> Work;
            public Mesh Whole;
            public Mesh[] Pieces;
            public int Bent;

            /// <summary>It has been hit again since: what it shows stays until the new dents are in.</summary>
            public bool Old;
        }

        public readonly VehicleKit.Kit Kit;
        public readonly string Number;
        public readonly Transform Root;
        public readonly Flap[] Doors, Lids;
        public readonly Flap Bonnet, Glovebox;

        /// <summary>The steering wheel or handlebar (its share from -1, left, to 1) and the needles; null until somebody was near, or where there is none.</summary>
        public Flap Steering { get; private set; }
        public Flap Speed { get; private set; }
        public Flap Revs { get; private set; }
        public Flap Fuel { get; private set; }

        /// <summary>The hubs: front left, front right, rear left, rear right.</summary>
        public readonly Transform[] Wheels = new Transform[4];

        private readonly LODGroup _group;
        private readonly MeshRenderer[] _whole = new MeshRenderer[VehicleKit.Levels], _shade = new MeshRenderer[Parted];
        private readonly MeshRenderer[][] _pieces = new MeshRenderer[Parted][], _wheels = new MeshRenderer[Parted][];
        private readonly Flap[] _flaps;
        private readonly Dented[] _dented = new Dented[CarForge.Levels];
        private CarMark[] _marks = Array.Empty<CarMark>();
        private MeshRenderer _bar;
        private MeshRenderer[] _signs, _turning;
        private uint _bits;
        private bool _live, _open;

        /// <param name="root">The object it is drawn under, in the vehicle's frame.</param>
        /// <param name="name">The name of the object that shows it across the street.</param>
        /// <param name="number">What its plates say (<see cref="Afterfall.Domain.Vehicles.NumberPlates"/>); null leaves them blank.</param>
        public Bodywork(Transform root, VehicleKit.Kit kit, string name, string number = null)
        {
            Kit = kit;
            Number = number;
            Root = root;
            TallVehicles.Add(root, kit.Figures.Side, kit.Figures.Nose, kit.Figures.Tail, kit.Figures.Roof);
            VehicleKit.Piece[] pieces = kit.Levels[0].Pieces;
            _flaps = new Flap[pieces.Length];
            for (int i = 1; i < pieces.Length; i++)
            {
                _flaps[i] = new Flap(pieces[i], Root);
                if (pieces[i].Name == "Bonnet") Bonnet = _flaps[i];
                else if (pieces[i].Name == "Glovebox") Glovebox = _flaps[i];
            }
            // The doors of a wreck are welded to it: it has only its body.
            int doors = pieces.Length > 1 ? kit.Figures.Doors.Length : 0;
            Doors = new Flap[doors];
            if (doors > 0) Array.Copy(_flaps, 1, Doors, 0, doors);
            Lids = Array.FindAll(_flaps, f => f != null && Array.IndexOf(Doors, f) < 0 && f != Bonnet && f != Glovebox);
            for (int i = 0; i < 4 && kit.Levels[0].WheelLeft != null; i++)
            {
                Wheels[i] = new GameObject("Hub").transform;
                Wheels[i].SetParent(Root, false);
                Wheels[i].localPosition = kit.Figures.Wheels[i].Local();
            }
            for (int i = 0; i < VehicleKit.Levels; i++)
                _whole[i] = Draw(Root, i == CarForge.Levels - 1 ? name : "Level " + i, kit.Levels[i].Mesh, i < Parted ? ShadowCastingMode.Off : ShadowCastingMode.On);
            for (int i = 0; i < Parted; i++) _shade[i] = Draw(Root, "Shade", kit.Levels[i + 1].Mesh, ShadowCastingMode.ShadowsOnly);
            _group = Root.gameObject.AddComponent<LODGroup>();
            // A fade is a screen of dots. On smooth paint nobody sees it; ash and rust it turns to grain, so one level of a wreck, whose
            // outline is that of the next, gives way to it at once.
            _group.fadeMode = kit.Wreck ? LODFadeMode.None : LODFadeMode.CrossFade;
            _group.animateCrossFading = !kit.Wreck;
            Sort();
        }

        private MeshRenderer Draw(Transform parent, string name, Mesh mesh, ShadowCastingMode shadow)
        {
            var go = new GameObject(name) { layer = Root.gameObject.layer };
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = VehicleKit.MaterialsOf(mesh);
            r.shadowCastingMode = shadow;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.SetShaderUserValue(_bits);
            return r;
        }

        /// <summary>The faces of each level, for the report of the tour.</summary>
        internal string Lods => string.Join("/", Array.ConvertAll(Kit.Levels, l => $"{l.Mesh.GetIndexCount(0) / 3 + (l.Mesh.subMeshCount > 1 ? l.Mesh.GetIndexCount(1) / 3 : 0) + (l.Mesh.subMeshCount > 2 ? l.Mesh.GetIndexCount(2) / 3 : 0)}")) + " faces";

        // ---------------------------------------------------------------- how it looks

        /// <summary>Paint, wear, lamps and breakage (<see cref="CarBits"/>).</summary>
        public uint Bits
        {
            get => _bits;
            set
            {
                if (value == _bits) return;
                _bits = value;
                Set(_whole);
                Set(_shade);
                foreach (MeshRenderer[] row in _pieces) Set(row);
                foreach (MeshRenderer[] row in _wheels) Set(row);
                Set(_signs);
                Set(_turning);
                if (_bar != null) _bar.SetShaderUserValue(_bits);
            }
        }

        private void Set(MeshRenderer[] row)
        {
            if (row == null) return;
            foreach (MeshRenderer r in row)
                if (r != null) r.SetShaderUserValue(_bits);
        }

        /// <summary>The wheels turn, steer or stand off their places: they are drawn by themselves.</summary>
        public bool Live
        {
            get => _live;
            set
            {
                if (_live == value) return;
                _live = value;
                Show();
            }
        }

        /// <summary>Opens or shuts a door or a lid by a share of its swing.</summary>
        public void Stand(Flap flap, float share)
        {
            flap.Stand(share);
            bool open = Array.Exists(_flaps, f => f != null && f.Share > 0f);
            if (open == _open) return;
            _open = open;
            Show();
        }

        /// <summary>Puts the light bar of the model on the roof or takes it off. False when the model has none.</summary>
        public bool Bar(bool on)
        {
            if (Kit.Bar == null) return false;
            if (_bar == null)
            {
                if (!on) return true;
                _bar = Draw(Root, "Light bar", Kit.Bar.Mesh, ShadowCastingMode.On);
                Sort();
            }
            ShadeBar(_bar);
            _bar.gameObject.SetActive(on);
            return true;
        }

        /// <summary>
        /// Whether a light bar throws a shadow. On Low a dot of the sun's shadow map is as large as the bar is high: that makes grey smears
        /// on the wall and the roof beside it, not its shadow. The quality may change while the bar is on the roof.
        /// </summary>
        internal static void ShadeBar(Renderer bar)
        {
            ShadowCastingMode shade = QualitySettings.GetQualityLevel() <= 0 ? ShadowCastingMode.Off : ShadowCastingMode.On;
            if (bar.shadowCastingMode != shade) bar.shadowCastingMode = shade;
        }

        /// <summary>Turns the steering wheel (-1 left .. 1 right) and the needles of speed, revs and fuel (0 .. 1), once they are drawn.</summary>
        public void Turn(float steering, float speed, float revs, float fuel)
        {
            Turn(Steering, Mathf.Clamp(steering, -1f, 1f));
            Turn(Speed, Mathf.Clamp01(speed));
            Turn(Revs, Mathf.Clamp01(revs));
            Turn(Fuel, Mathf.Clamp01(fuel));
        }

        private static void Turn(Flap flap, float share)
        {
            if (flap != null && Mathf.Abs(flap.Share - share) > 0.0004f) flap.Stand(share);
        }

        /// <summary>Puts in what turns. (The simpler levels have the wheel in the body and no dials.)</summary>
        private void MakeTurning()
        {
            _turning = new MeshRenderer[Kit.Turning.Length];
            for (int i = 0; i < _turning.Length; i++)
            {
                var flap = new Flap(Kit.Turning[i], Root);
                if (flap.Name == CarModel.Steering) Steering = flap;
                else if (flap.Name == CarModel.Speed) Speed = flap;
                else if (flap.Name == CarModel.Revs) Revs = flap;
                else Fuel = flap;
                _turning[i] = Draw(flap.Pivot, flap.Name, Kit.Turning[i].Mesh, ShadowCastingMode.Off);
                _turning[i].transform.localPosition = -flap.Hinge;
            }
            Fasten();
        }

        /// <summary>Keeps what turns on its dashboard, wherever a blow has pushed that.</summary>
        private void Fasten()
        {
            if (_turning == null) return;
            foreach (MeshRenderer r in _turning)
            {
                Transform pivot = r.transform.parent;
                Vector3 hinge = -r.transform.localPosition;
                pivot.localPosition = hinge + CarDents.Push(_marks, new System.Numerics.Vector3(hinge.x, hinge.y, hinge.z), out _).Local();
            }
        }

        /// <summary>How many plates show its number now.</summary>
        /// <remarks>The two sides of a cab or a patrol car count too.</remarks>
        internal int Signed => _signs == null ? 0 : Kit.Figures.Plates.Length + Kit.Figures.Badges.Length;

        /// <summary>Writes the number on the plates and the sides, as they are bent now: the only shape that is not shared with others of its kind.</summary>
        private void Sign()
        {
            MeshRenderer[] old = _signs;
            Dictionary<string, CarMesh> numbers = CarForge.Numbers(Kit.Figures, Number);
            _signs = new MeshRenderer[numbers.Count];
            int i = 0;
            foreach (KeyValuePair<string, CarMesh> on in numbers)
            {
                CarBlock number = CarBlock.Of("Number " + Number, on.Value);
                if (_marks.Length > 0) number = CarDents.Bend(number, System.Numerics.Vector3.Zero, _marks) ?? number;
                Flap flap = Array.Find(_flaps, f => f != null && f.Name == on.Key);
                MeshRenderer sign = Draw(flap != null ? flap.Pivot : Root, "Number", VehicleKit.Upload(number), ShadowCastingMode.Off);
                if (flap != null) sign.transform.localPosition = -flap.Hinge;
                StreamedMeshes.TakeOwnership(sign.gameObject);
                _signs[i++] = sign;
            }
            if (old != null)
                foreach (MeshRenderer r in old) UnityEngine.Object.Destroy(r.gameObject);
            Sort();
        }

        private void Show()
        {
            bool apart = _live || _open, made = false;
            for (int level = 0; level < Parted; level++)
            {
                if (apart && _wheels[level] == null)
                {
                    made = true;
                    _wheels[level] = new MeshRenderer[4];
                    for (int i = 0; i < 4; i++)
                        _wheels[level][i] = Draw(Wheels[i], "Wheel", (i % 2 == 0 ? Kit.Levels[level].WheelLeft : Kit.Levels[level].WheelRight).Mesh, ShadowCastingMode.Off);
                }
                if (_open && _pieces[level] == null)
                {
                    made = true;
                    MakePieces(level);
                }
                Enable(_wheels[level], apart);
                Enable(_pieces[level], _open);
                _whole[level].sharedMaterials = VehicleKit.MaterialsOf(Kit.Levels[level].Mesh, !apart);
                _whole[level].enabled = _shade[level].enabled = !_open;
                // With something open the shut shape would throw the wrong shadow.
                if (_wheels[level] != null)
                    foreach (MeshRenderer r in _wheels[level]) r.shadowCastingMode = _open ? ShadowCastingMode.On : ShadowCastingMode.Off;
            }
            if (made) Sort();
        }

        private static void Enable(MeshRenderer[] row, bool on)
        {
            if (row == null) return;
            foreach (MeshRenderer r in row)
                if (r != null && r.enabled != on) r.enabled = on;
        }

        private void MakePieces(int level)
        {
            VehicleKit.Piece[] pieces = Kit.Levels[level].Pieces;
            _pieces[level] = new MeshRenderer[pieces.Length];
            for (int i = 0; i < pieces.Length; i++)
            {
                Flap flap = i == 0 ? null : Array.Find(_flaps, f => f != null && f.Name == pieces[i].Name);
                MeshRenderer r = Draw(flap != null ? flap.Pivot : Root, "Panel", ShapeOf(level, i), ShadowCastingMode.On);
                if (flap != null) r.transform.localPosition = -flap.Hinge;
                _pieces[level][i] = r;
            }
        }

        /// <summary>Hands the renderers to their distances.</summary>
        private void Sort()
        {
            var lods = new LOD[VehicleKit.Levels];
            Bounds b = _whole[CarForge.Levels - 1].GetComponent<MeshFilter>().sharedMesh.bounds;
            float size = Mathf.Max(b.size.x, b.size.y, b.size.z);
            for (int i = 0; i < lods.Length; i++)
            {
                var rows = new List<Renderer> { _whole[i] };
                if (i < Parted)
                {
                    rows.Add(_shade[i]);
                    if (_pieces[i] != null) rows.AddRange(_pieces[i]);
                    if (_wheels[i] != null) rows.AddRange(_wheels[i]);
                    if (_signs != null) rows.AddRange(_signs);
                }
                if (i == 0 && _turning != null) rows.AddRange(_turning);
                if (_bar != null) rows.Add(_bar);
                lods[i] = new LOD(i < Reach.Length ? size / (2f * Mathf.Tan(Mathf.PI / 6f) * Reach[i]) : 0f, rows.ToArray());
            }
            _group.SetLODs(lods);
            _group.localReferencePoint = b.center;
            _group.size = size;
        }

        /// <summary>Metres from which on the level after this one is drawn, for a lens of so many degrees on the present graphics quality (the tour).</summary>
        internal float ChangesAt(int level, float fov) => _group.size * QualitySettings.lodBias / (2f * Mathf.Tan(fov * Mathf.Deg2Rad * 0.5f) * _group.GetLODs()[level].screenRelativeTransitionHeight);

        /// <summary>The middle of the vehicle, from which that is measured.</summary>
        internal Vector3 Middle => _group.transform.TransformPoint(_group.localReferencePoint);

        /// <summary>The levels some camera draws now, both of them while one fades into the other.</summary>
        internal string Shown => string.Join("+", Array.ConvertAll(Array.FindAll(new[] { 0, 1, 2, 3 }, i => _whole[i].isVisible), i => i.ToString()));

        /// <summary>Holds one level whatever the distance, to compare it with the next; -1 lets go.</summary>
        internal void Hold(int level) => _group.ForceLOD(level);

        // ---------------------------------------------------------------- dents

        /// <summary>Panels that are bent now, at the finest level that has its dents.</summary>
        public int BentPanels
        {
            get
            {
                foreach (Dented d in _dented)
                    if (d != null && d.Whole != null) return d.Bent;
                return 0;
            }
        }

        /// <summary>Whether dents are still being bent in.</summary>
        public bool Bending => Array.Exists(_dented, d => d != null && (d.Old || d.Work != null));

        /// <summary>The marks of blows on it, in its own frame. An empty list gives it its shape back.</summary>
        public void Dent(CarMark[] marks)
        {
            _marks = marks;
            for (int i = 0; i < _dented.Length; i++)
                if (marks.Length == 0) Forget(i);
                else if (_dented[i] != null) _dented[i].Old = true;
            if (marks.Length == 0 && _signs != null) Sign();
            if (marks.Length == 0) Fasten();
        }

        /// <summary>
        /// Puts in its steering wheel and needles and writes its number when somebody at <paramref name="away"/> metres could make them out, bends the levels that can be seen from
        /// there, and lets go of those that cannot.
        /// </summary>
        public void Tick(float away)
        {
            if (_bar != null) ShadeBar(_bar);
            if (_turning == null && away < DentsWithin[Parted - 1])
            {
                MakeTurning();
                if (_signs != null || Number == null) Sort();
            }
            if (_signs == null && Number != null && away < DentsWithin[Parted - 1]) Sign();
            if (_marks.Length == 0) return;
            for (int i = 0; i < _dented.Length; i++)
            {
                Dented d = _dented[i];
                if (d?.Work != null)
                {
                    if (!d.Work.IsCompleted) continue;
                    Take(i, d);
                    if (i < Parted && _signs != null) Sign();
                    return; // one level a frame
                }
                if (d != null && away > DentsWithin[i] * Keep) Forget(i);
                else if (d == null ? away < DentsWithin[i] : d.Old)
                {
                    d ??= _dented[i] = new Dented();
                    d.Old = false;
                    VehicleKit.Level level = Kit.Levels[i];
                    CarMark[] marks = _marks;
                    d.Work = VehicleKit.Later(() => Bend(level, marks));
                }
            }
        }

        /// <summary>The pieces with the dents in them, null where none reaches, and at the end all of them together.</summary>
        private static CarBlock[] Bend(VehicleKit.Level level, CarMark[] marks)
        {
            int n = level.Pieces.Length;
            var bent = new CarBlock[n + 1];
            var all = new CarBlock[n];
            for (int i = 0; i < n; i++)
            {
                bent[i] = CarDents.Bend(level.Pieces[i].Block, System.Numerics.Vector3.Zero, marks);
                all[i] = bent[i] ?? level.Pieces[i].Block;
            }
            bent[n] = CarBlock.Join(level.Pieces[0].Block.Name + " dented", all, level.Wheels);
            return bent;
        }

        private void Take(int level, Dented d)
        {
            if (d.Work.IsFaulted)
            {
                Debug.LogException(d.Work.Exception);
                d.Work = null;
                return;
            }
            CarBlock[] bent = d.Work.Result;
            d.Work = null;
            Mesh whole = d.Whole;
            Mesh[] pieces = d.Pieces;
            d.Whole = VehicleKit.Upload(bent[bent.Length - 1]);
            d.Pieces = new Mesh[bent.Length - 1];
            d.Bent = 0;
            for (int i = 0; i < d.Pieces.Length; i++)
            {
                if (bent[i] == null) continue;
                d.Bent++;
                if (level < Parted) d.Pieces[i] = VehicleKit.Upload(bent[i]);
            }
            Fit(level);
            Release(whole, pieces);
            if (level == 0) Fasten();
        }

        /// <summary>Gives the renderers of a level the mesh it has now.</summary>
        private void Fit(int level)
        {
            Mesh whole = _dented[level]?.Whole != null ? _dented[level].Whole : Kit.Levels[level].Mesh;
            _whole[level].GetComponent<MeshFilter>().sharedMesh = whole;
            if (level > 0) _shade[level - 1].GetComponent<MeshFilter>().sharedMesh = whole;
            if (level >= Parted || _pieces[level] == null) return;
            for (int i = 0; i < _pieces[level].Length; i++) _pieces[level][i].GetComponent<MeshFilter>().sharedMesh = ShapeOf(level, i);
        }

        private Mesh ShapeOf(int level, int piece)
        {
            Mesh[] bent = _dented[level]?.Pieces;
            return bent != null && bent[piece] != null ? bent[piece] : Kit.Levels[level].Pieces[piece].Mesh;
        }

        /// <summary>Gives a level its own shape back.</summary>
        private void Forget(int level)
        {
            Dented d = _dented[level];
            if (d == null) return;
            _dented[level] = null;
            if (d.Whole == null) return;
            Fit(level);
            Release(d.Whole, d.Pieces);
        }

        private static void Release(Mesh whole, Mesh[] pieces)
        {
            if (whole != null) UnityEngine.Object.Destroy(whole);
            if (pieces == null) return;
            foreach (Mesh m in pieces)
                if (m != null) UnityEngine.Object.Destroy(m);
        }

        /// <summary>Destroys the meshes that are its own. The objects go with their parent.</summary>
        public void Dispose()
        {
            foreach (Dented d in _dented)
                if (d != null) Release(d.Whole, d.Pieces);
        }
    }
}
