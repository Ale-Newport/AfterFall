using System;
using System.Collections.Generic;
using System.Diagnostics;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;
using Afterfall.Domain.Survival;
using Afterfall.Domain.World;
using Afterfall.Services;

namespace Afterfall.Tests
{
    /// <summary>
    /// A survivor who lives by simple rules, through the same commands as a player: makes an axe, searches what is near,
    /// eats and drinks when it needs to, tends its wounds, rests when it is hurt, fights one or two infected stepping back
    /// between blows and runs from more, and spends the night indoors. It is no judge of how hard the game is (it walks
    /// through walls and lakes, never builds and never learns); what it shows is a change: the same lives before and after
    /// a new number.
    /// </summary>
    internal sealed class SurvivalBot : IDisposable
    {
        /// <summary>What a life came to.</summary>
        public sealed class Life
        {
            public double Days;
            public string Cause = "";
            public int Kills, Hits, Searched, Meals, Drinks, Dressed;
            public float LowestFood = 100f, LowestWater = 100f, LowestWarmth = 100f, LowestHealth = 100f;

            /// <summary>Days of food and drink in the backpack at the end, at the rate this game uses them.</summary>
            public float FoodDays, WaterDays;

            public double SecondsPerDay;

            /// <summary>What happened and when, to see how a life ended.</summary>
            public readonly List<string> Diary = new List<string>();
            public bool Alive => Cause.Length == 0;

            /// <summary>Everything but the time it took: the same for the same seed.</summary>
            public string Story => $"{Days:0.000} {Cause} {Kills} {Hits} {Searched} {Meals} {Drinks} {Dressed} {LowestFood:0.0} {LowestWater:0.0} {LowestWarmth:0.0} {LowestHealth:0.0}";
        }

        // The survivor's own paces (PlayerCharacter), which live on the Unity side.
        private const float BackingPace = 2.4f, RunPace = 4.6f, SprintPace = 7.2f;
        private const float Reach = 1.1f, SearchSeconds = 3f, SipSeconds = 1.5f, EatSeconds = 2.5f, DressSeconds = 4f;
        private const float WaryAt = 14f, SafeAt = 28f, StaysAwayFrom = 16f;
        private const float AxeDamage = 10f;

        // Points of food and drink worth carrying: about three days of each.
        private const float FoodStock = 150f, WaterStock = 220f;
        private const int Dressings = 8;

        private readonly GameSession _s;
        private readonly List<IDisposable> _heard = new List<IDisposable>();
        private readonly HashSet<EntityId> _done = new HashSet<EntityId>();
        private readonly HashSet<string> _useless = new HashSet<string>(StringComparer.Ordinal);
        private readonly EntityId[] _target = new EntityId[1];
        private readonly Life _life = new Life();
        private Vec3 _goal, _refuge;
        private EntityId _goalId;
        private Aim _aim;
        private Vec3? _water;
        private double _busyUntil, _thinkAt;
        private bool _flees, _rests;

        private enum Aim
        {
            None,
            Search,
            Gather,
            Drink,
            Refuge
        }

        public SurvivalBot(GameSession session)
        {
            _s = session;
            _refuge = session.Player.Position;
            session.Zombies.Adapter = new Walls(session);
            _heard.Add(session.Events.Subscribe<PlayerDamaged>(e =>
            {
                _life.Hits++;
                Note($"hurt by {e.Source} ({e.Amount:0})");
            }));
            _heard.Add(session.Events.Subscribe<PlayerDied>(e =>
            {
                _life.Cause = e.Cause;
                Note("died of " + e.Cause);
            }));
            _heard.Add(session.Events.Subscribe<ZombieKilled>(_ =>
            {
                _life.Kills++;
                Note("killed one");
            }));
        }

        public void Dispose()
        {
            foreach (IDisposable d in _heard) d.Dispose();
        }

        private SurvivalState V => _s.Player.Vitals;
        private Inventory Bag => _s.Player.Inventory;

