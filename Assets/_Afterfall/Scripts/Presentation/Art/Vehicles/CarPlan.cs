using System;
using System.Numerics;

namespace Afterfall.Presentation.Art
{
    /// <summary>The wheels a body stands on.</summary>
    internal enum RimStyle
    {
        /// <summary>Pressed steel under a plastic cap.</summary>
        Capped,
        Alloy,
        /// <summary>Bare pressed steel with a hub cap in the middle.</summary>
        Steel,
        /// <summary>A deep commercial wheel with holes and wheel nuts.</summary>
        Heavy,
        Quad
    }

    /// <summary>How the back of a body opens.</summary>
    internal enum BackDoor
    {
        None,
        /// <summary>A boot lid that swings up from below the rear window.</summary>
        Lid,
        /// <summary>A tailgate with a window that swings up from the roof.</summary>
        Hatch,
        /// <summary>A flap that drops, behind an open bed.</summary>
        Drop,
        /// <summary>Two doors that open to the sides.</summary>
        Pair
    }

    /// <summary>A door on the left side, drawn from the side (z, y); the right side has the same.</summary>
    internal sealed class DoorPlan
    {
        public Vector2[] Region, Window;
        public float HingeZ, HandleZ, HandleY;
    }

    /// <summary>One cover of a lamp unit: its outline on the sheet of the body (metres round from the middle, height) and what it is.</summary>
    internal sealed class LampPlan
    {
        public Vector2[] Region;
        public Coat Cover;
        public CarLight Light;

        /// <summary>Behind a clear cover: how deep the housing is, and the bowls in it (metres round, height, half their width).</summary>
        public float Bowl, BowlUp, BowlSize = 0.045f;
        public float[] BowlAt = Array.Empty<float>();
    }

    /// <summary>A bumper: its section (out from the body, height) and what it is made of.</summary>
    internal sealed class BumperPlan
    {
        public Vector2[] Section;
        public Coat Coat;

        /// <summary>A strip along it of another stuff: from which to which height.</summary>
        public float StripLow, StripHigh;
        public Coat Strip;

        /// <summary>The mouth that lets air in (metres round from the middle, height).</summary>
        public Vector2[] Intake;
    }

    /// <summary>Everything that makes one body this body and no other. All measures in metres, the ground at 0, the front ahead (+z).</summary>
    internal sealed class CarPlan
    {
        public string Visual;
        public CarShell Lower, Upper;
        public float FrontAxle, RearAxle, HalfTrack, Radius, Tyre, Arch;
        public RimStyle Rim;
        public DoorPlan[] Doors = Array.Empty<DoorPlan>();

        /// <summary>Fixed panes of the sides (z, y).</summary>
        public Vector2[][] Panes = Array.Empty<Vector2[]>();

        /// <summary>The dark band of the window line between the panes (z, y).</summary>
        public Vector2[][] Posts = Array.Empty<Vector2[]>();

        /// <summary>The screens on the sheet of the cabin (stretch round, height 0 to 1).</summary>
        public Vector2[] Windscreen, RearPane;

        /// <summary>Seen from above (x, z).</summary>
        public Vector2[] Bonnet;
        public BackDoor Back;

        /// <summary>The lid from above (x, z) and from behind (x, y).</summary>
        public Vector2[] LidTop, LidBack;

        /// <summary>A tailgate or rear door on the sheet of the cabin (stretch round from the middle of the back, height 0 to 1), and the panes in it.</summary>
        public Vector2[] LidHigh, LidPane;
        public Vector3 LidHinge, BonnetHinge;

        /// <summary>How far a tailgate that is hinged at the roof swings up, in degrees: so far that whoever stands under it is clear of it.</summary>
        public float HatchSwing = 82f;
        public LampPlan[] FrontLamps = Array.Empty<LampPlan>(), RearLamps = Array.Empty<LampPlan>();
        public Vector2[] Grille;
        public int GrilleBars = 5;
        public bool GrilleUpright;
        public Coat GrilleCoat;
        public BumperPlan FrontBumper, RearBumper;

