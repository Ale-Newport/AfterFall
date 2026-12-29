using System;
using System.Collections.Generic;
using System.Numerics;
using static Afterfall.Presentation.Art.CarWork;

namespace Afterfall.Presentation.Art
{
    /// <summary>
    /// Makes the vehicles: a body is a lower shell and a cabin with true curved surfaces, out of which windows, doors, lids, lamps
    /// and wheel arches are cut along their outlines, then what is bolted to it, its cabin and its wheels. Free of the engine.
    /// </summary>
    public sealed partial class CarForge
    {
        /// <summary>How many levels of detail a vehicle has: near by with everything that opens, across the street, and far off.</summary>
        public const int Levels = 3;

        private readonly CarPlan _plan;
        private readonly int _level;
        private readonly CarModel _model;
        private CarWipers _wipers;

        /// <summary>The left halves of the outer skin, from which the pieces are cut.</summary>
        private Skin _lower, _upper, _box;

        /// <summary>
        /// A piece of the skin and, near by, what lies behind it: the same surface drawn with fewer steps, which becomes the
        /// inside of the door, wing or roof.
        /// </summary>
        private sealed class Skin
        {
            public CarSheet Out, In;

            public Skin Cut(Func<CarVertex, Vector2> view, Vector2[] region, Func<CarVertex, bool> only = null) =>
                new Skin { Out = Out.Cut(view, region, only), In = In?.Cut(view, region, only) };

            /// <summary>
            /// Draws the inner sheet back from a cut as the outer one was, or its edge stands out past the frame as a pale line.
            /// <paramref name="beside"/>: the border of the outer sheet where a lamp reaches over the gap. The frame leaves off there and
            /// nothing but the lining is between the lamp and the cabin, so there it stays.
            /// </summary>
            public void Follow(Func<CarVertex, Vector2> view, Vector2[] region, Func<CarVertex, bool> only, float gap, bool middle = false, CarRim beside = null)
            {
                if (In == null) return;
                List<Vector3> ends = beside?.Ends();
                bool Framed(CarVertex v) => (only == null || only(v)) && (beside == null || beside.Near(v.P, gap * 3f) && !ends.Exists(e => Vector3.DistanceSquared(e, v.P) < 4e-4f));
                In.DrawBack(In.Rim(view, region, Framed, middle), gap);
            }
        }

        private readonly List<CarPlate> _plates = new List<CarPlate>();
        private readonly List<CarBadge> _badges = new List<CarBadge>();

        /// <summary>The corners of the body that only show while the bonnet stands open.</summary>
        private readonly List<(int From, int To)> _bay = new List<(int, int)>();

        /// <summary>What a fire left: no glass, no plastic, no tyres.</summary>
        private bool _wreck;

        private CarForge(CarPlan plan, int level)
        {
            _plan = plan;
            _level = level;
            _model = new CarModel { Visual = plan.Visual, Level = level };
        }

        public static IReadOnlyList<string> Visuals => CarPlans.Visuals;

        public static CarModel Make(string visual, int level) => new CarForge(CarPlans.Of(visual), level).Forge();

        /// <summary>A whole vehicle or wreck of the farthest level drawn again with few faces, for the distance beyond it.</summary>
        public static CarMesh Few(CarModel far)
        {
            CarMesh whole = far.Whole(true);
            whole.Solid.RemoveRange(far.Written.From, far.Written.Count);
            CarMesh few = CarFew.Of(whole, Math.Clamp(whole.Triangles * 2 / 7, 900, 1300));
            CarShade.Bake(new[] { few }, 0.07f, true);
            return few;
        }

        private bool Near => _level == 0;

        private CarModel Forge()
        {
            if (_plan.Lower == null)
            {
                Quad();
                Wheels();
                _model.Figures = Figures();
                Shaded();
                return _model;
            }
            float fine = Near ? 1f : _level == 1 ? 0.5f : 0.26f;
            if (!Near) _plan.Sparser(_level == 1 ? 0.004f : 0.015f);
            // With so few corners the cabin's foot would hang over the deck here and there: it goes in a little.
            if (_level == 2) _plan.Upper.FootAt = (x, z) => _plan.Deck(x, z) - 0.03f;
            _lower = Drawn(_plan.Lower, fine);
            _upper = Drawn(_plan.Upper, fine);
            if (_plan.Box != null) _box = Drawn(_plan.Box, fine);
            if (!_wreck) Livery();
            Arches();
            Lamps();
            Bumpers();
            Openings();
            if (_wreck) Ashes();
            else Fittings();
            Equipment();
            Remains();
            if (_wreck) Frames();
            else if (_level < 2) Cabin();
            Wheels();
            _model.Figures = Figures();
            Shaded();
            return _model;
        }

