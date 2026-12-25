using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Items;

namespace Afterfall.Domain.Survival
{
    /// <summary>What kind of injury a wound is: each bleeds, goes bad, heals and is treated in its own way.</summary>
    public enum WoundKind
    {
        /// <summary>Skin broken by nails or teeth: hardly bleeds and heals quickly, but can still go bad.</summary>
        Scratch,

        /// <summary>An open cut: bleeds until it is dressed.</summary>
        Cut,

        /// <summary>A deep gash: bleeds hard; a dressing slows it until it clots, stitches stop it at once.</summary>
        Deep,

        /// <summary>Glass in the flesh: bleeds a little and cannot be dressed or heal until the glass is out.</summary>
        Shard,

        /// <summary>A broken bone: no bleeding; a broken leg slows, a broken arm or hand tires every swing, until it is splinted and knits.</summary>
        Fracture,

        /// <summary>The infected's teeth: it bleeds like a cut, heals slowly and goes bad fast, and may carry the infection (<see cref="InfectionRules"/>).</summary>
        Bite
    }

    /// <summary>One injury on the survivor's body (saved with <see cref="SurvivalState"/>).</summary>
    public sealed class Wound
    {
        public WoundKind Kind { get; set; }

        /// <summary>Where it is, for the player ("left forearm", "right leg").</summary>
        public string Place { get; set; } = "";

        /// <summary>How much healing is left (0..100); the wound is gone at 0.</summary>
        public float Severity { get; set; }

        public bool Bleeding { get; set; }

        /// <summary>Under a dressing, for <see cref="DressingHours"/> game hours (it gets dirty after <see cref="WoundRules.DressingLifeHours"/>).</summary>
        public bool Dressed { get; set; }

        public float DressingHours { get; set; }

        /// <summary>Game hours it stays clean after disinfecting (no new infection while above 0).</summary>
        public float CleanHours { get; set; }

        /// <summary>0..100: up to <see cref="WoundRules.Established"/> the body copes; from there it stops healing, gives fever (sickness) and grows by itself until treated.</summary>
        public float Infection { get; set; }

        /// <summary>Glass still in it (a shard wound).</summary>
        public bool Embedded { get; set; }

        public bool Stitched { get; set; }

        public bool Splinted { get; set; }

        /// <summary>Game hours left in which its infection is known exactly (a stethoscope); otherwise it shows past <see cref="WoundRules.InfectionShows"/>.</summary>
        public float ExaminedHours { get; set; }
    }

    /// <summary>What a first-aid supply does to a wound (content: an item's <c>firstAid</c>).</summary>
    public sealed class FirstAidStats
    {
        /// <summary>dress, disinfect, antibiotic, stitch or splint.</summary>
        public string Act { get; set; } = "";

        /// <summary>Infection points it clears: an antibiotic or remedy on every wound, a disinfectant on the one it cleans.</summary>
        public float Strength { get; set; }

        /// <summary>A dressing soaked in alcohol: it cleans the wound as it goes on.</summary>
        public bool Cleans { get; set; }

        /// <summary>"small": scratches and cuts only (an adhesive bandage); "hand": a splint for a hand or wrist only.</summary>
        public string Fits { get; set; } = "";
    }

    /// <summary>
    /// Wounds: how the survivor gets them (the infected's teeth and nails, glass, crashes), how they bleed, go bad and
    /// heal over game hours, and how first aid treats them: dressings, disinfectant, antibiotics, stitches, splints, and
    /// the instruments that take glass out, lance an infection, examine, and cut an old dressing off. Every refusal says why.
    /// </summary>
    public static class WoundRules
    {
        /// <summary>Acts of first-aid supplies (<see cref="FirstAidStats.Act"/>).</summary>
        public const string Dress = "dress", Disinfect = "disinfect", Antibiotic = "antibiotic", Stitch = "stitch", Splint = "splint";

        /// <summary>Tool actions of the instruments.</summary>
        public const string Extract = "extract", Suture = "suture", Lance = "lance", Examine = "examine", CutDressing = "cut_dressing";

        /// <summary>The requirement for cutting a dressing off: medical scissors, or any knife.</summary>
        public const string CutDressingTool = "cut_dressing|cut";

        /// <summary>Health a bleeding wound costs a game hour (a dressed deep wound a quarter of it).</summary>
        public const float CutBleedPerHour = 4f, DeepBleedPerHour = 10f, ShardBleedPerHour = 2f, ScratchBleedPerHour = 0f;

