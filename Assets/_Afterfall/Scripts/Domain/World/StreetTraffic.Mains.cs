using Afterfall.Core;

namespace Afterfall.Domain.World
{
    // Signals without power: every driver stops at the line and takes a turn, one road after the other. Which signals are dark
    // and whose turn it is follow from the clock alone, so nothing here is saved.
    public sealed partial class StreetTraffic
    {
        /// <summary>At a dark crossing one road goes, then the other, every so many seconds, and only in the first second of its turn.</summary>
        public const double TurnSeconds = 4, GoSeconds = 1;

        /// <summary>A car has stopped when it is this close to the line (m).</summary>
        private const float AtTheLine = .12f;

        private int _middleWard;
        private bool[] _darkWards;
        private double _mainsSeen = double.NaN;

        /// <summary>Whether the signals of a crossing are out.</summary>
        public bool SignalsOut(District area) => _darkWards != null && _darkWards[area.Home.Index];

        /// <summary>Whether the signals of the big Northbridge junction are out.</summary>
        public bool MiddleOut => _darkWards != null && _darkWards[_middleWard];

        /// <summary>
        /// Whether a driver who has stopped at a dark crossing may go now. The time for walkers stays theirs: nobody drives
        /// in it, as when the lamps still showed it.
        /// </summary>
        public static bool MyTurn(int road, double now)
        {
            double t = now % NorthbridgeJunction.Cycle;
            return t < 36 && (int)(t / TurnSeconds) % 2 == road % 2 && t % TurnSeconds < GoSeconds;
        }

        private void FollowMains(double now)
        {
            if (_timeline == null || now == _mainsSeen) return;
            _mainsSeen = now;
            if (_darkWards == null)
            {
                _darkWards = new bool[_timeline.Places.Count];
                _middleWard = _timeline.PlaceAt(NorthbridgeJunction.Centre.X, NorthbridgeJunction.Centre.Z).Index;
            }
            for (int i = 0; i < _darkWards.Length; i++) _darkWards[i] = _timeline.MainsAt(_timeline.Places[i], now) < .5f;
        }

        /// <summary>Whether the signal lets a car on that is so far from its line.</summary>
        private bool Lets(District area, Signal head, float distance, double now) => SignalsOut(area)
            ? distance <= AtTheLine && MyTurn(head.Phase, now + area.Offset)
            : area.Light(head, now) == NorthbridgeJunction.Light.Green;

        private bool MiddleLets(int arm, float distance, double now) => MiddleOut
            ? distance <= AtTheLine && MyTurn(arm, now)
            : NorthbridgeJunction.Signal(arm, now) == NorthbridgeJunction.Light.Green;
    }
}