        /// <summary>The heights of the lower body along z.</summary>
        public CarCurve SillLine, TopLine, CrownLine, RoofLine;
        public float RoofCrown;

        public Vector3 Filler;

        /// <summary>The flap over the filler, on the right side (z, y).</summary>
        public Vector2[] Flap;

        /// <summary>What the lips of the wheel arches are made of, if not of the body's paint.</summary>
        public Coat? ArchCoat;

        /// <summary>The strip along the sides: from which to which height, and its stuff; none if both are 0.</summary>
        public float StripLow, StripHigh;
        public Coat Strip;

        /// <summary>The stuffs of the cabin.</summary>
        public Coat Cloth = new Coat(CarStuff.Cloth, 0.055f, 0.06f, 0.07f), Fascia = new Coat(CarStuff.Trim, 0.045f, 0.045f, 0.047f), Carpet = new Coat(CarStuff.Cloth, 0.03f, 0.03f, 0.032f, 0f, CarLight.None, 1f);

        /// <summary>The middle of the steering wheel and half its width; it leans by this many degrees from the upright.</summary>
        public Vector3 SteeringWheel;
        public float SteeringRadius = 0.185f, SteeringLean = 28f;
        public float MirrorZ, MirrorY;
        public Coat? MirrorCoat, HandleCoat;
        public bool Aerial = true;
        public float ExhaustX = -0.5f, PlateFrontY = 0.42f, PlateBackY = 0.77f, PlateBackX;
        public bool PlateBackOnBumper;
        public float[] WiperFeet = { -0.56f, 0.02f };

        /// <summary>Shut lines of what stays shut: a van's sliding door, a hatch in a box (z, y).</summary>
        public Vector2[][] Seams = Array.Empty<Vector2[]>();

        /// <summary>The inside of the bed of a pickup from above (x, z), and how high its floor lies.</summary>
        public Vector2[] Bed;
        public float BedFloor;

        /// <summary>A body of its own behind the cab.</summary>
        public CarShell Box;

        /// <summary>Whether the space behind the seats is one with the cabin.</summary>
        public bool Open;

        /// <summary>Rails along the roof, a spare wheel on the back, steps along the sides.</summary>
        public bool Rails, Spare, Steps;

        /// <summary>The seat of the driver (the floor below it), the seats beside and behind.</summary>
        public Vector3 Seat;
        public float RearSeatZ, FloorY, CabinBack, DashZ;
        public bool RearSeats = true;

        public float Deck(float x, float z)
        {
            float t = x / MathF.Max(0.2f, Lower.Foot.HalfAt(z));
            return TopLine.At(z) + CrownLine.At(z) * (1f - t * t);
        }

        public float RoofAt(float x, float z)
        {
            float t = x / MathF.Max(0.2f, Upper.Top.HalfAt(z));
            return RoofLine.At(z) + RoofCrown * (1f - t * t);
        }

        /// <summary>Ties the two shells to the lines.</summary>
        public CarPlan Joined()
        {
            Lower.Metres = true;
            if (Box != null) Box.Metres = true;
            Lower.FootAt = (x, z) => SillLine.At(z);
            Lower.LidAt = Deck;
            if (Upper != null)
            {
                Upper.FootAt = Deck;
                Upper.LidAt = RoofAt;
            }
            return this;
        }

