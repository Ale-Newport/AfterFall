using System;
using System.Numerics;

namespace Afterfall.Presentation.Art
{
    /// <summary>
    /// How a felled tree goes down. It tips over the front edge of its stump, slowly at first; when it hangs well over, its butt
    /// slips off, and it comes to lie on the ground before the stump. Everything is measured from the foot of the standing tree,
    /// in metres and seconds.
    /// </summary>
    public readonly struct TreeFall
    {
        /// <summary>How long it falls, lies there and dissolves.</summary>
        public const float Falls = 2.1f, Lies = 3.2f, Fades = 1.4f;

        // The trunk settles a little into the grass, a hand's breadth before the foot of the stump.
        private const float Settles = 0.92f, Before = 0.08f;

        private readonly Quaternion _turn;
        private readonly Vector3 _way, _middle, _lies;
        private readonly float _angle, _radius;

        /// <summary>
        /// yaw: how the tree stood turned (radians); wide, tall: its scale; way: where to, level and of length 1; angle: how far it
        /// tips until it lies (radians); drop: how much higher the ground is where the butt comes to lie (<see cref="Reach"/>).
        /// </summary>
        public TreeFall(in TreeCut cut, float yaw, float wide, float tall, Vector3 way, float angle, float drop)
        {
            _turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, yaw);
            _way = way;
            _middle = Vector3.Transform(cut.Middle * new Vector3(wide, tall, wide), _turn);
            _angle = angle;
            _radius = cut.Radius * wide;
            _lies = _middle + way * Reach(cut, wide);
            _lies.Y = drop + _radius * Settles;
        }

        /// <summary>How far from the middle of the stump the butt comes to lie.</summary>
        public static float Reach(in TreeCut cut, float wide) => cut.Foot * wide + Before;

        /// <summary>The middle of the sawn face where the trunk lies in the end.</summary>
        public Vector3 Butt => _lies;

        /// <summary>Where the foot of the tree would be after so many seconds, had it not been cut off, and how the tree is turned.</summary>
        public void At(float t, out Vector3 foot, out Quaternion turn)
        {
            float k = Math.Clamp(t / Falls, 0f, 1f), after = t - Falls, part = MathF.Pow(k, 2.7f), angle = _angle * part;
            // It shudders when it lands.
            if (after > 0f) angle -= 0.038f * MathF.Exp(-after * 4f) * MathF.Abs(MathF.Sin(after * 9f));
            Vector3 middle = _middle + (_way * (1f - MathF.Cos(angle)) + Vector3.UnitY * MathF.Sin(angle)) * _radius;
            // First forward over the edge, then down.
            float ahead = Ease((part - 0.3f) / 0.5f), down = Ease((part - 0.55f) / 0.45f);
            Vector3 level = Vector3.Lerp(middle, _lies, ahead);
            middle = new Vector3(level.X, middle.Y + (_lies.Y - middle.Y) * down, level.Z);
            Quaternion tips = Quaternion.CreateFromAxisAngle(Vector3.Cross(Vector3.UnitY, _way), angle);
            turn = tips * _turn;
            foot = middle - Vector3.Transform(_middle, tips);
        }

        private static float Ease(float x)
        {
            x = Math.Clamp(x, 0f, 1f);
            return x * x * (3f - 2f * x);
        }
    }
}