        /// <summary>Lives until the first death or for so many days.</summary>
        public Life Live(double days)
        {
            double day = _s.World.Clock.DayLengthSeconds, start = _s.Now, end = start + days * day;
            var watch = Stopwatch.StartNew();
            while (_s.Now < end && _life.Alive)
            {
                float dt = Act();
                _s.Update(dt);
                _life.LowestFood = Math.Min(_life.LowestFood, V.Hunger);
                _life.LowestWater = Math.Min(_life.LowestWater, V.Thirst);
                _life.LowestWarmth = Math.Min(_life.LowestWarmth, V.Warmth);
                _life.LowestHealth = Math.Min(_life.LowestHealth, V.Health);
            }
            _life.Days = (_s.Now - start) / day;
            _life.SecondsPerDay = watch.Elapsed.TotalSeconds / Math.Max(0.01, _life.Days);
            return _life;
        }

        /// <summary>Taken stock of now and then: the dead carry nothing.</summary>
        private void TakeStock()
        {
            float drain = Math.Max(0.01f, _s.World.Settings.SurvivalDrain);
            _life.FoodDays = Carried(FoodIn) / 100f * _s.Content.Survival.HungerDaysToEmpty / drain;
            _life.WaterDays = Carried(DrinkIn) / 100f * _s.Content.Survival.ThirstDaysToEmpty / drain;
        }

        private void Note(string what)
        {
            SimulationClock c = _s.World.Clock;
            _life.Diary.Add($"day {c.Day} {(int)c.Hours24:00}:{(int)(c.Hours24 % 1.0 * 60.0):00} {what} | {_aim} | health {V.Health:0} food {V.Hunger:0} water {V.Thirst:0} warmth {V.Warmth:0} stamina {V.Stamina:0}" +
                $"{(_s.Player.Sheltered ? " indoors" : "")}, infected near {_s.Zombies.AliveCount}");
        }

        /// <summary>One moment; gives how long it takes, shorter in a fight.</summary>
        private float Act()
        {
            ZombieState near = Nearest(out float distance, out int hunting);
            if (hunting == 0) _flees = false;
            if (near != null && (hunting > 0 || distance < 4f))
            {
                Defend(near, distance, hunting, 0.1f);
                return 0.1f;
            }
            const float dt = 0.2f;
            if (_s.Now < _busyUntil || _s.Now < _s.Player.NextActionTime)
            {
                Stand(true);
                return dt;
            }
            if (Tend() || Drink() || Eat() || Wear()) return dt;
            if (_s.Now >= _thinkAt || _aim == Aim.None)
            {
                _thinkAt = _s.Now + 3.0;
                Think();
            }
            if (_aim == Aim.None)
            {
                Stand(true);
                return dt;
            }
            if (Vec3.DistanceXZ(_s.Player.Position, _goal) > Reach) Walk(_goal, RunPace, false, dt);
            else Arrive();
            return dt;
        }

        // ------------------------------------------------------------------ what to do next

        private void Think()
        {
            TakeStock();
            bool night = _s.World.Clock.Hours24 >= 19.5 || _s.World.Clock.Hours24 < 6.0;
            _rests = V.Health < (_rests ? 75f : 45f) && V.Hunger > 30f;
            if (V.Thirst < 55f && FindWater())
            {
                Aimed(Aim.Drink, _water.Value, EntityId.None);
                return;
            }
            if (V.Warmth < 40f || _rests || (night && V.Hunger > 25f))
            {
                Aimed(Aim.Refuge, _refuge, EntityId.None);
                return;
            }
            _aim = Aim.None;
            if (Best(out _) < AxeDamage && MakeAxe()) return;
            Vec3 p = _s.Player.Position;
            float best = float.MaxValue;
            foreach (float radius in new[] { 80f, 250f, 700f })
            {
                foreach (Structure c in _s.World.StructuresNear(p, radius))
                {
                    if (c.PlayerBuilt || c.Storage == null || !c.IsComplete || c.StorageLocked || c.Searched || _done.Contains(c.Id)) continue;
                    // A floor up or down costs the stairs.
                    float d = Vec3.DistanceXZ(c.Position, p) + 4f * Math.Abs(c.Position.Y - p.Y);
                    if (d >= best || Guarded(c.Position)) continue;
                    best = d;
                    Aimed(Aim.Search, c.Position, c.Id);
                }
                if (_aim != Aim.None) break;
            }
            if (V.Hunger < 60f || (_aim == Aim.None && Carried(FoodIn) < FoodStock)) Find("bush_berry", best);
            // Nothing left to look for: no reason to be out.
            if (_aim == Aim.None) Aimed(Aim.Refuge, _refuge, EntityId.None);
        }

