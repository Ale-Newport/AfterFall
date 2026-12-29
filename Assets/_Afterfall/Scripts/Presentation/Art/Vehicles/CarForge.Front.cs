using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using static Afterfall.Presentation.Art.CarWork;

namespace Afterfall.Presentation.Art
{
    /// <summary>Lamps, grille and bumpers.</summary>
    public sealed partial class CarForge
    {
        private void Lamps()
        {
            CarPlan p = _plan;
            foreach (LampPlan lamp in p.FrontLamps) Lamp(_lower, lamp, Round, v => v.A.X > -1.7f);
            foreach (LampPlan lamp in p.RearLamps) Lamp(_box ?? _lower, lamp, RoundBack, v => v.A.X < 1.7f - (p.Box ?? p.Lower).Length);
            if (p.Grille != null) Grille();
        }

        private void Lamp(Skin skin, LampPlan lamp, Func<CarVertex, Vector2> view, Func<CarVertex, bool> only)
        {
            bool housed = lamp.Bowl > 0f && _level < 2;
            // A bowl needs room behind the skin; behind a mere cover the lining goes on, or the lit lamp would glow in the cabin.
            CarSheet cover = _wreck || housed ? skin.Cut(view, lamp.Region, only).Out : skin.Out.Cut(view, lamp.Region, only);
            if (cover.Empty) return;
            CarRim rim = cover.Rim(view, lamp.Region);
            CarPart body = _model.Body;
            if (_wreck)
            {
                // An empty socket.
                if (_level < 2) Twice(body, Edge(rim, (q, n) => -n * 0.04f, CarPlans.Under));
                Twice(body, cover.Raised(_level < 2 ? -0.04f : -0.002f).Dress(CarPlans.Under.Tinted(0.4f)));
                return;
            }
            if (_level < 2) Twice(body, CarSheet.Band(rim, new[] { V(-0.005f, -0.006f), V(-0.003f, 0.001f), V(0.003f, 0.0005f) }).Dress(CarPlans.Black));
            if (!housed)
            {
                Coat coat = lamp.Bowl > 0f ? CarPlans.Bowl : lamp.Cover;
                cover = cover.Raised(-0.001f).Dress(coat.With(lamp.Light));
                if (lamp.Bowl <= 0f && _level < 2)
                {
                    // How far up the cover a spot lies: near by, what is behind it is brightest in the middle.
                    float foot = lamp.Region.Min(q => q.Y), head = lamp.Region.Max(q => q.Y);
                    cover.Each(v =>
                    {
                        v.K.W = 0.1f + 0.9f * Math.Clamp((v.P.Y - foot) / (head - foot), 0f, 1f);
                        return v;
                    });
                }
                Twice(body, cover);
                return;
            }
            Twice(body, cover.Raised(-0.001f).Dress(lamp.Cover.With(lamp.Light)), true);
            // The housing: a tray, and in it the bowl round the bulb.
            Vector3 In(Vector3 q, Vector3 n) => -Vector3.UnitZ * (lamp.Bowl * (n.Z > 0f ? 1f : -1f));
            Twice(body, Edge(rim, In, CarPlans.Bowl.With(lamp.Light).Tinted(0.35f)).Turned());
            Twice(body, cover.Copy().Each(v =>
            {
                v.P += In(v.P, v.N);
                return v;
            }).Dress(CarPlans.Bowl.With(lamp.Light).Tinted(0.4f)));
            foreach (float along in lamp.BowlAt)
            {
                CarVertex near = Spot(cover, view, V(along, lamp.BowlUp));
                float r = lamp.BowlSize, front = near.N.Z > 0f ? 1f : -1f;
                CarSheet bowl = Lathe(new[] { V(0f, -r * 0.62f), V(r * 0.45f, -r * 0.5f), V(r * 0.8f, -r * 0.2f), V(r, 0f), V(r * 1.05f, -r * 0.1f) }, Near ? 20 : 10, 60f);
                bowl.Append(Lathe(new[] { V(0f, r * 0.05f), V(r * 0.12f, 0f), V(r * 0.14f, -r * 0.5f) }, 8));
                Twice(body, bowl.Moved(Set(V(near.P.X, lamp.BowlUp, near.P.Z - front * 0.012f), 0f, front > 0f ? -90f : 90f)).Dress(CarPlans.Bowl.With(lamp.Light)));
            }
        }