        /// <summary>A dressing stays clean this long; a dressed deep wound clots after <see cref="ClotHours"/>.</summary>
        public const float DressingLifeHours = 12f, ClotHours = 6f;

        /// <summary>A wound disinfected but left open stays clean this long.</summary>
        public const float OpenCleanHours = 3f;

        /// <summary>
        /// Infection an unclean open wound gains a game hour (a scratch half, a bite half as much again). From <see cref="Established"/>
        /// on it stops healing and the infection grows by itself.
        /// </summary>
        public const float InfectionPerHour = 5f, InfectionGrowthPerHour = 2f, Established = 10f;

        /// <summary>
        /// The share of it that gets under a fresh dressing. A cut dressed within the hour closes (9 hours) before it goes bad; a
        /// gash and a bite outlast the dressing (<see cref="DressingLifeHours"/>) and have to be cleaned.
        /// </summary>
        public const float UnderDressing = 0.1f;

        /// <summary>An infection shows (red, hot, swollen) past this without examining: early enough for any disinfectant to turn it back.</summary>
        public const float InfectionShows = 15f;

        /// <summary>Sickness (fever) an infection of 100 adds a game hour.</summary>
        public const float FeverPerHour = 14f;

        public const float ExamineHours = 6f, LanceClears = 40f, DisinfectClears = 15f;

        /// <summary>Speed with a broken leg, and the stamina cost of a swing with a broken arm or hand (splinted, then not).</summary>
        public const float LegSplinted = 0.85f, LegBroken = 0.6f, ArmSplinted = 1.3f, ArmBroken = 2f;

        /// <summary>Speed with a deep gash or a bite in a leg (dressed or stitched, then open), and with an open cut or glass in it.</summary>
        public const float LegDressed = 0.94f, LegGashed = 0.82f, LegCut = 0.95f;

        public static float StartSeverity(WoundKind k) =>
            k == WoundKind.Scratch ? 25f : k == WoundKind.Cut ? 45f : k == WoundKind.Deep ? 75f : k == WoundKind.Shard ? 40f : k == WoundKind.Bite ? 60f : 100f;

        /// <summary>Severity healed a game hour once nothing stops it.</summary>
        public static float HealPerHour(WoundKind k) =>
            k == WoundKind.Scratch ? 10f : k == WoundKind.Cut ? 5f : k == WoundKind.Deep ? 3f : k == WoundKind.Shard ? 5f : k == WoundKind.Bite ? 3.5f : 1.5f;

        public static bool IsLeg(Wound w) => w.Place.Contains("leg") || w.Place.Contains("knee") || w.Place.Contains("ankle") || w.Place.Contains("calf") || w.Place.Contains("thigh");

        public static bool IsArm(Wound w) => IsHand(w) || w.Place.Contains("arm") || w.Place.Contains("elbow") || w.Place.Contains("shoulder");

        public static bool IsHand(Wound w) => w.Place.Contains("hand") || w.Place.Contains("wrist") || w.Place.Contains("finger");

        /// <summary>A new wound, bleeding as its kind does.</summary>
        public static Wound Inflict(SurvivalState s, WoundKind kind, string place)
        {
            var w = new Wound
            {
                Kind = kind, Place = place ?? "", Severity = StartSeverity(kind),
                Bleeding = kind == WoundKind.Cut || kind == WoundKind.Deep || kind == WoundKind.Shard || kind == WoundKind.Bite,
                Embedded = kind == WoundKind.Shard
            };
            s.Wounds.Add(w);
            return w;
        }

        private static readonly string[] AttackPlaces = { "left forearm", "right forearm", "left hand", "right hand", "left shoulder", "right calf", "neck" };

        /// <summary>
        /// What an infected's blow leaves, if anything (after clothing took its share): the harder the blow the likelier a
        /// wound and the worse it is. Rolled from <paramref name="rng"/> (the saved session stream). This is the blow of a game
        /// without the infection; with it, <see cref="InfectionRules.Strike"/> decides.
        /// </summary>
        public static Wound FromAttack(SurvivalState s, float damage, DeterministicRandom rng, float factor = 1f)
        {
            if (s.IsDead || damage <= 0.5f) return null;
            float chance = Math.Max(0.1f, Math.Min(0.8f, damage / 30f)) * factor;
            if (!rng.Chance(chance)) return null;
            float roll = rng.NextFloat();
            WoundKind kind = damage > 12f && roll < 0.2f ? WoundKind.Deep : roll < 0.6f ? WoundKind.Cut : WoundKind.Scratch;
            return Inflict(s, kind, AttackPlaces[rng.Range(0, AttackPlaces.Length)]);
        }

