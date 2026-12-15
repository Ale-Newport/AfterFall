namespace Afterfall.Domain.World
{
    /// <summary>Seeded material fields for version-three terrain paint. Safe to share between tile workers.</summary>
    public sealed class BasinSurfaceNoise
    {
        public const int PaintVersion = 1;
        private readonly FastNoiseLite _soil;
        private readonly FastNoiseLite _outcrops;

        public BasinSurfaceNoise(int seed)
        {
            _soil = Field(unchecked(seed + 501), 0.013f, 3);
            _outcrops = Field(unchecked(seed + 502), 0.051f, 2);
        }

        private static FastNoiseLite Field(int seed, float frequency, int octaves)
        {
            var field = new FastNoiseLite(seed);
            field.SetNoiseType(FastNoiseLite.NoiseType.OpenSimplex2S);
            field.SetFrequency(frequency);
            field.SetFractalType(FastNoiseLite.FractalType.FBm);
            field.SetFractalOctaves(octaves);
            return field;
        }

        public float Soil(float x, float z) => _soil.GetNoise(x, z);
        public float Outcrops(float x, float z) => _outcrops.GetNoise(x, z);
    }
}
