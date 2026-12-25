using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Colony;
using Afterfall.Domain.Corpses;

namespace Afterfall.Services
{
    // The dead: they stay where they fell (docs/INFECTED.md).
    public sealed partial class GameSession
    {
        partial void CreateCorpses() => Scheduler.Register(new CorpseSystem(this), 1);
    }

    /// <summary>
    /// Looks after the dead once a second: whoever died in the settlement becomes a body like any other, and bodies that have
    /// lain too long or are too many go while nobody looks.
    /// </summary>
    internal sealed class CorpseSystem : ISimulationSystem
    {
        private readonly GameSession _s;
        private readonly List<ColonistState> _fallen = new List<ColonistState>();

        public CorpseSystem(GameSession session)
        {
            _s = session;
        }

        public string Name => "Bodies";

        public void Tick(double dt)
        {
            LayOut();
            // One a second: the limits are soft, and nothing in sight disappears for them.
            CorpseState old = CorpseRules.NextToGo(_s.World, _s.PlaceInView);
            if (old != null) _s.World.RemoveCorpse(old.Id);
        }

        /// <summary>Settlers who died have fallen by now. Strangers the infected caught are the street's until their time comes.</summary>
        private void LayOut()
        {
            foreach (ColonistState c in _s.World.Colonists.Values)
                if (c.Activity == ColonistActivity.Down && !_s.World.Outbreak.Lying.ContainsKey(c.Id.Value) && _s.Now >= c.DiedAt + CorpseRules.SettleSeconds)
                    _fallen.Add(c);
            foreach (ColonistState c in _fallen)
            {
                _s.World.Colonists.Remove(c.Id);
                // Somebody the world made is not made again.
                if (c.SeedKey.Length > 0) _s.World.Outbreak.Gone.Add(c.SeedKey);
                _s.World.AddCorpse(CorpseRules.Of(c, _s.World));
                _s.World.MarkChanged();
            }
            _fallen.Clear();
        }
    }
}
