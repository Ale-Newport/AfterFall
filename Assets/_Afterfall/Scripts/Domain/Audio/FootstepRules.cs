using System;

namespace Afterfall.Domain.Audio
{
    /// <summary>What is under a foot.</summary>
    public enum Ground
    {
        Grass,
        Leaves,
        Dirt,
        Mud,
        Sand,
        Gravel,
        Snow,
        Asphalt,
        Concrete,
        Tile,
        Wood,
        Metal,
        Water
    }

    /// <summary>Which sound a step makes and how loud it is.</summary>
    public static class FootstepRules
    {
        public const int Takes = 5;

        private static readonly string[] Names = { "grass", "leaves", "dirt", "mud", "sand", "gravel", "snow", "asphalt", "concrete", "tile", "wood", "metal", "water" };
        private static readonly string[][] Clips = MakeClips();

        private static string[][] MakeClips()
        {
            var clips = new string[Names.Length][];
            for (int g = 0; g < Names.Length; g++)
            {
                clips[g] = new string[Takes];
                for (int t = 0; t < Takes; t++) clips[g][t] = "step_" + Names[g] + t;
            }
            return clips;
        }

        public static string Name(Ground g) => Names[(int)g];

        /// <summary>The clip of a take, without building a new string.</summary>
        public static string Clip(Ground g, int take) => Clips[(int)g][((take % Takes) + Takes) % Takes];

        /// <summary>The next version: any but the last one, as one shoe never sounds the same twice in a row.</summary>
        public static int NextTake(int last, float chance)
        {
            int k = (int)(Math.Max(0f, Math.Min(0.999f, chance)) * (Takes - 1));
            return last < 0 ? k : (last + 1 + k) % Takes;
        }

        /// <summary>Crouched steps are placed, running steps strike.</summary>
        public static float Volume(bool crouched, bool sprinting, bool slow, float loadShare)
        {
            float v = crouched ? 0.32f : sprinting ? 1f : slow ? 0.45f : 0.68f;
            return v * (0.92f + 0.16f * Math.Max(0f, Math.Min(1.25f, loadShare)));
        }

        /// <summary>Straps and buckles are heard from this load on, in one step of three at first and in every step when full.</summary>
        public static float GearChance(float loadShare) => loadShare < 0.35f ? 0f : Math.Min(1f, 0.3f + (loadShare - 0.35f) * 1.2f);

        /// <summary>From the layer of the terrain that is strongest at a place.</summary>
        public static Ground OfTerrain(int layer, bool forest, float wet, float snow)
        {
            if (snow > 0.45f) return Ground.Snow;
            switch (layer)
            {
                case 0: return wet > 0.75f ? Ground.Mud : Ground.Grass;
                case 1: return wet > 0.75f ? Ground.Mud : forest ? Ground.Leaves : Ground.Dirt;
                case 2: return wet > 0.45f ? Ground.Mud : Ground.Dirt;
                case 3: return Ground.Concrete;
                case 4: return Ground.Grass;
                case 5: return Ground.Asphalt;
                case 6: return Ground.Gravel;
                case 7: return Ground.Gravel;
                case 8: return Ground.Snow;
                case 9: return Ground.Sand;
                case 10: return Ground.Concrete;
                case 11: return Ground.Asphalt;
                default: return Ground.Dirt;
            }
        }

        /// <summary>From the finish of a room's floor.</summary>
        public static Ground OfFinish(string finish) => finish == "tiles" ? Ground.Tile : finish == "concrete" ? Ground.Concrete : finish == "metal" ? Ground.Metal : Ground.Wood;

        /// <summary>Hard ground that a film of water makes splash.</summary>
        public static bool SplashesWhenWet(Ground g) => g == Ground.Asphalt || g == Ground.Concrete || g == Ground.Tile || g == Ground.Metal || g == Ground.Wood || g == Ground.Gravel;

        /// <summary>What tyres roll on.</summary>
        public static string RollClip(Ground g, float wet)
        {
            switch (g)
            {
                case Ground.Asphalt:
                case Ground.Concrete:
                case Ground.Tile:
                case Ground.Metal: return wet > 0.35f ? "loop_roll_wet" : "loop_roll_asphalt";
                case Ground.Gravel:
                case Ground.Leaves: return "loop_roll_gravel";
                default: return "loop_roll_soft";
            }
        }

        /// <summary>Loose ground: tyres throw it up instead of leaving rubber on it.</summary>
        public static bool Loose(Ground g) => !(g == Ground.Asphalt || g == Ground.Concrete || g == Ground.Tile || g == Ground.Metal || g == Ground.Wood);
    }
}
