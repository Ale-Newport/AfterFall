using System.Collections.Generic;
using Afterfall.Domain.Threats;
using Afterfall.Domain.World;

namespace Afterfall.Presentation.UI
{
    public static partial class MenuScreens
    {
        /// <summary>In the order the choices are shown.</summary>
        private static readonly InfectedReturn[] Returns = { InfectedReturn.Off, InfectedReturn.Slow, InfectedReturn.Normal };

        static partial void PopulationOptions(List<WorldOption> options)
        {
            options.Add(new WorldOption
            {
                Group = "Infected",
                Label = "Infected return",
                Hint = "Killed infected never come back by themselves. Off: nobody new arrives either, only stragglers from nearby streets. " +
                       "Slow: newcomers reach a street about a week after your last visit, a few at a time. Fast: after two days, and more of them. None arrive around your base.",
                Choices = new[] { "Off", "Slow", "Fast" },
                Read = s => System.Math.Max(0, System.Array.IndexOf(Returns, s.InfectedRespawn)),
                Write = (s, i) => s.InfectedRespawn = Returns[i],
                Live = true
            });
            options.Add(new WorldOption
            {
                Group = "Infected",
                Label = "Uncommon infected",
                Hint = "From the third day a few of the infected are different: crawlers, bloated ones that burst, screamers that call the others, and police, soldiers and firefighters in their armor. " +
                       "Each has a weakness. They never appear while you are looking at the spot, and never beside you.",
                Choices = new[] { "Off", "On" },
                Read = s => s.UncommonInfected ? 1 : 0,
                Write = (s, i) => s.UncommonInfected = i == 1,
                Live = true
            });
        }
    }
}
