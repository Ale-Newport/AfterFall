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
                       "Slow: newcomers reach a street about a week after your last visit, a few at a time. Normal: after two days, and faster. Never around your base.",
                Choices = new[] { "Off", "Slow", "Normal" },
                Read = s => System.Math.Max(0, System.Array.IndexOf(Returns, s.InfectedRespawn)),
                Write = (s, i) => s.InfectedRespawn = Returns[i],
                Live = true
            });
        }
    }
}