        /// <summary>Aims for the nearest plant, pile or rock of a kind that is closer than <paramref name="within"/>.</summary>
        private bool Find(string kind, float within)
        {
            Vec3 p = _s.Player.Position;
            bool found = false;
            foreach (ResourceNodeState n in _s.World.ResourceNodes.Values)
            {
                if (n.DefId != kind || n.Depleted || _done.Contains(n.Id)) continue;
                float d = Vec3.DistanceXZ(n.Position, p);
                if (d >= within || Guarded(n.Position)) continue;
                within = d;
                found = true;
                Aimed(Aim.Gather, n.Position, n.Id);
            }
            return found;
        }

        /// <summary>The first thing anyone makes. True while it is about it.</summary>
        private bool MakeAxe()
        {
            if (Bag.Count("rope") == 0 && Bag.Count("fiber") < 4) return Find("plant_fiber", 250f);
            if (Bag.Count("stone") < 3) return Find("rock_small", 250f);
            if (Bag.Count("wood") < 2) return Find("branch_pile", 250f);
            string make = Bag.Count("rope") == 0 ? "rope" : "stone_axe";
            if (!_s.Craft(make).Ok) return false;
            _busyUntil = _s.Now + _s.Content.Recipe(make).Duration + 0.5;
            _thinkAt = _busyUntil;
            return true;
        }

        /// <summary>Two or more infected are about: there are other places.</summary>
        private bool Guarded(Vec3 place)
        {
            int near = 0;
            foreach (ZombieState z in _s.World.Zombies.Values)
                if (!z.IsDead && Vec3.DistanceXZ(z.Position, place) < StaysAwayFrom && ++near >= 2) return true;
            return false;
        }

        private void Aimed(Aim aim, Vec3 at, EntityId id)
        {
            bool changed = aim != _aim;
            _aim = aim;
            _goal = at;
            _goalId = id;
            if (changed) Note("goes to " + aim.ToString().ToLowerInvariant());
        }

        private void Arrive()
        {
            _s.ReportPlayerTransform(_goal, _s.Player.Yaw, new PlayerActivity());
            switch (_aim)
            {
                case Aim.Drink:
                    if (V.Thirst >= 95f) _aim = Aim.None;
                    else if (_s.DrinkFromWater().Ok)
                    {
                        _life.Drinks++;
                        _busyUntil = _s.Now + SipSeconds;
                    }
                    else
                    {
                        _water = null;
                        _aim = Aim.None;
                    }
                    break;
                case Aim.Gather:
                    OpResult r = _s.Harvest(_goalId);
                    if (!r.Ok && r.Code != "busy" && r.Code != "exhausted")
                    {
                        _done.Add(_goalId);
                        _aim = Aim.None;
                    }
                    else if (_s.World.ResourceNodes.TryGetValue(_goalId, out ResourceNodeState bush) && bush.Depleted) _aim = Aim.None;
                    break;
                case Aim.Search:
                    Search();
                    _aim = Aim.None;
                    break;
                case Aim.Refuge:
                    // Warm, or morning: Think sends it out again.
                    Stand(true);
                    break;
            }
        }

        private void Search()
        {
            _done.Add(_goalId);
            if (!_s.World.Structures.TryGetValue(_goalId, out Structure c) || c.Storage == null) return;
            if (_s.Player.Sheltered) _refuge = _goal;
            if (!_s.CanAccess(c.Storage.Id, out _)) return;
            _s.MarkSearched(c.Storage.Id);
            _life.Searched++;
            _busyUntil = _s.Now + SearchSeconds;
            for (int i = 0; i < c.Storage.SlotCount; i++)
            {
                ItemStack st = c.Storage.GetSlot(i);
                if (!st.IsEmpty && Wants(st)) _s.Transfer(c.Storage.Id, i, Bag.Id, st.Quantity);
            }
        }

