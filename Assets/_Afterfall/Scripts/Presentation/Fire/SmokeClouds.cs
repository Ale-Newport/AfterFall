using Afterfall.Core;
using Afterfall.Domain.Items;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The clouds that have a body: the smoke of a bomb, as far and as thick as the simulation says, and the fireballs of blasts
    /// with the smoke they leave. A fixed number of each. <see cref="SmokePicture"/> draws them. Who stands in the smoke of a bomb
    /// sees no farther than the simulation lets them, wherever the camera behind them hangs; only they themselves are never lost.
    /// </summary>
    internal sealed class SmokeClouds
    {
        /// <summary>Room for the smoke of so many bombs, and for so many blasts, which no smoke takes away.</summary>
        internal const int Smokes = 12, Blasts = 6, Most = Smokes + Blasts;

        /// <summary>Beyond this from the eye nothing is drawn (m).</summary>
        private const float SeenTo = 260f;

        /// <summary>Seconds without a word from the device after which its smoke goes on by itself.</summary>
        private const float Quiet = 0.3f;

        /// <summary>One more bomb than there is room for gets the place of the farthest only if it is nearer by this much, or they would take it from each other in turn.</summary>
        private const float Nearer = 0.8f;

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
            public SmokeField Field;
            public int Drawn;
            public Texture2D Plan;
            public float Away;

            /// <summary>The survivor in it: how deep they stand in it, how much of what is before them is taken away, and how high it stands for their eye.</summary>
            public float Within, Veil, Stands;

            public readonly Vector4[] Billows = new Vector4[BillowCount];
            public readonly MaterialPropertyBlock Look = new MaterialPropertyBlock();
        }

        private static readonly int PlanId = Shader.PropertyToID("_CloudPlan"), MiddleId = Shader.PropertyToID("_CloudMiddle"), StateId = Shader.PropertyToID("_CloudState"), DriftId = Shader.PropertyToID("_CloudDrift"),
            LowId = Shader.PropertyToID("_CloudLow"), HighId = Shader.PropertyToID("_CloudHigh"), SkyId = Shader.PropertyToID("_CloudSky"), SideId = Shader.PropertyToID("_CloudSide"), BillowsId = Shader.PropertyToID("_CloudBillows"),
            WhoId = Shader.PropertyToID("_CloudWho"), CloseId = Shader.PropertyToID("_CloudClose");

        /// <summary>Steps a ray takes through a cloud, by quality level, and in how many clouds in view it takes all of them.</summary>
        private static readonly int[] Steps = { 12, 20, 28, 34 };

        private const float Whole = 2f;

        private readonly Cloud[] _clouds = new Cloud[Most];
        private readonly ushort[] _half = new ushort[SmokeField.Side * SmokeField.Side * 4];
        private readonly Plane[] _view = new Plane[6];
        private readonly SmokePicture _picture;
        private Vector3 _who, _eye;
        private float _clear = 0.5f, _follows, _share = 1f, _several;
        private int _born;

        internal Cloud this[int i] => _clouds[i];

        /// <summary>Clouds there are now, and how many of them are in the picture.</summary>
        internal int There { get; private set; }

        internal int InView { get; private set; }

        /// <summary>Left out of the picture (the tour: what would be seen without them).</summary>
        internal bool Hidden { get; set; }

        /// <summary>How far the smoke closes in round the survivor in the picture: 0 not at all, 1 to the distance at which the simulation hides somebody.</summary>
        internal float Within { get; private set; }

        internal SmokeClouds(Transform parent)
        {
            for (int i = 0; i < Most; i++)
            {
                var go = new GameObject("Cloud " + i);
                go.transform.SetParent(parent, false);
                _clouds[i] = new Cloud
                {
                    At = go.transform,
                    Blast = i >= Smokes,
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
            foreach (Cloud known in _clouds)
                if (known.Used && !known.Blast && known.Owner == owner) c = known;
            if (c == null)
            {
                Vector3 at = field.Middle.ToUnity();
                c = Room(at);
                if (c == null) return;
                c.Used = true;
                c.Owner = owner;
                c.At.position = at;
                c.Radius = field.Radius;
                c.Height = field.Height;
                c.Seconds = seconds;
                c.Drift = Vector3.zero;
                c.Field = null;
                // Each of its own shape, but the same one whenever it is looked at.
                c.Seed = Mathf.Repeat(owner * 1.618f, 7f);
            }
            if (c.Field != field) Take(c, field);
            c.Age = age;
            c.Told = Time.time;
        }

        /// <summary>
        /// A blast on the ground at <paramref name="at"/>, with what holds it in. Its size is that of a blast that reaches
        /// <paramref name="radius"/> metres.
        /// </summary>
        internal void Blast(Vector3 at, float radius, SmokeField field)
        {
            Cloud c = null;
            foreach (Cloud known in _clouds)
            {
                if (!known.Blast) continue;
                if (!known.Used)
                {
                    c = known;
                    break;
                }
                // Too many at once: the one with the least left to show makes room.
                if (c == null || known.Seconds - known.Age < c.Seconds - c.Age) c = known;
            }
            c.Used = true;
            c.Size = Mathf.Clamp(radius / 6f, 0.35f, 2f);
            c.Seed = Mathf.Repeat(++_born * 1.618f, 7f);
            c.At.position = at;
            c.Seconds = 8f + 5f * c.Size;
            c.Age = 0f;
            Take(c, field);
            c.Drift = c.Indoors ? Vector3.zero : Wind.Now;
        }

        /// <summary>A free place for the smoke of one more bomb, or that of the farthest there is; null when all are nearer than it.</summary>
        private Cloud Room(Vector3 at)
        {
            Cloud farthest = null;
            float most = 0f;
            foreach (Cloud c in _clouds)
            {
                if (c.Blast) continue;
                if (!c.Used) return c;
                float away = Vector3.Distance(c.At.position, _eye);
                if (away <= most) continue;
                most = away;
                farthest = c;
            }
            return Vector3.Distance(at, _eye) < most * Nearer - 1f ? farthest : null;
        }

        private static void Take(Cloud c, SmokeField field)
        {
            c.Field = field;
            c.Drawn = -1;
            c.Ceiling = field.Overhead;
            // It fills a room up to its ceiling. In the open the smoke of a bomb has a height of its own.
            c.Indoors = field.Overhead < SmokeField.Shut;
        }

        /// <summary>The plan the simulation works with, as a small picture (<see cref="SmokeField.Square"/>), a little farther than the smoke has got.</summary>
        private void Plan(Cloud c, float to)
        {
            SmokeField f = c.Field;
            f.Spread(to);
            if (c.Drawn == f.Version) return;
            c.Drawn = f.Version;
            const int side = SmokeField.Side;
            for (int i = 0; i < side * side; i++)
            {
                f.Square(i % side, i / side, out float far, out float open, out float floor, out float over);
                _half[i * 4] = Mathf.FloatToHalf(far);
                _half[i * 4 + 1] = Mathf.FloatToHalf(open);
                _half[i * 4 + 2] = Mathf.FloatToHalf(floor);
                _half[i * 4 + 3] = Mathf.FloatToHalf(over);
            }
            c.Plan.SetPixelData(_half, 0);
            c.Plan.Apply(false, false);
        }

        // ------------------------------------------------------------------ every frame

        /// <summary>
        /// Where the survivor stands and how many metres round their middle they (or the vehicle they sit in) fill, and whether the
        /// camera looks after them: 0 from the strategic view or in flight.
        /// </summary>
        internal void Follow(Vector3 who, float clear, float follows)
        {
            _who = who;
            _clear = clear;
            _follows = follows;
        }

        internal void Update(Camera view, float dt)
        {
            _eye = view.transform.position;
            There = 0;
            Within = 0f;
            int bombs = 0;
            foreach (Cloud c in _clouds)
            {
                if (!c.Used) continue;
                if (c.Blast || Time.time - c.Told > Quiet) c.Age += dt;
                if (Move(c, dt))
                {
                    There++;
                    if (!c.Blast) bombs++;
                }
                else
                {
                    c.Used = false;
                    c.Field = null;
                }
            }
            if (There == 0) InView = 0;
            _several = Mathf.MoveTowards(_several, bombs > 1 ? 1f : 0f, dt * 2f);
            _share = Mathf.MoveTowards(_share, Mathf.Clamp(Mathf.Sqrt(Whole / Mathf.Max(InView, 1)), 0.45f, 1f), dt);
            _picture.Show(There > 0 ? view : null);
        }

        /// <summary>Right before the camera draws: which of them it sees, how they look now, and in what order. False when it sees none.</summary>
        internal bool Look(Camera view)
        {
            InView = 0;
            if (Hidden) return false;
            Vector3 eye = view.transform.position;
            GeometryUtility.CalculateFrustumPlanes(view, _view);
            Color above = RenderSettings.ambientSkyColor.linear, around = RenderSettings.ambientEquatorColor.linear;
            // Under the moon the tone curve darkens grass and walls far more than something as bright as smoke, which would shine of itself.
            float hour = Mathf.Lerp(0.42f, 1f, Mathf.InverseLerp(0.06f, 0.24f, above.g));
            above *= hour;
            around *= hour;
            above.a = hour;
            float steps = Mathf.Round(Steps[Mathf.Clamp(QualitySettings.GetQualityLevel(), 0, Steps.Length - 1)] * _share);
            foreach (Cloud c in _clouds)
            {
                c.Seen = false;
                if (!c.Used) continue;
                Vector3 middle = c.At.position;
                if (!c.Blast) Close(c, eye - middle);
                c.Away = Vector3.Distance(middle + (c.Low + c.High) * 0.5f, eye);
                var box = new Bounds(middle + (c.Low + c.High) * 0.5f, c.High - c.Low);
                if (c.Within <= 0f && (c.Away > SeenTo || !GeometryUtility.TestPlanesAABB(_view, box))) continue;
                c.Seen = true;
                InView++;
                Vector3 who = _who - middle;
                c.Look.SetTexture(PlanId, c.Plan);
                c.Look.SetVector(MiddleId, new Vector4(middle.x, middle.y, middle.z, steps));
                c.Look.SetVector(LowId, new Vector4(c.Low.x, c.Low.y, c.Low.z, _several));
                c.Look.SetVector(HighId, c.High);
                c.Look.SetVector(SkyId, above);
                c.Look.SetVector(SideId, around);
                c.Look.SetVector(WhoId, new Vector4(who.x, who.y, who.z, _clear));
                if (c.Blast)
                {
                    c.Look.SetVector(StateId, new Vector4(c.Age, c.Size, c.Seed, c.Ceiling));
                    c.Look.SetVector(DriftId, c.Drift);
                    c.Look.SetVector(CloseId, new Vector4(0f, 0f, _follows, 1f));
                    c.Look.SetVectorArray(BillowsId, c.Billows);
                }
                else
                {
                    c.Look.SetVector(StateId, new Vector4(c.Reach, c.Thickness, c.Stands, c.Age));
                    c.Look.SetVector(DriftId, new Vector4(c.Drift.x, c.Drift.y, c.Drift.z, c.Seed));
                    c.Look.SetVector(CloseId, new Vector4(c.Within, c.Veil, _follows, c.Height / c.Stands));
                }
            }
            // The far one first.
            for (int i = 1; i < Most; i++)
                for (int k = i; k > 0 && Order(_clouds[k]) > Order(_clouds[k - 1]); k--)
                    (_clouds[k], _clouds[k - 1]) = (_clouds[k - 1], _clouds[k]);
            return InView > 0;
        }

        private static float Order(Cloud c) => c.Used && c.Seen ? c.Away : -1f;

        /// <summary>
        /// The camera hangs behind and above the survivor, often over the smoke they stand in. By how deep they stand in it the smoke
        /// closes round them in the picture and rises past the eye.
        /// </summary>
        private void Close(Cloud c, Vector3 eye)
        {
            c.Within = c.Veil = 0f;
            c.Stands = c.Height;
            if (_follows > 0f)
            {
                Vector3 feet = _who - c.At.position;
                float inIt = (Thick(c, feet, 0.9f) + Thick(c, feet, 1.5f)) * 0.5f, before = Thick(c, new Vector3(eye.x, feet.y, eye.z), 1.2f);
                c.Within = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.1f, 0.75f, inIt)) * _follows;
                c.Veil = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.02f, 0.3f, Mathf.Max(inIt, before)));
                Within = Mathf.Max(Within, c.Within);
                float share = Mathf.Min(1f, new Vector2(eye.x, eye.z).magnitude / (c.Reach + SmokeField.Rim)), over = Mathf.Min((eye.y + 1.3f) / Mathf.Max(Mathf.Sqrt(1f - share * share * 0.8f), 0.55f), 8f);
                c.Stands = Mathf.Lerp(c.Height, Mathf.Max(c.Height, over), c.Within);
            }
            // As far as its billows stand out over its rim (AfterfallCloudAt).
            float wide = c.Reach + 1.55f;
            c.Low = new Vector3(-wide, -1.3f - SmokeField.Rim, -wide);
            // Under a ceiling it goes no higher than that; up a stair it may.
            c.High = new Vector3(wide, c.Stands + 1.2f, wide);
        }

        private static float Thick(Cloud c, Vector3 feet, float up)
        {
            Vec3 m = c.Field.Middle;
            return c.Field.Thick(new Vec3(m.X + feet.x, m.Y + feet.y + up, m.Z + feet.z), c.Reach);
        }

        private bool Move(Cloud c, float dt)
        {
            if (c.Blast)
            {
                if (c.Age >= c.Seconds) return false;
                // It is thrown out in a tenth of a second: what is in its way is looked for just before it gets there.
                Plan(c, (1.8f + 34f * c.Age) * Mathf.Max(c.Size, 0.7f));
                Billows(c);
                return true;
            }
            c.Reach = DeviceRules.SmokeReach(c.Radius, Mathf.Max(c.Age, 0f));
            c.Thickness = DeviceRules.SmokeThickness(c.Seconds, c.Age);
            if (c.Thickness < 0.012f) return false;
            Plan(c, c.Reach + 1.3f);
            if (!c.Indoors) c.Drift += Wind.Now * (dt * 0.3f);
            return true;
        }

        private static float Frac(float x) => x - Mathf.Floor(x);

        /// <summary>
        /// Where the nine billows of a blast are at its age: five make the ball, low and round, the others are thrown up and
        /// become the column. Two of the ball stay down, or the whole of it would lift off the ground.
        /// </summary>
        private static void Billows(Cloud c)
        {
            float t = c.Age, s = c.Size, thrown = 1f - Mathf.Exp(-t / 0.075f), risen = 1f - Mathf.Exp(-t / 2.6f);
            c.Low = new Vector3(1000f, 1000f, 1000f);
            c.High = -c.Low;
            for (int i = 0; i < BillowCount; i++)
            {
                float r = Frac(Mathf.Sin((i + 1) * 12.9898f + c.Seed * 7.1f) * 43758.547f), q = Frac(r * 57.31f), a = i * 2.399963f + c.Seed * 3f;
                bool ball = i < 5, foot = i < 2;
                float aside = (ball ? 0.8f + 1.2f * r : 0.4f + 0.75f * r) * s, up = (foot ? 0.4f + 0.3f * q : ball ? 0.5f + 0.95f * q : 1.5f + 0.45f * (i - 5)) * s;
                float climbs = (foot ? 0.2f + 0.3f * q : ball ? 0.9f + 1.5f * q : 2.3f + 1.05f * (i - 5)) * s;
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