        /// <summary>The health it costs a game hour while it bleeds.</summary>
        public static float BleedPerHour(Wound w)
        {
            if (!w.Bleeding) return 0f;
            float rate = w.Kind == WoundKind.Cut || w.Kind == WoundKind.Bite ? CutBleedPerHour : w.Kind == WoundKind.Deep ? DeepBleedPerHour : w.Kind == WoundKind.Shard ? ShardBleedPerHour : ScratchBleedPerHour;
            return w.Dressed ? rate * 0.25f : rate;
        }

        public static bool IsBleeding(SurvivalState s)
        {
            foreach (Wound w in s.Wounds) if (BleedPerHour(w) > 0f) return true;
            return false;
        }

        public static bool IsInfected(SurvivalState s)
        {
            foreach (Wound w in s.Wounds) if (w.Infection >= Established) return true;
            return false;
        }

        /// <summary>Under a dressing that has got dirty: it keeps nothing out any more.</summary>
        public static bool DressingDirty(Wound w) => w.Dressed && w.DressingHours >= DressingLifeHours;

        /// <summary>Whether it has to be seen to before it gets worse: it no longer heals for the infection, or its dressing is dirty.</summary>
        public static bool GoingBad(Wound w) => w.Kind != WoundKind.Fracture && (w.Infection >= Established || DressingDirty(w));

        /// <summary>How many wounds anyone can see are infected.</summary>
        public static int ShowingInfection(SurvivalState s)
        {
            int n = 0;
            foreach (Wound w in s.Wounds) if (w.Infection >= InfectionShows) n++;
            return n;
        }

        /// <summary>Why it is not healing, or "" when it is.</summary>
        public static string Holding(Wound w)
        {
            if (w.Embedded) return "glass in it";
            if (w.Bleeding) return "bleeding";
            if (w.Infection >= Established) return "infected";
            if (w.Kind == WoundKind.Fracture && !w.Splinted) return "needs a splint";
            return "";
        }

        /// <summary>
        /// Advances every wound by <paramref name="hours"/> game hours: bleeding (health lost, returned), dressings getting
        /// dirty, infection taking hold and giving fever (sickness), and healing; healed wounds are removed and counted in
        /// <paramref name="healed"/>. <paramref name="infectionRate"/> and <paramref name="healRate"/> scale how fast they go
        /// bad and heal (skills, dirt, sleep).
        /// </summary>
        public static float Tick(SurvivalState s, float hours, out int healed, float infectionRate = 1f, float healRate = 1f)
        {
            healed = 0;
            if (s.IsDead || hours <= 0f || s.Wounds.Count == 0) return 0f;
            float blood = 0f;
            for (int i = s.Wounds.Count - 1; i >= 0; i--)
            {
                Wound w = s.Wounds[i];
                blood += BleedPerHour(w) * hours;
                if (w.Dressed)
                {
                    w.DressingHours += hours;
                    // A dressed deep wound clots in the end, even without stitches.
                    if (w.Kind == WoundKind.Deep && w.Bleeding && !w.Embedded && w.DressingHours >= ClotHours) w.Bleeding = false;
                }
                w.CleanHours = Math.Max(0f, w.CleanHours - hours);
                w.ExaminedHours = Math.Max(0f, w.ExaminedHours - hours);
                if (w.Kind != WoundKind.Fracture)
                {
                    if (w.Infection >= Established) w.Infection += InfectionGrowthPerHour * hours;
                    else if (w.CleanHours <= 0f)
                    {
                        float rate = InfectionPerHour * (w.Kind == WoundKind.Scratch ? 0.5f : w.Kind == WoundKind.Bite ? 1.5f : 1f) * infectionRate;
                        if (w.Dressed && !DressingDirty(w)) rate *= UnderDressing;
                        w.Infection += rate * hours;
                    }
                    w.Infection = Math.Min(100f, w.Infection);
                    if (w.Infection >= Established) s.Sickness = Math.Min(100f, s.Sickness + FeverPerHour * (w.Infection / 100f) * hours);
                }
                if (Holding(w).Length == 0)
                {
                    float rate = HealPerHour(w.Kind) * (w.Kind == WoundKind.Deep && !w.Stitched ? 0.5f : 1f) * healRate;
                    w.Severity -= rate * hours;
                    if (w.Severity <= 0f)
                    {
                        s.Wounds.RemoveAt(i);
                        healed++;
                    }
                }
            }
            if (blood > 0f) s.Health = Math.Max(0f, s.Health - blood);
            return blood;
        }