        private bool Wants(ItemStack st)
        {
            if (!_s.Content.Items.TryGet(st.ItemId, out ItemDefinition def)) return false;
            if (_s.CarriedWeight + def.Weight > PlayerState.CarryComfortKg) return false;
            if (FoodIn(st) > 0f) return Carried(FoodIn) < FoodStock;
            if (DrinkIn(st) > 0f) return Carried(DrinkIn) < WaterStock;
            if (st.ItemId == "cloth") return Bag.Count("cloth") < Dressings;
            if (def.FirstAid != null || def.Consumable?.Health > 0f) return Bag.Count(st.ItemId) < Dressings;
            if (def.Food == null && def.Tool != null && def.Tool.Damage > Best(out _) + 1f) return true;
            if (WoundRules.ActsOf(def).Contains(WoundRules.CutDressing)) return Supply(WoundRules.CutDressing, out _) < 0;
            return def.Wear != null && def.Wear.Insulation > 0f && WearRules.WornIndex(_s.Worn, _s.Content.Items, def.Wear.Slot) < 0;
        }

        private bool FindWater()
        {
            Vec3 p = _s.Player.Position;
            if (_water.HasValue && Vec3.DistanceXZ(_water.Value, p) < 300f) return true;
            WorldLayout l = _s.World.Layout;
            for (float r = 0f; r <= 900f; r += 15f)
            {
                int around = Math.Max(1, (int)(r * 2f * Math.PI / 20f));
                for (int i = 0; i < around; i++)
                {
                    double a = i * 2.0 * Math.PI / around;
                    float x = p.X + (float)Math.Cos(a) * r, z = p.Z + (float)Math.Sin(a) * r;
                    if (Math.Abs(x) > l.Size || Math.Abs(z) > l.Size || !l.IsWater(x, z)) continue;
                    _water = new Vec3(x, l.HeightAt(x, z), z);
                    return true;
                }
            }
            return _water.HasValue;
        }

        // ------------------------------------------------------------------ needs

        private bool Drink()
        {
            if (V.Thirst > 60f) return false;
            return Consume(DrinkIn, SipSeconds, ref _life.Drinks);
        }

        private bool Eat()
        {
            if (V.Hunger > 60f) return false;
            return Consume(FoodIn, EatSeconds, ref _life.Meals);
        }

        private bool Consume(Func<ItemStack, float> worth, float seconds, ref int counted)
        {
            int slot = -1;
            float best = 0f;
            for (int i = 0; i < Bag.SlotCount; i++)
            {
                float w = worth(Bag.GetSlot(i));
                if (w <= best) continue;
                best = w;
                slot = i;
            }
            if (slot < 0) return false;
            string id = Bag.GetSlot(slot).ItemId;
            OpResult r = _s.UseItem(slot);
            if (r.Ok) counted++;
            else if (r.Code != "busy")
            {
                // A tin without an opener: not worth another look.
                _useless.Add(id);
                return false;
            }
            _busyUntil = _s.Now + seconds;
            return true;
        }

        /// <summary>
        /// Sees to the wounds as the wounds list suggests: an open one is cleaned and dressed, medicine is for one that is
        /// red and hot, and an old dressing comes off when there is something to clean the wound with.
        /// </summary>
        private bool Tend()
        {
            for (int i = 0; i < V.Wounds.Count; i++)
            {
                Wound w = V.Wounds[i];
                if (w.Kind == WoundKind.Fracture) continue;
                bool bad = WoundRules.InfectionKnown(w);
                if (!w.Dressed && ((w.CleanHours <= 0f && Treat(i, WoundRules.Disinfect)) || Treat(i, WoundRules.Dress))) return true;
                if (!w.Dressed && MakeBandage()) return true;
                if (bad && Treat(i, WoundRules.Antibiotic)) return true;
                if (w.Dressed && (bad || w.DressingHours >= WoundRules.DressingLifeHours) && CanClean() && Treat(i, WoundRules.CutDressing)) return true;
            }
            if (V.Health > 55f || WoundRules.IsBleeding(V)) return false;
            for (int i = 0; i < Bag.SlotCount; i++)
            {
                ItemStack st = Bag.GetSlot(i);
                if (st.IsEmpty || !_s.Content.Items.TryGet(st.ItemId, out ItemDefinition def) || def.Food != null || !(def.Consumable?.Health > 10f)) continue;
                if (!_s.UseItem(i).Ok) continue;
                Tended();
                return true;
            }
            return false;
        }

        private bool Treat(int wound, string act)
        {
            int slot = Supply(act, out _);
            if (slot < 0 || !_s.TreatWound(wound, slot).Ok) return false;
            Tended();
            return true;
        }