        /// <summary>Draws every outline with fewer corners; none moves by more than the tolerance.</summary>
        public void Sparser(float by)
        {
            foreach (DoorPlan d in Doors)
            {
                d.Region = Sparse(d.Region, by);
                d.Window = Sparse(d.Window, by);
            }
            foreach (LampPlan[] lamps in new[] { FrontLamps, RearLamps })
                foreach (LampPlan l in lamps) l.Region = Sparse(l.Region, by);
            foreach (BumperPlan b in new[] { FrontBumper, RearBumper })
            {
                if (b == null) continue;
                b.Section = Sparse(b.Section, by, false);
                b.Intake = Sparse(b.Intake, by);
            }
            foreach (Vector2[][] many in new[] { Panes, Posts })
                for (int i = 0; i < many.Length; i++) many[i] = Sparse(many[i], by);
            Windscreen = Sparse(Windscreen, by);
            RearPane = Sparse(RearPane, by);
            Bonnet = Sparse(Bonnet, by);
            LidTop = Sparse(LidTop, by);
            LidBack = Sparse(LidBack, by);
            LidHigh = Sparse(LidHigh, by);
            LidPane = Sparse(LidPane, by);
            Grille = Sparse(Grille, by);
            Bed = Sparse(Bed, by);
        }

        public static Vector2[] Sparse(Vector2[] o, float by, bool closed = true)
        {
            if (o == null || o.Length < 5) return o;
            var keep = new bool[o.Length];
            // A closed outline is parted at its first corner and the one farthest from it.
            int far = o.Length - 1;
            if (closed)
                for (int i = 1; i < o.Length; i++)
                    if ((o[i] - o[0]).LengthSquared() > (o[far] - o[0]).LengthSquared()) far = i;
            keep[0] = keep[far] = true;
            Straighten(o, 0, far, by, keep);
            if (closed) Straighten(o, far, o.Length, by, keep);
            return Array.FindAll(o, q => keep[Array.IndexOf(o, q)]);
        }

        private static void Straighten(Vector2[] o, int from, int to, float by, bool[] keep)
        {
            Vector2 a = o[from], d = o[to % o.Length] - a;
            float l = d.Length(), most = by;
            int at = -1;
            for (int i = from + 1; i < to; i++)
            {
                Vector2 q = o[i] - a;
                float off = l > 1e-5f ? MathF.Abs(d.X * q.Y - d.Y * q.X) / l : q.Length();
                if (off <= most) continue;
                most = off;
                at = i;
            }
            if (at < 0) return;
            keep[at] = true;
            Straighten(o, from, at, by, keep);
            Straighten(o, at, to, by, keep);
        }

        /// <summary>Half the width of the body at a height and a place along it.</summary>
        public float SideAt(float y, float z)
        {
            if (Box != null && z < Box.Foot.Front) return Box.Foot.HalfAt(z);
            float low = Lower.Foot.HalfAt(z), deck = TopLine.At(z);
            if (Upper == null || y <= deck) return low - Lower.SideIn.At(y);
            float foot = Upper.Foot.HalfAt(z), top = Upper.Top.HalfAt(z), t = Math.Clamp((y - deck) / MathF.Max(0.05f, RoofLine.At(z) - deck), 0f, 1f);
            return foot + (top - foot) * t + Upper.SideOut * 4f * t * (1f - t);
        }

        /// <summary>The end of the body in the middle, without its bumper.</summary>
        public float Tail => Box != null ? Box.Foot.Back : Lower.Foot.Back;

        /// <summary>The front edge of the body at a distance from the middle.</summary>
        public float NoseAt(float x) => Lower.Foot.Front + (Lower.Foot.FrontSide - Lower.Foot.Front) * x * x / (Lower.Foot.HalfAt(Lower.Foot.FrontSide) * Lower.Foot.HalfAt(Lower.Foot.FrontSide));

        public float TailAt(float x) => Lower.Foot.Back + (Lower.Foot.BackSide - Lower.Foot.Back) * x * x / (Lower.Foot.HalfAt(Lower.Foot.BackSide) * Lower.Foot.HalfAt(Lower.Foot.BackSide));

        /// <summary>The foot of the windscreen at a distance from the middle.</summary>
        public float ScreenAt(float x) => Upper.Foot.Front + (Upper.Foot.FrontSide - Upper.Foot.Front) * x * x / (Upper.Foot.HalfAt(Upper.Foot.FrontSide) * Upper.Foot.HalfAt(Upper.Foot.FrontSide));
    }
}
