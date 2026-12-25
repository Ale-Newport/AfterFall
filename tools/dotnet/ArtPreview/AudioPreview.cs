using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Afterfall.Domain.Audio;

/// <summary>
/// Writes every sound of the catalogue as a WAV file and measures it: peak, offset, loudness, where the energy lies, how it
/// starts and falls, and the join of a loop. What falls outside the bounds given in its recipe is reported. With pictures
/// ("sheets") of the spectra over time, because a spectrum can be looked at where nobody can listen.
/// </summary>
internal static class AudioPreview
{
    public static int Write(string outDir, string filter)
    {
        bool sheets = filter == "sheets";
        if (sheets) filter = null;
        var jobs = new List<(SoundRecipe Recipe, string Name)>();
        foreach (SoundRecipe r in SoundCatalogue.All)
            foreach (string name in SoundCatalogue.Names(r))
                if (filter == null || filter.Split(',').Any(f => name.StartsWith(f, StringComparison.Ordinal))) jobs.Add((r, name));
        if (filter == null || filter.StartsWith("speech", StringComparison.Ordinal))
            for (int s = 0; s < Speech.Voices; s++)
            {
                string clip = SoundCatalogue.SpeechClip("This is an emergency broadcast. Stay indoors, keep your doors locked, and wait for help.", s);
                jobs.Add((SoundCatalogue.Find(clip), clip));
            }
        var measures = new SoundMeasure[jobs.Count];
        var sounds = new SoundBuffer[jobs.Count];
        var took = new double[jobs.Count];
        Parallel.For(0, jobs.Count, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i =>
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            sounds[i] = jobs[i].Recipe.Render(jobs[i].Name);
            took[i] = watch.Elapsed.TotalMilliseconds;
            measures[i] = SoundMeasure.Of(sounds[i]);
        });
        var table = new StringBuilder();
        table.AppendLine($"{"sound",-28}{"bus",-11}{"s",7}{"peak",7}{"offset",9}{"LUFS",8}{"Hz",7}{"85% Hz",8}{"rise ms",9}{"fall ms",9}{"flat",7}{"seam",7}{"cpu ms",8}  faults");
        int bad = 0;
        double seconds = 0.0, bytes = 0.0, cpu = 0.0;
        for (int i = 0; i < jobs.Count; i++)
        {
            (SoundRecipe r, string name) = jobs[i];
            SoundMeasure m = measures[i];
            string faults = Faults(r, m);
            if (faults.Length > 0) bad++;
            seconds += m.Seconds;
            bytes += sounds[i].Samples.Length * 4.0;
            cpu += took[i];
            string label = name.StartsWith("speech:", StringComparison.Ordinal) ? "speech_" + name[7] : name;
            table.AppendLine(FormattableString.Invariant(
                $"{label,-28}{r.Bus,-11}{m.Seconds,7:0.00}{m.Peak,7:0.00}{m.Offset,9:0.0000}{m.Loudness,8:0.0}{m.Centroid,7:0}{m.Rolloff,8:0}{m.Attack * 1000f,9:0}{m.Fall * 1000f,9:0}{m.Flatness,7:0.000}{(r.Loop ? m.Seam : 0f),7:0.00}{took[i],8:0}  {faults}"));
            Wav(Path.Combine(outDir, label + ".wav"), sounds[i]);
        }
        table.AppendLine(FormattableString.Invariant($"{jobs.Count} sounds, {seconds:0} s, {bytes / 1048576.0:0.0} MB as floats, {cpu / 1000.0:0.0} s of computing, {bad} with faults"));
        File.WriteAllText(Path.Combine(outDir, "audio.txt"), table.ToString());
        Console.Write(table);
        if (sheets)
            foreach (var group in jobs.Select((j, i) => (j, i)).GroupBy(x => x.j.Recipe.Bus))
            {
                var ones = group.GroupBy(x => x.j.Recipe).Select(g => g.First()).ToList();
                for (int page = 0; page * 24 < ones.Count; page++)
                {
                    var list = ones.Skip(page * 24).Take(24).ToList();
                    Sheet(Path.Combine(outDir, $"sheet_{group.Key}_{page}.png"), list.Select(x => sounds[x.i]).ToList());
                    Console.WriteLine($"sheet_{group.Key}_{page}: " + string.Join(", ", list.Select(x => x.j.Name.StartsWith("speech:") ? "speech" : x.j.Name)));
                }
            }
        return bad == 0 ? 0 : 1;
    }

    private static string Faults(SoundRecipe r, SoundMeasure m)
    {
        if (m.Broken) return "not a number";
        var f = new List<string>();
        if (m.Peak > 0.96f) f.Add($"peak {m.Peak:0.00}");
        if (m.Peak < 0.02f) f.Add("silent");
        if (Math.Abs(m.Offset) > 0.004f) f.Add($"offset {m.Offset:0.000}");
        if (r.Loop && m.Seam > 1.5f) f.Add($"loop seam {m.Seam:0.00}");
        if (Math.Abs(m.Loudness - r.Loudness) > 2.5f) f.Add($"loudness {m.Loudness:0.0} instead of {r.Loudness:0.0}");
        string shape = r.Shape.Fault(m);
        if (shape.Length > 0) f.Add(shape);
        return string.Join("; ", f);
    }

    private static void Wav(string path, SoundBuffer s)
    {
        using var w = new BinaryWriter(File.Create(path));
        int bytes = s.Samples.Length * 2;
        w.Write(Encoding.ASCII.GetBytes("RIFF"));
        w.Write(36 + bytes);
        w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
        w.Write(16);
        w.Write((short)1);
        w.Write((short)s.Channels);
        w.Write(s.Rate);
        w.Write(s.Rate * s.Channels * 2);
        w.Write((short)(s.Channels * 2));
        w.Write((short)16);
        w.Write(Encoding.ASCII.GetBytes("data"));
        w.Write(bytes);
        foreach (float x in s.Samples) w.Write((short)Math.Round(Math.Max(-1f, Math.Min(1f, x)) * 32767f));
    }

    /// <summary>Spectra over time, six to a row: time to the right, 50 Hz at the bottom to 12 kHz at the top, the envelope in white below.</summary>
    private static void Sheet(string path, List<SoundBuffer> sounds)
    {
        const int w = 250, h = 170, gap = 6;
        int cols = 6, rows = (sounds.Count + cols - 1) / cols, width = cols * (w + gap) + gap, height = rows * (h + gap) + gap;
        var rgba = new byte[width * height * 4];
        for (int i = 0; i < width * height; i++)
        {
            rgba[i * 4] = rgba[i * 4 + 1] = rgba[i * 4 + 2] = 46;
            rgba[i * 4 + 3] = 255;
        }
        for (int s = 0; s < sounds.Count; s++)
        {
            float[] x = sounds[s].Mono();
            int ox = gap + s % cols * (w + gap), oy = gap + s / cols * (h + gap), rate = sounds[s].Rate;
            var columns = new double[w][];
            double top = 1e-12;
            var level = new float[w];
            for (int c = 0; c < w; c++)
            {
                int size = 2048, at = (int)((long)c * Math.Max(1, x.Length - 256) / w) - size / 4;
                var part = new float[size + 1];
                for (int i = 0; i < size; i++)
                {
                    int k = at + i;
                    part[i] = k >= 0 && k < x.Length ? x[k] : 0f;
                    if (i < size / 2) level[c] = Math.Max(level[c], Math.Abs(part[i]));
                }
                columns[c] = SoundMeasure.PowerSpectrum(part, size);
                foreach (double p in columns[c]) top = Math.Max(top, p);
            }
            for (int c = 0; c < w; c++)
            {
                for (int y = 0; y < h - 30; y++)
                {
                    double hz = 50.0 * Math.Pow(240.0, y / (double)(h - 31));
                    int bin = (int)Math.Round(hz / rate * 2048.0);
                    double p = bin < 1024 ? columns[c][bin] : 0.0, k = Math.Max(0.0, 1.0 + Math.Log10(p / top + 1e-12) / 6.0);
                    int o = ((oy + h - 31 - y) * width + ox + c) * 4;
                    rgba[o] = (byte)(255 * Math.Min(1.0, k * 1.6));
                    rgba[o + 1] = (byte)(255 * Math.Max(0.0, k * 1.7 - 0.7));
                    rgba[o + 2] = (byte)(255 * (k < 0.5 ? k * 0.9 : Math.Max(0.0, 0.9 - k) + Math.Max(0.0, k - 0.85) * 5.0));
                }
                for (int y = 0; y < 28; y++)
                {
                    int o = ((oy + h - 1 - y) * width + ox + c) * 4;
                    byte v = y < level[c] * 28f ? (byte)225 : (byte)18;
                    rgba[o] = rgba[o + 1] = rgba[o + 2] = v;
                }
            }
        }
        Png.Write(path, width, height, rgba);
    }
}
