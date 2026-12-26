using System.Collections.Generic;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>Names in the strategic view: none over another or over a panel, and what matters most is named first.</summary>
    public class SceneLabelsTests
    {
        private static readonly string[] Machines = { "Diesel Generator: 1.5 kW", "Machine Workshop: Working", "Stone Furnace: No fuel", "Electric Furnace: Working", "Water Pump (blueprint)" };

        /// <summary>A settlement of twenty machines on a few metres of the picture, its people among them.</summary>
        private static (SceneLabels Names, List<(int Id, string Text)> Asked, int You, int Down) Settlement(SceneLabels names, float shift = 0f)
        {
            names.Clear(1920f, 1080f);
            names.KeepFree(new PanelRect(18f, 50f, 300f, 700f));
            names.KeepFree(new PanelRect(1522f, 50f, 380f, 900f));
            var asked = new List<(int, string)>();
            int Add(long key, string text, float x, float y, SceneLabels.Rank rank)
            {
                int id = names.Add(key, text, x + shift, y, rank);
                asked.Add((id, text));
                return id;
            }
            for (int i = 0; i < 20; i++) Add(i, Machines[i % Machines.Length], 700f + i % 5 * 70f, 420f + i / 5 * 26f, i % Machines.Length == 2 ? SceneLabels.Rank.Stopped : SceneLabels.Rank.Machine);
            Add(100, "Kessel Coast", 830f, 440f, SceneLabels.Rank.Place);
            Add(101, "Gullhaven", 200f, 300f, SceneLabels.Rank.Place);
            Add(102, "Mara: Working", 800f, 450f, SceneLabels.Rank.Person);
            int down = Add(103, "Tom: Down", 805f, 452f, SceneLabels.Rank.Trouble), you = Add(104, "You", 803f, 448f, SceneLabels.Rank.Chosen);
            names.Place();
            return (names, asked, you, down);
        }

        [Test]
        public void InACrowdedSettlement_NoNameLiesOnAnother_OrOnAPanel()
        {
            (SceneLabels names, List<(int Id, string Text)> asked, int you, int down) = Settlement(new SceneLabels());
            var shown = new List<(PanelRect Place, string Text)>();
            foreach ((int id, string text) in asked)
                if (names.Find(id, out float left, out float top)) shown.Add((new PanelRect(left, top, text.Length * 7.4f + 10f, SceneLabels.Line), text));
            for (int i = 0; i < shown.Count; i++)
                for (int k = i + 1; k < shown.Count; k++)
                    Assert.IsTrue(shown[i].Place.Within(shown[k].Place).Empty, $"\"{shown[i].Text}\" lies on \"{shown[k].Text}\"");
            Assert.Greater(shown.Count, 9, "names are moved before they are left out");
            Assert.IsTrue(names.Find(you, out float x, out float y));
            Assert.AreEqual(448f, y, "the survivor is named right where they are");
            Assert.IsTrue(names.Find(down, out _, out _), "so is one of theirs who is down");
            Assert.IsFalse(names.Find(21, out _, out _), "behind the panel nothing is named");
        }

        [Test]
        public void APersonWalksThroughTheNames_AndThoseNotInTheWayStay()
        {
            var names = new SceneLabels();
            int Walk(float x)
            {
                names.Clear(1920f, 1080f);
                int machine = names.Add(1, "Stone Furnace: Working", 900f, 500f, SceneLabels.Rank.Machine);
                names.Add(2, "Mara: Hauling", x, 500f, SceneLabels.Rank.Person);
                names.Place();
                return machine;
            }
            int m = Walk(500f);
            Assert.IsTrue(names.Find(m, out _, out float top));
            Assert.AreEqual(500f, top);
            m = Walk(880f);
            Assert.IsTrue(names.Find(m, out _, out top));
            Assert.AreNotEqual(500f, top, "it makes room");
            float moved = top;
            m = Walk(660f);
            Assert.IsTrue(names.Find(m, out _, out top));
            Assert.AreEqual(moved, top, "and does not hop back and forth");
        }

        [Test]
        public void WhatIsOffTheScreen_TakesNoRoom()
        {
            var names = new SceneLabels();
            names.Clear(1000f, 600f);
            int off = names.Add(1, "Far", 1400f, 300f, SceneLabels.Rank.Chosen), on = names.Add(2, "Near", 500f, 300f, SceneLabels.Rank.Place);
            names.Place();
            Assert.IsFalse(names.Find(off, out _, out _));
            Assert.IsTrue(names.Find(on, out _, out _));
        }
    }
}
