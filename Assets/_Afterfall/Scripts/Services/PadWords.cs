namespace Afterfall.Services
{
    /// <summary>What happens to the stack in the frame when the gamepad's button is pressed on it.</summary>
    public enum SlotAction
    {
        /// <summary>It goes to the other side of the window at once.</summary>
        Move,

        /// <summary>The same, from a place that nothing can be put into.</summary>
        Take,

        /// <summary>It is loaded into the machine.</summary>
        PutIn,

        /// <summary>It comes out of the machine, always all of it.</summary>
        TakeOut,

        /// <summary>It is worn, and comes off.</summary>
        TakeOff,

        /// <summary>A place in the bag on the survivor's back: what was chosen before goes in, else what lies there comes out.</summary>
        Bag,

        /// <summary>It is chosen, to be laid somewhere else, and it can be used on the spot: the survivor's own backpack.</summary>
        Choose,

        /// <summary>Nothing: this side takes no part here.</summary>
        None
    }

    /// <summary>The line at the foot of the screen that says what the gamepad's buttons do to a stack.</summary>
    public static class PadWords
    {
        /// <summary>
        /// The parts of the line for a slot, without the way out: "A move · RB move half". Only where a stack can be used does it name
        /// the button for that, and only there does the button do anything (<see cref="Uses"/>).
        /// </summary>
        public static string Slot(SlotAction does, string pick, string use, string half)
        {
            switch (does)
            {
                case SlotAction.Move: return $"{pick} move · {half} move half";
                case SlotAction.Take: return $"{pick} take · {half} take half";
                case SlotAction.PutIn: return $"{pick} put in · {half} put in half";
                case SlotAction.TakeOut: return $"{pick} take out";
                case SlotAction.TakeOff: return $"{pick} take off / put on";
                case SlotAction.Bag: return $"{pick} put in / take out · {half} take out half";
                case SlotAction.Choose: return $"{pick} pick up / put down · {use} use or equip · {half} split in half";
                default: return "";
            }
        }

        /// <summary>Whether the button that uses or equips acts on such a slot; elsewhere it must not carry the stack off instead.</summary>
        public static bool Uses(SlotAction does) => does == SlotAction.Choose;

        /// <summary>The way out at the end of the line: "close" where the button shuts the window, "back" where it leads to the page before.</summary>
        public static string With(string line, string back, string way)
        {
            if (string.IsNullOrEmpty(way)) return line;
            return line.Length == 0 ? $"{back} {way}" : $"{line} · {back} {way}";
        }
    }
}
