using System;
using System.Numerics;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Items;

namespace Afterfall.Presentation.Art
{
    /// <summary>A piece of furniture as somebody who takes things out of it meets it: half its size across and deep, its height, and what its front is like.</summary>
    public readonly struct FurnitureFigures
    {
        public readonly float HalfX, HalfZ, Height;

        /// <summary>It hangs on a wall.</summary>
        public readonly bool Hung;

        /// <summary>No doors before its shelves: a hand gets in through the front.</summary>
        public readonly bool Open;

        public FurnitureFigures(float width, float depth, float height, bool hung, bool open)
        {
            HalfX = MathF.Max(0.05f, width * 0.5f);
            HalfZ = MathF.Max(0.05f, depth * 0.5f);
            Height = height;
            Hung = hung;
            Open = open;
        }

        /// <summary>
        /// Those of a building's own model, or of the piece <paramref name="setDown"/> from the backpack that it became: that one's
        /// size and front count then.
        /// </summary>
        public static FurnitureFigures Of(BuildingDefinition def, ItemDefinition setDown)
        {
            FurnitureStats f = def.Storage != null ? setDown?.Furniture : null;
            if (f == null) return new FurnitureFigures(def.SizeX, def.SizeZ, def.SizeY, false, FurnitureReach.IsOpen(def.Visual));
            ItemArt art = setDown.Art;
            // Over a chest of drawers with a mirror behind it a hand gets in as between shelves.
            bool open = art != null && (FurnitureReach.IsOpen(art.Shape) || art.Shape == "dresser" && (int)art.Get("kind", 0f) == 1);
            return new FurnitureFigures(f.Width, f.Depth, f.Height, FurnitureRules.OnWall(f), open);
        }

        /// <summary>Low pieces are taken from on top (tables, counters, chests), tall ones and those on a wall through the front.</summary>
        public bool FromFront => Hung || Height > FurnitureReach.TopReach;
    }

    /// <summary>
    /// Where a hand takes something kept in a piece of furniture, where one stands for it and how one gets there, in the piece's own
    /// space: about the middle of its foot, the front toward +z. Through its sides, its back and its doors goes no arm.
    /// </summary>
    public static class FurnitureReach
    {
        /// <summary>Pieces at most this tall are taken from on top (tables, counters, desks, crates).</summary>
        public const float TopReach = 1.3f;

        /// <summary>How far away something may be for the hand to go to it without a step (m, along the floor).</summary>
        public const float Arm = 0.6f;

        // The hand is this far in from an edge or behind an open front, and before a closed one: the fingers touch the door.
        private const float In = 0.14f, Before = 0.1f;

        // The feet: how far before the front, and how far to the left of the hand.
        private const float Off = 0.41f, Aside = 0.15f;

        // Round a corner of it the middle of the body goes at this distance; nearer than the second it would brush along the piece.
        private const float Round = 0.42f, Brush = 0.33f;

        // The shoulders beside the middle of the body, and how far to both sides of the place the hands feel about.
        private const float Shoulder = 0.19f, FeelRight = 0.16f, FeelLeft = 0.28f;

        /// <summary>The models of shelves without doors.</summary>
        public static bool IsOpen(string shape) => shape == "shelf" || shape == "bookshelf" || shape == "shelf_unit" || shape == "wall_shelf";

        /// <summary>On the top of a low piece, in from the edge nearest to somebody at <paramref name="from"/>.</summary>
        public static Vector3 OnTop(FurnitureFigures f, Vector3 from)
        {
            var edge = new Vector2(Math.Clamp(from.X, -f.HalfX, f.HalfX), Math.Clamp(from.Z, -f.HalfZ, f.HalfZ));
            float far = edge.Length();
            edge *= far < 1e-4f ? 0f : 1f - MathF.Min(1f, MathF.Min(In, MathF.Min(f.HalfX, f.HalfZ)) / far);
            return new Vector3(edge.X, f.Height + 0.03f, edge.Y);
        }

        /// <summary>
        /// At the front, before the right hand of somebody who comes from <paramref name="from"/>: in between open shelves about a meter
        /// up, or at the door before them. Both hands feel about there without meeting the sides.
        /// </summary>
        public static Vector3 AtFront(FurnitureFigures f, Vector3 from) => AtFront(f, from.X - Aside);

        private static Vector3 AtFront(FurnitureFigures f, float x)
        {
            float low = -f.HalfX + FeelRight + 0.09f, high = f.HalfX - FeelLeft - 0.05f;
            return new Vector3(low < high ? Math.Clamp(x, low, high) : (low + high) * 0.5f, Level(f), f.Open ? f.HalfZ - In : f.HalfZ + Before);
        }

        /// <summary>Another place at the front, where something stands before the first: the middle, then the end that is farther off.</summary>
        public static Vector3 AtFront(FurnitureFigures f, Vector3 from, int choice) =>
            choice == 0 ? AtFront(f, from) : AtFront(f, choice == 1 ? 0f : from.X > 0f ? -f.HalfX : f.HalfX);

