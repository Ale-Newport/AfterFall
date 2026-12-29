using System;
using System.Collections.Generic;
using System.IO;
using Afterfall.Presentation.Art;

/// <summary>
/// The lettering of signs as the game shows it: one sample per pixel, no smoothing, from across the street and along the wall.
/// </summary>
internal static class SignPreview
{
    private const int Wide = 1100, High = 130;

    internal static int Write(string outDir)
    {
        // Name, capital height, bold; then how far away and at what angle to the wall it is seen.
        var signs = new (string Text, float Cap, bool Bold)[] { ("Tanner Police Station", 0.3f, false), ("Tanner Police Station", 0.3f, true), ("Tanner Police Station", 0.48f, true), ("ABCDEFGHIJKLMNOPQRSTUVWXYZ", 0.48f, true), ("0123456789 – ' . , : / & é", 0.48f, true),
            ("184 Iron Avenue", 0.2f, false), ("184 Iron Avenue", SignLetters.Fit("184 Iron Avenue", 2.44f, 0.24f, true), true) };
        var views = new (float Away, float Angle)[] { (6f, 90f), (14f, 35f), (22f, 90f), (22f, 35f), (22f, 14f) };
        var image = new byte[Wide * High * signs.Length * views.Length * 4];
        for (int v = 0; v < views.Length; v++)
            for (int s = 0; s < signs.Length; s++)
                Draw(image, (v * signs.Length + s) * High, signs[s], views[v].Away, views[v].Angle);
        Png.Write(Path.Combine(outDir, "signs.png"), Wide, High * signs.Length * views.Length, image);
        return 0;
    }

    private static void Draw(byte[] image, int top, (string Text, float Cap, bool Bold) sign, float away, float angle)
    {
        // The strokes on the wall, in metres from the middle of the line.
        var triangles = new List<float[]>();
        float pen = -SignLetters.Width(sign.Text, sign.Bold) * 0.5f;
        for (int i = 0; i < sign.Text.Length; i++)
        {
            SignLetters.Glyph g = SignLetters.Of(sign.Text[i], sign.Bold);
            for (int k = 0; g != null && k < g.Triangles.Length; k += 3)
            {
                var t = new float[6];
                for (int c = 0; c < 3; c++)
                {
                    t[c * 2] = (pen + g.Points[g.Triangles[k + c] * 2]) * sign.Cap;
                    t[c * 2 + 1] = (g.Points[g.Triangles[k + c] * 2 + 1] - 0.5f) * sign.Cap;
                }
                triangles.Add(t);
            }
            pen += SignLetters.Advance(sign.Text, i, sign.Bold);
        }
        // A lens of 52 degrees on 900 lines, aimed at the middle of the sign.
        double pixel = 2 * Math.Tan(26 * Math.PI / 180) / 900, sin = Math.Sin(angle * Math.PI / 180), cos = Math.Cos(angle * Math.PI / 180);
        for (int y = 0; y < High; y++)
            for (int x = 0; x < Wide; x++)
            {
                double across = (x - Wide / 2 + 0.5) * pixel, up = -(y - High / 2 + 0.5) * pixel;
                // Where the ray meets the wall: the eye stands back by away * sin and to the side by away * cos.
                double along = away * across / (sin - across * cos), depth = away + along * cos;
                float u = (float)along, h = (float)(up * depth);
                bool lit = depth > 0.1 && triangles.Exists(t => Inside(t, u, h));
                int at = ((top + y) * Wide + x) * 4;
                image[at] = lit ? (byte)255 : (byte)(y == 0 ? 90 : 48);
                image[at + 1] = lit ? (byte)246 : (byte)(y == 0 ? 90 : 78);
                image[at + 2] = lit ? (byte)230 : (byte)(y == 0 ? 90 : 112);
                image[at + 3] = 255;
            }
    }

    private static bool Inside(float[] t, float x, float y)
    {
        float Side(int a, int b) => (t[b * 2] - t[a * 2]) * (y - t[a * 2 + 1]) - (t[b * 2 + 1] - t[a * 2 + 1]) * (x - t[a * 2]);
        float p = Side(0, 1), q = Side(1, 2), r = Side(2, 0);
        return (p >= 0f && q >= 0f && r >= 0f) || (p <= 0f && q <= 0f && r <= 0f);
    }
}
