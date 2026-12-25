using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Afterfall.Domain.World;
using Afterfall.Persistence;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>
    /// The balance of a new life, measured with <see cref="SurvivalBot"/>. The short lives run with every suite; the long
    /// matrix is run by hand before and after a change to needs, loot, weather or the infected (docs/TESTING.md) and prints
    /// a table to compare. The bot never tires of being careful, so it lives longer than most people would. Last measured
    /// in the valley: in Exploration all five live through the week; in Survival two of five die late in it, one of a bite and
    /// one of hunger; in Hardcore all five die, half of them by day 4. The bands are wide on purpose and catch a game that
    /// became impossible or trivial.
    /// </summary>
    public class BalanceTests
    {
        private const int DiaryLines = 14;
        private static readonly int[] Seeds = { 101, 202, 303, 404, 505 };

        private static GameSession World(int seed, DifficultyPreset preset, bool coast)
        {
            GameSettings settings = GameSettings.FromPreset(preset);
            if (coast)
            {
                settings.WorldVersion = 3;
                settings.BasinContent = GameSettings.HillsideContent;
            }
            return NewGameFactory.Create(TestSupport.Content, seed, settings);
        }

        private static SurvivalBot.Life Live(int seed, DifficultyPreset preset, double days, bool coast = false)
        {
            GameSession s = World(seed, preset, coast);
            using (var bot = new SurvivalBot(s))
            {
                SurvivalBot.Life life = bot.Live(days);
                CollectionAssert.IsEmpty(SaveValidator.Validate(s.World), $"the world of seed {seed} after {life.Days:0.0} days");
                return life;
            }
        }

        private static void Row(StringBuilder table, string world, DifficultyPreset preset, int seed, SurvivalBot.Life l)
        {
            table.AppendLine($"{world,-7} {preset,-12} {seed,8}  {l.Days,5:0.00}  {(l.Alive ? "alive" : l.Cause),-24} {l.Kills,5} {l.Hits,5} {l.Searched,8} {l.Meals,5} {l.Drinks,6} {l.Dressed,7}  " +
                $"{l.LowestFood,4:0} {l.LowestWater,5:0} {l.LowestWarmth,6:0} {l.LowestHealth,6:0}  {l.FoodDays,9:0.0} {l.WaterDays,10:0.0}  {l.SecondsPerDay,7:0.0}");
            // The last moments say more than the cause.
            if (!l.Alive) foreach (string line in l.Diary.Skip(Math.Max(0, l.Diary.Count - DiaryLines))) table.AppendLine("            " + line);
        }

        private static StringBuilder Table() => new StringBuilder("world   preset           seed   days  end                      kills  hits searched meals drinks dressed  " +
            "low: food water warmth health  food days water days  s / day\n");

        private static void Print(StringBuilder table)
        {
            TestContext.WriteLine(table.ToString());
            Console.WriteLine(table.ToString());
        }

        [Test]
        public void ANewLife_LastsThroughTheFirstNight()
        {
            SurvivalBot.Life life = Live(101, DifficultyPreset.Survival, 1.5);
            StringBuilder table = Table();
            Row(table, "valley", DifficultyPreset.Survival, 101, life);
            Print(table);
            Assert.Greater(life.Searched, 5, "it finds things to search near the start");
            Assert.Greater(life.Meals + life.Drinks, 1, "and something to live on");
            Assert.Greater(life.Days, 0.75, life.Cause);
        }

        [Test]
        public void TheSameSeed_LivesTheSameLife()
        {
            Assert.AreEqual(Live(202, DifficultyPreset.Hardcore, 0.35).Story, Live(202, DifficultyPreset.Hardcore, 0.35).Story);
        }

        [Test, Explicit("Fifteen lives of a week in the valley and two on the coast: minutes. Compare the table before and after a change of balance.")]
        public void TheLongMatrix()
        {
            StringBuilder table = Table();
            var lives = new Dictionary<DifficultyPreset, List<SurvivalBot.Life>>();
            foreach (DifficultyPreset preset in new[] { DifficultyPreset.Exploration, DifficultyPreset.Survival, DifficultyPreset.Hardcore })
            {
                lives[preset] = new List<SurvivalBot.Life>();
                foreach (int seed in Seeds)
                {
                    SurvivalBot.Life life = Live(seed, preset, 7);
                    lives[preset].Add(life);
                    Row(table, "valley", preset, seed, life);
                }
            }
            var coast = new List<SurvivalBot.Life>();
            foreach (int seed in Seeds.Take(2))
            {
                SurvivalBot.Life life = Live(seed, DifficultyPreset.Survival, 3, coast: true);
                coast.Add(life);
                Row(table, "coast", DifficultyPreset.Survival, seed, life);
            }
            double Median(IEnumerable<SurvivalBot.Life> of) => of.Select(l => l.Days).OrderBy(d => d).ElementAt(of.Count() / 2);
            double Of(DifficultyPreset p) => Median(lives[p]);
            table.AppendLine($"median days: Exploration {Of(DifficultyPreset.Exploration):0.0}, Survival {Of(DifficultyPreset.Survival):0.0}, Hardcore {Of(DifficultyPreset.Hardcore):0.0}");
            Print(table);
            double easy = Of(DifficultyPreset.Exploration), normal = Of(DifficultyPreset.Survival), hard = Of(DifficultyPreset.Hardcore);
            Assert.GreaterOrEqual(lives[DifficultyPreset.Exploration].Count(l => l.Alive), 3, "most Exploration lives reach day 7");
            Assert.GreaterOrEqual(normal, 1.5, "a Survival life lasts more than a night");
            Assert.That(lives[DifficultyPreset.Survival].Count(l => !l.Alive), Is.InRange(1, 4), "and is not safe for a week, even for the careful");
            Assert.That(hard, Is.InRange(0.25, 5.0), "a Hardcore life is short, but not over at once");
            Assert.LessOrEqual(lives[DifficultyPreset.Hardcore].Count(l => l.Alive), 1, "and hardly anybody sees the end of the week");
            Assert.LessOrEqual(hard, normal, "Hardcore is no easier than Survival");
            Assert.LessOrEqual(normal, easy, "and Survival no easier than Exploration");
            Assert.IsTrue(coast.All(l => l.Days >= 0.75 && l.Searched >= 2), "a life on the coast lasts through the first night and finds things to search");
        }
    }
}
