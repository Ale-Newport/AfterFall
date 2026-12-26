using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Events;
using Afterfall.Domain.Survival;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>The messages at the edge of the screen: how many, in what order, what is joined, and what the log keeps.</summary>
    public class MessageFeedTests
    {
        private static Wound W(WoundKind kind, string place = "right forearm") =>
            new Wound { Kind = kind, Place = place, Bleeding = kind != WoundKind.Scratch && kind != WoundKind.Fracture };

        private static string[] Texts(MessageFeed f)
        {
            var list = new List<string>();
            foreach (FeedLine l in f.Shown) list.Add(l.Shown);
            return list.ToArray();
        }

        [Test]
        public void AtMostFourLinesShowDangersFirstThenTheNewest()
        {
            var f = new MessageFeed();
            f.Post("one", Severity.Info, 0);
            f.Post("careful", Severity.Warning, 0.1);
            f.Post("two", Severity.Success, 0.2);
            f.Post("three", Severity.Info, 0.3);
            f.Post("run", Severity.Danger, 0.4);
            f.Post("four", Severity.Info, 0.5);
            Assert.That(Texts(f), Is.EqualTo(new[] { "run", "careful", "four", "three" }));
        }

        [Test]
        public void AMessageThatCannotBeShownWaitsAndThenIsOnlyInTheLog()
        {
            var f = new MessageFeed { Room = 1 };
            f.Post("run", Severity.Danger, 0, "Day 1, 08:00");
            f.Post("later", Severity.Info, 1, "Day 1, 08:00");
            Assert.That(Texts(f), Is.EqualTo(new[] { "run" }));
            f.Tick(7.5);
            Assert.That(Texts(f), Is.EqualTo(new[] { "later" }), "it comes up once the danger has gone");
            Assert.That(f.Shown[0].Until, Is.GreaterThan(11), "its time only starts then");
            f.Post("run again", Severity.Danger, 8, "Day 1, 08:01");
            f.Post("too late", Severity.Info, 8.1, "Day 1, 08:01");
            f.Post("run on", Severity.Danger, 14, "Day 1, 08:02");
            f.Tick(17);
            f.Tick(30);
            Assert.That(Texts(f), Is.Empty);
            Assert.That(f.Log.Count, Is.EqualTo(5), "the log keeps all of them");
        }

        [Test]
        public void TheSameMessageIsCountedNotRepeated()
        {
            var f = new MessageFeed();
            f.Post("You are out of breath.", Severity.Warning, 0, "Day 1, 08:00");
            f.Post("You are out of breath.", Severity.Warning, 2, "Day 1, 08:01");
            f.Post("You are out of breath.", Severity.Warning, 4, "Day 1, 08:02");
            Assert.That(Texts(f), Is.EqualTo(new[] { "You are out of breath.  ×3" }));
            Assert.That(f.Shown[0].Until, Is.GreaterThanOrEqualTo(8.5), "it stands as long as it keeps coming");
            Assert.That(f.Log.Count, Is.EqualTo(1));
            Assert.That(f.Log[0].Count, Is.EqualTo(3));
            Assert.That(f.Log[0].When, Is.EqualTo("Day 1, 08:02"));
            f.Tick(20);
            f.Post("You are out of breath.", Severity.Warning, 21);
            Assert.That(Texts(f), Is.EqualTo(new[] { "You are out of breath." }), "a line that has gone starts anew");
        }

        [Test]
        public void WoundsOfOneFightBecomeOneLine()
        {
            var f = new MessageFeed();
            f.Post("You are bitten in the neck! Bites carry the infection.", Severity.Danger, 0, "Day 1, 08:00", W(WoundKind.Bite, "neck"));
            f.Post("The infected leave a scratch on your right forearm.", Severity.Warning, 1, "Day 1, 08:00", W(WoundKind.Scratch));
            Assert.That(Texts(f), Is.EqualTo(new[] { "You are bitten in the neck! Bites carry the infection.", "The infected leave a scratch on your right forearm." }),
                "the first bite is told in full, on its own");
            f.Post("The infected leave a scratch on your right forearm.", Severity.Warning, 3, "Day 1, 08:00", W(WoundKind.Scratch));
            f.Post("You are bitten in the right forearm! Bites carry the infection.", Severity.Danger, 5, "Day 1, 08:01", W(WoundKind.Bite));
            Assert.That(Texts(f)[0], Is.EqualTo("Two scratches and a bite on the right forearm. Bleeding."));
            Assert.That(f.Shown[0].Severity, Is.EqualTo(Severity.Danger), "it is as grave as the worst of them");
            Assert.That(f.Log.Count, Is.EqualTo(3), "the two scratches are counted there");
            Assert.That(f.Log[2].Text, Does.StartWith("You are bitten in the right forearm"), "the log has the words of each");
            f.Post("The infected leave a cut on your left hand: it is bleeding.", Severity.Warning, 12, null, W(WoundKind.Cut, "left hand"));
            Assert.That(Texts(f), Does.Contain("The infected leave a cut on your left hand: it is bleeding."), "a wound of another fight has its own line");
        }

        [Test]
        public void WoundsAreToldPlaceByPlaceUntilThereAreTooMany()
        {
            Assert.That(MessageFeed.Tell(new[] { W(WoundKind.Scratch, "left hand"), W(WoundKind.Cut), W(WoundKind.Cut) }),
                Is.EqualTo("A scratch on the left hand and two cuts on the right forearm. Bleeding."));
            Assert.That(MessageFeed.Tell(new[] { W(WoundKind.Scratch, "left hand"), W(WoundKind.Scratch) }),
                Is.EqualTo("A scratch on the left hand and a scratch on the right forearm."));
            Assert.That(MessageFeed.Tell(new[] { W(WoundKind.Fracture, "left leg"), W(WoundKind.Cut, "forehead") }),
                Is.EqualTo("A broken left leg and a cut on the forehead. Bleeding."));
            Assert.That(MessageFeed.Tell(new[] { W(WoundKind.Scratch, "a"), W(WoundKind.Scratch, "b"), W(WoundKind.Deep, "c"), W(WoundKind.Bite, "d") }),
                Is.EqualTo("Two scratches, a deep gash and a bite. Bleeding."));
        }

        [Test]
        public void TheLogForgetsTheOldestAndAnotherGameStartsWithoutIt()
        {
            var f = new MessageFeed();
            for (int i = 0; i < MessageFeed.LogSize + 5; i++) f.Post("message " + i, Severity.Info, i, "Day 1, 08:00");
            Assert.That(f.Log.Count, Is.EqualTo(MessageFeed.LogSize));
            Assert.That(f.Log[0].Text, Is.EqualTo("message 5"));
            f.Post("You died.", Severity.Danger, 196, "Day 1, 08:00");
            f.Post("The save could not be written.", Severity.Danger, 200, "Day 1, 08:00", outlasts: true);
            // The page of the death stands for a while, and the world goes on behind it.
            f.Hold(20);
            f.Post("A window breaks: the infected are coming in!", Severity.Warning, 220, "Day 1, 08:00");
            f.Hold(5);
            f.Forget();
            f.Tick(225.1);
            Assert.That(f.Log, Is.Empty);
            Assert.That(Texts(f), Is.EqualTo(new[] { "The save could not be written." }), "only what it says about its file still runs out over the menu");
        }

        [Test]
        public void WhatAPageSaysIsOnlyKeptInTheLog()
        {
            var f = new MessageFeed();
            f.Keep("You died.", Severity.Danger, "Day 1, 08:00");
            Assert.That(f.Tick(1), Is.False);
            Assert.That(f.Shown, Is.Empty);
            Assert.That(f.Log[0].Text, Is.EqualTo("You died."));
        }

        [Test]
        public void ACoveredScreenTakesNothingFromTheTimeToRead()
        {
            var f = new MessageFeed();
            f.Post("Welcome back.", Severity.Info, 10);
            double left = f.Shown[0].Until - 10;
            f.Hold(30);
            Assert.That(f.Tick(40), Is.False);
            Assert.That(f.Shown[0].Until - 40, Is.EqualTo(left).Within(1e-6));
            f.Tick(40 + left);
            Assert.That(f.Shown, Is.Empty);
        }

        [Test]
        public void LessRoomTakesLinesAwayAndMoreBringsThemBack()
        {
            var f = new MessageFeed();
            f.Post("a", Severity.Info, 0);
            f.Post("b", Severity.Info, 0.1);
            f.Post("c", Severity.Info, 0.2);
            int version = f.Version;
            f.Room = 1;
            Assert.That(f.Tick(0.3), Is.True);
            Assert.That(f.Version, Is.Not.EqualTo(version));
            Assert.That(Texts(f), Is.EqualTo(new[] { "c" }));
            f.Room = 9;
            f.Tick(0.4);
            Assert.That(f.Room, Is.EqualTo(MessageFeed.MostShown));
            Assert.That(Texts(f), Is.EqualTo(new[] { "c", "b", "a" }));
            Assert.That(f.Tick(0.5), Is.False, "nothing to draw again");
        }

        [Test]
        public void ADayIsNeverToldTwice()
        {
            var clock = new SimulationClock();
            Assert.That(clock.FormatTime(), Is.EqualTo("Day 1  07:11"));
            Assert.That(clock.Stamp(), Is.EqualTo("Day 1, 07:11"));
            Assert.That(SimulationClock.Stamp(clock.Day, clock.FormatTime()), Is.EqualTo("Day 1, 07:11"), "a save's header has the day in its time");
            Assert.That(SimulationClock.Stamp(12, "Day 12  23:05"), Is.EqualTo("Day 12, 23:05"));
            Assert.That(SimulationClock.Stamp(3, "06:30"), Is.EqualTo("Day 3, 06:30"));
            Assert.That(SimulationClock.Stamp(3, null), Is.EqualTo("Day 3"));
        }
    }
}
