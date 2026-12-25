using Afterfall.Core;
using Afterfall.Domain.Outbreak;

namespace Afterfall.Services
{
    // Moving the clock of the fall to where the lamps go out, the taps run dry or the buses come.
    public sealed partial class CreativeTools
    {
        /// <summary>Seconds of play before what is asked for happens: time to look up.</summary>
        private const double Ahead = 4;

        /// <summary>The next moments bring a power cut to the district the survivor is in; it passes again.</summary>
        public OpResult CutPowerHere() => MainsTo(p => _session.Outbreak.LastCut(p), "The power is cut in a moment, and comes back.");

        /// <summary>The next moments end the power of the district the survivor is in for good.</summary>
        public OpResult FailPowerHere() => MainsTo(p => p.DarkAt, "The power fails for good in a moment.");

        /// <summary>The next moments end the water of the district the survivor is in for good.</summary>
        public OpResult DrainTapsHere() => MainsTo(p => p.DryAt, "The taps run dry in a moment.");

        private OpResult MainsTo(System.Func<OutbreakTimeline.Place, double> when, string done)
        {
            OpResult ready = CheckOutbreak(out OutbreakTimeline timeline);
            if (!ready.Ok) return ready;
            Vec3 at = World.Player.Position;
            OutbreakTimeline.Place place = timeline.PlaceAt(at.X, at.Z);
            double hour = when(place);
            if (double.IsInfinity(hour)) return OpResult.Fail("never", $"That never happens in {place.Name}.");
            MoveTo(timeline, hour);
            return OpResult.Success($"{place.Name}: {done}");
        }

        /// <summary>Puts the outbreak at the hour at which the evacuation post nearest to the survivor opens, or closes for good.</summary>
        public OpResult EvacuationHere(bool closes)
        {
            OpResult ready = CheckOutbreak(out OutbreakTimeline timeline);
            if (!ready.Ok) return ready;
            EvacuationPost near = null;
            foreach (EvacuationPost post in _session.EvacuationPosts)
                if (near == null || Vec3.DistanceXZ(post.At, World.Player.Position) < Vec3.DistanceXZ(near.At, World.Player.Position)) near = post;
            if (near == null) return OpResult.Fail("none", "There is no evacuation post in this world.");
            MoveTo(timeline, closes ? near.LeavesAt : near.OpensAt);
            return OpResult.Success(closes ? $"The last bus leaves {near.Name} in a moment." : $"The evacuation post at {near.Name} opens in a moment.");
        }

        private void MoveTo(OutbreakTimeline timeline, double hour) =>
            _session.SetOutbreakHours(hour - (timeline.Hours(_session.Now + Ahead) - timeline.Hours(_session.Now)));
    }
}
