using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Corpses;
using Afterfall.Domain.World;

namespace Afterfall.Domain.Outbreak
{
    /// <summary>What a person of the living city is doing about the infected.</summary>
    public enum StreetMood
    {
        /// <summary>Frozen for a moment, looking at it.</summary>
        Alert,

        /// <summary>Running for a door or down the street.</summary>
        Flee,

        /// <summary>Behind a door, out of sight.</summary>
        Shelter,

        /// <summary>Crouched in the open, nowhere to go or out of breath.</summary>
        Cower,

        /// <summary>Walking back to where they were.</summary>
        Return,

        /// <summary>Walking home for good (or for the night).</summary>
        Leave,

        /// <summary>Caught and lying in the street; they get up again as one of the infected.</summary>
        Down,

        /// <summary>Getting up again, no longer themselves.</summary>
        Rising,

        /// <summary>Caught, and not getting up.</summary>
        Dead
    }

    /// <summary>
    /// A street walker or a driver on foot whose day has been interrupted. Calm walkers need none of this: they follow
    /// their crossing's timetable. Saved whole, so a panic goes on where it was.
    /// </summary>
    public sealed class StreetPerson
    {
        /// <summary>Keys from here on are drivers who left their car (plus its slot); below, the crossing's index.</summary>
        public const int DriverKey = 1 << 16;

        /// <summary>In the look of a named person: the number of their outfit follows.</summary>
        public const string OutfitMark = "#";

        public const float RunSpeed = 4.6f, WalkSpeed = 1.76f;

        public int Key { get; set; }

        /// <summary>Identity their clothes and face come from; they keep it when they turn.</summary>
        public string Look { get; set; } = "";

        public StreetMood Mood { get; set; }
        public Vec3 At { get; set; }
        public float Yaw { get; set; }

        /// <summary>Seconds left of this mood (how long is left of the fright, the hiding, the lying still).</summary>
        public float Timer { get; set; }

        /// <summary>What they are running from.</summary>
        public Vec3 Threat { get; set; }

        /// <summary>Points still to pass, in order.</summary>
        public List<Vec3> Path { get; set; } = new List<Vec3>();

        /// <summary>The path ends behind a door.</summary>
        public bool ToDoor { get; set; }

        /// <summary>The doors they have found locked, by the middle of each: they do not run to one of them again.</summary>
        public List<Vec3> Shut { get; } = new List<Vec3>();

        /// <summary>Before a door that does not open, trying it.</summary>
        public bool AtShutDoor => Mood == StreetMood.Alert && ToDoor;

        /// <summary>Knocked down by a car and not dead of it: they get up as themselves, and run.</summary>
        public bool Hurt { get; set; }

        /// <summary>The infected had them: there is blood on their clothes for as long as anything is left of them.</summary>
        public bool Bitten { get; set; }

        /// <summary>What brought them down, and whether they lie on their face: their body lies the same way.</summary>
        public BodyFall Fall { get; set; }

        public bool OnFace { get; set; }

        public bool IsDriver => Key >= DriverKey;

        /// <summary>Whether there is anyone to see.</summary>
        public bool InStreet => Mood != StreetMood.Shelter;

        /// <summary>Whether the infected can still take them.</summary>
        public bool Alive => Mood != StreetMood.Shelter && Mood != StreetMood.Down && Mood != StreetMood.Rising && Mood != StreetMood.Dead;

        public float Speed => Mood == StreetMood.Flee ? RunSpeed : Mood == StreetMood.Return || Mood == StreetMood.Leave ? WalkSpeed : 0f;
    }

    /// <summary>How a driver takes what they see through the windscreen.</summary>
    public enum DriverMood
    {
        Calm,

        /// <summary>Foot down, getting away.</summary>
        Rush,

        /// <summary>Stopped dead, on the horn.</summary>
        Freeze,

        /// <summary>Pulling over to leave the car and run.</summary>
        Bail,

        /// <summary>Pulling over to park and go home.</summary>
        Park
    }

    /// <summary>One frightened driver; saved until they calm down.</summary>
    public sealed class DriverNerve
    {
        public DriverMood Mood { get; set; }
        public double Until { get; set; }

        /// <summary>When they last leaned on the horn.</summary>
        public double HornAt { get; set; } = -1000;

        /// <summary>The car's metres to the right of its lane, how far its nose is turned off it, and its speed.</summary>
        public float Side { get; set; }
        public float Lean { get; set; }
        public float Speed { get; set; }