        /// <summary>Movement with the worst wound in a leg (1 with none).</summary>
        public static float SpeedFactor(SurvivalState s)
        {
            float f = 1f;
            foreach (Wound w in s.Wounds)
            {
                if (!IsLeg(w)) continue;
                switch (w.Kind)
                {
                    case WoundKind.Fracture: f = Math.Min(f, w.Splinted ? LegSplinted : LegBroken); break;
                    case WoundKind.Deep:
                    case WoundKind.Bite: f = Math.Min(f, w.Dressed || w.Stitched ? LegDressed : LegGashed); break;
                    case WoundKind.Cut:
                    case WoundKind.Shard: if (!w.Dressed) f = Math.Min(f, LegCut); break;
                }
            }
            return f;
        }

        /// <summary>
        /// What the worst wound in an arm or hand does to blows and aim: <paramref name="worst"/> with an open gash, bite or
        /// unsplinted break, half of it once that is dressed or splinted, 1 with none.
        /// </summary>
        public static float ArmFactor(SurvivalState s, float worst)
        {
            float hurt = 0f;
            foreach (Wound w in s.Wounds)
            {
                if (w.Kind == WoundKind.Scratch || !IsArm(w)) continue;
                bool bad = w.Kind == WoundKind.Deep || w.Kind == WoundKind.Bite || w.Kind == WoundKind.Fracture;
                float h = bad ? 1f : 0.35f;
                if ((w.Dressed || w.Splinted || w.Stitched) && !w.Embedded) h *= 0.5f;
                hurt = Math.Max(hurt, h);
            }
            return 1f + (worst - 1f) * hurt;
        }

        /// <summary>How much more a swing costs with a broken arm or hand (1 otherwise).</summary>
        public static float SwingCostFactor(SurvivalState s)
        {
            float f = 1f;
            foreach (Wound w in s.Wounds)
                if (w.Kind == WoundKind.Fracture && !IsLeg(w)) f = Math.Max(f, w.Splinted ? ArmSplinted : ArmBroken);
            return f;
        }

        // ------------------------------------------------------------------------------------------- what it is

        public static string KindWord(WoundKind k) =>
            k == WoundKind.Scratch ? "scratch" : k == WoundKind.Cut ? "cut" : k == WoundKind.Deep ? "deep gash" : k == WoundKind.Shard ? "glass cut" : k == WoundKind.Bite ? "bite" : "broken bone";

        /// <summary>"the cut on your left forearm", "your broken right leg".</summary>
        public static string Name(Wound w) =>
            w.Kind == WoundKind.Fracture ? $"your broken {w.Place}" : $"the {KindWord(w.Kind)} on your {w.Place}";

        /// <summary>"a cut on your left forearm", "a broken left leg": a wound just taken.</summary>
        public static string Fresh(Wound w) =>
            w.Kind == WoundKind.Fracture ? $"a broken {w.Place}" : $"a {KindWord(w.Kind)} on your {w.Place}";

        /// <summary>Whether the survivor can tell it is infected (it shows, or it was examined).</summary>
        public static bool InfectionKnown(Wound w) => w.Infection >= InfectionShows || (w.ExaminedHours > 0f && w.Infection >= 1f);

