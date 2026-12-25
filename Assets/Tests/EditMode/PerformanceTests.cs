using System;
using System.Diagnostics;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.World;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>
    /// Coarse simulation budget check: a busy settlement (40 machines, generators, infected)
    /// must simulate far faster than real time. Thresholds are generous so the test is stable
    /// on slow CI machines; the measured numbers are printed for the progress log.
    /// </summary>
    public class PerformanceTests
    {
        [Test]
        public void BusySettlement_SimulatesWellWithinFrameBudget()
        {
            GameSession s = TestSupport.NewSession(4242);
            s.World.Tech.Unlocked.Add("metalworking");
            s.World.Tech.Unlocked.Add("electricity");
            Vec3 c = s.Player.Position;
            for (int i = 0; i < 40; i++)
            {
                var pos = new Vec3(c.X + (i % 10) * 3f, c.Y, c.Z + (i / 10) * 3f + 6f);
                bool electric = i % 2 == 0;
                Structure st = TestSupport.Build(s.World, electric ? "workshop" : "furnace", pos);
                st.Machine.RecipeId = electric ? "gears" : "smelt_scrap";
                st.Machine.Input.AddUpTo(electric ? "iron_ingot" : "scrap_metal", 90);
                st.Machine.Fuel?.AddUpTo("charcoal", 30);
                if (i % 8 == 0)
                {
                    Structure g = TestSupport.Build(s.World, "generator", new Vec3(pos.X, pos.Y, pos.Z - 1.5f));
                    g.Generator.Fuel.AddUpTo("fuel_can", 5);
                }
            }
            s.World.Clock.Advance(s.World.Clock.DayLengthSeconds * 0.6); // night: larger infected population

            const double seconds = 120;
            const double frame = 1.0 / 60.0;
            var sw = Stopwatch.StartNew();
            int frames = 0;
            for (double t = 0; t < seconds; t += frame)
            {
                s.Update(frame);
                frames++;
            }
            sw.Stop();
            double perFrame = sw.Elapsed.TotalMilliseconds / frames;
            string report = $"{frames} frames, {perFrame:0.0000} ms/frame, structures={s.World.Structures.Count}, infected={s.Zombies.AliveCount}";
            foreach (TickScheduler.Entry e in s.Scheduler.Entries) report += $"\n  {e.System.Name}: avg {e.AverageTickMs:0.0000} ms, max {e.MaxTickMs:0.000} ms";
            TestContext.WriteLine(report);
            Console.WriteLine(report);
            Assert.Less(perFrame, 2.0, "simulation must stay far below a 16.7 ms frame");
        }

        [Test]
        public void CraftingList_CostsNextToNothingWhileNothingChanges()
        {
            GameSession s = TestSupport.NewSession(4243);
            Vec3 c = s.Player.Position;
            for (int i = 0; i < 12; i++)
            {
                Structure crate = TestSupport.Build(s.World, "storage_crate", new Vec3(c.X + (i % 4) - 2f, c.Y, c.Z + i / 4 + 1f));
                foreach (string item in new[] { "wood", "stone", "scrap_metal", "nails", "cloth" }) crate.Storage.TryAdd(item, 20);
            }
            TestSupport.Build(s.World, "workbench", new Vec3(c.X + 3f, c.Y, c.Z));
            foreach (string item in new[] { "wood", "stone", "planks", "nails", "rope", "cloth" }) s.Player.Inventory.TryAdd(item, 5);
            var shown = new System.Collections.Generic.List<RecipeEntry>();
            s.RecipeBook.Refresh();
            s.RecipeBook.Select("", null, "", false, false, shown);
            for (int i = 0; i < 3; i++) s.CheckRecipe(shown[i].Recipe.Id); // warm

            // What the window did before: every recipe checked against the whole surroundings, ten times a second.
            var sw = Stopwatch.StartNew();
            foreach (RecipeEntry e in s.RecipeBook.All) s.CheckRecipe(e.Recipe.Id);
            double before = sw.Elapsed.TotalMilliseconds;

            // A window open for a minute, refreshed ten times a second, with something new in the backpack every five seconds.
            double idle = 0;
            int idles = 0;
            var changes = new System.Collections.Generic.List<double>();
            for (int i = 0; i < 600; i++)
            {
                s.World.Clock.Advance(0.1);
                bool fresh = i % 50 == 0;
                if (fresh) s.Player.Inventory.TryAdd("nails", 1);
                sw.Restart();
                if (s.RecipeBook.Refresh()) s.RecipeBook.Select("", null, "", false, false, shown);
                if (fresh) changes.Add(sw.Elapsed.TotalMilliseconds);
                else
                {
                    idle += sw.Elapsed.TotalMilliseconds;
                    idles++;
                }
            }
            changes.Sort(); // the middle one: a busy machine makes a few of them slow
            string report = $"crafting list of {s.RecipeBook.All.Count}: every recipe on its own {before:0.00} ms; list when something changed {changes[changes.Count / 2]:0.000} ms; otherwise {idle / idles:0.00000} ms";
            TestContext.WriteLine(report);
            Console.WriteLine(report);
            Assert.Less(idle / idles, 0.1, "an open crafting list must not cost a frame anything");
            Assert.Less(idle / idles, before / 20.0, "the list must not be checked again while nothing changes");
        }
    }
}
