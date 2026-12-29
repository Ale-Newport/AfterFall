using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Numerics;
using Afterfall.Presentation.Art;

/// <summary>Pictures of the vehicles, and what each costs.</summary>
internal static class CarPreview
{
    private static readonly Dictionary<string, (float X, float Y, float Z)> Views = new()
    {
        ["front"] = (-3.6f, 1.55f, 4.6f), ["side"] = (-7.2f, 1.2f, 0f), ["rear"] = (-3.7f, 1.7f, -4.6f), ["nose"] = (0.3f, 1.1f, 6.4f), ["tail"] = (0.3f, 1.2f, -6.4f), ["top"] = (-2.6f, 5.6f, 1.6f),
        ["right"] = (3.6f, 1.55f, 4.6f), ["left0"] = (-40f, 0.9f, 0f), ["back0"] = (0f, 0.9f, -40f), ["front0"] = (0f, 0.9f, 40f)
    };

    public static int Write(string dir, string filter)
    {
        string[] words = (filter ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries);
        bool clay = words.Contains("clay");
        int level = words.Contains("l1") ? 1 : words.Contains("l2") ? 2 : words.Contains("l3") ? 3 : 0;
        string[] visuals = CarForge.Visuals.Where(v => words.Length == 0 || words.Contains(v)).ToArray();
        if (visuals.Length == 0) visuals = CarForge.Visuals.ToArray();
        string[] views = Views.Keys.Concat(new[] { "wheel", "door", "seat", "open", "lamp", "back", "pillar", "hood", "post", "mirror", "round", "dent", "jamb", "gate", "window", "plate", "plate4", "plate12" }).Where(words.Contains).ToArray();
        if (views.Length == 0) views = new[] { "front", "side", "rear", "wheel", "door" };
        if (words.Contains("wrecks")) return Wrecks(dir, level, views, words);
        foreach (string visual in visuals)
        {
            var watch = Stopwatch.StartNew();
            CarModel car = Drawn(l => CarForge.Make(visual, l), level);
            double ms = watch.Elapsed.TotalMilliseconds;
            int body = 0, all = 0;
            foreach (CarPart p in car.Parts().Concat(car.Turning))
            {
                all += p.Mesh.Triangles;
                if (p == car.Body) body = p.Mesh.Triangles;
            }
            all += 4 * (car.WheelLeft?.Mesh.Triangles ?? 0);
            car.Bounds(out Vector3 low, out Vector3 high);
            Console.WriteLine($"{visual,-10} level {level}: {all} triangles (body {body}, wheel {car.WheelLeft?.Mesh.Triangles}), {ms:0} ms, from {low} to {high}");
            if (words.Contains("figures"))
            {
                Figures(car.Figures);
                continue;
            }
            if (words.Contains("dented")) Dent(car);
            if (words.Contains("count"))
            {
                foreach (CarPart p in car.Parts().Append(car.WheelLeft).Where(p => p != null))
                    Console.WriteLine("  " + p.Name + ": " + string.Join(", ", p.Mesh.Solid.Concat(p.Mesh.Glass).Where((_, i) => i % 3 == 0).GroupBy(i => (CarStuff)(int)p.Mesh.Vertices[i].K.X).OrderByDescending(g => g.Count()).Select(g => $"{g.Key} {g.Count()}")));
                continue;
            }
            Vector3 middle = new Vector3(0f, (low.Y + high.Y) * 0.42f, 0f);
            float k = (high.Z - low.Z) / 4.5f;
            foreach (string view in views)
            {
                var picture = new CarPicture(1280, 760) { Clay = clay, Faces = words.Contains("faces") };
                float open = view == "door" || view == "open" || view == "seat" || view == "jamb" ? 1f : 0f;
                picture.Add(car, Matrix4x4.Identity, new CarLook { Paint = Paint(visual), Wear = 0.2f, Dirt = 0.35f, Smashed = words.Contains("smashed") }, view == "seat" ? 0f : open, view == "open" || view == "back" || view == "gate" ? 1f : 0f, view == "wheel" ? 20f : 0f);
                Vector3 eye, at = middle;
                float fov = 34f;
                CarFigures f = car.Figures;
                switch (view)
                {
                    case "wheel":
                        at = f.Wheels[0] + new Vector3(-0.1f, 0.05f, 0f);
                        eye = at + new Vector3(-1.5f, 0.45f, 0.75f);
                        break;
                    case "door":
                        at = f.Seat + new Vector3(0.1f, 0.62f, 0.2f);
                        eye = at + new Vector3(-2.1f, 0.62f, -0.55f);
                        fov = 48f;
                        break;
                    case "seat":
                        eye = f.Eye;
                        at = eye + new Vector3(0f, visual == "atv" ? -0.306f : -0.176f, 1f);
                        fov = 63f;
                        break;
                    case "open":
                        eye = new Vector3(-4.2f, 2.6f, 4.4f) * k;
                        fov = 44f;
                        break;
                    case "back":
                        eye = new Vector3(-1.6f, 1.9f, -4.4f) * k;
                        at = new Vector3(0f, 0.7f, low.Z + 0.4f);
                        break;
                    case "pillar":
                        at = new Vector3(-0.75f, high.Y * 0.63f, -1.45f);
                        eye = at + new Vector3(-0.9f, 0.55f, -0.75f);
                        break;
                    case "jamb":
                        // The upper edges of the opening of a door and of the door itself.
                        at = f.Eye + new Vector3(-0.35f, -0.1f, 0.25f);
                        eye = at + new Vector3(-2.2f, 0.75f, -1.9f);
                        fov = 30f;
                        break;
                    case "gate":
                        // Into the open back.
                        at = new Vector3(0f, high.Y * 0.62f, low.Z + 0.5f);
                        eye = at + new Vector3(1.6f, 0.9f, -3.4f);
                        fov = 30f;
                        break;
                    case "dent":
                        // Where Dent hits it from the side.
                        at = new Vector3(-f.Side, 0.75f, -0.6f);
                        eye = at + new Vector3(-2.6f, 0.75f, 1.3f);
                        break;
                    case "window":
                        at = f.Eye + new Vector3(-0.4f, -0.16f, 0.1f);
                        eye = at + new Vector3(-1.3f, 0.35f, 0.25f);
                        break;
                    case "plate":
                    case "plate4":
                    case "plate12":
                        // As the game shows it at that distance through its lens.
                        at = f.Plates[0].Pose.Translation;
                        eye = at + Vector3.Normalize(new Vector3(-0.35f, 0.3f, 1f)) * (view == "plate" ? 1.6f : view == "plate4" ? 4f : 12f);
                        fov = view == "plate" ? 34f : 42f;
                        break;
                    case "mirror":
                        at = f.Eye + new Vector3(-0.62f, -0.12f, 0.6f);
                        eye = at + new Vector3(-0.35f, 0.2f, -0.9f);
                        break;
                    case "post":
                        eye = f.Eye;
                        at = eye + new Vector3(-0.8f, -0.12f, -0.5f);
                        fov = 68f;
                        break;
                    case "round":
                        // Looking round from the seat, past the other one.
                        eye = f.Eye + new Vector3(0.3f, 0.05f, 0f);
                        at = eye + new Vector3(0.12f, -0.25f, -1f);
                        fov = 62f;
                        break;
                    case "hood":
                        at = new Vector3(-0.72f, f.BonnetTip.Y + 0.12f, f.BonnetBack);
                        eye = at + new Vector3(-0.7f, 0.6f, 1f);
                        break;
                    case "lamp":
                        at = new Vector3(-0.6f, 0.6f, high.Z - 0.1f);
                        eye = at + new Vector3(-0.8f, 0.45f, 1.6f);
                        break;
                    default:
                        (float x, float y, float z) = Views[view];
                        eye = new Vector3(x, y, z) * k;
                        break;
                }
                if (view.EndsWith('0')) fov = view == "left0" ? 6.4f : 4.4f;
                Png.Write(Path.Combine(dir, $"{visual}{(level > 0 ? "-l" + level : "")}{(words.Contains("dented") ? "-dented" : "")}-{view}.png"), 1280, 760, picture.Render(eye, at, fov));
            }
        }
        return 0;
    }

