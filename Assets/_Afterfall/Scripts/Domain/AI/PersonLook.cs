using System;
using System.Collections.Generic;
using System.Globalization;
using Afterfall.Domain.Corpses;
using Afterfall.Domain.Outbreak;

namespace Afterfall.Domain.AI
{
    /// <summary>
    /// What somebody of the living looks like, as one number: a body (face, hair and suit) and the tint of the clothes. The
    /// walkers at the crossings, the drivers, the people with a name and whatever becomes of them all go by it, so it is the
    /// same person at the wheel, on foot, as one of the infected and dead. The first three are the figures everybody had in
    /// games from before there were more. Numbers from <see cref="Count"/> on are the same people in the other shirt of their body.
    /// </summary>
    public static class PersonLook
    {
        /// <summary>The bodies are women and men by turns, women first; the survivor's own is not among them.</summary>
        public const int Bodies = 7, Tints = 5;

        public const int Count = Bodies * Tints;

        /// <summary>People closer together than this are seen together: they get different bodies while there are enough.</summary>
        public const float Together = 60f;

        private const int Before = 3;

        /// <summary>The bodies that share a suit with another one. Each has it in two shirts: a street full of one of them looks like a uniform.</summary>
        private static readonly bool[] Shares = { false, true, true, false, true, true, false };

        public static int Body(int look) => Within(look, Count) % Bodies;

        public static int Tint(int look) => (Body(look) + Within(look, Count) / Bodies) % Tints;

        public static bool Female(int look) => Body(look) % 2 == 0;

        /// <summary>One of the three figures everybody had once, whatever their name said.</summary>
        public static bool OfOldGames(int look) => Within(look, 2 * Count) < Before;

        /// <summary>Whether they wear the other shirt of their body. A number that was kept from before there was one never says so.</summary>
        public static bool OtherShirt(int look) => Within(look, 2 * Count) >= Count && Shares[Body(look)];

        /// <summary>The number for a body in a tint, in the clothes it always had.</summary>
        public static int Of(int body, int tint) => body + Bodies * Within(tint - body, Tints);

        /// <summary>
        /// The number for somebody new, in the shirt that fewer of those <paramref name="around"/> with the same body wear. While that
        /// says nothing, of two bodies with the same suit each has another one.
        /// </summary>
        private static int New(int body, int tint, List<int> around)
        {
            int look = Of(body, tint), more = 0;
            if (!Shares[body]) return look;
            for (int i = 0; around != null && i < around.Count; i++)
                if (Body(around[i]) == body) more += OtherShirt(around[i]) ? 1 : -1;
            return more < 0 || more == 0 && (body == 2 || body == 5) ? look + Count : look;
        }

        /// <summary>
        /// The look of somebody new: always the same for the same <paramref name="who"/>, of the sex their name says (null:
        /// either), and of the bodies the one that those <paramref name="around"/> have least; so with the two shirts of a suit.
        /// </summary>
        public static int Choose(string who, bool? female, List<int> around)
        {
            uint seed = CorpseRules.PoseSeed(who) >> 7;
            int step = female == null ? 1 : 2, of = female == null ? Bodies : female.Value ? (Bodies + 1) / 2 : Bodies / 2, first = female == false ? 1 : 0;
            int body = 0, fewest = int.MaxValue;
            for (int i = 0; i < of; i++)
            {
                int b = first + step * (int)((seed + i) % of), worn = 0;
                foreach (int other in around)
                    if (Body(other) == b) worn++;
                if (worn >= fewest) continue;
                fewest = worn;
                body = b;
            }
            int tint = 0;
            fewest = int.MaxValue;
            for (int i = 0; i < Tints; i++)
            {
                int t = (int)((seed / Bodies + i) % Tints), worn = 0;
                foreach (int other in around)
                    if (Body(other) == body && Tint(other) == t) worn++;
                if (worn >= fewest) continue;
                fewest = worn;
                tint = t;
            }
            return New(body, tint, around);
        }

        /// <summary>Who drives a car of the traffic, by its number. Cars numbered one after the other have different drivers.</summary>
        public static int Driver(int slot) => New(InfectedLook.Step((ulong)slot, 0.6180339887498949, Bodies), InfectedLook.Step((ulong)slot, 0.4142135623730951, Tints), null);

        /// <summary>
        /// The number at the end of what a body, an infected or somebody on the run keeps of who they are. Games from before
        /// there were numbers have a walker's key alone, or the paint of a driver's car: they stay who they were.
        /// </summary>
        public static int Read(string look)
        {
            const string driver = "driver:";
            int mark = look.LastIndexOf(StreetPerson.OutfitMark, StringComparison.Ordinal);
            if (mark > 0) return Number(look.Substring(mark + 1));
            if (!look.StartsWith(driver, StringComparison.Ordinal)) return OfOldKey(look, 0);
            int end = look.IndexOf(':', driver.Length);
            return Within(Number(look.Substring(driver.Length, (end < 0 ? look.Length : end) - driver.Length)), Before);
        }

        /// <summary>
        /// What somebody with a name looked like in a game that did not keep it. Among the living it only holds where it fits them
        /// (<see cref="Colony.ColonySystem.DressOldPeople"/>).
        /// </summary>
        public static int OfOldKey(string key, long id)
        {
            if (!key.StartsWith("survivor:street:", StringComparison.Ordinal)) return (int)(id % Before);
            int hash = 0;
            foreach (char ch in key) hash = unchecked(hash * 31 + ch);
            return Within(hash, Before);
        }

        private static int Number(string text) => int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) ? n : 0;

        private static int Within(int n, int count) => (n % count + count) % count;
    }
}
