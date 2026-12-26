using Afterfall.Core;
using Afterfall.Domain.Items;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The clouds that have a body: the smoke of a bomb, as far as the simulation says it reaches, and the fireballs of blasts
    /// with the smoke they leave. A fixed number of them, the oldest making room. <see cref="SmokePicture"/> draws them.
    /// </summary>
    internal sealed class SmokeClouds
    {
        internal const int Most = 6;

        /// <summary>Beyond this from the eye nothing is drawn (m).</summary>
        private const float SeenTo = 260f;

        /// <summary>Seconds without a word from the device after which its smoke goes on by itself.</summary>
        private const float Quiet = 0.3f;

        internal const int BillowCount = 9;

        /// <summary>One of them. Positions are metres from its middle, which moves with the world.</summary>
        internal sealed class Cloud
        {
            public Transform At;
            public bool Used, Blast, Indoors, Seen;
            public int Owner;
            public float Age, Seconds, Told;

            /// <summary>Smoke: how far it reaches and how high it stands. A blast: how large it is, 1 for a radius of 6 m.</summary>
            public float Radius, Height, Size;

            public float Reach, Thickness, Ceiling, Seed;
            public Vector3 Drift, Low, High;
            public Texture2D Plan;
            public float Away;
            public readonly Vector4[] Billows = new Vector4[BillowCount];
            public readonly MaterialPropertyBlock Look = new MaterialPropertyBlock();
        }

        private static readonly int PlanId = Shader.PropertyToID("_CloudPlan"), MiddleId = Shader.PropertyToID("_CloudMiddle"), StateId = Shader.PropertyToID("_CloudState"), DriftId = Shader.PropertyToID("_CloudDrift"),
            LowId = Shader.PropertyToID("_CloudLow"), HighId = Shader.PropertyToID("_CloudHigh"), SkyId = Shader.PropertyToID("_CloudSky"), SideId = Shader.PropertyToID("_CloudSide"), BillowsId = Shader.PropertyToID("_CloudBillows");

        /// <summary>Steps a ray takes through a cloud, by quality level.</summary>
        private static readonly int[] Steps = { 12, 20, 28, 34 };

        private readonly Cloud[] _clouds = new Cloud[Most];
        private readonly Vector4[] _plan = new Vector4[SmokeField.Side * SmokeField.Side];
        private readonly ushort[] _half = new ushort[SmokeField.Side * SmokeField.Side * 4];
        private readonly Plane[] _view = new Plane[6];
        private readonly SmokePicture _picture;
        private int _born;

        internal Cloud this[int i] => _clouds[i];

        /// <summary>Clouds there are now, and how many of them are in the picture.</summary>
        internal int There { get; private set; }

        internal int InView { get; private set; }

        internal SmokeClouds(Transform parent)
        {
            for (int i = 0; i < Most; i++)
            {
                var go = new GameObject("Cloud " + i);
                go.transform.SetParent(parent, false);
                _clouds[i] = new Cloud
                {
                    At = go.transform,
                    Plan = new Texture2D(SmokeField.Side, SmokeField.Side, TextureFormat.RGBAHalf, false, true) { name = "Cloud plan", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear }
                };
            }
            _picture = SmokePicture.Create(parent, this);
        }

        internal void Dispose()
        {
            foreach (Cloud c in _clouds) Object.Destroy(c.Plan);
            _picture.Dispose();
        }

        // ------------------------------------------------------------------ what makes them

        /// <summary>
        /// The smoke of a device that has been smoking for <paramref name="age"/> of its <paramref name="seconds"/>. Its owner says
        /// so every frame; when it falls silent the smoke thins out and is gone.
        /// </summary>
        internal void Smoke(int owner, SmokeField field, float seconds, float age)
        {
            Cloud c = null;
            for (int i = 0; i < Most; i++)
                if (_clouds[i].Used && !_clouds[i].Blast && _clouds[i].Owner == owner) c = _clouds[i];
            if (c == null)
            {
                c = Take(false);
                c.Owner = owner;
                c.At.position = field.Middle.ToUnity();
                c.Radius = field.Radius;
                c.Height = field.Height;
                c.Seconds = seconds;
                c.Drift = Vector3.zero;
                Plan(c, field, true);
            }
            c.Age = age;
            c.Told = Time.time;
        }

        /// <summary>
        /// A blast on the ground at <paramref name="at"/>, with what holds it in. Its size is that of a blast that reaches
        /// <paramref name="radius"/> metres.
        /// </summary>
        internal void Blast(Vector3 at, float radius, SmokeField field)
        {
            Cloud c = Take(true);
            c.Size = Mathf.Clamp(radius / 6f, 0.35f, 2f);
            c.At.position = at;
            c.Seconds = 8f + 5f * c.Size;
            c.Age = 0f;
            Plan(c, field, false);
            c.Drift = c.Indoors ? Vector3.zero : Wind.Now;
        }

        private Cloud Take(bool blast)
        {
            Cloud best = null;
            foreach (Cloud c in _clouds)
            {
                if (!c.Used)
                {
                    best = c;
                    break;
                }
                // The one with the least left to show, a blast's smoke before a bomb's.
                if (best == null || Left(c) < Left(best)) best = c;
            }
            best.Used = true;
            best.Blast = blast;
            best.Owner = 0;
            // Each of its own shape, but the same one whenever it is looked at.
            best.Seed = Mathf.Repeat(++_born * 1.618f, 7f);
            return best;
        }

        private static float Left(Cloud c) => c.Seconds - c.Age + (c.Blast ? 0f : 60f);

        // The plan the simulation works with, as a small picture: metres from the middle, open or walled off, floor and ceiling.
        private void Plan(Cloud c, SmokeField f, bool smoke)
        {
            const int side = SmokeField.Side;
            float ceiling = 1000f;
            for (int i = 0; i < _plan.Length; i++)
            {
                f.Square(i % side, i / side, out float far, out float open, out float floor, out float over);
                _plan[i] = new Vector4(Mathf.Min(far, 1000f), open, floor - f.Middle.Y, over - f.Middle.Y);
            }
            int middle = (side / 2) * side + side / 2;
            // It fills a room up to its ceiling. In the open the smoke of a bomb has a height of its own.
            c.Indoors = _plan[middle].w - _plan[middle].z < f.Height - 0.05f;
            if (c.Indoors) ceiling = _plan[middle].w;
            if (!smoke)
                // What the smoke of a bomb would not get to at all is walled off as well, or a blast would show through from the next room.
                for (int ring = 1; ring < side / 2; ring++)
                    for (int i = 0; i < _plan.Length; i++)
                    {
                        int x = i % side, z = i / side, dx = x < side / 2 ? side / 2 - 1 - x : x - side / 2, dz = z < side / 2 ? side / 2 - 1 - z : z - side / 2;
                        if (Mathf.Max(dx, dz) != ring || _plan[i].x < 900f) continue;
                        int inner = (z + (dz == ring ? z < side / 2 ? 1 : -1 : 0)) * side + x + (dx == ring ? x < side / 2 ? 1 : -1 : 0);
                        _plan[i].y = _plan[inner].y;
                        _plan[i].z = _plan[inner].z;
                        _plan[i].w = _plan[inner].w;
                    }
            for (int i = 0; i < _plan.Length; i++)
            {
                _half[i * 4] = Mathf.FloatToHalf(_plan[i].x);
                _half[i * 4 + 1] = Mathf.FloatToHalf(_plan[i].y);
                _half[i * 4 + 2] = Mathf.FloatToHalf(_plan[i].z);
                _half[i * 4 + 3] = Mathf.FloatToHalf(_plan[i].w);
            }
            c.Plan.SetPixelData(_half, 0);
            c.Plan.Apply(false, false);
            c.Ceiling = ceiling;
        }

        // ------------------------------------------------------------------ every frame

        internal void Update(Camera view, float dt)
        {
            There = 0;
            foreach (Cloud c in _clouds)
            {
                if (!c.Used) continue;
                if (c.Blast || Time.time - c.Told > Quiet) c.Age += dt;
                if (Move(c, dt)) There++;
                else c.Used = false;
            }
            if (There == 0) InView = 0;
            _picture.Show(There > 0 ? view : null);
        }

        /// <summary>
        /// Right before the camera draws: which of them it sees, how they look now, and in what order. False when it sees none;
        /// otherwise how near the nearest is, and whether the eye is in one.
        /// </summary>
        internal bool Look(Camera view, out float front, out bool inside)
        {
            InView = 0;
            Vector3 eye = view.transform.position;
            GeometryUtility.CalculateFrustumPlanes(view, _view);
            Color above = RenderSettings.ambientSkyColor.linear, around = RenderSettings.ambientEquatorColor.linear;
            float steps = Steps[Mathf.Clamp(QualitySettings.GetQualityLevel(), 0, Steps.Length - 1)];
            front = float.MaxValue;
            inside = false;
            foreach (Cloud c in _clouds)
            {
                c.Seen = false;
                if (!c.Used) continue;
                Vector3 middle = c.At.position;
                c.Away = Vector3.Distance(middle + (c.Low + c.High) * 0.5f, eye);
                var box = new Bounds(middle + (c.Low + c.High) * 0.5f, c.High - c.Low);
                if (c.Away > SeenTo || !GeometryUtility.TestPlanesAABB(_view, box)) continue;
                c.Seen = true;
                InView++;
                float gap = Mathf.Sqrt(box.SqrDistance(eye));
                front = Mathf.Min(front, gap);
                inside |= gap <= 0f;
                c.Look.SetTexture(PlanId, c.Plan);
                c.Look.SetVector(MiddleId, new Vector4(middle.x, middle.y, middle.z, steps));
                c.Look.SetVector(LowId, c.Low);
                c.Look.SetVector(HighId, c.High);
                c.Look.SetVector(SkyId, above);
                c.Look.SetVector(SideId, around);
                if (c.Blast)
                {
                    c.Look.SetVector(StateId, new Vector4(c.Age, c.Size, c.Seed, c.Ceiling));
                    c.Look.SetVector(DriftId, c.Drift);
                    c.Look.SetVectorArray(BillowsId, c.Billows);
                }
                else
                {
                    c.Look.SetVector(StateId, new Vector4(c.Reach, c.Thickness, c.Height, c.Age));
                    c.Look.SetVector(DriftId, new Vector4(c.Drift.x, c.Drift.y, c.Drift.z, c.Seed));
                }
            }
            // The far one first.
            for (int i = 1; i < Most; i++)
                for (int k = i; k > 0 && Order(_clouds[k]) > Order(_clouds[k - 1]); k--)
                    (_clouds[k], _clouds[k - 1]) = (_clouds[k - 1], _clouds[k]);
            return InView > 0;
        }

        private static float Order(Cloud c) => c.Used && c.Seen ? c.Away : -1f;

        private static bool Move(Cloud c, float dt)
        {
            if (c.Blast)
            {
                if (c.Age >= c.Seconds) return false;
                Billows(c);
                return true;
            }
            c.Reach = DeviceRules.SmokeReach(c.Radius, Mathf.Max(c.Age, 0f));
            c.Thickness = DeviceRules.SmokeThickness(c.Seconds, c.Age);
            if (c.Thickness < 0.012f) return false;
            if (!c.Indoors) c.Drift += Wind.Now * (dt * 0.3f);
            float wide = c.Reach + 0.95f;
            c.Low = new Vector3(-wide, -1.3f, -wide);
            c.High = new Vector3(wide, Mathf.Min(c.Height + 1.2f, c.Ceiling), wide);
            return true;
        }

        private static float Frac(float x) => x - Mathf.Floor(x);

        /// <summary>
        /// Where the nine billows of a blast are at its age: five make the ball, low and round, the others are thrown up and
        /// become the column.
        /// </summary>
        private static void Billows(Cloud c)
        {
            float t = c.Age, s = c.Size, thrown = 1f - Mathf.Exp(-t / 0.075f), risen = 1f - Mathf.Exp(-t / 2.6f);
            c.Low = new Vector3(1000f, 1000f, 1000f);
            c.High = -c.Low;
            for (int i = 0; i < BillowCount; i++)
            {
                float r = Frac(Mathf.Sin((i + 1) * 12.9898f + c.Seed * 7.1f) * 43758.547f), q = Frac(r * 57.31f), a = i * 2.399963f + c.Seed * 3f;
                bool ball = i < 5;
                float aside = (ball ? 0.8f + 1.2f * r : 0.4f + 0.75f * r) * s, up = (ball ? 0.5f + 0.95f * q : 1.5f + 0.45f * (i - 5)) * s;
                float climbs = (ball ? 0.9f + 1.5f * q : 2.3f + 1.05f * (i - 5)) * s;
                var at = new Vector3(Mathf.Cos(a) * aside * thrown, up * thrown + climbs * risen, Mathf.Sin(a) * aside * thrown);
                float wide = s * ((ball ? 0.85f + 0.8f * Frac(q * 31.7f) : 1f + 0.6f * q) * (0.25f + 0.75f * thrown) + (ball ? 0.34f + 0.14f * r : 0.4f + 0.06f * (i - 5)) * Mathf.Pow(t, 0.72f));
                // Under a ceiling it cannot rise: it runs out along it.
                float over = at.y + wide * 0.55f - c.Ceiling;
                if (over > 0f)
                {
                    at.y -= over;
                    at += new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (Mathf.Min(over, 2f) * 0.8f);
                }
                at += c.Drift * (t * Mathf.Clamp01(0.25f + at.y * 0.11f) * 0.8f);
                c.Billows[i] = new Vector4(at.x, at.y, at.z, wide);
                c.Low = Vector3.Min(c.Low, at - Vector3.one * wide);
                c.High = Vector3.Max(c.High, at + Vector3.one * wide);
            }
            c.Low.y = Mathf.Max(c.Low.y, -1.3f);
            c.High.y = Mathf.Min(c.High.y, c.Ceiling);
        }
    }
}