        /// <summary>One line for the wounds list: its state as the survivor sees it.</summary>
        public static string Describe(Wound w)
        {
            var bits = new List<string>();
            if (w.Embedded) bits.Add("glass in it");
            if (BleedPerHour(w) > 0f) bits.Add(w.Dressed ? "bleeding through the dressing" : "bleeding");
            if (w.Stitched) bits.Add("stitched");
            if (w.Splinted) bits.Add("splinted");
            if (w.Dressed) bits.Add(DressingDirty(w) ? "dressing dirty" : "dressed");
            if (w.CleanHours > 0f) bits.Add("clean");
            if (w.ExaminedHours > 0f) bits.Add(w.Infection >= 1f ? $"infection {w.Infection:0} %" : "no infection");
            else if (w.Infection >= InfectionShows) bits.Add("infected: red, hot and swollen");
            bits.Add(Holding(w).Length == 0 ? $"healing ({w.Severity:0} % to go)" : "not healing");
            string name = w.Kind == WoundKind.Fracture ? $"Broken {w.Place}" : char.ToUpperInvariant(KindWord(w.Kind)[0]) + KindWord(w.Kind).Substring(1) + " on the " + w.Place;
            return name + ": " + string.Join(", ", bits);
        }

        /// <summary>Whether a wound needs treating now: bleeding, glass in it, an infection, a dirty dressing or an unsplinted break.</summary>
        public static bool NeedsCare(SurvivalState s)
        {
            foreach (Wound w in s.Wounds)
                if (BleedPerHour(w) > 0f || w.Embedded || GoingBad(w) || (w.Kind == WoundKind.Fracture && !w.Splinted)) return true;
            return false;
        }

        /// <summary>The summary for the HUD: what needs seeing to first ("" when unhurt).</summary>
        public static string Status(SurvivalState s)
        {
            if (s.Wounds.Count == 0) return "";
            var bits = new List<string>();
            int bleeding = 0, fractures = 0, infected = 0, glass = 0, dirty = 0, stuck = 0;
            foreach (Wound w in s.Wounds)
            {
                if (BleedPerHour(w) > 0f) bleeding++;
                if (w.Kind == WoundKind.Fracture && !w.Splinted) fractures++;
                if (w.Embedded) glass++;
                if (!GoingBad(w)) continue;
                if (w.Infection >= Established && InfectionKnown(w)) infected++;
                else if (DressingDirty(w)) dirty++;
                else stuck++;
            }
            if (bleeding > 0) bits.Add(bleeding == 1 ? "bleeding" : $"bleeding from {bleeding} wounds");
            if (glass > 0) bits.Add("glass in a wound");
            if (infected > 0) bits.Add(infected == 1 ? "a wound infected" : $"{infected} wounds infected");
            if (dirty > 0) bits.Add(dirty == 1 ? "a dirty dressing" : $"{dirty} dirty dressings");
            if (stuck > 0) bits.Add(stuck == 1 ? "a wound not healing" : $"{stuck} wounds not healing");
            if (fractures > 0) bits.Add("a broken bone");
            if (bits.Count == 0) bits.Add(s.Wounds.Count == 1 ? "a wound healing" : $"{s.Wounds.Count} wounds healing");
            return string.Join(" · ", bits);
        }

        // ------------------------------------------------------------------------------------------- treatment

        public static readonly string[] InstrumentActs = { Extract, Suture, Lance, Examine, CutDressing };

        /// <summary>
        /// The first-aid acts an item can perform: a supply's one act, or an instrument's actions (any knife can cut a
        /// dressing off). Empty when it is not first aid.
        /// </summary>
        public static List<string> ActsOf(ItemDefinition item)
        {
            var acts = new List<string>();
            if (item == null) return acts;
            if (item.FirstAid != null && !string.IsNullOrEmpty(item.FirstAid.Act))
            {
                acts.Add(item.FirstAid.Act);
                return acts;
            }
            if (item.Tool == null) return acts;
            foreach (string a in InstrumentActs)
                if (item.Tool.Can(a)) acts.Add(a);
            if (!acts.Contains(CutDressing) && item.Tool.Can("cut")) acts.Add(CutDressing);
            return acts;
        }

        public static bool IsFirstAid(ItemDefinition item) => ActsOf(item).Count > 0;