        /// <summary>A sheet at one spot of its view, between the corners of the face there, so that it is the same however fine the net is; beside the sheet its nearest corner.</summary>
        private static CarVertex Spot(CarSheet sheet, Func<CarVertex, Vector2> view, Vector2 at)
        {
            CarVertex near = sheet.Vertices[0];
            for (int t = 0; t < sheet.Triangles.Count; t += 3)
            {
                CarVertex a = sheet.Vertices[sheet.Triangles[t]], b = sheet.Vertices[sheet.Triangles[t + 1]], c = sheet.Vertices[sheet.Triangles[t + 2]];
                Vector2 o = view(a), u = view(b) - o, v = view(c) - o, q = at - o;
                float area = u.X * v.Y - u.Y * v.X, s = (q.X * v.Y - q.Y * v.X) / area, r = (u.X * q.Y - u.Y * q.X) / area;
                if (MathF.Abs(area) > 1e-9f && s >= 0f && r >= 0f && s + r <= 1f)
                {
                    a.P += (b.P - a.P) * s + (c.P - a.P) * r;
                    return a;
                }
                foreach (CarVertex w in new[] { a, b, c })
                    if ((view(w) - at).LengthSquared() < (view(near) - at).LengthSquared()) near = w;
            }
            return near;
        }

        private void Grille()
        {
            CarPlan p = _plan;
            CarSheet front = _lower.Cut(Round, p.Grille, v => v.A.X > -1.2f).Out;
            if (front.Empty) return;
            CarRim rim = front.Rim(Round, p.Grille);
            CarPart body = _model.Body;
            if (_level == 2)
            {
                // Chrome bars and the dark between them: together a dull grey, and no mirror of the sky.
                Twice(body, front.Dress(p.GrilleCoat.Stuff == CarStuff.Chrome ? CarPlans.Grey.Tinted(1.6f) : p.GrilleCoat.Tinted(0.7f)));
                return;
            }
            Twice(body, CarSheet.Band(rim, new[] { V(-0.012f, -0.02f), V(-0.012f, 0.002f), V(-0.008f, 0.006f), V(0f, 0.006f), V(0.004f, 0.001f) }).Dress(p.GrilleCoat));
            Twice(body, front.Raised(-0.03f).Dress(CarPlans.Under.Tinted(0.35f)));
            if (_wreck) return;
            // Bars follow the curve of the nose.
            Vector2 low = p.Grille[0], high = p.Grille[0];
            foreach (Vector2 q in p.Grille)
            {
                low = Vector2.Min(low, q);
                high = Vector2.Max(high, q);
            }
            for (int i = 1; i <= p.GrilleBars; i++)
            {
                if (p.GrilleUpright)
                {
                    float x = high.X * (i - 0.5f) / p.GrilleBars;
                    CarSheet bar = front.Copy().Cut(Round, new[] { V(x - 0.007f, low.Y), V(x - 0.007f, high.Y), V(x + 0.007f, high.Y), V(x + 0.007f, low.Y) });
                    Twice(body, Ridge(bar, 0.004f, 0.02f).Dress(p.GrilleCoat));
                    continue;
                }
                float y = low.Y + (high.Y - low.Y) * i / (p.GrilleBars + 1f);
                CarSheet strip = front.Copy().Cut(Round, new[] { V(-1f, y - 0.0045f), V(-1f, y + 0.0045f), V(high.X, y + 0.0045f), V(high.X, y - 0.0045f) });
                Twice(body, Ridge(strip, 0f, 0.02f).Dress(p.GrilleCoat));
            }
        }

        private static float Mix(float a, float b, float t) => a + (b - a) * t;

        /// <summary>A strip of a sheet as a bar of its own: its face, and its edges turned in.</summary>
        private static CarSheet Ridge(CarSheet strip, float raised, float deep)
        {
            CarSheet s = strip.Raised(raised);
            CarRim rim = s.Rim(null, null, null);
            CarSheet edge = CarSheet.Band(rim, new[] { V(0f, 0f), V(0f, -deep) });
            s.Append(edge);
            return s;
        }

        private void Bumpers()
        {
            Bumper(_plan.FrontBumper, true);
            Bumper(_plan.RearBumper, false);
        }

