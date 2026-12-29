using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Audio;
using Afterfall.Domain.World;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests.EditMode
{
    /// <summary>Steps, voices of the infected, the mix, engines, ambience and the music of danger.</summary>
    public sealed class SoundRulesTests
    {
        // ------------------------------------------------------------------ steps

        [Test]
        public void EveryGroundHasItsOwnFiveSteps()
        {
            var clips = new HashSet<string>();
            foreach (Ground g in Enum.GetValues(typeof(Ground)))
                for (int t = 0; t < FootstepRules.Takes; t++)
                {
                    string clip = FootstepRules.Clip(g, t);
                    Assert.IsNotNull(SoundCatalogue.Find(clip), clip);
                    clips.Add(clip);
                }
            Assert.AreEqual(Enum.GetValues(typeof(Ground)).Length * FootstepRules.Takes, clips.Count);
        }

        [Test]
        public void TheSameStepNeverSoundsTwiceInARow()
        {
            int last = -1;
            for (int i = 0; i < 200; i++)
            {
                int next = FootstepRules.NextTake(last, i * 0.37f % 1f);
                Assert.AreNotEqual(last, next);
                Assert.That(next, Is.InRange(0, FootstepRules.Takes - 1));
                last = next;
            }
        }

        [Test]
        public void CrouchingIsQuieterThanWalkingAndRunningLouder()
        {
            float crouch = FootstepRules.Volume(true, false, false, 0f), slow = FootstepRules.Volume(false, false, true, 0f), walk = FootstepRules.Volume(false, false, false, 0f),
                run = FootstepRules.Volume(false, true, false, 0f);
            Assert.Less(crouch, slow);
            Assert.Less(slow, walk);
            Assert.Less(walk, run);
            Assert.AreEqual(0f, FootstepRules.GearChance(0.2f));
            Assert.Greater(FootstepRules.GearChance(1f), 0.9f);
        }

        [Test]
        public void WetEarthIsMudAndSnowCoversEverything()
        {
            Assert.AreEqual(Ground.Dirt, FootstepRules.OfTerrain(2, false, 0f, 0f));
            Assert.AreEqual(Ground.Mud, FootstepRules.OfTerrain(2, false, 0.8f, 0f));
            Assert.AreEqual(Ground.Snow, FootstepRules.OfTerrain(5, false, 0f, 0.9f));
            Assert.AreEqual(Ground.Asphalt, FootstepRules.OfTerrain(5, false, 0.8f, 0f));
            Assert.AreEqual(Ground.Tile, FootstepRules.OfFinish("tiles"));
            Assert.AreEqual(Ground.Wood, FootstepRules.OfFinish("planks"));
        }

        // ------------------------------------------------------------------ the infected

        [Test]
        public void WhatOneOfThemDoesIsHeardInItsVoice()
        {
            foreach (InfectedMood mood in Enum.GetValues(typeof(InfectedMood)))
                for (int own = 0; own < 12; own++)
                    for (float c = 0f; c < 1f; c += 0.05f)
                    {
                        string clip = InfectedVoiceRules.Clip(mood, own % 2 == 0, own, c);
                        if (mood == InfectedMood.Silent) Assert.IsNull(clip);
                        else Assert.IsNotNull(SoundCatalogue.Find(clip), clip);
                    }
            StringAssert.StartsWith("infected_scream", InfectedVoiceRules.Clip(InfectedMood.Chasing, true, 1, 0.3f));
            StringAssert.StartsWith("infected_snarl", InfectedVoiceRules.Clip(InfectedMood.Breaching, false, 1, 0.3f));
            Assert.Less(InfectedVoiceRules.Pause(InfectedMood.Chasing).Max, InfectedVoiceRules.Pause(InfectedMood.Idle).Min);
        }

        [Test]
        public void AtAWindowTheyBreakInAsTheyDoAtADoor()
        {
            var z = new ZombieState { Mode = ZombieMode.Chase };
            Assert.AreEqual(InfectedMood.Chasing, InfectedVoiceRules.Mood(z));
            z.AtWindow = "house:0:3";
            Assert.IsTrue(InfectedVoiceRules.BreaksIn(z));
            Assert.AreEqual(InfectedMood.Breaching, InfectedVoiceRules.Mood(z));
            z.Climb = 0.5f;
            Assert.AreEqual(InfectedMood.Breaching, InfectedVoiceRules.Mood(z), "and while it climbs in");
            z.LeaveWindow();
            z.BreachTarget = new EntityId(7);
            Assert.AreEqual(InfectedMood.Breaching, InfectedVoiceRules.Mood(z));
            z.Down = 1f;
            Assert.AreEqual(InfectedMood.Idle, InfectedVoiceRules.Mood(z), "one that was felled beats at nothing");
            z.Down = 0f;
            z.Stagger = 0.4f;
            Assert.AreEqual(InfectedMood.Silent, InfectedVoiceRules.Mood(z));
        }

        [Test]
        public void OneThatCrawls_DragsItselfAndIsHeardFromTheGround()
        {
            GameSession s = TestSupport.NewSession(9351);
            s.Threats.SpawningEnabled = false;
            Vec3 at = s.Player.Position + new Vec3(20f, 0f, 0f);
            ZombieState walker = s.Zombies.Spawn(at, "wanderer", new DeterministicRandom(1)), crawler = s.Zombies.Spawn(at, "wanderer", new DeterministicRandom(2));
            s.Zombies.Become(crawler, InfectedKinds.Crawler);
            Assert.IsFalse(crawler.IsDown, "it is not knocked down, it is what it is");
            foreach (bool left in new[] { true, false })
            {
                Assert.IsTrue(InfectedVoiceRules.Drags(s.Zombies.LiesLow(crawler), left, false), "it has no foot to step with");
                Assert.AreEqual(left, InfectedVoiceRules.Drags(s.Zombies.LiesLow(walker), left, false), "one foot steps, the other is dragged");
                Assert.IsFalse(InfectedVoiceRules.Drags(false, left, true), "a runner in full chase drags neither");
            }
            Assert.Less(InfectedVoiceRules.MouthHeight(s.Zombies.LiesLow(crawler)), 0.6f);
            Assert.Greater(InfectedVoiceRules.MouthHeight(s.Zombies.LiesLow(walker)), 1.4f);
        }

        [Test]
        public void WhoIsAfterSomebodyElse_IsNotSaidToBeAfterTheSurvivor()
        {
            var z = new ZombieState { Mode = ZombieMode.Chase };
            Assert.IsTrue(StealthRules.HuntsAnother(z));
            StringAssert.DoesNotContain("you", InfectedVoiceRules.Caption(InfectedMood.Chasing, false, true));
            StringAssert.Contains("you", InfectedVoiceRules.Caption(InfectedMood.Chasing, false));
            Assert.AreEqual(CaptionRank.News, InfectedVoiceRules.Rank(InfectedMood.Chasing, true));
            Assert.AreEqual(CaptionRank.Threat, InfectedVoiceRules.Rank(InfectedMood.Chasing));
            Assert.AreEqual(CaptionRank.Threat, InfectedVoiceRules.Rank(InfectedMood.Breaching));
            Assert.AreEqual(CaptionRank.Background, InfectedVoiceRules.Rank(InfectedMood.Idle));
            Assert.IsFalse(InfectedVoiceRules.StrikesAnother(z), "without another target a blow is meant for the survivor");
            z.WindUpPrey = 4;
            Assert.IsTrue(InfectedVoiceRules.StrikesAnother(z));
            z.WindUpPrey = -1;
            z.WindUpTarget = new EntityId(9);
            Assert.IsTrue(InfectedVoiceRules.StrikesAnother(z));
        }

        [Test]
        public void CaptionsSayHowNearWithoutPromisingMetres()
        {
            Assert.AreEqual("very close", InfectedVoiceRules.Distance(3f));
            Assert.AreEqual("close", InfectedVoiceRules.Distance(12f));
            Assert.AreEqual("nearby", InfectedVoiceRules.Distance(30f));
            Assert.AreEqual("far off", InfectedVoiceRules.Distance(55f));
            Assert.AreEqual(0f, InfectedVoiceRules.Murmur(12));
            Assert.Greater(InfectedVoiceRules.Murmur(40), InfectedVoiceRules.Murmur(14));
            Assert.AreEqual(0f, InfectedVoiceRules.Answer(50f));
        }

        // ------------------------------------------------------------------ the mix

        [Test]
        public void NothingSoundsPastTheMix()
        {
            // An AudioSource made elsewhere would miss the sliders, the walls and the limit on voices (docs/AUDIO.md).
            var makers = Directory.GetFiles(TestSupport.ScriptsDirectory(), "*.cs", SearchOption.AllDirectories)
                .Where(f => Regex.IsMatch(File.ReadAllText(f), @"AddComponent<AudioSource>|typeof\(AudioSource\)|PlayClipAtPoint")).Select(Path.GetFileName).ToList();
            CollectionAssert.AreEqual(new[] { "SoundVoice.cs" }, makers);
        }

        [Test]
        public void AnImportantSoundTakesTheVoiceOfALesserOneAndNeverTheOtherWay()
        {
            var v = new VoicePick.Voice[3];
            for (int i = 0; i < 3; i++) v[i] = new VoicePick.Voice { Playing = true, Priority = 60, Since = i, Audible = 0.5f };
            Assert.AreEqual(-1, VoicePick.Choose(v, 20), "a step must not cut off a scream");
            Assert.AreEqual(0, VoicePick.Choose(v, 60), "of equals the oldest");
            v[2].Audible = 0.05f;
            Assert.AreEqual(2, VoicePick.Choose(v, 60), "of equals the one hardly heard");
            v[1].Priority = 15;
            Assert.AreEqual(1, VoicePick.Choose(v, 90));
            v[0].Playing = false;
            Assert.AreEqual(0, VoicePick.Choose(v, 5));
        }

        [Test]
        public void AShotPushesTheBackgroundDownForAMoment()
        {
            var mix = new MixRules();
            mix.Tick(0.1f, false);
            Assert.AreEqual(1f, mix.Ducking(SoundBus.Ambience), 1e-4f);
            mix.Shot();
            Assert.AreEqual(MixRules.Gain(-6f), mix.Ducking(SoundBus.Ambience), 0.01f);
            Assert.AreEqual(1f, mix.Ducking(SoundBus.Interface));
            Assert.AreEqual(1f, mix.Ducking(SoundBus.Effects), 1e-4f, "the shot itself is not lowered");
            for (int i = 0; i < 10; i++) mix.Tick(0.05f, false);
            Assert.AreEqual(1f, mix.Ducking(SoundBus.Ambience), 1e-3f);
            Assert.IsTrue(mix.Blast(6f));
            Assert.IsFalse(mix.Blast(40f));
            Assert.Less(mix.Ducking(SoundBus.Ambience), 0.3f);
        }

        [Test]
        public void SoundFallsWithDistanceAndEndsAtItsReach()
        {
            float last = 2f;
            for (float d = 0f; d <= 60f; d += 0.5f)
            {
                float g = MixRules.Distance(d, 2.7f, 60f);
                Assert.LessOrEqual(g, last + 1e-5f);
                last = g;
            }
            Assert.AreEqual(1f, MixRules.Distance(1f, 2.7f, 60f));
            Assert.AreEqual(0.5f, MixRules.Distance(5.4f, 2.7f, 60f), 0.01f);
            Assert.AreEqual(0f, MixRules.Distance(60f, 2.7f, 60f));
        }

        [TestCase("door_bang", 60f, 100f)]
        [TestCase("player_hurt", 30f, 1000f)]
        [TestCase("player_hurt_f", 30f, 1000f)]
        [TestCase("wood_break", 40f, 300f)]
        [TestCase("glass_tap", 40f, 60f)]
        [TestCase("impact_wood", 30f, 60f)]
        [TestCase("glass_break", 50f, 65f)]
        [TestCase("body_hiss", 30f, 90f)]
        [TestCase("body_burst", 60f, 90f)]
        [TestCase("loop_alarm_clock", 50f, 300f)]
        [TestCase("loop_car_alarm", 130f, 600f)]
        public void WhatIsToldInACaption_CarriesExactlyAsFarAsItIsHeard(string clip, float heard, float silent)
        {
            float reach = SoundCatalogue.Find(clip).Reach;
            foreach (float metres in new[] { 0f, heard, reach, silent })
                Assert.AreEqual(MixRules.Distance(metres, MixRules.Near(reach), reach) > 0f, SoundCatalogue.Carries(clip, metres), $"{clip} at {metres} m");
            Assert.IsTrue(SoundCatalogue.Carries(clip, heard));
            Assert.IsFalse(SoundCatalogue.Carries(clip, silent));
        }

        [Test]
        public void AWallTakesTheHighsAndTheEarFollowsSmoothly()
        {
            Assert.AreEqual(Occlusion.WallHz, Occlusion.Cutoff(1f), 1f);
            Assert.AreEqual(Occlusion.OpenHz, Occlusion.Cutoff(0f), 1f);
            Assert.AreEqual(MixRules.Gain(-8f), Occlusion.Gain(1f), 1e-3f);
            float now = 0f;
            for (int i = 0; i < 60; i++) now = Occlusion.Follow(now, 1f, 1f / 60f);
            Assert.Greater(now, 0.99f);
            Assert.Less(Occlusion.Follow(0f, 1f, 1f / 60f), 0.2f);
            Assert.Less(Occlusion.Air(120f), Occlusion.Air(20f));
        }

        [Test]
        public void AHallRingsLongerThanABedroomAndTilesLongerThanPlanks()
        {
            Acoustics bed = RoomAcoustics.Room(4f, 4f, 2.6f, "planks"), bath = RoomAcoustics.Room(4f, 4f, 2.6f, "tiles", false), hall = RoomAcoustics.Room(30f, 40f, 9f, "concrete", false);
            Assert.Less(bed.Decay, 0.6f);
            Assert.Greater(bath.Decay, bed.Decay * 1.5f);
            Assert.Greater(hall.Decay, bath.Decay);
            Assert.Greater(hall.First, bed.First);
            Assert.Greater(RoomAcoustics.Street(1f).Decay, RoomAcoustics.Street(0f).Decay);
            Assert.Greater(RoomAcoustics.Street(1f).Level, RoomAcoustics.Open.Level);
        }

        // ------------------------------------------------------------------ engines and tyres

        [Test]
        public void AnEngineRevsUpWithoutASoundBeingCut()
        {
            EngineMix before = EngineSoundRules.Mix(700f, 1f);
            float lastPitch = 0f;
            for (float rpm = 700f; rpm < 6500f; rpm += 10f)
            {
                EngineMix m = EngineSoundRules.Mix(rpm, 1f);
                Assert.AreEqual(0, m.First % 2);
                Assert.AreEqual(1, m.Second % 2);
                // A pair changes its loop only while it is silent.
                if (m.First != before.First) Assert.Less(Math.Max(m.FirstVolume, before.FirstVolume), 0.06f, $"at {rpm}");
                if (m.Second != before.Second) Assert.Less(Math.Max(m.SecondVolume, before.SecondVolume), 0.06f, $"at {rpm}");
                Assert.AreEqual(1f, m.FirstVolume * m.FirstVolume + m.SecondVolume * m.SecondVolume, 0.01f);
                float pitch = m.FirstPitch * SoundCatalogue.EngineSpeeds[m.First];
                Assert.GreaterOrEqual(pitch, lastPitch - 0.01f);
                Assert.AreEqual(pitch, m.SecondPitch * SoundCatalogue.EngineSpeeds[m.Second], 0.5f);
                if (m.FirstVolume > 0.3f) Assert.Less(m.FirstPitch, 2.3f);
                lastPitch = pitch;
                before = m;
            }
            foreach (string kind in SoundCatalogue.EngineKinds)
                for (int i = 0; i < 4; i++)
                {
                    Assert.IsNotNull(SoundCatalogue.Find(SoundCatalogue.EngineLoop(kind, i, true)));
                    Assert.IsNotNull(SoundCatalogue.Find(SoundCatalogue.EngineLoop(kind, i, false)));
                }
        }

        [Test]
        public void TyresSqueelOnlyWhenTheySlideAndMove()
        {
            Assert.AreEqual(0f, EngineSoundRules.Skid(0.2f, 20f));
            Assert.AreEqual(0f, EngineSoundRules.Skid(1f, 0.5f));
            Assert.Greater(EngineSoundRules.Skid(1f, 12f), 0.9f);
            Assert.Greater(EngineSoundRules.Skid(-1f, 12f), 0.9f);
            Assert.IsNull(EngineSoundRules.CrashClip(0.5f));
            Assert.AreEqual("car_crash_heavy", EngineSoundRules.CrashClip(14f));
            Assert.IsTrue(FootstepRules.Loose(Ground.Grass));
            Assert.IsFalse(FootstepRules.Loose(Ground.Asphalt));
        }

        // ------------------------------------------------------------------ the land

        private static AmbienceScene Woods() => new AmbienceScene { Forest = 1f, Daylight = 0.8f, Temperature = 15f, Undisturbed = 999f };

        private static List<string> BedsOf(AmbienceScene s)
        {
            var into = new BedLevel[AmbienceRules.Beds];
            int n = AmbienceRules.Choose(s, into);
            Assert.LessOrEqual(n, AmbienceRules.Beds);
            for (int i = 1; i < n; i++) Assert.LessOrEqual(into[i].Volume, into[i - 1].Volume);
            for (int i = 0; i < n; i++) Assert.IsNotNull(SoundCatalogue.Find(into[i].Clip), into[i].Clip);
            return into.Take(n).Select(b => b.Clip).ToList();
        }

        [Test]
        public void BirdsFallSilentAfterAShotAndSitOutTheRain()
        {
            AmbienceScene s = Woods();
            CollectionAssert.Contains(BedsOf(s), "bed_forest_day");
            s.Undisturbed = 5f;
            CollectionAssert.DoesNotContain(BedsOf(s), "bed_forest_day");
            CollectionAssert.Contains(BedsOf(s), "loop_wind");
            s = Woods();
            s.Rain = 0.8f;
            CollectionAssert.DoesNotContain(BedsOf(s), "bed_forest_day");
            CollectionAssert.Contains(BedsOf(s), "loop_rain");
            s.Indoors = 1f;
            CollectionAssert.Contains(BedsOf(s), "loop_rain_roof");
            s.Indoors = 0f;
            s.Cabin = 1f;
            CollectionAssert.Contains(BedsOf(s), "loop_rain_car");
        }

        [Test]
        public void CricketsSingOnMildNightsOnly()
        {
            AmbienceScene s = Woods();
            s.Daylight = 0f;
            CollectionAssert.Contains(BedsOf(s), "bed_night");
            s.Temperature = 1f;
            CollectionAssert.DoesNotContain(BedsOf(s), "bed_night");
        }

        [Test]
        public void ACityHumsWhileSomebodyLivesInIt()
        {
            var s = new AmbienceScene { City = 1f, Life = 1f, Daylight = 0.8f, Temperature = 15f, Undisturbed = 999f };
            CollectionAssert.Contains(BedsOf(s), "bed_city_live");
            s.Life = 0f;
            CollectionAssert.AreEqual(new[] { "bed_city_dead" }, BedsOf(s));
            for (float c = 0f; c < 1f; c += 0.01f)
            {
                string far = AmbienceRules.Distant(s, c);
                Assert.That(far, Is.Not.EqualTo("far_shot").And.Not.EqualTo("far_siren"), "nobody is left to fire or to drive");
            }
            s.Falling = true;
            CollectionAssert.Contains(Enumerable.Range(0, 100).Select(i => AmbienceRules.Distant(s, i / 100f)).ToList(), "far_shot");
        }

        // ------------------------------------------------------------------ the music of danger

        [Test]
        public void TheMusicKnowsNoMoreThanTheSurvivor()
        {
            Assert.AreEqual(0f, TensionRules.Target(new Danger { Health = 1f }), "infected that have noticed nothing are not part of it");
            float search = TensionRules.Target(new Danger { Searching = 2, Health = 1f }), one = TensionRules.Target(new Danger { Chasing = 1, Nearest = 30f, Health = 1f }),
                many = TensionRules.Target(new Danger { Chasing = 8, Nearest = 5f, Health = 1f });
            Assert.Less(search, one);
            Assert.GreaterOrEqual(one, 0.45f);
            Assert.Less(one, many);
            Assert.Greater(TensionRules.Layer(3, many), 0.5f, "strings when many are close");
            Assert.AreEqual(0f, TensionRules.Layer(2, one), 0.05f);
        }

        [Test]
        public void TensionRisesFastAndEbbsSlowly()
        {
            var t = new TensionRules();
            var danger = new Danger { Chasing = 8, Nearest = 3f, Health = 0.2f };
            for (int i = 0; i < 25; i++) t.Tick(danger, 0.1f);
            Assert.AreEqual(1f, t.Tension, 0.1f);
            Assert.AreEqual(0f, t.CalmFor);
            for (int i = 0; i < 50; i++) t.Tick(new Danger { Health = 1f }, 0.1f);
            Assert.That(t.Tension, Is.InRange(0.45f, 0.7f), "after five seconds");
            for (int i = 0; i < 80; i++) t.Tick(new Danger { Health = 1f }, 0.1f);
            Assert.AreEqual(0f, t.Tension, 1e-3f);
            Assert.AreEqual(13f, t.CalmFor, 0.2f);
            foreach (string stem in SoundCatalogue.TensionStems) Assert.AreEqual(SoundCatalogue.Find(SoundCatalogue.TensionStems[0]).Frames, SoundCatalogue.Find(stem).Frames, "layers must stay together");
        }

        // ------------------------------------------------------------------ tyres and services

        [Test]
        public void TyresLeaveRubberOnlyWhereItSticks()
        {
            Assert.AreEqual(0f, TyreRules.Mark(Ground.Asphalt, 0.05f, 20f, 0f), "rolling on a road leaves nothing");
            float dry = TyreRules.Mark(Ground.Asphalt, 1f, 15f, 0f), wet = TyreRules.Mark(Ground.Asphalt, 1f, 15f, 1f);
            Assert.Greater(dry, 0.5f);
            Assert.Less(wet, dry * 0.3f, "wet asphalt takes no rubber");
            Assert.AreEqual(0f, TyreRules.Mark(Ground.Asphalt, 1f, 0.2f, 0f), "a wheel that spins on the spot at walking pace or less marks nothing yet");
            float rut = TyreRules.Mark(Ground.Mud, 0f, 5f, 0f);
            Assert.Greater(rut, 0.1f, "soft ground takes a track without a skid");
            Assert.Greater(TyreRules.Mark(Ground.Mud, 1f, 5f, 0f), rut, "a slide digs deeper");
            Assert.AreEqual(0f, TyreRules.Mark(Ground.Water, 1f, 10f, 0f));
        }

        [Test]
        public void DustNeedsDryLooseGroundAndSpeed()
        {
            Assert.Greater(TyreRules.Dust(Ground.Dirt, 0f, 20f, 0f), 0.3f);
            Assert.AreEqual(0f, TyreRules.Dust(Ground.Dirt, 0f, 2f, 0f));
            Assert.AreEqual(0f, TyreRules.Dust(Ground.Dirt, 0f, 20f, 0.8f), "rain lays the dust");
            Assert.AreEqual(0f, TyreRules.Dust(Ground.Grass, 0f, 20f, 0f));
            Assert.AreEqual(0f, TyreRules.Dust(Ground.Asphalt, 0f, 30f, 0f));
            Assert.Greater(TyreRules.Dust(Ground.Asphalt, 1f, 12f, 0f), 0f, "a full skid smokes");
            Assert.Greater(TyreRules.Dust(Ground.Gravel, 0f, 10f, 0f) * TyreRules.DustBorn * 2f * 0.6f, TyreRules.DustEvery, "even fresh and small they run into each other");
        }

        [Test]
        public void PullingAwayDoesNotSquealButLockedWheelsDo()
        {
            // What the wheels of a sedan say under a full pedal at 21 km/h.
            Assert.AreEqual(0f, EngineSoundRules.Skid(TyreRules.Slip(1.14f, 0.02f, false, Ground.Asphalt), 5.8f), "a wheel the engine spins on a hard road");
            Assert.AreEqual(1f, TyreRules.Slip(1.14f, 0f, false, Ground.Dirt), "on loose ground it digs");
            Assert.AreEqual(1f, TyreRules.Slip(0.95f, 0f, true, Ground.Asphalt), "a locked wheel slides");
            Assert.AreEqual(1f, TyreRules.Slip(-0.95f, 0f, true, Ground.Asphalt), "backwards too");
            Assert.AreEqual(1f, TyreRules.Slip(0f, 0.5f, false, Ground.Asphalt), "so does one that goes sideways");
        }

        [Test]
        public void AServiceIsHeardToSetOffAndToStop()
        {
            var basin = (BasinWorld)WorldGenerator.Generate(20261107, 3, 3).Chunks;
            foreach (TransitLine line in basin.Lines)
            {
                double start = Math.Ceiling(line.Phase / (line.HalfPeriod * 2.0)) * line.HalfPeriod * 2 - line.Phase;
                Assert.AreEqual(0f, line.Pace(start + 4), 1e-3f, line.Key + " waits at its stop");
                if (line.IsBus)
                {
                    // It turns round first, and stands at lights: when it cruises depends on the way.
                    Assert.Greater(Enumerable.Range(0, line.HalfPeriod).Max(t => line.Pace(start + t)), .9f, line.Key + " cruises");
                    Assert.AreEqual(0f, line.Pace(start + line.HalfPeriod - 1), 1e-3f, line.Key + " is there in time");
                    continue;
                }
                Assert.AreEqual(0.5f, line.Pace(start + 10), 1e-3f, line.Key + " sets off");
                Assert.AreEqual(1f, line.Pace(start + line.HalfPeriod * 0.5), 1e-3f, line.Key + " cruises");
                Assert.AreEqual(0.25f, line.Pace(start + line.HalfPeriod - 1), 1e-3f, line.Key + " brakes");
            }
        }
    }
}
