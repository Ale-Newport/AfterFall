using System;

namespace Afterfall.Presentation.Art
{
    public static partial class ItemIconArt
    {
        /// <summary>
        /// The survivor's condition icons: light, simple shapes that read at 36 pixels on a coloured plate. False when
        /// <paramref name="name"/> is none of them.
        /// </summary>
        private static bool DrawCondition(IconCanvas art, string name)
        {
            Rgba bone = new Rgba(0.95f, 0.92f, 0.84f), dark = new Rgba(0.13f, 0.11f, 0.1f);
            switch (name)
            {
                case "cond_bleeding":
                    Part(art, l =>
                    {
                        Paint red = Paint.Shaded(new Rgba(0.86f, 0.14f, 0.12f), 25f, 20f, 75f, 90f, 0.3f);
                        l.Circle(50f, 62f, 27f, red);
                        l.Polygon(red, 50f, 8f, 74f, 50f, 26f, 50f);
                        l.Ellipse(40f, 62f, 5f, 11f, 20f, new Rgba(1f, 0.75f, 0.7f, 0.75f));
                    }, 2.5f, 0f);
                    return true;
                case "cond_infection":
                    // Three hooked arms around a core.
                    Part(art, l =>
                    {
                        Rgba green = new Rgba(0.66f, 0.86f, 0.28f);
                        for (int i = 0; i < 3; i++)
                        {
                            float a = -MathF.PI / 2f + i * MathF.PI * 2f / 3f;
                            float x = 50f + MathF.Cos(a) * 21f, y = 53f + MathF.Sin(a) * 21f;
                            l.Arc(x, y, 18f, 9f, a * 180f / MathF.PI + 55f, 250f, green);
                        }
                        l.Circle(50f, 53f, 9f, green);
                        l.Circle(50f, 53f, 4f, dark);
                    }, 2f, 0f);
                    return true;
                case "cond_wound":
                    // A plaster with the red skin spreading round it.
                    Part(art, l => l.Circle(50f, 50f, 38f, Paint.Radial(new Rgba(0.86f, 0.24f, 0.2f), new Rgba(0.6f, 0.62f, 0.2f), 50f, 50f, 38f)), 2f, 0f);
                    Part(art, l =>
                    {
                        l.RoundRect(50f, 50f, 74f, 25f, 12f, -38f, Paint.Shaded(new Rgba(0.93f, 0.78f, 0.6f), 20f, 25f, 80f, 75f, 0.2f));
                        l.RoundRect(50f, 50f, 24f, 21f, 3f, -38f, bone);
                    }, 2f, 0f);
                    return true;
                case "cond_fracture":
                    Part(art, l =>
                    {
                        Paint p = Paint.Shaded(bone, 15f, 15f, 85f, 85f, 0.2f);
                        l.Line(24f, 76f, 42f, 58f, 14f, p);
                        l.Circle(18f, 73f, 10f, p);
                        l.Circle(27f, 82f, 10f, p);
                        l.Line(59f, 43f, 76f, 24f, 14f, p);
                        l.Circle(73f, 18f, 10f, p);
                        l.Circle(82f, 27f, 10f, p);
                    }, 2.5f, 0f);
                    Part(art, l => l.Polyline(new Rgba(0.95f, 0.35f, 0.2f), 5f, 36f, 40f, 46f, 45f, 50f, 34f), 0f, 0f);
                    Part(art, l => l.Polyline(new Rgba(0.95f, 0.35f, 0.2f), 5f, 52f, 68f, 56f, 56f, 66f, 61f), 0f, 0f);
                    return true;
                case "cond_sick":
                    Face(art, new Rgba(0.6f, 0.78f, 0.36f), l =>
                    {
                        l.Line(30f, 38f, 42f, 44f, 5f, dark);
                        l.Line(70f, 38f, 58f, 44f, 5f, dark);
                        l.Polyline(dark, 5f, 30f, 66f, 37f, 60f, 44f, 67f, 51f, 60f, 58f, 67f, 65f, 60f, 71f, 66f);
                    });
                    return true;
                case "cond_cold":
                    Part(art, l =>
                    {
                        Rgba ice = new Rgba(0.74f, 0.91f, 1f);
                        for (int i = 0; i < 6; i++)
                        {
                            float a = i * MathF.PI / 3f + MathF.PI / 6f, cx = MathF.Cos(a), cy = MathF.Sin(a);
                            l.Line(50f, 50f, 50f + cx * 40f, 50f + cy * 40f, 7f, ice);
                            float bx = 50f + cx * 25f, by = 50f + cy * 25f;
                            for (int s = -1; s <= 1; s += 2)
                            {
                                float b = a + s * 0.85f;
                                l.Line(bx, by, bx + MathF.Cos(b) * 13f, by + MathF.Sin(b) * 13f, 5f, ice);
                            }
                        }
                    }, 1f, 0f);
                    return true;
                case "cond_hungry":
                    // Fork and knife.
                    Part(art, l =>
                    {
                        Paint p = Paint.Shaded(bone, 20f, 10f, 80f, 90f, 0.2f);
                        l.Line(33f, 44f, 33f, 88f, 9f, p);
                        foreach (float x in new[] { 22f, 33f, 44f }) l.Line(x, 12f, x, 32f, 5f, p);
                        l.RoundRect(33f, 37f, 27f, 13f, 6f, 0f, p);
                        l.Line(68f, 52f, 68f, 88f, 9f, p);
                        l.Polygon(p, 64f, 10f, 80f, 26f, 80f, 54f, 64f, 54f);
                    }, 2.2f, 0f);
                    return true;
                case "cond_thirsty":
                    // A glass with a finger of water left.
                    Part(art, l =>
                    {
                        l.Polygon(new Rgba(0.8f, 0.92f, 1f, 0.35f), 22f, 12f, 78f, 12f, 70f, 90f, 30f, 90f);
                        l.Polygon(new Rgba(0.3f, 0.62f, 0.95f), 28f, 66f, 72f, 66f, 70f, 88f, 30f, 88f);
                        l.Polyline(new Rgba(0.92f, 0.97f, 1f), 6f, 22f, 12f, 30f, 89f, 70f, 89f, 78f, 12f);
                    }, 1.5f, 0f);
                    return true;
                case "cond_pain":
                    // A jagged burst.
                    Part(art, l =>
                    {
                        var pts = new float[32];
                        for (int i = 0; i < 16; i++)
                        {
                            float a = -MathF.PI / 2f + i * MathF.PI / 8f, r = i % 2 == 1 ? 21f : i % 4 == 0 ? 45f : 36f;
                            pts[i * 2] = 50f + MathF.Cos(a) * r;
                            pts[i * 2 + 1] = 50f + MathF.Sin(a) * r;
                        }
                        l.Polygon(Paint.Radial(new Rgba(1f, 0.92f, 0.5f), new Rgba(0.95f, 0.3f, 0.12f), 50f, 50f, 40f), pts);
                    }, 2f, 0f);
                    return true;
                case "cond_panic":
                    Face(art, new Rgba(0.96f, 0.86f, 0.6f), l =>
                    {
                        foreach (float x in new[] { 35f, 65f })
                        {
                            l.Circle(x, 41f, 11f, new Rgba(1f, 1f, 1f));
                            l.Circle(x, 42f, 4.5f, dark);
                        }
                        l.Ellipse(50f, 70f, 9f, 12f, 0f, dark);
                    });
                    return true;
                case "cond_tired":
                    Part(art, l =>
                    {
                        Rgba blue = new Rgba(0.78f, 0.84f, 1f);
                        l.Polyline(blue, 9f, 14f, 44f, 48f, 44f, 14f, 86f, 50f, 86f);
                        l.Polyline(blue, 7f, 56f, 14f, 84f, 14f, 58f, 48f, 86f, 48f);
                    }, 1.5f, 0f);
                    return true;
                case "cond_stress":
                    // A head with a tangle over it.
                    Part(art, l =>
                    {
                        Paint p = Paint.Shaded(bone, 25f, 45f, 75f, 95f, 0.2f);
                        l.Circle(50f, 64f, 20f, p);
                        l.Polygon(p, 22f, 96f, 30f, 84f, 70f, 84f, 78f, 96f);
                    }, 2.2f, 0f);
                    Part(art, l =>
                    {
                        var pts = new float[64];
                        for (int i = 0; i < 32; i++)
                        {
                            float t = i / 31f, a = t * MathF.PI * 5.2f, r = 4f + 17f * t;
                            pts[i * 2] = 50f + MathF.Cos(a) * r * 1.45f;
                            pts[i * 2 + 1] = 25f + MathF.Sin(a) * r;
                        }
                        l.Polyline(new Rgba(0.98f, 0.5f, 0.24f), 4.5f, pts);
                    }, 0f, 0f);
                    return true;
                case "cond_bored":
                    Face(art, new Rgba(0.86f, 0.82f, 0.72f), l =>
                    {
                        foreach (float x in new[] { 35f, 65f })
                        {
                            l.Ellipse(x, 45f, 10f, 7f, 0f, new Rgba(1f, 1f, 1f));
                            l.Circle(x, 47f, 4.5f, dark);
                            l.Rect(x - 12f, 35f, x + 12f, 44f, new Rgba(0.72f, 0.67f, 0.57f));
                            l.Line(x - 12f, 44f, x + 12f, 44f, 3.5f, dark);
                        }
                        l.Line(36f, 69f, 64f, 69f, 5f, dark);
                    });
                    return true;
                case "cond_wet":
                    Part(art, l =>
                    {
                        Paint p = Paint.Shaded(new Rgba(0.42f, 0.72f, 0.98f), 15f, 10f, 85f, 90f, 0.3f);
                        Drop(l, 34f, 40f, 15f, p);
                        Drop(l, 69f, 32f, 11f, p);
                        Drop(l, 60f, 76f, 14f, p);
                    }, 2f, 0f);
                    return true;
                case "cond_toilet":
                    // A roll with a sheet hanging down.
                    Part(art, l => l.Polygon(Paint.Shaded(bone, 40f, 30f, 90f, 95f, 0.22f), 38f, 34f, 88f, 34f, 88f, 90f, 80f, 85f, 72f, 90f, 64f, 85f, 57f, 90f, 57f, 60f), 2f, 0f);
                    Part(art, l =>
                    {
                        l.Ellipse(38f, 36f, 24f, 26f, 0f, Paint.Shaded(bone.Lighter(0.4f), 14f, 10f, 62f, 62f, 0.18f));
                        l.Ellipse(38f, 36f, 9f, 10f, 0f, new Rgba(0.45f, 0.34f, 0.24f));
                    }, 2f, 0f);
                    return true;
                case "cond_dirty":
                    // A smear of mud and the smell off it.
                    Part(art, l =>
                    {
                        Paint mud = Paint.Shaded(new Rgba(0.52f, 0.37f, 0.2f), 15f, 55f, 85f, 95f, 0.3f);
                        l.Ellipse(50f, 80f, 38f, 13f, 0f, mud);
                        l.Circle(36f, 70f, 14f, mud);
                        l.Circle(58f, 66f, 18f, mud);
                    }, 2.5f, 0f);
                    Part(art, l =>
                    {
                        Rgba smell = new Rgba(0.78f, 0.84f, 0.42f);
                        foreach (float x in new[] { 24f, 50f, 76f }) l.Polyline(smell, 5f, x, 44f, x + 6f, 35f, x - 5f, 25f, x + 3f, 13f);
                    }, 0f, 0f);
                    return true;
                case "cond_overloaded":
                    // An iron weight.
                    Part(art, l => l.Ring(50f, 26f, 13f, 8f, Steel), 2f, 0f);
                    Part(art, l =>
                    {
                        l.Polygon(Paint.Shaded(Steel, 14f, 36f, 86f, 90f, 0.35f), 30f, 38f, 70f, 38f, 88f, 90f, 12f, 90f);
                        l.Line(38f, 66f, 62f, 66f, 6f, dark);
                    }, 2.4f, 0f);
                    return true;
                default: return false;
            }
        }

        private static void Face(IconCanvas art, Rgba skin, Action<IconCanvas> features)
        {
            Part(art, l => l.Circle(50f, 50f, 40f, Paint.Shaded(skin, 10f, 10f, 90f, 90f, 0.25f)), 2.2f, 0f);
            Part(art, features, 0f, 0f);
        }
    }
}
