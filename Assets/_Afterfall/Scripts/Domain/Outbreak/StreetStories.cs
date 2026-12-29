using Afterfall.Core;

namespace Afterfall.Domain.Outbreak
{
    /// <summary>
    /// What a named person of the coast says and asks for, by how far their district has gone. Chosen when they are
    /// spoken to, from their key, so the same person says the same thing until something changes. Once the district has
    /// fallen they tell the story they always had, except the porters: theirs is of buses that no longer run.
    /// </summary>
    public static class StreetStories
    {
        /// <summary>What someone says to the survivor now, and what they want for coming along.</summary>
        public struct Terms
        {
            public string Story;
            public string Item;
            public int Count;

            /// <summary>They see no reason to leave their home yet.</summary>
            public bool Settled;
        }

        /// <summary>How the key of the porter at a bus stop ends.</summary>
        private const string PorterKey = ":porter";

        private static readonly string[] CalmLines =
        {
            "I'm {trade} here in {place}. Have you heard about St. Anne?",
            "They say it's only a fever. I'm {trade}, not a doctor, but I've never seen a fever like it.",
            "Half my street is ill. I'm {trade}, I can't just stop working.",
            "The buses are full this morning. Everyone suddenly has family in the country."
        };

        private static readonly string[] CalmMarketLines =
        {
            "I work at the market. Have you heard about St. Anne?",
            "People buy cans and water this week and don't stop to talk. That's how you know.",
            "I've had this stall for eleven years. A fever won't close it."
        };

        private static readonly string[] UneasyLines =
        {
            "They took my neighbor away last night. He bit the ambulance driver.",
            "I'm {trade}. I've packed a bag, I just don't know where to go.",
            "Don't stay out after dark in {place}. I mean it.",
            "I heard shouting two streets over. Then I heard nothing, which was worse."
        };

        private static readonly string[] EvacuationLines =
        {
            "They're clearing {place}. I have no car and the buses are full.",
            "My family went ahead. I said I'd follow.",
            "Everyone is leaving {place} and nobody can say where to.",
            "I'm {trade}. I can work, I can walk, I just can't do this alone."
        };

        private static readonly string[] FallingLines =
        {
            "Keep your voice down. They're in the next street.",
            "I saw what happened to the ones who ran. I'm not going out there alone.",
            "It took an hour. This morning {place} was still {place}."
        };

        private static readonly string[] StayLines =
        {
            "Leave my home? Why would I?",
            "I have work in the morning. Why would I leave?",
            "My whole life is here. Ask me again if it gets worse."
        };

        private static readonly string[] JoinLines =
        {
            "Have you got a bed somewhere safe? Then take me with you.",
            "If you have a bed for me, I'm coming."
        };

        private static readonly string[] RunningLines =
        {
            "Don't stand there. Run!",
            "They bite! Get inside, anywhere, just get inside!",
            "Not now. Did you see its face?",
            "It got up again. I saw it get up again!"
        };

        private static readonly string[] StartledLines =
        {
            "Not now. Didn't you hear that?",
            "I'm not staying to find out what that was.",
            "Get off the street, you idiot!"
        };

        private static readonly string[] HuddledLines =
        {
            "Quiet. Please. They'll hear us.",
            "I can't move. My legs won't do it.",
            "Go away. You'll bring them here.",
            "Is it gone? Tell me it's gone."
        };

        private static readonly string[] ShakenLines =
        {
            "Give me a minute. My hands won't stop shaking.",
            "I'm not moving until it's quiet again.",
            "Is it over?"
        };

        private static readonly string[] DoorLines =
        {
            "I'm not opening. Not while they're out there.",
            "Get them away from this door first.",
            "Quiet! They don't know I'm in here."
        };

        private static readonly string[] CallLines =
        {
            "You there! Come to the door, quietly.",
            "Are you alive? Come closer, let me see you.",
            "Over here. I'll open if you come to the door."
        };