        /// <summary>What a first-aid item does, for its details.</summary>
        public static string Explain(ItemDefinition item)
        {
            var bits = new List<string>();
            FirstAidStats f = item.FirstAid;
            foreach (string act in ActsOf(item))
                switch (act)
                {
                    case Dress:
                        bits.Add("dresses a wound: a cut stops bleeding, a deep gash bleeds slower until it clots" +
                                 (f != null && f.Fits == "small" ? " (scratches and cuts only)" : "") + (f != null && f.Cleans ? "; it cleans the wound too" : ""));
                        break;
                    case Disinfect: bits.Add("cleans an open wound so it does not go bad (dress it after)"); break;
                    case Antibiotic: bits.Add($"eases infected wounds (infection −{(f != null && f.Strength > 0f ? f.Strength : 30f):0})"); break;
                    case Stitch: bits.Add("stitches a gash closed, held in a needle holder or forceps"); break;
                    case Splint: bits.Add(f != null && f.Fits == "hand" ? "splints a broken hand or wrist" : "splints a broken bone so it can knit"); break;
                    case Extract: bits.Add("takes glass out of a wound"); break;
                    case Suture: bits.Add("holds a suture needle to stitch a gash closed"); break;
                    case Lance: bits.Add("lances an infected wound so it drains"); break;
                    case Examine: bits.Add("tells how infected each wound is before it shows"); break;
                    case CutDressing: bits.Add("cuts a dirty dressing off so a fresh one can go on"); break;
                }
            return bits.Count == 0 ? "" : "First aid: " + string.Join("; ", bits);
        }

        public static string Verb(string act)
        {
            switch (act)
            {
                case Dress: return "Dress";
                case Disinfect: return "Clean";
                case Antibiotic: return "Treat the infection in";
                case Stitch: case Suture: return "Stitch";
                case Splint: return "Splint";
                case Extract: return "Take the glass out of";
                case Lance: return "Lance";
                case Examine: return "Examine";
                case CutDressing: return "Cut the dressing off";
                default: return "Treat";
            }
        }

        /// <summary>Why <paramref name="act"/> (with the supply <paramref name="supply"/>, if any) cannot be done to the wound, or "".</summary>
        public static string Problem(SurvivalState s, Wound w, string act, FirstAidStats supply)
        {
            if (s.IsDead) return "You are dead.";
            if (w == null) return "There is no such wound.";
            bool fracture = w.Kind == WoundKind.Fracture;
            switch (act)
            {
                case Dress:
                    if (fracture) return "A dressing does nothing for a broken bone: it needs a splint.";
                    if (w.Embedded) return "Take the glass out first: a dressing would drive it in.";
                    if (supply != null && supply.Fits == "small" && (w.Kind == WoundKind.Deep || w.Kind == WoundKind.Bite)) return $"An adhesive bandage is far too small for a {KindWord(w.Kind)}.";
                    if (w.Dressed && !DressingDirty(w)) return "It is dressed already, and the dressing is still clean.";
                    if (w.Dressed) return "Cut the dirty dressing off first (medical scissors or a knife).";
                    return "";
                case Disinfect:
                    if (fracture) return "There is no open wound to clean on a broken bone.";
                    if (w.Embedded) return "Take the glass out first.";
                    if (w.Dressed) return "It is under a dressing: cut it off to clean the wound.";
                    if (w.CleanHours > 0f && w.Infection < 1f) return "It is clean already.";
                    return "";
                case Antibiotic:
                    foreach (Wound o in s.Wounds) if (o.Infection >= 1f) return "";
                    return "None of your wounds is infected.";
                case Stitch:
                case Suture:
                    if (w.Kind == WoundKind.Bite) return "A bite is left open to drain: clean it and dress it.";
                    if (w.Kind != WoundKind.Deep && w.Kind != WoundKind.Cut) return fracture ? "A broken bone is splinted, not stitched." : "It is too small to need stitches.";
                    if (w.Embedded) return "Take the glass out first.";
                    if (w.Stitched) return "It is stitched already.";
                    if (w.Dressed) return "It is under a dressing: cut it off to stitch the wound.";
                    return "";
                case Splint:
                    if (!fracture) return "Only a broken bone needs a splint.";
                    if (w.Splinted) return "It is splinted already.";
                    if (supply != null && supply.Fits == "hand" && !IsHand(w)) return "Too short to splint anything but a hand or a wrist.";
                    return "";
                case Extract:
                    return w.Embedded ? "" : "There is no glass in it.";
                case Lance:
                    if (fracture) return "There is nothing to lance on a broken bone.";
                    if (!InfectionKnown(w)) return w.Infection >= 1f ? "It does not look infected yet: examine it first." : "It is not infected.";
                    if (w.Dressed) return "It is under a dressing: cut it off first.";
                    return "";
                case Examine:
                    return "";
                case CutDressing:
                    return w.Dressed ? "" : "It has no dressing.";
                default:
                    return "That is not first aid.";
            }
        }