    /// <summary>A model at a level; the one after the last is the mesh of few faces.</summary>
    private static CarModel Drawn(Func<int, CarModel> make, int level)
    {
        CarModel car = make(Math.Min(level, CarForge.Levels - 1));
        if (level < CarForge.Levels) return car;
        var few = new CarModel { Visual = car.Visual, Level = level, Figures = car.Figures };
        few.Body.Mesh = CarForge.Few(car);
        return few;
    }

    private static int Wrecks(string dir, int level, string[] views, string[] words)
    {
        for (int i = 0; i < CarForge.Wrecks; i++)
        {
            var watch = Stopwatch.StartNew();
            int number = i;
            CarModel car = Drawn(l => CarForge.Wreck(number, l, words.Contains("picked")), level);
            car.Body.Mesh.Bounds(out Vector3 low, out Vector3 high);
            Console.WriteLine($"wreck {i} ({car.Visual}) level {level}: {car.Body.Mesh.Triangles} triangles, {watch.Elapsed.TotalMilliseconds:0} ms, from {low} to {high}");
            if (words.Contains("count")) continue;
            foreach (string view in views)
            {
                if (!Views.TryGetValue(view, out (float X, float Y, float Z) v)) continue;
                var picture = new CarPicture(1280, 760);
                picture.Add(car.Body.Mesh, Matrix4x4.Identity, new CarLook { Paint = Linear(CarForge.WreckPaint(number)), Burnt = true });
                float k = (high.Z - low.Z) / 4.5f;
                Png.Write(Path.Combine(dir, $"wreck{i}{(words.Contains("picked") ? "-picked" : "")}{(level > 0 ? "-l" + level : "")}-{view}.png"), 1280, 760, picture.Render(new Vector3(v.X, v.Y, v.Z) * k, new Vector3(0f, high.Y * 0.4f, 0f), 34f));
            }
        }
        return 0;
    }