        /// <summary>Two pieces of cloth, by hand.</summary>
        private bool MakeBandage()
        {
            if (Bag.Count("cloth") < 2 || !_s.Craft("bandage").Ok) return false;
            _busyUntil = _s.Now + _s.Content.Recipe("bandage").Duration + 0.5;
            return true;
        }

        private void Tended()
        {
            _life.Dressed++;
            _busyUntil = _s.Now + DressSeconds;
        }

        private bool CanClean()
        {
            if (Supply(WoundRules.Disinfect, out _) >= 0) return true;
            Supply(WoundRules.Dress, out bool cleans);
            return cleans;
        }

        /// <summary>The slot of something that does this to a wound, a dressing that also cleans before a plain one; or -1.</summary>
        private int Supply(string act, out bool cleans)
        {
            int found = -1;
            cleans = false;
            for (int i = 0; i < Bag.SlotCount && !cleans; i++)
            {
                ItemStack st = Bag.GetSlot(i);
                if (st.IsEmpty || !_s.Content.Items.TryGet(st.ItemId, out ItemDefinition def) || !WoundRules.ActsOf(def).Contains(act)) continue;
                cleans = def.FirstAid != null && def.FirstAid.Cleans;
                if (found < 0 || cleans) found = i;
            }
            return found;
        }

        private bool Wear()
        {
            for (int i = 0; i < Bag.SlotCount; i++)
            {
                ItemStack st = Bag.GetSlot(i);
                if (st.IsEmpty || !_s.Content.Items.TryGet(st.ItemId, out ItemDefinition def) || def.Wear == null || def.Wear.Insulation <= 0f) continue;
                if (WearRules.WornIndex(_s.Worn, _s.Content.Items, def.Wear.Slot) >= 0 || !_s.Wear(i).Ok) continue;
                _busyUntil = _s.Now + 2.0;
                return true;
            }
            return false;
        }

        private float FoodIn(ItemStack st)
        {
            if (st.IsEmpty || _useless.Contains(st.ItemId) || !_s.Content.Items.TryGet(st.ItemId, out ItemDefinition def)) return 0f;
            if (def.Food != null) return FoodRules.IsSafeToEat(def, st.State, ItemClock.Now) ? FoodRules.EffectOf(def, st.State, ItemClock.Now).Hunger : 0f;
            return def.Consumable?.Hunger ?? 0f;
        }

        private float DrinkIn(ItemStack st)
        {
            if (st.IsEmpty || _useless.Contains(st.ItemId) || !_s.Content.Items.TryGet(st.ItemId, out ItemDefinition def)) return 0f;
            if (def.Fluid != null)
            {
                FluidDefinition fluid = FluidRules.FluidOf(st) is string id ? _s.Content.Fluid(id) : null;
                return fluid != null && fluid.Drinkable && fluid.Sickness <= 0f ? fluid.Thirst * FluidRules.Contents(st) / 1000f : 0f;
            }
            return def.Food != null || def.Consumable == null || def.Consumable.Thirst < 10f ? 0f : def.Consumable.Thirst;
        }

        private float Carried(Func<ItemStack, float> worth)
        {
            float sum = 0f;
            for (int i = 0; i < Bag.SlotCount; i++)
            {
                ItemStack st = Bag.GetSlot(i);
                if (!st.IsEmpty) sum += worth(st) * st.Quantity;
            }
            return sum;
        }

        // ------------------------------------------------------------------ the infected

        private ZombieState Nearest(out float distance, out int hunting)
        {
            ZombieState best = null;
            distance = float.MaxValue;
            hunting = 0;
            foreach (ZombieState z in _s.World.Zombies.Values)
            {
                if (z.IsDead) continue;
                float d = Vec3.Distance(z.Position, _s.Player.Position);
                bool hunts = z.Mode == ZombieMode.Chase || z.Mode == ZombieMode.Attack;
                if (d > (_flees && hunts ? SafeAt : WaryAt)) continue;
                if (hunts) hunting++;
                // The one that hunts matters before the one that strolls; ids settle a tie.
                float rank = hunts ? d : d + SafeAt;
                if (best != null && (rank > distance || (rank == distance && z.Id.Value > best.Id.Value))) continue;
                best = z;
                distance = rank;
            }
            if (best != null) distance = Vec3.Distance(best.Position, _s.Player.Position);
            return best;
        }