        /// <summary>
        /// Applies <paramref name="act"/> to the wound (the checks done: <see cref="Problem"/> was ""); returns what the
        /// survivor sees. A supply's <see cref="FirstAidStats.Strength"/> and <see cref="FirstAidStats.Cleans"/> count.
        /// </summary>
        public static string Apply(SurvivalState s, Wound w, string act, FirstAidStats supply)
        {
            string name = Name(w);
            switch (act)
            {
                case Dress:
                {
                    bool wasClean = w.CleanHours > 0f;
                    w.Dressed = true;
                    w.DressingHours = 0f;
                    if (w.Kind != WoundKind.Deep || w.Stitched) w.Bleeding = false;
                    if (supply != null && supply.Cleans)
                    {
                        w.CleanHours = DressingLifeHours;
                        w.Infection = Math.Max(0f, w.Infection - DisinfectClears);
                    }
                    else if (wasClean) w.CleanHours = DressingLifeHours;
                    string what = supply != null && supply.Cleans ? "dress and clean" : "dress";
                    return w.Bleeding ? $"You {what} {name}: the bleeding slows; it will clot under the dressing, or stitch it." : $"You {what} {name}: the bleeding stops.";
                }
                case Disinfect:
                    w.CleanHours = OpenCleanHours;
                    w.Infection = Math.Max(0f, w.Infection - (supply != null && supply.Strength > 0f ? supply.Strength : DisinfectClears));
                    return $"You clean {name}. Dress it to keep it clean.";
                case Antibiotic:
                {
                    float clears = supply != null && supply.Strength > 0f ? supply.Strength : 30f;
                    int eased = 0;
                    foreach (Wound o in s.Wounds)
                        if (o.Infection >= 1f)
                        {
                            o.Infection = Math.Max(0f, o.Infection - clears);
                            eased++;
                        }
                    return eased == 1 ? "The infection is eased." : $"The infection is eased in {eased} wounds.";
                }
                case Stitch:
                case Suture:
                    w.Stitched = true;
                    w.Bleeding = false;
                    return $"You stitch {name} closed: the bleeding stops.";
                case Splint:
                    w.Splinted = true;
                    return $"You splint {name}: it can knit now.";
                case Extract:
                    w.Embedded = false;
                    return $"You take the glass out of {name}. Dress it to stop the bleeding.";
                case Lance:
                    w.Infection = Math.Max(0f, w.Infection - LanceClears);
                    if (!w.Stitched && w.Kind != WoundKind.Scratch) w.Bleeding = true;
                    return $"You lance {name} and drain it: the infection eases, and it bleeds again.";
                case Examine:
                {
                    var notes = new List<string>();
                    foreach (Wound o in s.Wounds)
                    {
                        o.ExaminedHours = ExamineHours;
                        if (o.Kind != WoundKind.Fracture) notes.Add($"{KindWord(o.Kind)} on the {o.Place}: " + (o.Infection >= 1f ? $"infection {o.Infection:0} %" : "no infection"));
                    }
                    if (s.Sickness > 0f) notes.Add($"fever {s.Sickness:0} %");
                    return notes.Count == 0 ? "You examine yourself: nothing is infected." : "You examine yourself: " + string.Join("; ", notes) + ".";
                }
                case CutDressing:
                    w.Dressed = false;
                    w.DressingHours = 0f;
                    w.CleanHours = 0f;
                    return $"You cut the dressing off {name}.";
                default:
                    return "";
            }
        }

        /// <summary>The wound most in need of one of <paramref name="acts"/> (bleeding first, then glass, infection, broken bones), or -1.</summary>
        public static int MostPressing(SurvivalState s, IReadOnlyList<string> acts, FirstAidStats supply)
        {
            int best = -1;
            float score = float.MinValue;
            for (int i = 0; i < s.Wounds.Count; i++)
            {
                Wound w = s.Wounds[i];
                bool any = false;
                foreach (string act in acts)
                    if (Problem(s, w, act, supply).Length == 0) any = true;
                if (!any) continue;
                float sc = BleedPerHour(w) * 10f + (w.Embedded ? 50f : 0f) + w.Infection + (w.Kind == WoundKind.Fracture ? 30f : 0f) + w.Severity * 0.1f;
                if (sc <= score) continue;
                score = sc;
                best = i;
            }
            return best;
        }
    }
}
