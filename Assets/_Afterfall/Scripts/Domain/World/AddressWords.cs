using System;
using System.Text;

namespace Afterfall.Domain.World
{
    /// <summary>
    /// The names of locks, keys and rooms as the player reads them. What is saved keeps its first wording ("Regent House · Flat 3A",
    /// "Panel van · LW-5804"), because a key finds its lock by it, and floors are counted from 0 in the plans; on the screen they are
    /// apartments and cargo vans, and the floor at the street is the first.
    /// </summary>
    public static class AddressWords
    {
        /// <summary>What was called one thing and is shown as another, where it stands as whole words.</summary>
        private static readonly (string Was, string Is)[] Words =
        {
            ("Quad Bike", "ATV"), ("Quad bike", "ATV"), ("quad bike", "ATV"),
            ("Off-Roader", "SUV"), ("Off-roader", "SUV"), ("off-roader", "SUV"),
            ("Panel Van", "Cargo Van"), ("Panel van", "Cargo van"), ("panel van", "cargo van"),
            ("Grey", "Gray"), ("grey", "gray"),
            ("Ground floor", "Floor 1"), ("ground floor", "first floor"), ("first floor", "second floor"), ("second floor", "third floor"),
            ("cloakroom", "powder room"), ("kitchen-diner", "kitchen and dining room"), ("living kitchen", "living room and kitchen"), ("utility", "laundry room"),
            ("Corner shop", "Corner store"), ("Bookshop", "Bookstore"), ("Washrooms", "Restrooms")
        };

        /// <summary>Words that a number follows; a unit ("3A") begins with its floor.</summary>
        private static readonly (string Was, string Is)[] Numbered = { ("Flat ", "Apt. "), ("Room ", "Room "), ("Office ", "Office "), ("Floor ", "Floor ") };

        /// <summary>The number of a floor as it is written on a button or a sign; <paramref name="floor"/> counts from 0 at the street.</summary>
        public static string Floor(int floor) => (floor + 1).ToString();

        /// <summary>The name as it is shown; the same string when there is nothing to change.</summary>
        public static string Shown(string name)
        {
            if (string.IsNullOrEmpty(name)) return name ?? "";
            StringBuilder made = null;
            int copied = 0;
            for (int i = 0; i < name.Length;)
            {
                if (i > 0 && (char.IsLetterOrDigit(name[i - 1]) || name[i - 1] == '-') || !char.IsLetter(name[i]))
                {
                    i++;
                    continue;
                }
                string shown = Word(name, i, out int end) ?? Number(name, i, out end);
                if (shown == null)
                {
                    i++;
                    continue;
                }
                made ??= new StringBuilder(name.Length + 8);
                made.Append(name, copied, i - copied).Append(shown);
                copied = i = end;
            }
            return made == null ? name : made.Append(name, copied, name.Length - copied).ToString();
        }

        private static string Word(string name, int at, out int end)
        {
            foreach ((string was, string shown) in Words)
            {
                end = at + was.Length;
                if (string.CompareOrdinal(name, at, was, 0, was.Length) == 0 && (end >= name.Length || !char.IsLetterOrDigit(name[end]))) return shown;
            }
            end = at;
            return null;
        }

        private static string Number(string name, int at, out int end)
        {
            foreach ((string was, string shown) in Numbered)
            {
                end = at + was.Length;
                if (string.CompareOrdinal(name, at, was, 0, was.Length) != 0) continue;
                int digits = end;
                while (digits < name.Length && name[digits] >= '0' && name[digits] <= '9') digits++;
                if (digits == end || digits - end > 4) continue;
                int number = int.Parse(name.Substring(end, digits - end), System.Globalization.CultureInfo.InvariantCulture);
                bool unit = digits < name.Length && name[digits] >= 'A' && name[digits] <= 'Z';
                // "Flat 3" is the third of its house; "Flat 3A" lies on the floor that the plan counts as 3.
                if (unit || was == "Floor ") number++;
                end = digits;
                return shown + number.ToString(System.Globalization.CultureInfo.InvariantCulture);
            }
            end = at;
            return null;
        }
    }
}