        private void Defend(ZombieState z, float distance, int hunting, float dt)
        {
            float damage = Best(out int slot);
            bool armed = damage >= AxeDamage;
            // One at a time, or two with a weapon and in good health; nobody outruns a runner for long.
            bool stands = !_flees && (hunting <= 1 ? V.Health > (armed ? 35f : 60f) : hunting == 2 && armed && V.Health > 60f);
            if ((!stands && z.Archetype != "runner") || !_s.CanSwing(out _))
            {
                _flees = true;
                Back(z, z.Archetype == "runner" ? SprintPace : RunPace, dt);
                return;
            }
            if (slot >= 0 && Bag.GetSlot(slot).ItemId != _s.EquippedItem?.Id) _s.UseItem(slot);
            if (distance > _s.AttackRange + 0.5f)
            {
                // Lets it come, facing it.
                Stand(false);
                return;
            }
            if (_s.Now < _s.Player.NextActionTime)
            {
                Back(z, BackingPace, dt);
                return;
            }
            Stand(false);
            _target[0] = z.Id;
            _s.MeleeAttack(_target);
        }

        private void Back(ZombieState z, float pace, float dt)
        {
            Vec3 away = _s.Player.Position - z.Position;
            away.Y = 0f;
            if (away.Magnitude < 0.1f) away = new Vec3(1f, 0f, 0f);
            Walk(_s.Player.Position + away.Normalized * 10f, pace, pace >= SprintPace, dt);
        }

        /// <summary>The damage of the best thing to swing that is carried (7 with bare hands) and its slot.</summary>
        private float Best(out int slot)
        {
            slot = -1;
            float best = 7f;
            for (int i = 0; i < Bag.SlotCount; i++)
            {
                ItemStack st = Bag.GetSlot(i);
                if (st.IsEmpty || !_s.Content.Items.TryGet(st.ItemId, out ItemDefinition def) || def.Tool == null || def.Tool.Damage <= best) continue;
                if (def.HasDurability && st.Durability <= 0) continue;
                best = def.Tool.Damage;
                slot = i;
            }
            return best;
        }

        // ------------------------------------------------------------------ moving

        private void Stand(bool crouched) => _s.ReportPlayerTransform(_s.Player.Position, _s.Player.Yaw, new PlayerActivity { Crouching = crouched });

        private void Walk(Vec3 to, float pace, bool sprint, float dt)
        {
            Vec3 p = _s.Player.Position, d = to - p;
            d.Y = 0f;
            float left = d.Magnitude;
            if (sprint && !_s.CanSprint)
            {
                sprint = false;
                pace = RunPace;
            }
            float step = Math.Min(left, pace * _s.SpeedMultiplier * dt);
            Vec3 next = left > 0.01f ? p + d.Normalized * step : p;
            // Up and down stairs inside, along the ground outside.
            next.Y = left < 6f ? p.Y + (to.Y - p.Y) * Math.Min(1f, step / Math.Max(0.01f, left)) : _s.World.Layout.HeightAt(next.X, next.Z);
            _s.ReportPlayerTransform(next, (float)(Math.Atan2(d.X, d.Z) * 180.0 / Math.PI), new PlayerActivity { Moving = true, Sprinting = sprint });
        }

        /// <summary>The infected walk straight, as everywhere in these tests, but do not see into a house from outside.</summary>
        private sealed class Walls : IZombieWorldAdapter
        {
            private const float ThroughADoor = 6f;
            private readonly DirectZombieAdapter _straight = new DirectZombieAdapter();
            private readonly GameSession _s;

            public Walls(GameSession session)
            {
                _s = session;
            }

            public bool HasLineOfSight(ZombieState zombie, Vec3 target) => !_s.Player.Sheltered || Vec3.Distance(zombie.Position, target) < ThroughADoor;
            public ZombieNavStatus GetNavStatus(ZombieState zombie) => _straight.GetNavStatus(zombie);
            public void Apply(ZombieState zombie, ZombieArchetype archetype, ZombieDecision decision, float dt) => _straight.Apply(zombie, archetype, decision, dt);
        }
    }
}