        /// <summary>
        /// What someone frightened says to the survivor: on the run or crouching, because of the infected or only of a noise.
        /// </summary>
        public static string Afraid(int seed, string key, bool crouching, bool infected)
        {
            string[] lines = crouching ? (infected ? HuddledLines : ShakenLines) : infected ? RunningLines : StartledLines;
            return lines[DeterministicRandom.Derive(seed, "afraid:" + key + ":" + (crouching ? 1 : 0) + (infected ? 1 : 0)).Range(0, lines.Length)];
        }

        /// <summary>What someone hiding behind a door says to the survivor in front of it.</summary>
        public static string BehindDoor(int seed, string key) =>
            DoorLines[DeterministicRandom.Derive(seed, "afraid:" + key + ":door").Range(0, DoorLines.Length)];

        /// <summary>What someone who has shut themselves in after the fall calls to a survivor in the street.</summary>
        public static string CallFromDoor(int seed, string key) =>
            CallLines[DeterministicRandom.Derive(seed, "indoors:" + key).Range(0, CallLines.Length)];

        /// <summary>
        /// The terms of someone whose own story and wish are <paramref name="story"/>, <paramref name="item"/> and
        /// <paramref name="count"/>.
        /// </summary>
        public static Terms Of(int seed, string key, string trade, DistrictStage stage, string place, string story, string item, int count)
        {
            var terms = new Terms { Story = story, Item = item ?? "", Count = count };
            bool porter = key.EndsWith(PorterKey, System.StringComparison.Ordinal);
            if (porter) trade = "a porter";
            if (stage == DistrictStage.Fallen)
            {
                if (porter) terms.Story = "No bus comes anymore, and I still stand here waiting for one. " + (terms.Item.Length > 0 ? Ask(terms.Item, count) : JoinLines[1]);
                return terms;
            }
            var rng = DeterministicRandom.Derive(seed, "story:" + key + ":" + stage);
            string[] lines = stage == DistrictStage.Uneasy ? UneasyLines : stage == DistrictStage.Evacuation ? EvacuationLines :
                stage == DistrictStage.Falling ? FallingLines : key.StartsWith("survivor:market:", System.StringComparison.Ordinal) ? CalmMarketLines : CalmLines;
            string line = lines[rng.Range(0, lines.Length)];
            // Nobody in St. Anne asks whether you have heard about St. Anne.
            if (place == "St. Anne") line = line.Replace("Have you heard about St. Anne?", "Have you seen the line outside the hospital?");
            string ask;
            if (stage >= DistrictStage.Evacuation)
            {
                // With the infected at the door a bed is all anyone wants.
                terms.Item = "";
                terms.Count = 0;
                ask = JoinLines[rng.Range(0, JoinLines.Length)];
            }
            else if (terms.Item.Length > 0 && count > 0) ask = Ask(terms.Item, count);
            else if (stage == DistrictStage.Uneasy) ask = "If you have somewhere safe with a bed, I'd come now, while I still can.";
            else
            {
                terms.Settled = true;
                ask = StayLines[rng.Range(0, StayLines.Length)];
            }
            terms.Story = line.Replace("{trade}", trade).Replace("{place}", place) + " " + ask;
            return terms;
        }

        private static string Ask(string item, int count)
        {
            switch (item)
            {
                case "canned_food": return "The shop has run out of canned food. Two cans of food and a bed, and I'd come with you.";
                case "water_bottle": return "They told us not to drink from the tap. Two bottles of clean water and a bed, and I'm yours.";
                case "bandage": return "The drugstore has no dressings left and this cut won't close. " + (count == 1 ? "One bandage" : "Two bandages") + ", and I'd owe you.";
                case "medkit": return "I'm hurt and the hospital sends everyone away. Find me a medkit and I'll come and work for you.";
                case "snack_bar": return "I've been on my feet since five with nothing to eat. Three snack bars and a bed, and you've got yourself a worker.";
                default: return "Bring me what I need and give me a bed, and I'll come with you.";
            }
        }
    }
}