        internal StreetTraffic.Car Car;
    }

    public sealed partial class OutbreakState
    {
        /// <summary>Everyone on foot whose day was interrupted, in the order it happened.</summary>
        public List<StreetPerson> People { get; } = new List<StreetPerson>();

        /// <summary>Drivers who are not calm, by their car's key.</summary>
        public SortedDictionary<string, DriverNerve> Drivers { get; } = new SortedDictionary<string, DriverNerve>(System.StringComparer.Ordinal);

        /// <summary>By crossing: the walker the infected took, and the walker who is at home.</summary>
        public bool[] Taken { get; set; } = System.Array.Empty<bool>();
        public bool[] Home { get; set; } = System.Array.Empty<bool>();

        /// <summary>Named people who are afraid, by id: until when, if nothing more frightens them.</summary>
        public SortedDictionary<long, double> Scared { get; } = new SortedDictionary<long, double>();

        /// <summary>Those of them who got behind a door, by id: nobody sees them and nothing can take them.</summary>
        public SortedSet<long> Hidden { get; } = new SortedSet<long>();

        /// <summary>Named people the infected killed, by id: when they get up again, or may be carried away.</summary>
        public SortedDictionary<long, double> Lying { get; } = new SortedDictionary<long, double>();

        /// <summary>Named people who have moved to a doorway since their district fell, by id.</summary>
        public SortedSet<long> Inside { get; } = new SortedSet<long>();

        /// <summary>Named people who left, died or turned, by key: they are not made again.</summary>
        public SortedSet<string> Gone { get; } = new SortedSet<string>(System.StringComparer.Ordinal);

        /// <summary>Those of them who turned and where they walk, until the survivor comes near.</summary>
        public SortedDictionary<string, Vec3> Restless { get; } = new SortedDictionary<string, Vec3>(System.StringComparer.Ordinal);

        /// <summary>By crossing: when its walker last stopped at the sight of a body (<see cref="Corpses.BodySight"/>); the four of the middle junction below 0.</summary>
        public SortedDictionary<int, double> Looked { get; } = new SortedDictionary<int, double>();

        /// <summary>When someone last screamed (a street does not scream in chorus).</summary>
        public double ScreamAt { get; set; } = Never;

        public const double Never = -1000;

        /// <summary>
        /// Whether anybody in the streets is out of their usual way and has to be saved, with or without an outbreak: afraid, struck
        /// or gone, or a driver who makes room for a siren or a bus.
        /// </summary>
        public bool Marked => People.Count > 0 || Drivers.Count > 0 || Scared.Count > 0 || Hidden.Count > 0 || Lying.Count > 0 || Gone.Count > 0 ||
            Restless.Count > 0 || Looked.Count > 0 || ScreamAt > Never || System.Array.IndexOf(Taken, true) >= 0 || System.Array.IndexOf(Home, true) >= 0;
    }

    /// <summary>What the streets need from the rest of the game while people run in them.</summary>
    public interface IStreetHost
    {
        /// <summary>A sound people make; with a radius above zero the infected hear it too.</summary>
        void Cry(string clip, Vec3 at, float noise, string source);

        /// <summary>An infected's bite has landed on somebody standing <paramref name="at"/>.</summary>
        void Bite(Vec3 at, Vec3 from, float damage);

        /// <summary>Whether a body may get up as one of the infected there (never next to the survivor's base).</summary>
        bool CanRise(Vec3 at);

        /// <summary>They get up, one of the infected now, looking as they did.</summary>
        void Rise(StreetPerson person);

        /// <summary>They do not get up any more: their body stays where it lies.</summary>
        void LieDead(StreetPerson person);

        /// <summary>Leaves the car standing where it is as a real vehicle; false when it cannot be.</summary>
        bool LeaveCar(StreetTraffic.Car car, bool inPanic);

        /// <summary>Whether the player could be looking at a spot.</summary>
        bool Seen(Vec3 at);

        /// <summary>Whether a street door lets people in as it stands now, by its key; null while its building has not been made.</summary>
        bool? LetsIn(string door);
    }
}

namespace Afterfall.Domain.AI
{
    public sealed partial class ZombieState
    {
        /// <summary>Who they were: the walker or driver whose clothes and face they still have ("" for the rest).</summary>
        public string Look { get; set; } = "";
    }
}
