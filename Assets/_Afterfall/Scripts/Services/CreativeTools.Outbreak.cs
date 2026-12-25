using System;
using Afterfall.Core;
using Afterfall.Domain.Outbreak;

namespace Afterfall.Services
{
    // Moving the fall of the coast along.
    public sealed partial class CreativeTools
    {
        /// <summary>Begins the outbreak in a Kessel Coast game that has none.</summary>
        public OpResult StartOutbreak(OutbreakMode mode) => Enabled ? _session.StartOutbreak(mode) : OpResult.Fail("locked", Locked);

        /// <summary>Jumps the timeline to the next stage of the district the survivor is in.</summary>
        public OpResult NextOutbreakStageHere()
        {
            OpResult ready = CheckOutbreak(out OutbreakTimeline timeline);
            if (!ready.Ok) return ready;
            Vec3 at = World.Player.Position;
            OutbreakTimeline.Place place = timeline.PlaceAt(at.X, at.Z);
            DistrictStage stage = timeline.StageOf(place, _session.Now);
            if (stage == DistrictStage.Fallen) return OpResult.Fail("fallen", $"{place.Name} has already fallen.");
            double hour = OutbreakTimeline.HourOf(place, stage + 1);
            if (double.IsInfinity(hour)) return OpResult.Fail("holds", $"{place.Name} holds out: it never goes further than {OutbreakWords.Label(stage)}.");
            // A minute in, so rounding never leaves it on the old stage.
            _session.SetOutbreakHours(hour + 1 / 60d);
            return OpResult.Success($"{place.Name} is now {OutbreakWords.Label(stage + 1)}.");
        }

        /// <summary>Puts the outbreak at the start of its <paramref name="day"/>th day, forwards or backwards.</summary>
        public OpResult SetOutbreakDay(int day)
        {
            OpResult ready = CheckOutbreak(out OutbreakTimeline timeline);
            if (!ready.Ok) return ready;
            if (day < 1 || day > 60) return OpResult.Fail("range", "Type a day of the outbreak from 1 to 60.");
            _session.SetOutbreakHours((day - 1) * 24);
            OutbreakTimeline.Place next = timeline.NextFall(_session.Now);
            return OpResult.Success($"Day {day} of the outbreak. " + (next == null ? "Every place that will fall has fallen." : $"Next to fall: {next.Name}."));
        }

        private OpResult CheckOutbreak(out OutbreakTimeline timeline)
        {
            timeline = _session.Outbreak;
            if (!Enabled) return OpResult.Fail("locked", Locked);
            if (timeline == null) return OpResult.Fail("none", "There is no outbreak in this game. Start one first.");
            return OpResult.Success();
        }
    }
}
