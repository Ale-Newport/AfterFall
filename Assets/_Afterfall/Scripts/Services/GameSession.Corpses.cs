using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Colony;
using Afterfall.Domain.Corpses;
using Afterfall.Domain.Items;
using Afterfall.Domain.Survival;

namespace Afterfall.Services
{
    // The dead: they stay where they fell (docs/INFECTED.md).
    public sealed partial class GameSession
    {
        /// <summary>Going through the pockets of the dead is not something one gets used to: the stress of it.</summary>
        private const float SearchStress = 2f;

        partial void CreateCorpses() => Scheduler.Register(new CorpseSystem(this), 1);

        /// <summary>What a body within reach stands for in a sentence: a name, or "the body".</summary>
        public static string CalledBody(CorpseState c) => c.Name.Length > 0 ? c.Name + "'s body" : "the body";

        private OpResult AtBody(EntityId id, out CorpseState c)
        {
            if (!World.Corpses.TryGetValue(id, out c)) return OpResult.Fail("missing", "Nothing there.");
            OpResult r = CanWork();
            if (!r.Ok) return r;
            if (Vec3.Distance(CorpseRules.Middle(c), Player.Position) > InteractRange) return OpResult.Fail("too_far", "Move closer.");
            return c.Burning ? OpResult.Fail("burning", "It is burning.") : OpResult.Success();
        }

        /// <summary>Whether the survivor can reach into a body's pockets from where they stand.</summary>
        public bool BodyInReach(EntityId id, out CorpseState c) =>
            World.Corpses.TryGetValue(id, out c) && !c.Burning && !c.Held && Vec3.Distance(CorpseRules.Middle(c), Player.Position) <= InteractRange;

        /// <summary>
        /// Goes through somebody's pockets, adding <paramref name="dt"/> seconds of work: succeeds with no message while there is
        /// more to do. Then <see cref="CorpseState.Contents"/> is known, and is a container like any other.
        /// </summary>
        public OpResult SearchBody(EntityId id, double dt)
        {
            OpResult r = AtBody(id, out CorpseState c);
            if (!r.Ok) return r;
            if (c.Searched) return OpResult.Success();
            bool done = KeepAt("search:" + id.Value, dt, SearchSeconds, out bool beat);
            if (beat || done) EmitNoise(c.Position, LootRules.Noise, "rummaging");
            if (!done) return OpResult.Success();
            Pockets(c);
            MarkSearched(c.Contents.Id);
            Practise(SkillIds.Foraging, 1f);
            FeelStress(SearchStress);
            return OpResult.Success(c.Contents.IsEmpty ? "There is nothing on " + CalledBody(c) + "." : "");
        }

        /// <summary>How far the search of this body is while its key is held, 0 to 1.</summary>
        public float SearchedBody01(EntityId id) => WorkingAt("search:" + id.Value) ? HeldWork01 : 0f;

        private bool WorkingAt(string job) => _heldJob == job && Now - _heldLast <= HeldGap;

        /// <summary>How long a body takes to go through.</summary>
        private float SearchSeconds => LootingTakesTime ? CorpseRules.SearchSeconds / LootPace : 0.5f;

        /// <summary>The pockets of a body within reach as a container, for the window of everything around the survivor; not yet looked through.</summary>
        public OpResult ReachBody(EntityId id, out Inventory pockets)
        {
            pockets = null;
            OpResult r = AtBody(id, out CorpseState c);
            if (r.Ok) pockets = Pockets(c);
            return r;
        }

        /// <summary>What is on a body, made up the first time anybody asks.</summary>
        private Inventory Pockets(CorpseState c)
        {
            if (c.Contents != null) return c.Contents;
            c.Contents = new Inventory(World.Ids.Allocate(), Content.Items, CorpseLoot.Slots, label: "Pockets");
            // Nothing in them is fresher than the hour they died.
            double date = Math.Min(LootDate(c.Position), c.DiedAt / World.Clock.SecondsPerGameHour);
            using (ItemClock.At(date)) CorpseLoot.Fill(Content, c.Contents, c, World.Seed, World.Settings.LootAbundance);
            World.RegisterInventory(c.Contents, c.Id);
            return c.Contents;
        }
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