        private static float Level(FurnitureFigures f) => f.Hung ? f.Height * 0.5f : Math.Clamp(1f, 0.3f, MathF.Max(0.3f, f.Height - 0.3f));

        /// <summary>Where one stands to have <paramref name="hand"/> at the front.</summary>
        public static Vector3 Stand(FurnitureFigures f, Vector3 hand) =>
            new Vector3(hand.X + Aside, 0f, MathF.Max(f.HalfZ + Off, hand.Z + 0.45f));

        /// <summary>Whether both arms of somebody at <paramref name="from"/> get to <paramref name="hand"/> through the front, and not through a side.</summary>
        public static bool Gets(FurnitureFigures f, Vector3 from, Vector3 hand)
        {
            if (from.Z < f.HalfZ + 0.25f || Along(from, hand) > Arm + 0.2f) return false;
            return !f.Open || Clears(f, from, -Shoulder, hand, -FeelRight) && Clears(f, from, Shoulder, hand, FeelLeft);
        }

        private static bool Clears(FurnitureFigures f, Vector3 from, float shoulder, Vector3 hand, float feel)
        {
            float a = from.X + shoulder, b = hand.X + feel, share = (from.Z - f.HalfZ) / (from.Z - hand.Z);
            return MathF.Abs(a + (b - a) * share) < f.HalfX - 0.01f;
        }

        public static float Along(Vector3 a, Vector3 b) => new Vector2(a.X - b.X, a.Z - b.Z).Length();

        /// <summary>The nearest place on the outside of the piece: all a hand gets to from beside or behind it.</summary>
        public static Vector3 Outside(FurnitureFigures f, Vector3 from)
        {
            var at = new Vector2(Math.Clamp(from.X, -f.HalfX, f.HalfX), Math.Clamp(from.Z, -f.HalfZ, f.HalfZ));
            Vector2 way = new Vector2(from.X, from.Z) - at;
            float far = way.Length();
            if (far > 1e-3f) at += way / far * MathF.Min(Before, far);
            else at.Y = f.HalfZ + Before;
            return new Vector3(at.X, Level(f), at.Y);
        }

        /// <summary>A way round the piece, by none, one or two of its corners.</summary>
        public struct Way
        {
            public int Corners;
            public Vector3 First, Second;
            public float Length;
        }

        /// <summary>The ways from <paramref name="from"/> to <paramref name="to"/> that do not lead through the piece, the shortest first; returns how many (at most 5).</summary>
        public static int Ways(FurnitureFigures f, Vector3 from, Vector3 to, Way[] into)
        {
            from.Y = to.Y = 0f;
            int n = 0;
            Offer(f, from, to, new Way(), into, ref n);
            for (int side = -1; side <= 1; side += 2)
            {
                var front = new Vector3(side * (f.HalfX + Round), 0f, f.HalfZ + Round);
                Offer(f, from, to, new Way { Corners = 1, First = front }, into, ref n);
                Offer(f, from, to, new Way { Corners = 2, First = new Vector3(front.X, 0f, -front.Z), Second = front }, into, ref n);
            }
            return n;
        }

        private static void Offer(FurnitureFigures f, Vector3 from, Vector3 to, Way way, Way[] into, ref int n)
        {
            Vector3 a = way.Corners > 0 ? way.First : to, b = way.Corners > 1 ? way.Second : to;
            if (Through(f, from, a) || way.Corners > 0 && Through(f, a, b) || way.Corners > 1 && Through(f, b, to)) return;
            way.Length = Along(from, a) + (way.Corners > 0 ? Along(a, b) : 0f) + (way.Corners > 1 ? Along(b, to) : 0f);
            int i = n++;
            for (; i > 0 && into[i - 1].Length > way.Length; i--) into[i] = into[i - 1];
            into[i] = way;
        }

        /// <summary>Whether a body on the straight way between two spots would meet the piece.</summary>
        private static bool Through(FurnitureFigures f, Vector3 from, Vector3 to)
        {
            // Whoever stands close by it already only goes no closer.
            float off = MathF.Max(0f, MathF.Min(Brush, MathF.Min(ToPiece(f, from), ToPiece(f, to)) - 0.02f));
            float enter = 0f, leave = 1f;
            return Within(from.X, to.X, f.HalfX + off, ref enter, ref leave) && Within(from.Z, to.Z, f.HalfZ + off, ref enter, ref leave) && enter < leave;
        }

        private static bool Within(float a, float b, float half, ref float enter, ref float leave)
        {
            if (MathF.Abs(b - a) < 1e-5f) return MathF.Abs(a) < half;
            float x = (-half - a) / (b - a), y = (half - a) / (b - a);
            enter = MathF.Max(enter, MathF.Min(x, y));
            leave = MathF.Min(leave, MathF.Max(x, y));
            return enter < leave;
        }

        /// <summary>How far a spot is out from the nearer of the lines its sides run along.</summary>
        private static float ToPiece(FurnitureFigures f, Vector3 at) => MathF.Max(MathF.Abs(at.X) - f.HalfX, MathF.Abs(at.Z) - f.HalfZ);
    }
}