        private void Shaded()
        {
            var all = new List<CarMesh>();
            foreach (CarPart part in _model.Parts()) all.Add(part.Mesh);
            foreach (CarPart part in _model.Turning) all.Add(part.Mesh);
            if (_model.Bar != null) all.Add(_model.Bar.Mesh);
            CarShade.Bake(all, Near ? 0.045f : 0.07f, true);
            foreach (CarPart lid in _model.Lids) Aired(lid, n => n.Y < -0.5f || n.Z > 0.5f);
            if (_model.Bonnet != null) Aired(_model.Bonnet, n => n.Y < -0.5f);
            // Under the open bonnet the walls get some of that light too, and less of it the deeper they lie.
            List<CarVertex> body = _model.Body.Mesh.Vertices;
            foreach ((int from, int to) in _bay)
                for (int i = from; i < to; i++)
                {
                    CarVertex v = body[i];
                    v.C.W += (1f - v.C.W) * 0.22f;
                    body[i] = v;
                }
            CarShade.Bake(new[] { _model.WheelLeft.Mesh }, 0.028f, false);
            CarShade.Bake(new[] { _model.WheelRight.Mesh }, 0.028f, false);
        }

        /// <summary>The inside of a lid is only seen when it stands open, and then half the sky lights it: the dark it lies in while it is shut must not stick to it.</summary>
        private static void Aired(CarPart lid, Func<Vector3, bool> inside)
        {
            List<CarVertex> all = lid.Mesh.Vertices;
            for (int i = 0; i < all.Count; i++)
            {
                CarVertex v = all[i];
                if (!inside(v.N)) continue;
                v.C.W = MathF.Max(v.C.W, 0.5f);
                all[i] = v;
            }
        }

        private Skin Drawn(CarShell shell, float fine)
        {
            // Across the street the light on the paint still breaks at the waistline; on burnt metal nothing shines.
            CarShell drawn = fine < 1f ? shell.Coarser(fine, _level == 1 && !_wreck) : shell;
            var skin = new Skin { Out = drawn.Left().Dress(CarPlans.Paint), In = Near ? shell.Coarser(0.42f).Left() : null };
            shell.Length = drawn.Length;
            return skin;
        }

        // ---------------------------------------------------------------- how a sheet is looked at when it is cut

        private static Vector2 Beside(CarVertex v) => new Vector2(v.P.Z, v.P.Y);
        private static Vector2 Above(CarVertex v) => new Vector2(v.P.X, v.P.Z);
        private static Vector2 Behind(CarVertex v) => new Vector2(v.P.X, v.P.Y);
        private static Vector2 Round(CarVertex v) => new Vector2(-v.A.X, v.P.Y);
        private Vector2 RoundBack(CarVertex v) => new Vector2((_plan.Box ?? _plan.Lower).Length + v.A.X, v.P.Y);
        private static Vector2 Screen(CarVertex v) => new Vector2(v.A.X, v.A.Y);
        private static Vector2 RearScreen(CarVertex v) => new Vector2(v.A.X + 5f, v.A.Y);

        /// <summary>Puts a sheet of the left side into a part, and its mirror image too.</summary>
        private static void Twice(CarPart part, CarSheet sheet, bool glass = false)
        {
            if (sheet == null || sheet.Empty) return;
            part.Mesh.Add(sheet, glass);
            part.Mesh.Add(OtherSide(sheet), glass);
        }

        /// <summary>The mirror image, with the lamps of the other side.</summary>
        internal static CarSheet OtherSide(CarSheet sheet) => sheet.Mirrored().Each(v =>
        {
            v.K.Y = Opposite((int)v.K.Y);
            if (v.K.X == (float)CarStuff.Line) v.C.X = Packed(-Unpacked(v.C.X));
            return v;
        });

        private static int Opposite(int light)
        {
            if (light >= (int)CarLight.HeadLeft && light <= (int)CarLight.TurnRight) return light % 2 == 1 ? light + 1 : light - 1;
            return light == (int)CarLight.BarLeft ? (int)CarLight.BarRight : light == (int)CarLight.BarRight ? (int)CarLight.BarLeft : light;
        }
    }
}