    private static void Figures(CarFigures f)
    {
        Console.WriteLine($"  seat {f.Seat} eye {f.Eye} wheel {f.SteeringWheel} r {f.SteeringRadius} lean {f.SteeringLean} filler {f.Filler} glovebox {f.Glovebox}");
        Console.WriteLine($"  hitch {f.HitchFront} {f.HitchRear} exhaust {f.Exhaust} roof {f.RoofMount} tip {f.BonnetTip} hands {f.BonnetHand} {f.LidHand}");
        Console.WriteLine($"  bonnet back {f.BonnetBack} low {f.BonnetLow} lid front {f.LidFront} low {f.LidLow} nose {f.Nose} tail {f.Tail} side {f.Side} roof {f.Roof} cabin {f.CabinLow} {f.CabinHigh}");
        foreach (CarDoor d in f.Doors) Console.WriteLine($"  door {d.Side}: {d.Back} to {d.Front}, low {d.Low}, belt {d.Belt}, handle {d.Handle}");
        for (int i = 1; i < CarFigures.Lights; i++) Console.WriteLine($"  {(CarLight)i}: {f.FrontLamps[i]} {f.RearLamps[i]}");
        foreach (CarSolid s in f.Solids) Console.WriteLine($"  solid {s.Name}: {s.Points.Length} corners");
    }

    /// <summary>Bends a model as the game does after a few crashes.</summary>
    private static void Dent(CarModel car)
    {
        CarMark[] marks =
        {
            new() { At = new Vector3(-0.6f, 0.6f, car.Figures.Nose), Way = Vector3.Normalize(new Vector3(0.2f, 0f, -1f)), Depth = 0.2f, Radius = 0.66f },
            new() { At = new Vector3(-car.Figures.Side, 0.7f, -0.6f), Way = Vector3.UnitX, Depth = 0.12f, Radius = 0.5f }
        };
        var watch = Stopwatch.StartNew();
        foreach (CarPart part in car.Parts().Concat(car.Bar != null ? new[] { car.Bar } : Array.Empty<CarPart>()))
        {
            CarBlock bent = CarDents.Bend(CarBlock.Of(part.Name, part.Mesh), Vector3.Zero, marks);
            if (bent == null) continue;
            var mesh = new CarMesh();
            foreach (CarCorner c in bent.Corners)
                mesh.Vertices.Add(new CarVertex { P = c.P, N = c.N, C = new Vector4(c.R * c.R / 65025f, c.G * c.G / 65025f, c.B * c.B / 65025f, c.Open / 255f) * new Vector4(new Vector3(1f - c.Bare / 255f * 0.7f), 1f), K = new Vector4(c.Stuff, c.Light, 0f, c.Figure / 255f) });
            for (int i = 0; i < bent.Indices.Length; i++) (i < bent.Solid ? mesh.Solid : mesh.Glass).Add(bent.Indices[i]);
            part.Mesh = mesh;
        }
        Console.WriteLine($"  bent in {watch.Elapsed.TotalMilliseconds:0.0} ms");
    }

    private static Vector3 Linear(Vector3 c) => new(MathF.Pow(c.X, 2.2f), MathF.Pow(c.Y, 2.2f), MathF.Pow(c.Z, 2.2f));

    private static Vector3 Paint(string visual)
    {
        static Vector3 C(int hex) => Linear(new Vector3(hex >> 16 & 255, hex >> 8 & 255, hex & 255) / 255f);
        return visual switch
        {
            "sedan" => C(0x2F5E8C),
            "hatchback" => C(0xB8372B),
            "wagon" => C(0x3F5A48),
            "suv" => C(0x6B2A24),
            "pickup" => C(0xC9B48A),
            "van" => C(0xDAD9D2),
            "taxi" => C(0xE0A51E),
            "police" => C(0x1D2733),
            "ambulance" => C(0xE9E6DC),
            _ => C(0xB5541E)
        };
    }
}
