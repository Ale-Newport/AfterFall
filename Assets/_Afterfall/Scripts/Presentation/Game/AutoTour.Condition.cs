using System.Collections;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Survival;
using Afterfall.Domain.World;
using Afterfall.Presentation.Art;
using Afterfall.Presentation.UI;
using Afterfall.Services;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The survivor's body and mind (<c>-afterfall-tour-scene condition</c>): the condition icons mild and grave, the edges of
    /// panic, the sleep window, the dark and waking up, an infected that wakes the sleeper, and a fall that breaks a leg.
    /// </summary>
    public sealed partial class AutoTour
    {
        partial void RegisterConditionScenes() => _scenes["condition"] = ConditionScene;

        /// <summary>
        /// The long tour runs for most of a game day without a rest: there the survivor neither tires nor frets nor catches the
        /// infection, so its walks and fights measure the same every time. The scene below is about all of that.
        /// </summary>
        private static void SteadyBody(GameController gc)
        {
            GameSettings set = gc.Session.World.Settings;
            set.SleepNeeded = false;
            set.Nerves = false;
            set.Infection = InfectionMode.Off;
        }

        private IEnumerator ConditionScene(GameController gc)
        {
            GameSession s = gc.Session;
            HudView hud = gc.Ui.Hud;
            PlayerState p = s.Player;
            s.World.Settings.SleepNeeded = s.World.Settings.Nerves = true;
            s.World.Settings.Infection = InfectionMode.Bites;
            RemoveZombies(gc);
            SkipTo(gc, 15.0);
            p.Condition = null;
            p.Vitals.ResetForRespawn();
            p.Vitals.Wounds.Clear();
            yield return Seconds(1f);
            int shown = 0;
            for (int i = 0; i < ConditionIcons.Count; i++) shown += hud.ShownLevel((ConditionIcon)i) > 0 ? 1 : 0;
            Check(shown <= 1, $"A rested, healthy survivor shows no condition icons ({shown})");

            int topped = gc.RocksWalkedOn(200f, out int rocks);
            if (rocks == 0) Line("No rocks, ore or scrap within 200 m, so whether anybody could stand on them is not looked at");
            else Check(topped == 0, $"Nobody can stand on the rocks, ore and scrap within 200 m: {topped} of {rocks} have walkable ground on top");

            // A long day: a little of everything.
            ConditionState c = p.EnsureCondition();
            c.Fatigue = 45f;
            c.Stress = 40f;
            c.Boredom = 50f;
            p.Vitals.Hunger = 35f;
            p.Vitals.Thirst = 30f;
            p.Vitals.Hygiene = 35f;
            p.Vitals.Bladder = 65f;
            yield return Seconds(0.4f);
            Check(hud.ShownLevel(ConditionIcon.Tired) == 1 && hud.ShownLevel(ConditionIcon.Hungry) == 1 && hud.ShownLevel(ConditionIcon.Thirsty) == 1, "Mild icons for fatigue, hunger and thirst");
            yield return Capture("condition_1_mild");

            // A bad one.
            c.Fatigue = 90f;
            c.Stress = 92f;
            c.InfectedHours = 40f;
            c.InfectionTold = InfectionStage.Fever;
            p.Vitals.Hunger = 4f;
            p.Vitals.Thirst = 6f;
            p.Vitals.Bladder = 90f;
            p.Vitals.Hygiene = 3f;
            p.Vitals.Sickness = 60f;
            WoundRules.Inflict(p.Vitals, WoundKind.Deep, "right forearm");
            WoundRules.Inflict(p.Vitals, WoundKind.Bite, "neck");
            for (float t = 0f; t < 0.8f; t += Time.unscaledDeltaTime)
            {
                // Held up while nothing is there to be afraid of.
                c.Panic = 90f;
                p.Vitals.Health = Mathf.Max(p.Vitals.Health, 60f);
                yield return null;
            }
            Check(hud.ShownLevel(ConditionIcon.Bleeding) == 4 && hud.ShownLevel(ConditionIcon.Panic) >= 3 && hud.ShownLevel(ConditionIcon.Infection) == 3, "Grave icons for bleeding, panic and the infection");
            yield return Capture("condition_2_grave_and_panic");
            gc.Ui.OpenInventory();
            yield return Seconds(0.6f);
            yield return Capture("condition_3_inventory");
            gc.Ui.CloseWindow();

            // Well again but tired: a bed for the night.
            p.Vitals.ResetForRespawn();
            p.Vitals.Wounds.Clear();
            p.Vitals.Hunger = p.Vitals.Thirst = 100f;
            c.ClearInfection();
            c.Panic = c.Stress = c.Boredom = 0f;
            c.Fatigue = 78f;
            SkipTo(gc, 22.0);
            Vector3 stand = gc.Player.transform.position;
            Vector3 at = FreeSpotNear(gc, stand, 4f);
            Structure bed = StructureFactory.Create(s.World, s.Content.Building("bed"), at.ToSim(), 0f, StructureState.Complete);
            StructureFactory.InitializeComponents(s.World, s.Content, bed);
            s.World.AddStructure(bed);
            StandAndLook(gc, at + new Vector3(1.4f, 0f, 0f), at);
            yield return Seconds(1f);
            StructureView view = gc.Sync.StructureViewOf(bed.Id);
            Check(view != null && view.Prompt(gc).Contains("rest or sleep"), $"The bed offers to rest or sleep: \"{view?.Prompt(gc)}\"");
            gc.OpenSleep(s.SpotOn(bed));
            yield return Seconds(0.5f);
            yield return Capture("condition_4_sleep_window");
            double from = s.World.Clock.GameHours;
            float tired = c.Fatigue;
            OpResult r = gc.StartSleep(s.SpotOn(bed), 7);
            Check(r.Ok && gc.Sleeping, $"The survivor falls asleep ({r.Message})");
            for (float end = Time.realtimeSinceStartup + P(6f); !gc.Player.OnBed && Time.realtimeSinceStartup < end;) yield return null;
            yield return Capture("condition_5_going_to_bed");
            for (float end = Time.realtimeSinceStartup + P(6f); !gc.Sync.BodiesAway && Time.realtimeSinceStartup < end;) yield return null;
            bool lies = LiesOn(gc, gc.Player.Rig, bed.Position, Berths.Of(s.Content.Building(bed.DefId), null), out string how);
            Check(gc.Player.LiesInBed && lies, "The survivor lies in bed when it is dark: " + how);
            yield return Seconds(1f);
            yield return Capture("condition_5_asleep");
            for (float end = Time.realtimeSinceStartup + P(90f); gc.Sleeping && Time.realtimeSinceStartup < end;) yield return null;
            double slept = s.World.Clock.GameHours - from;
            Check(!gc.Sleeping && slept > 6.0 && c.Fatigue < tired - 30f, $"Slept {slept:0.0} h in {gc.LastSleepSeconds:0.0} s, fatigue {tired:0} -> {c.Fatigue:0}");
            Check(!gc.Sync.BodiesAway && !(gc.Ui.CurrentWindow is SleepOverlay), "Awake: the bodies are back and the dark is gone");
            yield return Seconds(0.5f);
            yield return Capture("condition_6_getting_up");
            for (float end = Time.realtimeSinceStartup + P(8f); gc.Player.Abed && Time.realtimeSinceStartup < end;) yield return null;
            Check(!gc.Player.Abed && gc.GameplayInputActive, "On their feet beside the bed again");
            yield return Seconds(0.4f);
            yield return Capture("condition_6_awake");

            // Danger in the night.
            c.Fatigue = 80f;
            SkipTo(gc, 23.0);
            p.Vitals.Warmth = 90f;
            RemoveZombies(gc);
            r = gc.StartSleep(s.SpotOn(bed), 8);
            Check(r.Ok, $"Back to bed ({r.Message})");
            if (r.Ok)
            {
                Vector3 far = Ground(gc, gc.Player.transform.position + new Vector3(42f, 0f, 0f));
                ZombieState z = s.Zombies.Spawn(far.ToSim(), "wanderer", DeterministicRandom.Derive(1, "tour:condition"));
                z.Mode = ZombieMode.Chase;
                z.LastKnownTarget = p.Position;
                z.TimeSinceSeen = 0f;
                for (float end = Time.realtimeSinceStartup + P(20f); gc.Sleeping && Time.realtimeSinceStartup < end;) yield return null;
                float near = z.IsDead ? 999f : Vec3.Distance(z.Position, p.Position);
                Check(!gc.Sleeping && near > 4f, $"An infected on the hunt wakes the survivor while it is still {near:0} m away");
                if (gc.Sleeping) s.WakeUp("", false);
                yield return Seconds(0.5f);
                RemoveZombies(gc);
            }

            // Off the height of two storeys.
            p.Vitals.ResetForRespawn();
            p.Vitals.Wounds.Clear();
            Vector3 ground = Ground(gc, FreeSpotNear(gc, gc.Player.transform.position, 8f));
            gc.Player.Teleport(ground);
            for (float end = Time.realtimeSinceStartup + P(4f); !gc.Player.IsGrounded && Time.realtimeSinceStartup < end;) yield return null;
            yield return Seconds(0.3f);
            GameObject ledge = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ledge.transform.position = ground + new Vector3(0f, 6f, 0f);
            ledge.transform.localScale = new Vector3(2f, 0.4f, 2f);
            gc.Player.Teleport(ground + new Vector3(0f, 6.4f, 0f));
            for (float end = Time.realtimeSinceStartup + P(4f); !gc.Player.IsGrounded && Time.realtimeSinceStartup < end;) yield return null;
            yield return Seconds(0.4f);
            float health = p.Vitals.Health = p.Vitals.MaxHealth;
            Destroy(ledge);
            yield return Seconds(2.2f);
            Check(p.Vitals.Health < health - 20f && !p.Vitals.IsDead, $"A fall of six metres hurts: health {health:0} -> {p.Vitals.Health:0}, {WoundRules.Status(p.Vitals)}");
            yield return Capture("condition_7_after_a_fall");
            p.Vitals.ResetForRespawn();
            p.Vitals.Wounds.Clear();
            s.World.RemoveStructure(bed.Id);
            yield return SurvivorLies(gc);
            yield return SleeperShots(gc);
        }
    }
}
