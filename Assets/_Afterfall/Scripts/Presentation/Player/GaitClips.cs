using System;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// Motion-captured clips from the CMU Graphics Lab Motion Capture Database, converted by
    /// tools/mocap/convert_cmu.py into the rig's own pose parameters (pelvis offset and swing, chest and
    /// head swing, upper arms and elbows, ankle targets and foot pitch): a walk, a run, a creeping walk
    /// for crouching and a limp for the infected (gait cycles of <see cref="Clip.stride"/> metres, played
    /// by distance so a planted foot stays still at any speed); standing (a loop played by time); and
    /// stepping round on the spot to the left and right (one cycle per <see cref="Clip.degrees"/>, played
    /// by the angle turned). The <c>-afterfall-procedural-gait</c> flag turns them all off.
    /// </summary>
    public static class GaitClips
    {
        [Serializable]
        public sealed class Frame
        {
            public float[] pelvis = new float[3], pelvisRot = new float[3], chestRot = new float[3], headRot = new float[3];
            public float[] armL = new float[3], armR = new float[3], footL = new float[3], footR = new float[3];
            public float foreL, foreR, pitchL, pitchR;
        }

        [Serializable]
        public sealed class Clip
        {
            public string name = "", source = "", kind = "gait";
            public float stride, duration, speed, degrees;

            /// <summary>The pelvis's mean height above the ground (rig metres): compares clips of one subject.</summary>
            public float height;
            public Frame[] frames = Array.Empty<Frame>();

            [NonSerialized] internal bool MeanDone;
            [NonSerialized] internal Sample MeanSample;
            [NonSerialized] private bool _meanDone;
            [NonSerialized] private float _armMeanL, _armMeanR;

            /// <summary>The upper arm's mean forward/back angle over the cycle (degrees), the centre its swing is measured from.</summary>
            public float ArmMean(bool left)
            {
                if (!_meanDone)
                {
                    _meanDone = true;
                    foreach (Frame f in frames)
                    {
                        _armMeanL += f.armL[0];
                        _armMeanR += f.armR[0];
                    }
                    _armMeanL /= Mathf.Max(1, frames.Length);
                    _armMeanR /= Mathf.Max(1, frames.Length);
                }
                return left ? _armMeanL : _armMeanR;
            }
        }

        /// <summary>A pose sampled from the clips (rig parameters, before the rig's own posture is added).</summary>
        public struct Sample
        {
            public Vector3 Pelvis, PelvisRot, ChestRot, HeadRot, ArmL, ArmR, FootL, FootR;
            public float ForeL, ForeR, PitchL, PitchR;
        }

        public static bool Enabled = Array.IndexOf(Environment.GetCommandLineArgs(), "-afterfall-procedural-gait") < 0;

        private static bool _loaded;
        private static Clip _walk, _run, _idle, _crouch, _limp, _turnLeft, _turnRight;

        public static Clip Walk
        {
            get
            {
                Load();
                return _walk;
            }
        }

        public static Clip Run
        {
            get
            {
                Load();
                return _run;
            }
        }

        public static bool Available => Enabled && Walk != null && Run != null;

        /// <summary>Standing (a loop), or null when off or missing.</summary>
        public static Clip Idle => Get(ref _idle);

        /// <summary>A careful creeping walk, for moving while crouched.</summary>
        public static Clip Crouch => Get(ref _crouch);

        /// <summary>A walk with a limp, for the infected.</summary>
        public static Clip Limp => Get(ref _limp);

        /// <summary>Stepping round on the spot (to the left: negative degrees; to the right: positive).</summary>
        public static Clip TurnLeft => Get(ref _turnLeft);

        public static Clip TurnRight => Get(ref _turnRight);

        private static Clip Get(ref Clip c)
        {
            Load();
            return Enabled ? c : null;
        }

        private static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            _walk = Read("walk");
            _run = Read("run");
            _idle = Read("idle");
            _crouch = Read("crouch");
            _limp = Read("limp");
            _turnLeft = Read("turn_left");
            _turnRight = Read("turn_right");
        }

        private static Clip Read(string name)
        {
            var text = Resources.Load<TextAsset>("Characters/Motion/" + name);
            if (text == null) return null;
            Clip c = JsonUtility.FromJson<Clip>(text.text);
            if (c == null || c.frames.Length < 2) return null;
            switch (c.kind)
            {
                case "loop": return c.duration > 0.5f ? c : null;
                case "turn": return Mathf.Abs(c.degrees) > 10f ? c : null;
                default: return c.stride > 0.1f ? c : null;
            }
        }

        /// <summary>How much of the run is mixed in at a speed (m/s): all walk below 2 m/s, all run above 3.6.</summary>
        public static float RunWeight(float speed) => Mathf.Clamp01((speed - 2f) / 1.6f);

        /// <summary>Metres per full gait cycle. At a sprint, cover more ground in flight.</summary>
        public static float Stride(float speed)
        {
            if (speed <= 3.6f) return Mathf.Lerp(Walk.stride, Run.stride, RunWeight(speed));
            float cycles = Mathf.Lerp(3.6f / Run.stride, 2f, Mathf.InverseLerp(3.6f, PlayerCharacter.SprintSpeed, speed));
            return speed / cycles;
        }

        // Phase remains in capture space across changes of speed. During the first half of each
        // step the planted foot tracks the ground at the original rate. Only the flight portion
        // stretches. Integrate across step boundaries without depending on the rendering rate.
        public static float Advance(float phase, float speed, float dt)
        {
            float stride = Stride(speed);
            if (speed <= 3.6f) return Mathf.Repeat(phase + speed * dt / stride, 1f);
            float step = phase * 2f;
            float foot = Mathf.Floor(step);
            float planted = Run.stride * .25f;
            float airborne = stride * .5f - planted;
            float u = (step - foot) * 2f;
            float distance = foot * stride * .5f + Mathf.Min(1, u) * planted + Mathf.Max(0, u - 1) * airborne;
            distance = Mathf.Repeat(distance + speed * dt, stride);
            foot = distance < stride * .5f ? 0f : 1f;
            distance -= foot * stride * .5f;
            u = distance < planted ? distance / planted : 1f + (distance - planted) / airborne;
            return foot * .5f + u * .25f;
        }

        /// <summary>The walk and run mixed at <paramref name="phase"/> (0..1, from the left heel strike).</summary>
        public static Sample At(float phase, float runWeight)
        {
            if (runWeight <= 0f) return At(Walk, phase);
            if (runWeight >= 1f) return At(Run, phase);
            return Mix(At(Walk, phase), At(Run, phase), runWeight);
        }

        /// <summary>One clip at <paramref name="phase"/> (0..1 through its cycle or loop).</summary>
        public static Sample At(Clip c, float phase)
        {
            int n = c.frames.Length;
            float f = Mathf.Repeat(phase, 1f) * n;
            int i0 = Mathf.FloorToInt(f) % n, i1 = (i0 + 1) % n;
            float t = f - Mathf.Floor(f);
            Frame a = c.frames[i0], b = c.frames[i1];
            return new Sample
            {
                Pelvis = V(a.pelvis, b.pelvis, t),
                PelvisRot = V(a.pelvisRot, b.pelvisRot, t),
                ChestRot = V(a.chestRot, b.chestRot, t),
                HeadRot = V(a.headRot, b.headRot, t),
                ArmL = V(a.armL, b.armL, t),
                ArmR = V(a.armR, b.armR, t),
                FootL = V(a.footL, b.footL, t),
                FootR = V(a.footR, b.footR, t),
                ForeL = Mathf.Lerp(a.foreL, b.foreL, t),
                ForeR = Mathf.Lerp(a.foreR, b.foreR, t),
                PitchL = Mathf.Lerp(a.pitchL, b.pitchL, t),
                PitchR = Mathf.Lerp(a.pitchR, b.pitchR, t)
            };
        }

        /// <summary>Two samples mixed: <paramref name="t"/> 0 is <paramref name="a"/>, 1 is <paramref name="b"/> (beyond 1 exaggerates).</summary>
        public static Sample Mix(Sample a, Sample b, float t) => new Sample
        {
            Pelvis = Vector3.LerpUnclamped(a.Pelvis, b.Pelvis, t),
            PelvisRot = Vector3.LerpUnclamped(a.PelvisRot, b.PelvisRot, t),
            ChestRot = Vector3.LerpUnclamped(a.ChestRot, b.ChestRot, t),
            HeadRot = Vector3.LerpUnclamped(a.HeadRot, b.HeadRot, t),
            ArmL = Vector3.LerpUnclamped(a.ArmL, b.ArmL, t),
            ArmR = Vector3.LerpUnclamped(a.ArmR, b.ArmR, t),
            FootL = Vector3.LerpUnclamped(a.FootL, b.FootL, t),
            FootR = Vector3.LerpUnclamped(a.FootR, b.FootR, t),
            ForeL = Mathf.LerpUnclamped(a.ForeL, b.ForeL, t),
            ForeR = Mathf.LerpUnclamped(a.ForeR, b.ForeR, t),
            PitchL = Mathf.LerpUnclamped(a.PitchL, b.PitchL, t),
            PitchR = Mathf.LerpUnclamped(a.PitchR, b.PitchR, t)
        };

        /// <summary>The clip's average pose over all its frames (the centre its motion moves about).</summary>
        public static Sample Mean(Clip c)
        {
            if (c.MeanDone) return c.MeanSample;
            Sample m = At(c, 0f);
            int n = c.frames.Length;
            for (int i = 1; i < n; i++) m = Mix(m, At(c, i / (float)n), 1f / (i + 1));
            c.MeanSample = m;
            c.MeanDone = true;
            return m;
        }

        private static Vector3 V(float[] a, float[] b, float t) =>
            a.Length < 3 || b.Length < 3 ? Vector3.zero : Vector3.Lerp(new Vector3(a[0], a[1], a[2]), new Vector3(b[0], b[1], b[2]), t);
    }
}
