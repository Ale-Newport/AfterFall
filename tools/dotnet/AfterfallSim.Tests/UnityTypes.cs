using System;

// The few Unity types the engine-independent parts of the picture use (SkyPalette), so that their tests run without
// Unity as well. Inside Unity's Test Runner the same tests use the real ones.
namespace UnityEngine
{
    public struct Color
    {
        public float r, g, b, a;

        public Color(float r, float g, float b, float a = 1f)
        {
            this.r = r;
            this.g = g;
            this.b = b;
            this.a = a;
        }

        public static Color Lerp(Color x, Color y, float t)
        {
            t = Mathf.Clamp01(t);
            return new Color(x.r + (y.r - x.r) * t, x.g + (y.g - x.g) * t, x.b + (y.b - x.b) * t, x.a + (y.a - x.a) * t);
        }

        public static Color operator *(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, c.a * k);
    }

    public struct Vector2
    {
        public float x, y;

        public Vector2(float x, float y)
        {
            this.x = x;
            this.y = y;
        }
    }

    public struct Vector3
    {
        public float x, y, z;

        public Vector3(float x, float y, float z)
        {
            this.x = x;
            this.y = y;
            this.z = z;
        }

        public Vector3 normalized => this * (1f / Mathf.Max(1e-9f, (float)Math.Sqrt(x * x + y * y + z * z)));

        public static Vector3 operator +(Vector3 a, Vector3 b) => new Vector3(a.x + b.x, a.y + b.y, a.z + b.z);

        public static Vector3 operator *(Vector3 a, float k) => new Vector3(a.x * k, a.y * k, a.z * k);

        public static Vector3 Lerp(Vector3 a, Vector3 b, float t) => a * (1f - Mathf.Clamp01(t)) + b * Mathf.Clamp01(t);
    }

    /// <summary>Turns about the vertical only.</summary>
    public struct Quaternion
    {
        private float _yaw;

        public static Quaternion Euler(float x, float y, float z)
        {
            if (x != 0f || z != 0f) throw new NotSupportedException("Only turns about the vertical");
            return new Quaternion { _yaw = y * Mathf.Deg2Rad };
        }

        public static Vector3 operator *(Quaternion q, Vector3 v)
        {
            float sin = Mathf.Sin(q._yaw), cos = Mathf.Cos(q._yaw);
            return new Vector3(v.x * cos + v.z * sin, v.y, v.z * cos - v.x * sin);
        }
    }

    public static class Mathf
    {
        public const float Deg2Rad = (float)(Math.PI / 180.0), Rad2Deg = (float)(180.0 / Math.PI);

        public static float Sin(float x) => (float)Math.Sin(x);

        public static float Cos(float x) => (float)Math.Cos(x);

        public static float Asin(float x) => (float)Math.Asin(x);

        public static float Max(float a, float b) => Math.Max(a, b);

        public static float Clamp(float x, float from, float to) => Math.Min(to, Math.Max(from, x));

        public static float Clamp01(float x) => Clamp(x, 0f, 1f);

        public static float Lerp(float a, float b, float t) => a + (b - a) * Clamp01(t);

        public static float InverseLerp(float a, float b, float x) => a == b ? 0f : Clamp01((x - a) / (b - a));

        public static float SmoothStep(float a, float b, float t)
        {
            t = Clamp01(t);
            return a + (b - a) * (t * t * (3f - 2f * t));
        }
    }
}
