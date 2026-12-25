using Afterfall.Core;
using Afterfall.Domain.Events;

namespace Afterfall.Domain.Outbreak
{
    /// <summary>How far the fever has got when the survivor wakes up.</summary>
    public enum OutbreakMode
    {
        /// <summary>No story of the fall: the city and the infected simply share the map.</summary>
        Off,

        /// <summary>The first morning: the cities still live, and fall one district at a time.</summary>
        FirstDays,

        /// <summary>Three weeks on: nearly everywhere has already fallen.</summary>
        WeeksLater
    }

    /// <summary>What a district is going through. It never goes back to an earlier one by itself.</summary>
    public enum DistrictStage
    {
        Calm,
        Uneasy,
        Evacuation,
        Falling,
        Fallen
    }

    /// <summary>A district moved on to another stage of the fall.</summary>
    public sealed class DistrictStageChanged : IGameEvent
    {
        public DistrictStageChanged(string placeId, string name, DistrictStage from, DistrictStage to)
        {
            PlaceId = placeId;
            Name = name;
            From = from;
            To = to;
        }

        public string PlaceId { get; }
        public string Name { get; }
        public DistrictStage From { get; }
        public DistrictStage To { get; }
        public override string ToString() => $"DistrictStageChanged {Name} {From}->{To}";
    }

    /// <summary>What the survivor is told about a district's stage.</summary>
    public static class OutbreakWords
    {
        /// <summary>One or two words for the map and the creative panel.</summary>
        public static string Label(DistrictStage stage)
        {
            switch (stage)
            {
                case DistrictStage.Calm: return "calm";
                case DistrictStage.Uneasy: return "uneasy";
                case DistrictStage.Evacuation: return "being evacuated";
                case DistrictStage.Falling: return "falling";
                default: return "fallen";
            }
        }

        /// <summary>The survivor is there when it happens.</summary>
        public static string Seen(DistrictStage stage, string name)
        {
            switch (stage)
            {
                case DistrictStage.Uneasy: return $"People in {name} are talking about the fever. Some shops are closing early.";
                case DistrictStage.Evacuation: return $"{name} is being evacuated. The last buses will not wait.";
                case DistrictStage.Falling: return $"{name} is falling. The infected are in the streets: get inside or get out.";
                case DistrictStage.Fallen: return $"{name} has fallen. Nobody is coming to take it back.";
                default: return $"{name} is calm.";
            }
        }

        /// <summary>The survivor hears it on the emergency broadcast.</summary>
        public static string Heard(DistrictStage stage, string name)
        {
            switch (stage)
            {
                case DistrictStage.Evacuation: return $"Radio: the evacuation of {name} has begun.";
                case DistrictStage.Falling: return $"Radio: contact with {name} is breaking down. Do not go there.";
                case DistrictStage.Fallen: return $"Radio: nobody in {name} answers any more.";
                default: return $"Radio: nothing to report from {name}.";
            }
        }

        /// <summary>The survivor walks into a place that has changed since they last knew of it.</summary>
        public static string Entered(DistrictStage stage, string name)
        {
            switch (stage)
            {
                case DistrictStage.Uneasy: return $"{name} is uneasy. People keep to themselves.";
                case DistrictStage.Evacuation: return $"{name} is being evacuated.";
                case DistrictStage.Falling: return $"{name} is falling. Expect infected in the open.";
                case DistrictStage.Fallen: return $"{name} has fallen.";
                default: return $"{name} still looks calm.";
            }
        }
    }
}