        private void Bumper(BumperPlan b, bool front)
        {
            if (b == null) return;
            if (_wreck && b.Coat.Stuff != CarStuff.Chrome)
            {
                // The cover has melted off the beam, which is bent round the body as the cover was.
                float y = Middle(b, 0.45f);
                b = new BumperPlan { Section = CarPlan.Sparse(CarPlans.Beam(y - 0.05f, y + 0.05f, 0.03f), 0.004f, false), Coat = CarPlans.Steel };
            }
            CarShell shell = Near ? _plan.Lower : _plan.Lower.Coarser(_level == 1 ? 0.5f : 0.26f);
            Vector2[] all = shell.Foot.Points(shell.Front, shell.Corner, shell.Side, shell.Back, out _), outs = CarLoop.Outs(all);
            var points = new List<Vector2>();
            var ways = new List<Vector2>();
            var along = new List<float>();
            float s = 0f;
            // It ends just before the wheel arch, wherever the corners of the net lie.
            float limit = front ? _plan.FrontAxle + _plan.Arch + 0.014f : _plan.RearAxle - _plan.Arch - 0.014f;
            for (int i = 0; i < all.Length; i++)
            {
                int k = front ? i : all.Length - 1 - i;
                Vector2 q = all[k], way = outs[k];
                bool last = front ? q.Y < limit : q.Y > limit;
                if (last)
                {
                    Vector2 before = points[points.Count - 1];
                    float t = (limit - before.Y) / (q.Y - before.Y);
                    q = Vector2.Lerp(before, q, t);
                    way = Vector2.Normalize(Vector2.Lerp(ways[ways.Count - 1], way, t));
                }
                if (i > 0) s += Vector2.Distance(q, points[points.Count - 1]);
                points.Add(q);
                ways.Add(way);
                along.Add(s);
                if (last) break;
            }
            int n = points.Count, m = b.Section.Length;
            // At its ends it lies close to the wing.
            float End(int i) => Math.Clamp((along[n - 1] - along[i]) / 0.09f, 0f, 1f);
            CarSheet bar = CarSheet.Grid(n, m, (u, v) =>
            {
                float close = End(u), t = MathF.Sqrt(1f - (1f - close) * (1f - close));
                float outwards = b.Section[v].X * (0.15f + 0.85f * t), y = b.Section[v].Y;
                Vector2 q = points[u] + ways[u] * (outwards - shell.In(ways[u], MathF.Min(y, 0.7f)) * (1f - t));
                return new Vector3(q.X, y, q.Y);
            }, (u, v) => new Vector2(-along[u], b.Section[v].Y), !front);
            CarSheet whole = bar.Copy();
            whole.Append(bar.Mirrored());
            whole.Smooth(42f);
            bar = whole.Cut(v => new Vector2(v.P.X, v.P.Y), new[] { V(-3f, -1f), V(-3f, 3f), V(0f, 3f), V(0f, -1f) });
            CarPart body = _model.Body;
            if (b.Intake != null)
            {
                CarSheet mouth = bar.Cut(Round, b.Intake);
                if (_level < 2) Twice(body, CarSheet.Band(bar.Rim(Round, b.Intake), new[] { V(-0.002f, 0f), V(0.002f, -0.006f), V(0.002f, -0.05f) }).Dress(b.Coat.Tinted(0.8f)));
                Twice(body, mouth.Raised(_level < 2 ? -0.045f : 0f).Dress(CarPlans.Under.Tinted(0.3f)));
                for (int i = 1; i < 3 && _level < 2; i++)
                {
                    float y = Mix(b.Intake[0].Y, b.Intake[1].Y, i / 3f);
                    CarSheet slat = mouth.Copy().Cut(Round, new[] { V(-1f, y - 0.006f), V(-1f, y + 0.006f), V(9f, y + 0.006f), V(9f, y - 0.006f) });
                    Twice(body, Ridge(slat, -0.02f, 0.02f).Dress(CarPlans.Black));
                }
            }
            if (b.StripHigh > b.StripLow)
            {
                Vector2[] region = { V(0f, b.StripLow), V(0f, b.StripHigh), V(s - 0.03f, b.StripHigh), V(s - 0.03f, b.StripLow) };
                region[0].X = region[1].X = -1f;
                CarSheet strip = bar.Cut(Round, region);
                if (_level < 2) Twice(body, CarSheet.Band(strip.Rim(Round, region), new[] { V(-0.006f, 0.007f), V(-0.001f, 0.006f), V(0f, 0f) }).Dress(b.Strip));
                Twice(body, strip.Raised(_level < 2 ? 0.007f : 0f).Dress(b.Strip));
            }
            Twice(body, bar.Dress(b.Coat));
        }
    }
}
