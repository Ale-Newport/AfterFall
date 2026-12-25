using System;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Domain.Audio;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.Weather;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests.EditMode
{
    /// <summary>The stations: what they send follows from the time and the state of the coast, and they go quiet as it falls.</summary>
    public sealed class RadioProgrammeTests
    {
        private static RadioScene Old(double now, float hour = 12f) => new RadioScene { Seed = 77, Now = now, Hour = hour };

        [Test]
        public void AProgrammeIsWhereItWouldHaveBeen()
        {
            for (int station = 0; station < RadioStations.All.Length; station++)
                for (double now = 0; now < 2000; now += 7.3)
                {
                    RadioItem a = RadioStations.Playing(station, Old(now, 20f)), b = RadioStations.Playing(station, Old(now, 20f));
                    Assert.AreEqual(a.Clip, b.Clip);
                    Assert.AreEqual(a.Into, b.Into);
                    if (a.Clip.Length == 0) continue;
                    SoundRecipe r = SoundCatalogue.Find(a.Clip);
                    Assert.IsNotNull(r, a.Clip);
                    Assert.AreEqual(r.Seconds, a.Length, 0.02f, a.Clip);
                    Assert.That(a.Into, Is.GreaterThanOrEqualTo(0f).And.LessThan(a.Length));
                }
        }

        [Test]
        public void ItRunsOnWithoutAJumpInTheMiddleOfAPiece()
        {
            for (int station = 0; station < RadioStations.All.Length; station++)
            {
                RadioItem last = RadioStations.Playing(station, Old(0, 20f));
                for (double now = 0.25; now < 1500; now += 0.25)
                {
                    RadioItem next = RadioStations.Playing(station, Old(now, 20f));
                    if (next.Clip == last.Clip && next.Clip.Length > 0) Assert.AreEqual(last.Into + 0.25f, next.Into, 0.01f, next.Clip);
                    else if (last.Clip.Length > 0) Assert.GreaterOrEqual(last.Into, last.Length - 0.3f, last.Clip + " was cut off");
                    last = next;
                }
            }
        }

        [Test]
        public void EveryLineFitsItsPlace()
        {
            foreach (string line in RadioStations.EveryLine()) Assert.Less(Speech.Seconds(line) + 0.4f, RadioStations.LineEvery, line);
            foreach (WeatherKind now in Enum.GetValues(typeof(WeatherKind)))
                foreach (WeatherKind next in Enum.GetValues(typeof(WeatherKind)))
                    Assert.Less(Speech.Seconds(RadioStations.WeatherLine(new WeatherForecast { Now = now, NextKind = next, NextInHours = 23, ColdSnapInHours = 21, StormInHours = -1 })), 22f);
        }

        [Test]
        public void AllSongsComeRoundBeforeOneIsPlayedAgain()
        {
            var heard = new List<string>();
            for (int block = 0; block < RadioStations.Songs; block++)
                heard.Add(RadioStations.Playing(RadioStations.Music, new RadioScene { Seed = 5, Now = (block + 0.5) * RadioStations.Block, Hour = 9f, Peace = true }).Clip);
            Assert.AreEqual(RadioStations.Songs, heard.Distinct().Count());
            foreach (string clip in heard) StringAssert.StartsWith("song_", clip);
        }

        [Test]
        public void InAnOldWorldOnlyMachinesAndOneVoiceAreLeft()
        {
            Assert.IsTrue(RadioStations.OnAir(RadioStations.Emergency, Old(100), out bool staffed));
            Assert.IsFalse(staffed);
            Assert.IsTrue(RadioStations.OnAir(RadioStations.Music, Old(100), out staffed));
            Assert.IsFalse(staffed);
            Assert.IsFalse(RadioStations.OnAir(RadioStations.Talk, Old(100), out _));
            Assert.IsFalse(RadioStations.OnAir(RadioStations.Free, Old(100, 12f), out _));
            Assert.IsTrue(RadioStations.OnAir(RadioStations.Free, Old(100, 21f), out _));
            Assert.AreEqual(RadioContent.Static, RadioStations.Playing(RadioStations.Talk, Old(100)).Content);
        }

        [Test]
        public void TheStationsGoQuietOneByOneAndAVoiceComesBack()
        {
            GameSession s = OutbreakSession();
            OutbreakTimeline t = s.Outbreak;
            RadioScene At(double hours, float hour = 12f) => new RadioScene { Seed = s.World.Seed, Now = t.TimeOf(hours), Hour = hour, Timeline = t };
            for (int station = 0; station < 3; station++) Assert.IsTrue(RadioStations.OnAir(station, At(1), out bool staffed) && staffed, RadioStations.All[station].Name);
            Assert.IsFalse(RadioStations.OnAir(RadioStations.Free, At(1, 21f), out _));

            double hill = t.Find("crownhill").FallsAt, port = t.Find("kesselmouth").FallsAt, city = t.Find("northbridge").FallsAt;
            Assert.IsTrue(RadioStations.OnAir(RadioStations.Music, At(hill - 1), out bool desk));
            Assert.IsFalse(desk, "the presenter has left, the machine plays on");
            Assert.IsFalse(RadioStations.OnAir(RadioStations.Music, At(t.Find("crownhill").DarkAt + 1), out _), "no mains, no music");
            Assert.IsFalse(RadioStations.OnAir(RadioStations.Talk, At(port + 1), out _));
            Assert.IsTrue(RadioStations.OnAir(RadioStations.Emergency, At(city + 20), out _));
            Assert.IsFalse(RadioStations.OnAir(RadioStations.Emergency, At(city + 200), out _));
            Assert.IsTrue(RadioStations.OnAir(RadioStations.Free, At(city + 200, 21f), out _));
            Assert.IsFalse(RadioStations.OnAir(RadioStations.Free, At(city + 200, 14f), out _));
        }

        [Test]
        public void TheAnnouncerReadsTheBulletinThatWasIssued()
        {
            GameSession s = OutbreakSession();
            OutbreakTimeline t = s.Outbreak;
            long block = (long)Math.Floor(t.TimeOf(10) / RadioStations.Block) + 1;
            var scene = new RadioScene { Seed = s.World.Seed, Now = block * RadioStations.Block + 5.0, Hour = 12f, Timeline = t };
            RadioItem item = RadioStations.Playing(RadioStations.Emergency, scene);
            Assert.AreEqual(RadioContent.Speech, item.Content);
            Assert.AreEqual(Bulletins.Read(t, s.World.Seed, Bulletins.Latest(t, block * RadioStations.Block, false), false).Text, item.Text);
        }

        private static GameSession OutbreakSession() => OutbreakTests.Start(OutbreakMode.FirstDays);
    }
}
