using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Colony;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Corpses;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;
using Afterfall.Domain.Survival;
using Afterfall.Domain.Vehicles;

namespace Afterfall.Services
{
    // The dead: they stay where they fell (docs/INFECTED.md).
    public sealed partial class GameSession
    {
        /// <summary>Going through the pockets of the dead is not something one gets used to: the stress of it.</summary>
        private const float SearchStress = 2f;

        partial void CreateCorpses()
        {
            Scheduler.Register(new CorpseSystem(this), 1);
            Scheduler.Register(new CorpseWork(this), 10);
        }

        /// <summary>What a body within reach stands for in a sentence: a name, or "the body".</summary>
        public static string CalledBody(CorpseState c) => c.Name.Length > 0 ? c.Name + "'s body" : "the body";

        private OpResult AtBody(EntityId id, out CorpseState c)
        {
            if (!World.Corpses.TryGetValue(id, out c)) return OpResult.Fail("missing", "Nothing there.");
            OpResult r = CanWork();
            if (!r.Ok) return r;
            if (Vec3.Distance(CorpseRules.Middle(c), Player.Position) > InteractRange) return OpResult.Fail("too_far", "Move closer.");
            if (c.Held) return OpResult.Fail("in_hand", "Let go of it first.");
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

        // ------------------------------------------------------------------ moving them

        /// <summary>The body the survivor has hold of (none).</summary>
        public EntityId DraggedBody { get; private set; }

        /// <summary>Takes a body by the ankles, standing at its feet: it is turned on its back and comes along behind.</summary>
        public OpResult TakeHold(EntityId id)
        {
            OpResult r = AtBody(id, out CorpseState c);
            if (!r.Ok) return r;
            if (DraggedBody.IsValid) return OpResult.Fail("busy", "Let go of the other one first.");
            if (Vec3.Distance(c.Position, Player.Position) > CorpseRules.HoldRange) return OpResult.Fail("too_far", "Take hold of it at the feet.");
            CorpseRules.TurnOver(c);
            c.Held = true;
            DraggedBody = id;
            World.CorpsesChanged();
            return OpResult.Success();
        }

        /// <summary>Lets go of the body in tow: it lies where it is.</summary>
        public void LetGo()
        {
            if (!DraggedBody.IsValid) return;
            if (World.Corpses.TryGetValue(DraggedBody, out CorpseState c)) c.Held = false;
            DraggedBody = EntityId.None;
            World.CorpsesChanged();
        }

        internal void ResumeDragging()
        {
            DraggedBody = EntityId.None;
            foreach (CorpseState c in World.Corpses.Values)
                if (c.Held) DraggedBody = c.Id;
        }

        internal void DragAlong()
        {
            if (!DraggedBody.IsValid) return;
            if (!World.Corpses.TryGetValue(DraggedBody, out CorpseState c) || Player.Vitals.IsDead || Player.InVehicle || Asleep || Player.Activity.Flying ||
                Vec3.Distance(c.Position, Player.Position) > CorpseRules.SlipRange)
            {
                LetGo();
                return;
            }
            CorpseRules.Drag(c, Player.Position);
        }

        // ------------------------------------------------------------------ burying

        /// <summary>Whether the ground gives under the presentation's own eyes (a slab, a deck, a bridge do not); null asks the map alone.</summary>
        public Func<Vec3, bool> GroundGives { get; set; }

        private Vec3 _dugAt;
        private bool? _dugSoft;

        /// <summary>Whether a grave can be dug here.</summary>
        public bool SoftGround(Vec3 at)
        {
            if (_dugSoft == null || Vec3.Distance(at, _dugAt) > 0.1f)
            {
                _dugAt = at;
                _dugSoft = CorpseRules.SoftGround(World.Layout, at) && GroundGives?.Invoke(at) != false;
            }
            return _dugSoft.Value;
        }

        private Vec3 _burntAt;
        private bool? _burnsHere;

        /// <summary>Whether a pyre can be lit here: under the open sky, not in a house.</summary>
        public bool BurnsHere(Vec3 at)
        {
            if (_burnsHere == null || Vec3.Distance(at, _burntAt) > 0.1f)
            {
                _burntAt = at;
                _burnsHere = World.Layout == null || World.Layout.RoomAt(at, out _) == null;
            }
            return _burnsHere.Value;
        }

        /// <summary>
        /// Digs a grave for a body where it lies, adding <paramref name="dt"/> seconds of work: succeeds with no message while there
        /// is more to do. What is on the body goes with it.
        /// </summary>
        public OpResult BuryBody(EntityId id, double dt)
        {
            OpResult r = AtBody(id, out CorpseState c);
            if (!r.Ok) return r;
            ToolRef spade = CarriedTool(CorpseRules.DigAction);
            if (!spade.Found) return OpResult.Fail("tool_required", "Digging a grave needs a shovel.");
            Vec3 at = CorpseRules.Middle(c);
            if (!SoftGround(at)) return OpResult.Fail("hard_ground", "The ground is too hard here. Drag the body to open ground.");
            if (!Tire(CorpseRules.BuryStamina * (float)dt)) return OpResult.Fail("exhausted", "Too exhausted. Catch your breath.");
            bool done = KeepAt("bury:" + id.Value, dt, CorpseRules.BurySeconds / Math.Max(0.25f, Modifier(Mod.BuildSpeed)), out bool beat);
            if (beat || done) EmitNoise(at, CorpseRules.DigNoise, "digging");
            if (!done) return OpResult.Success();
            ToolActions.Wear(spade);
            string who = CalledBody(c);
            RemoveBody(c, GraveKind.Mound);
            // A burial is remembered by those who live near; one of their own the longest.
            foreach (ColonistState settler in World.Colonists.Values)
            {
                if (!settler.Recruited || settler.Activity == ColonistActivity.Down || Vec3.DistanceXZ(settler.Position, at) > 2f * CorpseRules.CampRange) continue;
                bool known = c.Name.Length > 0;
                MoraleRules.Remember(settler, known ? c.Name + " was buried" : "the dead were buried", known ? 2f * CorpseRules.BuriedMorale : CorpseRules.BuriedMorale,
                    Now, World.Clock.SecondsPerGameHour, known ? 48f : 24f);
            }
            return OpResult.Success("You bury " + who + ".");
        }

        /// <summary>Puts a wooden cross on the unmarked grave nearest to <paramref name="at"/>.</summary>
        public OpResult MarkGrave(Vec3 at)
        {
            OpResult r = CanWork();
            if (!r.Ok) return r;
            GraveState grave = null;
            foreach (GraveState g in World.Graves)
                if (g.Kind == GraveKind.Mound && Vec3.Distance(g.Position, at) < 0.5f) grave = g;
            if (grave == null) return OpResult.Fail("missing", "There is no unmarked grave here.");
            if (Vec3.Distance(grave.Position, Player.Position) > CorpseRules.GraveRange) return OpResult.Fail("too_far", "Move closer.");
            Inventory bag = Player.Inventory;
            if (bag.Available(DismantleRules.PlankItem) < CorpseRules.MarkerPlanks || bag.Available(DismantleRules.NailItem) < CorpseRules.MarkerNails)
                return OpResult.Fail("missing_items", $"A marker takes {CorpseRules.MarkerPlanks} plank and {CorpseRules.MarkerNails} nails.");
            bag.TryRemove(DismantleRules.PlankItem, CorpseRules.MarkerPlanks);
            bag.TryRemove(DismantleRules.NailItem, CorpseRules.MarkerNails);
            grave.Kind = GraveKind.Marked;
            World.CorpsesChanged();
            EmitNoise(grave.Position, CorpseRules.DigNoise, "hammering");
            FeelStress(-SearchStress);
            return OpResult.Success("You put up a marker.");
        }

        private void RemoveBody(CorpseState c, GraveKind leaves)
        {
            Vec3 at = CorpseRules.Middle(c);
            if (DraggedBody == c.Id) LetGo();
            World.RemoveCorpse(c.Id);
            World.AddGrave(new GraveState { Position = at, Yaw = c.Yaw + (c.OnFace ? 0f : 180f), Kind = leaves, MadeAt = Now });
        }

        // ------------------------------------------------------------------ burning

        /// <summary>What a body could be burnt with now: "petrol", "wood", or "" when a flame or something that burns is missing.</summary>
        public string PyreWith()
        {
            Inventory bag = Player.Inventory;
            if (FireStartRules.FindFlame(bag, Content.Items) < 0) return "";
            int can = FuelRules.CanWithFuel(bag);
            if (can >= 0 && bag.GetSlot(can).Durability >= CorpseRules.PetrolDl) return "petrol";
            return bag.Available(CorpseRules.PyreWood) >= CorpseRules.PyreWoods ? "wood" : "";
        }

        /// <summary>
        /// Sets a body on fire with a little petrol or some firewood, adding <paramref name="dt"/> seconds of work: succeeds with no
        /// message while there is more to do. The fire goes over to bodies that lie against it.
        /// </summary>
        public OpResult BurnBody(EntityId id, double dt)
        {
            OpResult r = AtBody(id, out CorpseState c);
            if (!r.Ok) return r;
            Vec3 at = CorpseRules.Middle(c);
            if (!BurnsHere(at)) return OpResult.Fail("indoors", "Not in here. Drag the body outside first.");
            Inventory bag = Player.Inventory;
            string with = PyreWith();
            if (with.Length == 0)
                return FireStartRules.FindFlame(bag, Content.Items) < 0 ? OpResult.Fail("no_flame", "You need matches, a lighter or another flame.")
                    : OpResult.Fail("no_fuel", $"It takes {CorpseRules.PetrolDl / 10f:0.0} L of petrol in a jerrycan, or {CorpseRules.PyreWoods} {Content.Items.NameOf(CorpseRules.PyreWood).ToLowerInvariant()}.");
            if (!KeepAt("burn:" + id.Value, dt, CorpseRules.DouseSeconds, out _)) return OpResult.Success();
            if (!FireStartRules.Strike(bag, FireStartRules.FindFlame(bag, Content.Items), Content.Items, Rng, WeatherNow.Rain, out string failed)) return OpResult.Fail("did_not_catch", failed);
            if (with == "petrol") FuelRules.ChangeCan(bag, FuelRules.CanWithFuel(bag), -CorpseRules.PetrolDl);
            else bag.TryRemove(CorpseRules.PyreWood, CorpseRules.PyreWoods);
            SetAlight(c);
            return OpResult.Success("You set " + CalledBody(c) + " alight. Stand back.");
        }

        private void SetAlight(CorpseState c)
        {
            if (DraggedBody == c.Id) LetGo();
            c.FireLeft = CorpseRules.BurnSeconds;
            World.CorpsesChanged();
            Events.Publish(new BodyLit(c.Id, CorpseRules.Middle(c)));
        }

        private readonly List<CorpseState> _burning = new List<CorpseState>(), _caught = new List<CorpseState>();
        private readonly List<EntityId> _scorched = new List<EntityId>();
        private int _burningVersion = -1;

        /// <summary>Burns what is on fire: it spreads to what lies against it, hurts whoever stands in it, and leaves ashes.</summary>
        internal void TickPyres(float dt)
        {
            if (_burningVersion != World.CorpseVersion)
            {
                _burningVersion = World.CorpseVersion;
                _burning.Clear();
                foreach (CorpseState c in World.Corpses.Values)
                    if (c.Burning) _burning.Add(c);
                // In the order of their ids, so a loaded game burns on alike.
                _burning.Sort((a, b) => a.Id.Value.CompareTo(b.Id.Value));
            }
            if (_burning.Count == 0) return;
            _caught.Clear();
            _scorched.Clear();
            bool scorched = false;
            foreach (CorpseState c in _burning)
            {
                float before = CorpseRules.BurnSeconds - c.FireLeft, age = before + dt;
                c.FireLeft = Math.Max(0f, c.FireLeft - dt);
                Vec3 at = CorpseRules.Middle(c);
                if (before < CorpseRules.CatchAfter && age >= CorpseRules.CatchAfter)
                    foreach (CorpseState o in World.Corpses.Values)
                        if (!o.Burning && Vec3.Distance(CorpseRules.Middle(o), at) <= CorpseRules.CatchRange && !_caught.Contains(o)) _caught.Add(o);
                // Hot enough to hurt from the time it has flared up until it is embers.
                if (age < CorpseRules.FlareSeconds || c.FireLeft < 8f) continue;
                scorched |= Vec3.Distance(at, Player.Position) <= CorpseRules.FireRange;
                foreach (Domain.AI.ZombieState z in World.Zombies.Values)
                    if (!z.IsDead && Vec3.Distance(at, z.Position) <= CorpseRules.FireRange && !_scorched.Contains(z.Id)) _scorched.Add(z.Id);
            }
            if (scorched && !Player.InVehicle && !Asleep) DamagePlayer(CorpseRules.FireDamage * dt, "a fire");
            _scorched.Sort((a, b) => a.Value.CompareTo(b.Value));
            foreach (EntityId id in _scorched) Zombies.Damage(id, CorpseRules.FireDamage * dt, World.Zombies[id].Position, new Domain.AI.HitImpact { FromNobody = true });
            _caught.Sort((a, b) => a.Id.Value.CompareTo(b.Id.Value));
            foreach (CorpseState c in _caught) SetAlight(c);
            foreach (CorpseState c in _burning)
                if (!c.Burning) RemoveBody(c, GraveKind.Ashes);
        }

        // ------------------------------------------------------------------ the smell

        private double _smelt = -1e9;

        /// <summary>
        /// Rotting bodies make those ill who stay among them, unless a mask with a working filter keeps the smell off, and weigh on
        /// the settlers who live beside them.
        /// </summary>
        internal void TickSmell(double dt, bool settlers)
        {
            float hours = (float)(dt / World.Clock.SecondsPerGameHour);
            if (!World.Settings.IsCreative() && !Player.Vitals.IsDead && !Player.InVehicle && !Player.Activity.Flying)
            {
                float rate = CorpseRules.SicknessPerHour(CorpseRules.RipeNear(World, Player.Position, CorpseRules.SickRange));
                if (rate > 0f && !(MaskRules.WornMask(Player.Worn, Content.Items, out bool working) >= 0 && working) && Player.Vitals.Sickness < CorpseRules.MostSickness)
                {
                    Player.Vitals.Sickness = Math.Min(CorpseRules.MostSickness, Player.Vitals.Sickness + rate * hours);
                    if (Now - _smelt > 4.0 * World.Clock.SecondsPerGameHour)
                        Events.Publish(new Notification("The smell of rotting bodies makes you sick. Bury or burn them, or wear a mask with a filter.", Severity.Warning));
                    _smelt = Now;
                }
            }
            if (!settlers) return;
            string worst = null;
            hours *= SettlersSmellEvery;
            foreach (ColonistState c in World.Colonists.Values)
            {
                if (!c.Recruited || c.Activity == ColonistActivity.Down) continue;
                int near = CorpseRules.RipeNear(World, c.Position, CorpseRules.CampRange);
                if (near == 0) continue;
                if (!c.MoraleMemories.Exists(m => m.Reason == BodiesNear && m.Until > Now)) worst = c.Name;
                MoraleRules.Remember(c, BodiesNear, Math.Max(CorpseRules.CampMoraleMost, CorpseRules.CampMorale * near), Now, World.Clock.SecondsPerGameHour, 2f);
                float rate = CorpseRules.SicknessPerHour(CorpseRules.RipeNear(World, c.Position, CorpseRules.SickRange));
                if (rate > 0f && c.Vitals.Sickness < CorpseRules.MostSettlerSickness)
                    c.Vitals.Sickness = Math.Min(CorpseRules.MostSettlerSickness, c.Vitals.Sickness + rate * hours);
            }
            if (worst != null) Events.Publish(new Notification($"{worst} complains about bodies rotting near the camp. Bury or burn them.", Severity.Warning));
        }

        private const string BodiesNear = "bodies near the camp";

        /// <summary>The settlers' noses are asked once in this many seconds.</summary>
        internal const int SettlersSmellEvery = 10;
    }

    /// <summary>A body has been set on fire.</summary>
    public sealed class BodyLit : IGameEvent
    {
        public BodyLit(EntityId id, Vec3 position)
        {
            Id = id;
            Position = position;
        }

        public EntityId Id { get; }
        public Vec3 Position { get; }
    }

    /// <summary>Bodies in tow and on fire, ten times a second; nothing while there are none.</summary>
    internal sealed class CorpseWork : ISimulationSystem
    {
        private readonly GameSession _s;

        public CorpseWork(GameSession session)
        {
            _s = session;
            _s.ResumeDragging();
        }

        public string Name => "Bodies in hand";

        public void Tick(double dt)
        {
            _s.DragAlong();
            _s.TickPyres((float)dt);
            _s.TickGas((float)dt);
        }
    }

    /// <summary>
    /// Looks after the dead once a second: whoever died in the settlement becomes a body like any other, bodies that have
    /// lain too long or are too many go while nobody looks, and those that rot make themselves felt.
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
            if (_s.World.Corpses.Count > 0)
                _s.TickSmell(dt, Math.Floor(_s.Now / GameSession.SettlersSmellEvery) != Math.Floor((_s.Now - dt) / GameSession.SettlersSmellEvery));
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
