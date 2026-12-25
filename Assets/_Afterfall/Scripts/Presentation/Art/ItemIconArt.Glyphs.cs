using System;

namespace Afterfall.Presentation.Art
{
    /// <summary>Small UI symbols drawn in the same style as the item icons (recipe arrows, locks, bare hands, time).</summary>
    public static partial class ItemIconArt
    {
        /// <summary>Renders a UI glyph: "arrow", "lock", "hand", "clock", a map symbol or a condition icon (anything else draws a dot).</summary>
        public static IconCanvas RenderGlyph(string name, int size)
        {
            var art = new IconCanvas(size);
            Rgba bone = new Rgba(0.88f, 0.84f, 0.74f);
            switch (name)
            {
                case "arrow":
                    Part(art, l =>
                    {
                        l.RoundRect(40f, 50f, 50f, 16f, 4f, 0f, Paint.Shaded(bone, 15f, 42f, 65f, 58f, 0.2f));
                        l.Polygon(Paint.Shaded(bone, 55f, 22f, 90f, 78f, 0.2f), 56f, 22f, 90f, 50f, 56f, 78f);
                    }, 3f, 0f);
                    break;
                case "lock":
                    Part(art, l =>
                    {
                        l.Arc(50f, 42f, 17f, 8f, 180f, 180f, Paint.Shaded(Steel, 30f, 20f, 70f, 50f, 0.3f));
                        l.Line(33f, 42f, 33f, 50f, 8f, Steel.Darker(0.1f));
                        l.Line(67f, 42f, 67f, 50f, 8f, Steel.Darker(0.2f));
                    }, 2f, 0f);
                    Part(art, l =>
                    {
                        Rgba brass = new Rgba(0.84f, 0.66f, 0.28f);
                        l.RoundRect(50f, 66f, 52f, 40f, 6f, 0f, Paint.Shaded(brass, 24f, 46f, 76f, 86f, 0.28f));
                        l.Circle(50f, 62f, 6f, new Rgba(0.2f, 0.15f, 0.08f));
                        l.Polygon(new Rgba(0.2f, 0.15f, 0.08f), 46f, 64f, 54f, 64f, 52f, 76f, 48f, 76f);
                    }, 2.4f, 0.4f);
                    break;
                case "hand":
                    Part(art, l =>
                    {
                        Rgba skin = new Rgba(0.86f, 0.66f, 0.50f);
                        Paint p = Paint.Shaded(skin, 20f, 10f, 80f, 90f, 0.25f);
                        l.RoundRect(50f, 62f, 44f, 42f, 14f, 0f, p);
                        float[] fingers = { 33f, 45f, 56f, 67f };
                        float[] tops = { 28f, 18f, 20f, 30f };
                        for (int i = 0; i < 4; i++) l.Line(fingers[i], 56f, fingers[i], tops[i], 10f, p);
                        l.Line(28f, 70f, 14f, 50f, 11f, p);
                        Inside(l, d =>
                        {
                            for (int i = 1; i < 4; i++) d.Line(fingers[i] - 5.5f, 56f, fingers[i] - 5.5f, tops[i] + 8f, 1.2f, skin.Darker(0.4f).WithAlpha(0.6f));
                        });
                    }, 2.4f, 0f);
                    break;
                case "clock":
                    Part(art, l =>
                    {
                        l.Circle(50f, 50f, 36f, Paint.Shaded(new Rgba(0.82f, 0.66f, 0.30f), 14f, 14f, 86f, 86f, 0.25f));
                        l.Circle(50f, 50f, 29f, Paint.Shaded(bone.Lighter(0.3f), 21f, 21f, 79f, 79f, 0.12f));
                        for (int i = 0; i < 12; i++)
                        {
                            float a = i * MathF.PI / 6f;
                            l.Line(50f + MathF.Cos(a) * 23f, 50f + MathF.Sin(a) * 23f, 50f + MathF.Cos(a) * 26f, 50f + MathF.Sin(a) * 26f, i % 3 == 0 ? 3f : 1.6f, Ink.WithAlpha(0.7f));
                        }
                        l.Line(50f, 50f, 50f, 30f, 4f, Ink);
                        l.Line(50f, 50f, 64f, 56f, 4f, Ink);
                        l.Circle(50f, 50f, 3.5f, new Rgba(0.75f, 0.2f, 0.15f));
                    }, 2.4f, 0f);
                    break;
                case "map_player":
                    // An arrowhead pointing up (north on a north-up map); the UI rotates it to the heading.
                    Part(art, l => l.Polygon(Paint.Shaded(new Rgba(1f, 0.62f, 0.18f), 30f, 10f, 70f, 90f, 0.25f), 50f, 8f, 82f, 88f, 50f, 70f, 18f, 88f), 3f, 0f);
                    break;
                case "map_waypoint":
                    Part(art, l =>
                    {
                        l.Polygon(Paint.Shaded(new Rgba(1f, 0.84f, 0.3f), 20f, 10f, 80f, 90f, 0.3f), 50f, 8f, 88f, 50f, 50f, 92f, 12f, 50f);
                        l.Circle(50f, 50f, 10f, new Rgba(0.45f, 0.28f, 0.05f));
                    }, 3f, 0f);
                    break;
                case "map_marker":
                    Part(art, l =>
                    {
                        Paint red = Paint.Shaded(new Rgba(0.92f, 0.3f, 0.24f), 25f, 12f, 75f, 70f, 0.3f);
                        l.Polygon(red, 30f, 50f, 70f, 50f, 50f, 94f);
                        l.Circle(50f, 38f, 26f, red);
                        l.Circle(50f, 38f, 10f, new Rgba(0.98f, 0.94f, 0.86f));
                    }, 3f, 0f);
                    break;
                case "map_bookmark":
                    Part(art, l =>
                    {
                        var pts = new float[20];
                        for (int i = 0; i < 10; i++)
                        {
                            float a = -MathF.PI / 2f + i * MathF.PI / 5f;
                            float r = i % 2 == 0 ? 42f : 18f;
                            pts[i * 2] = 50f + MathF.Cos(a) * r;
                            pts[i * 2 + 1] = 52f + MathF.Sin(a) * r;
                        }
                        l.Polygon(Paint.Shaded(new Rgba(0.4f, 0.82f, 0.95f), 15f, 10f, 85f, 90f, 0.3f), pts);
                    }, 3f, 0f);
                    break;
                case "map_settlement":
                    Part(art, l =>
                    {
                        Paint wall = Paint.Shaded(new Rgba(0.55f, 0.85f, 0.45f), 20f, 40f, 80f, 90f, 0.25f);
                        l.RoundRect(50f, 66f, 56f, 40f, 3f, 0f, wall);
                        l.Polygon(Paint.Shaded(new Rgba(0.35f, 0.6f, 0.28f), 15f, 10f, 85f, 50f, 0.25f), 50f, 12f, 88f, 48f, 12f, 48f);
                        l.RoundRect(50f, 74f, 14f, 24f, 2f, 0f, new Rgba(0.2f, 0.3f, 0.15f));
                    }, 3f, 0f);
                    break;
                case "map_vehicle":
                    // A car seen from above, nose up.
                    Part(art, l =>
                    {
                        Rgba dark = new Rgba(0.12f, 0.12f, 0.13f);
                        foreach (float x in new[] { 28f, 72f })
                            foreach (float y in new[] { 30f, 72f })
                                l.RoundRect(x, y, 12f, 20f, 3f, 0f, dark);
                        l.RoundRect(50f, 51f, 44f, 76f, 12f, 0f, Paint.Shaded(new Rgba(0.35f, 0.78f, 0.95f), 28f, 13f, 72f, 89f, 0.3f));
                        l.RoundRect(50f, 38f, 34f, 14f, 4f, 0f, new Rgba(0.15f, 0.25f, 0.32f));
                        l.RoundRect(50f, 70f, 32f, 10f, 3f, 0f, new Rgba(0.15f, 0.25f, 0.32f));
                    }, 3f, 0f);
                    break;
                case "map_dot":
                    // White so the UI can tint it per kind.
                    Part(art, l => l.Circle(50f, 50f, 30f, new Rgba(1f, 1f, 1f)), 3f, 0f);
                    break;
                default:
                    if (DrawCondition(art, name)) break;
                    Part(art, l => l.Circle(50f, 50f, 20f, Paint.Shaded(bone, 30f, 30f, 70f, 70f, 0.25f)), 2f, 0f);
                    break;
            }
            art.Outline(3f, Ink.WithAlpha(0.92f));
            art.Shadow(1.5f, 3f, 5f, new Rgba(0f, 0f, 0f, 0.45f));
            return art;
        }
    }
}
