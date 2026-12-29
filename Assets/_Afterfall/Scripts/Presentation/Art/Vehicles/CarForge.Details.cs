using System;
using System.Collections.Generic;
using System.Numerics;
using static Afterfall.Presentation.Art.CarWork;

namespace Afterfall.Presentation.Art
{
    /// <summary>What is bolted on: strips, handles, mirrors, wipers, plates, the exhaust, and the bay under the bonnet and the boot.</summary>
    public sealed partial class CarForge
    {
        /// <summary>The strip that guards the sides, on whatever part of the skin it crosses.</summary>
        private void Moulding(CarSheet skin, CarPart part, bool both)
        {
            CarPlan p = _plan;
            if (_wreck || p.StripHigh <= p.StripLow) return;
            float front = p.FrontAxle + p.Arch + 0.02f, back = p.RearAxle - p.Arch - 0.02f;
            Vector2[] region = Pane(back, p.StripLow, front, p.StripHigh, 0.01f, 2);
            CarSheet strip = skin.Copy().Cut(Beside, region, v => v.N.X < -0.7f);
            if (strip.Empty) return;
            CarSheet s = strip.Raised(0.009f);
            if (_level < 2) s.Append(CarSheet.Band(strip.Rim(), new[] { V(-0.004f, 0.009f), V(0f, 0.006f), V(0f, -0.001f) }));
            s.Dress(p.Strip);
            if (both) Twice(part, s);
            else part.Mesh.Add(s);
        }

        /// <summary>The handles of a door, outside and inside, and what else sits on its card.</summary>
        private void DoorFittings(DoorPlan door, CarPart part)
        {
            if (_level == 2 || _wreck) return;
            CarPlan p = _plan;
            float x = -p.SideAt(door.HandleY, door.HandleZ);
            Coat grip = p.HandleCoat ?? CarPlans.Black;
            part.Mesh.Add(Box(V(x + 0.001f, door.HandleY, door.HandleZ), V(0.012f, 0.058f, 0.185f), 0.005f).Dress(CarPlans.Black.Tinted(0.6f)));
            part.Mesh.Add(Box(V(x - 0.013f, door.HandleY + 0.012f, door.HandleZ), V(0.016f, 0.026f, 0.165f), 0.006f).Dress(grip));
            if (!Near)
            {
                if (_model.Doors.Count == 0) part.Mesh.Add(FarMirror());
                return;
            }
            part.Mesh.Add(Lathe(new[] { V(0f, 0.012f), V(0.011f, 0.011f), V(0.013f, 0f) }, 10).Moved(Set(V(x + 0.002f, door.HandleY - 0.055f, door.HandleZ - 0.02f), 0f, 180f)).Dress(CarPlans.Chrome));
            // The card: arm rest with a grip, lever, winder, pocket, and a cloth panel.
            float low = p.TopLine.At(door.HandleZ), inside = x + 0.072f, middle = (door.HingeZ + door.HandleZ) * 0.5f - 0.02f, length = MathF.Abs(door.HingeZ - door.HandleZ) * 0.62f;
            part.Mesh.Add(Cushion(V(0.075f, length), V(0.06f, length * 0.95f), 0.055f, 0.018f, 0f).Moved(Set(V(inside + 0.025f, low - 0.29f, middle))).Dress(p.Fascia));
            part.Mesh.Add(Box(V(inside + 0.004f, low - 0.13f, middle), V(0.018f, 0.16f, length * 1.1f), 0.008f).Dress(p.Cloth));
            part.Mesh.Add(Box(V(inside + 0.02f, low - 0.17f, door.HingeZ - 0.26f), V(0.012f, 0.022f, 0.1f), 0.005f).Dress(CarPlans.Chrome.Tinted(0.8f)));
            part.Mesh.Add(Rod(V(inside, low - 0.36f, middle - 0.06f), V(inside + 0.035f, low - 0.36f, middle - 0.06f), 0.012f).Dress(p.Fascia));
            part.Mesh.Add(Box(V(inside + 0.036f, low - 0.36f, middle), V(0.012f, 0.02f, 0.13f), 0.005f).Dress(p.Fascia));
            part.Mesh.Add(Rod(V(inside + 0.03f, low - 0.36f, middle + 0.055f), V(inside + 0.065f, low - 0.36f, middle + 0.055f), 0.011f).Dress(CarPlans.Black));
            // The pocket lies at the foot of this door, and ends before the opening over the wheel.
            float foot = Lowest(door.Region) + 0.09f, ahead = MathF.Min(middle + length * 0.5f, p.FrontAxle - p.Arch - 0.08f), behind = MathF.Min(middle - length * 0.5f, ahead - 0.3f), at = (ahead + behind) * 0.5f;
            part.Mesh.Add(Box(V(-p.SideAt(foot, at) + 0.092f, foot, at), V(0.05f, 0.13f, ahead - behind), 0.015f).Dress(p.Fascia));
            if (_model.Doors.Count == 0) Mirror(part);
        }

        private void Mirror(CarPart door)
        {
            CarPlan p = _plan;
            float x = -p.SideAt(p.MirrorY - 0.07f, p.MirrorZ), w = 0.145f;
            Coat shell = p.MirrorCoat ?? CarPlans.Black;
            var at = V(x - w * 0.5f - 0.025f, p.MirrorY, p.MirrorZ);
            door.Mesh.Add(Cushion(V(w * 1.12f, 0.115f), V(w * 0.86f, 0.08f), 0.1f, 0.022f, 0.004f, 5, 2).Moved(Set(at - V(0f, 0f, 0.045f), 90f, 6f)).Dress(shell));
            door.Mesh.Add(Silver(Plate(Pane(-w * 0.46f, -0.045f, w * 0.46f, 0.045f, 0.02f, Near ? 4 : 1), 0.004f).Moved(Set(at - V(0f, 0f, 0.0475f), 0f, 6f)), at - V(0f, 0f, 0.0475f)));
            door.Mesh.Add(Taper(V(x - 0.02f, p.MirrorY - 0.085f, p.MirrorZ + 0.015f), V(0.085f, 0.09f), V(0.04f, 0.05f), 0.06f, 0.012f, V(-0.02f, 0f, 0f)).Dress(CarPlans.Black));
        }

        /// <summary>The left mirror as it looks from across the street: a block on its foot with a glass; farther off only the block, which reaches to the door.</summary>
        private CarSheet FarMirror()
        {
            CarPlan p = _plan;
            float x = -p.SideAt(p.MirrorY - 0.07f, p.MirrorZ), w = 0.145f;
            var at = V(x - w * 0.5f - 0.025f, p.MirrorY, p.MirrorZ);
            Coat shell = p.MirrorCoat ?? CarPlans.Black;
            if (_level == 2) return Box(at + V(0.015f, -0.01f, 0.005f), V(w * 1.06f + 0.03f, 0.11f, 0.09f), 0f).Dress(shell);
            CarSheet block = Cushion(V(w * 1.12f, 0.115f), V(w * 0.86f, 0.08f), 0.1f, 0.022f, 0.004f, 3, 1).Moved(Set(at - V(0f, 0f, 0.045f), 90f, 6f)).Dress(shell);
            // It shows what the glass near by shows, or the picture in it would jump.
            block.Append(Silver(Box(V(0f, 0f, 0f), V(w * 0.92f, 0.09f, 0.003f), 0f).Moved(Set(at - V(0f, 0f, 0.0475f), 0f, 6f)), at - V(0f, 0f, 0.0475f)));
            block.Append(Box(V(x - 0.022f, p.MirrorY - 0.057f, p.MirrorZ + 0.015f), V(0.065f, 0.056f, 0.075f), 0f).Dress(CarPlans.Black));
            return block;
        }

        private void Fittings()
        {
            CarPlan p = _plan;
            CarPart body = _model.Body;
            Underside();
            Plates();
            if (_level == 2) return;
            Wipers();
            Exhaust();
            if (p.Aerial)
            {
                var foot = V(0.7f, p.Deck(0.7f, p.FrontAxle - 0.18f) - 0.004f, p.FrontAxle - 0.18f);
                body.Mesh.Add(Lathe(new[] { V(0f, 0.022f), V(0.007f, 0.02f), V(0.016f, 0f) }, 10).Moved(Matrix4x4.CreateRotationZ(MathF.PI * 0.5f) * Matrix4x4.CreateTranslation(foot)).Dress(CarPlans.Black));
                const float thick = 0.0028f;
                // Dark: a bright one is a white stick from a few steps on, where it is drawn wider than it is.
                body.Mesh.Add(Tube(new[] { foot, foot + V(0.02f, 0.3f, -0.12f), foot + V(0.035f, 0.62f, -0.26f) }, thick, 5, false).Dress(new Coat(CarStuff.Thread, 0.09f, 0.09f, 0.095f, 0.15f, CarLight.None, thick / Widest)));
            }
            // Flaps behind the wheels, and an eye to tow by.
            foreach (float axle in new[] { p.FrontAxle, p.RearAxle })
                Twice(body, Box(V(-p.HalfTrack - 0.005f, p.Radius * 0.62f, axle - p.Arch - 0.004f), V(p.Tyre + 0.02f, p.Radius * 0.56f, 0.008f), 0.002f).Dress(CarPlans.Rubber));
            if (Near)
            {
                Eye(V(0.42f, p.SillLine.At(p.Lower.Foot.Front) - 0.015f, p.Lower.Foot.Front - 0.06f));
                Eye(V(-0.42f, p.SillLine.At(p.Tail) - 0.04f, p.Tail + 0.06f));
                int bay = body.Mesh.Vertices.Count;
                Engine();
                _bay.Add((bay, body.Mesh.Vertices.Count));
                Boot();
            }
        }

        private void Eye(Vector3 at)
        {
            var ring = new List<Vector3>();
            for (int i = 0; i <= 10; i++) ring.Add(at + V(0f, MathF.Sin(i * MathF.PI / 5f) * 0.028f, MathF.Cos(i * MathF.PI / 5f) * 0.034f));
            _model.Body.Mesh.Add(Tube(ring, 0.007f, 6, false).Dress(CarPlans.Steel));
        }

        /// <summary>The floor pan as one sees it from below, narrow between the wheels.</summary>
        private void Underside()
        {
            CarPlan p = _plan;
            float front = p.Lower.Foot.Front - 0.1f, back = p.Tail + 0.1f, near = p.HalfTrack - 0.3f;
            var z = new List<float> { front, p.FrontAxle + p.Arch + 0.004f, p.FrontAxle - p.Arch - 0.004f, 0f, p.RearAxle + p.Arch + 0.004f, p.RearAxle - p.Arch - 0.004f, back };
            // Behind a cab the box has its own floor.
            if (p.Box != null) z.InsertRange(4, new[] { p.Box.Foot.Front, p.Box.Foot.Front - 0.001f });
            for (int i = 0; i + 1 < z.Count; i++)
            {
                bool wheel = ByWheel((z[i] + z[i + 1]) * 0.5f);
                float a = wheel ? near : p.SideAt(0.25f, z[i]) - 0.02f, b = wheel ? near : p.SideAt(0.25f, z[i + 1]) - 0.02f;
                if (i == 0) a = MathF.Min(a, 0.62f);
                if (i + 2 == z.Count && p.Box == null) b = MathF.Min(b, 0.62f);
                float y0 = Foot(z[i]) + 0.002f, y1 = Foot(z[i + 1]) + 0.002f;
                var pan = new CarSheet();
                Quad(pan, V(-a, y0, z[i]), V(a, y0, z[i]), V(b, y1, z[i + 1]), V(-b, y1, z[i + 1]), -Vector3.UnitY);
                _model.Body.Mesh.Add(pan.Dress(CarPlans.Under));
            }
            if (_level == 2) return;
            // Axles, sills' jacking rails and the tank.
            _model.Body.Mesh.Add(Rod(V(-p.HalfTrack + 0.05f, p.Radius * 0.86f, p.RearAxle), V(p.HalfTrack - 0.05f, p.Radius * 0.86f, p.RearAxle), 0.035f, 8).Dress(CarPlans.Under.Tinted(1.6f)));
            _model.Body.Mesh.Add(Rod(V(-p.HalfTrack + 0.05f, p.Radius * 0.9f, p.FrontAxle), V(p.HalfTrack - 0.05f, p.Radius * 0.9f, p.FrontAxle), 0.028f, 8).Dress(CarPlans.Under.Tinted(1.6f)));
            if (Near) _model.Body.Mesh.Add(Box(V(0.2f, p.SillLine.At(p.RearAxle) - 0.02f, p.RearAxle + 0.62f), V(0.8f, 0.1f, 0.42f), 0.03f).Dress(CarPlans.Under));
        }

        private void Exhaust()
        {
            CarPlan p = _plan;
            Vector3 mouth = ExhaustEnd();
            float y = mouth.Y, end = mouth.Z;
            List<Vector3> path = Bent(0.12f, 3, V(p.ExhaustX * 0.3f, p.SillLine.At(0f) - 0.02f, 0.7f), V(p.ExhaustX * 0.3f, p.SillLine.At(0f) - 0.02f, p.RearAxle + 0.35f), V(p.ExhaustX, y, p.RearAxle - 0.35f), V(p.ExhaustX, y, end));
            _model.Body.Mesh.Add(Tube(path, 0.022f, 8).Dress(new Coat(CarStuff.Steel, 0.16f, 0.13f, 0.11f, 1f)));
            // The silencer lies between the wheel and the end of the car.
            float from = p.RearAxle - p.Arch - 0.05f, to = end + 0.14f, length = Math.Clamp(from - to, 0.16f, 0.42f);
            _model.Body.Mesh.Add(Cushion(V(0.2f, length), V(0.2f, length), 0.11f, 0.045f, 0f).Moved(Matrix4x4.CreateTranslation(p.ExhaustX, y - 0.03f, from - length * 0.5f)).Dress(new Coat(CarStuff.Steel, 0.14f, 0.12f, 0.1f, 1f)));
            if (!Near) return;
            // The end of the pipe is open.
            _model.Body.Mesh.Add(Lathe(new[] { V(0f, -0.06f), V(0.017f, -0.06f), V(0.0185f, 0f), V(0.0225f, 0f), V(0.0225f, -0.02f) }, 12, 30f).Moved(Matrix4x4.CreateRotationY(MathF.PI * 0.5f) * Matrix4x4.CreateTranslation(p.ExhaustX, y, end - 0.001f)).Dress(CarPlans.Steel.Tinted(0.5f)));
        }

        private Vector3 ExhaustEnd()
        {
            CarPlan p = _plan;
            return V(p.ExhaustX, p.SillLine.At(p.Tail) - 0.035f, p.Tail + (p.Box != null ? 0f : p.TailAt(p.ExhaustX) - p.Lower.Foot.Back) - 0.05f);
        }

        private void Plates()
        {
            CarPlan p = _plan;
            float reach = p.FrontBumper == null ? 0.004f : MathF.Max(0.05f, Reach(p.FrontBumper));
            NumberPlate(_model.Body, V(0f, p.PlateFrontY, p.Lower.Foot.Front + reach + 0.004f), true);
            // On a lid or a door it moves with it.
            CarPart lid = p.PlateBackOnBumper || _model.Lids.Count == 0 ? _model.Body : _model.Lids[0];
            NumberPlate(lid, V(p.PlateBackX, p.PlateBackY, (p.Box != null ? p.Tail : p.TailAt(p.PlateBackX)) - (p.PlateBackOnBumper ? Reach(p.RearBumper) : p.Box != null ? 0f : -p.Lower.BackIn.At(p.PlateBackY)) - 0.014f), false);
        }

        private static float Reach(BumperPlan b)
        {
            float far = 0f;
            foreach (Vector2 q in b.Section) far = MathF.Max(far, q.X);
            return far + (b.StripHigh > b.StripLow ? 0.007f : 0f);
        }

        /// <summary>The board of a number plate: aluminium, which no blow and no year makes rust. The shader knows its colour (CAR_BOARD).</summary>
        private static readonly Coat Board = new Coat(CarStuff.Enamel, 0.62f, 0.63f, 0.6f);

        /// <summary>Metres that a figure of 1 stands for on print, where it is the width of the strokes; only up to a half, beyond which enamel is chequered.</summary>
        public const float Broadest = 0.04f;

        /// <summary>The print on a number plate, in letters so high: where their strokes are finer than a pixel the shader lets them pale into the board.</summary>
        private static Coat Ink(float height) => new Coat(CarStuff.Enamel, 0.012f, 0.05f, 0.1f, 0f, CarLight.None, height * SignLetters.Stroke / Broadest);

        /// <summary>A number plate of the district of Kessel Basin. The number is each vehicle's own (<see cref="Number"/>).</summary>
        private void NumberPlate(CarPart to, Vector3 at, bool front)
        {
            Matrix4x4 pose = Set(at, 0f, front ? 180f : 0f);
            _plates.Add(new CarPlate { Pose = pose, On = to.Name });
            to.Mesh.Add(Plate(Pane(-0.155f, -0.0775f, 0.155f, 0.0775f, 0.012f, Near ? 3 : 1), 0.012f).Moved(pose).Dress(Board));
            const float small = 0.027f;
            if (Near) to.Mesh.Add(Letters("KESSEL BASIN", small, 0.27f, true).Moved(Set(V(0f, 0.0505f, -0.0012f)) * pose).Dress(Ink(small)));
        }

        /// <summary>The signs of a number on one of the plates, in the frame of the vehicle.</summary>
        public static CarMesh Number(CarPlate plate, string number)
        {
            var m = new CarMesh();
            const float high = 0.066f;
            m.Add(Letters(number, high, 0.285f).Moved(Set(V(0f, -0.014f, -0.002f)) * plate.Pose).Dress(Ink(high)));
            return m;
        }

        private void Wipers()
        {
            CarWipers w = _wipers;
            if (w == null) return;
            // Blades rest just above the foot of the screen, their arms on the cowl.
            foreach (Vector3 foot in w.Feet)
            {
                Vector3 On(float along, float off) => w.At(foot, along, along * CarWipers.Slant, off);
                var blade = new Vector3[Near ? 5 : 3];
                for (int i = 0; i < blade.Length; i++) blade[i] = On(CarWipers.Inner + (CarWipers.Outer - CarWipers.Inner) * i / (blade.Length - 1f), 0.016f);
                float half = (CarWipers.Inner + CarWipers.Outer) * 0.5f;
                var arm = new[] { On(0f, 0.03f), On(half * 0.35f, 0.04f), On(half * 0.75f, 0.034f), On(half, 0.016f) };
                Func<CarVertex, CarVertex> dress = w.Dress(foot);
                _model.Body.Mesh.Add(Lathe(new[] { V(0f, 0.02f), V(0.03f, 0.018f), V(0.034f, 0f) }, 6).Moved(Matrix4x4.CreateRotationZ(MathF.PI * 0.5f) * Matrix4x4.CreateTranslation(foot)).Dress(CarPlans.Black));
                _model.Body.Mesh.Add(Tube(arm, 0.005f, 4).Each(dress));
                _model.Body.Mesh.Add(Tube(blade, 0.0055f, 4).Each(dress));
            }
        }

        // ---------------------------------------------------------------- under the bonnet, in the boot

        private void Engine()
        {
            CarPlan p = _plan;
            if (p.Bonnet == null) return;
            CarPart body = _model.Body;
            void Put(CarSheet s, Coat coat) => body.Mesh.Add(s.Dress(coat));
            float z = p.FrontAxle + 0.12f, nose = p.Lower.Foot.Front - 0.16f, wall = p.ScreenAt(0f) + 0.01f, w = Between;
            float top = z < wall ? p.TopLine.At(nose) - 0.04f : p.Deck(0f, z) - 0.1f, low = p.SillLine.At(nose) + 0.02f;
            var iron = new Coat(CarStuff.Steel, 0.1f, 0.1f, 0.105f, 0.7f);
            var cast = new Coat(CarStuff.Steel, 0.28f, 0.28f, 0.29f, 0.3f);
            // Bulkhead, tray and the frame behind the lamps.
            var panel = new CarSheet();
            float broad = MathF.Min(w + 0.3f, p.SideAt(0.6f, wall - 0.06f) - 0.08f), sill = p.Deck(0.7f, wall) - 0.03f;
            Stand(panel, wall - 0.06f, low, sill, broad, Vector3.UnitZ);
            Quad(panel, V(-w, low, wall - 0.06f), V(w, low, wall - 0.06f), V(w, low, nose), V(-w, low, nose), Vector3.UnitY);
            Put(panel, CarPlans.Under.Tinted(1.4f));
            Put(Box(V(0f, low + 0.36f, nose), V(0.8f, 0.05f, 0.05f), 0.01f), Jamb);
            Put(Box(V(0f, low + 0.2f, nose - 0.05f), V(0.72f, 0.36f, 0.04f), 0.006f), CarPlans.Black);
            for (int i = 0; i < 2; i++) Put(Lathe(new[] { V(0f, 0.012f), V(0.13f, 0.012f), V(0.14f, 0f) }, 14).Moved(Set(V(-0.17f + i * 0.34f, low + 0.2f, nose - 0.075f), 0f, 90f)), CarPlans.Black.Tinted(1.3f));
            Battery(V(-0.38f, top - 0.14f, wall + 0.12f));
            Put(Cushion(V(0.13f, 0.16f), V(0.11f, 0.13f), 0.16f, 0.025f, 0f).Moved(Set(V(0.47f, top - 0.24f, nose - 0.2f))), new Coat(CarStuff.Plastic, 0.42f, 0.42f, 0.38f));
            Put(Rod(V(0.47f, top - 0.08f, nose - 0.2f), V(0.47f, top - 0.055f, nose - 0.2f), 0.026f, 8), new Coat(CarStuff.Plastic, 0.02f, 0.06f, 0.25f));
            // A van has its engine between the seats; under its short bonnet there is only this.
            if (z < wall) return;
            // The engine across the car, its gearbox to the left, the head with a ribbed cover.
            Put(Taper(V(0.08f, low + 0.01f, z - 0.02f), V(0.52f, 0.3f), V(0.46f, 0.26f), top - low - 0.12f, 0.03f), iron);
            Put(Taper(V(-0.32f, low + 0.01f, z - 0.02f), V(0.3f, 0.26f), V(0.24f, 0.2f), 0.2f, 0.05f), cast);
            Put(Box(V(0.08f, top - 0.08f, z - 0.02f), V(0.45f, 0.09f, 0.2f), 0.02f), cast);
            Put(Cushion(V(0.44f, 0.19f), V(0.41f, 0.15f), 0.07f, 0.022f, 0.004f).Moved(Set(V(0.08f, top - 0.04f, z - 0.02f))), new Coat(CarStuff.Steel, 0.05f, 0.052f, 0.056f, 0.2f));
            for (int i = 0; i < 4; i++) Put(Rod(V(-0.07f + i * 0.1f, top + 0.022f, z - 0.02f), V(-0.07f + i * 0.1f, top + 0.045f, z - 0.02f), 0.011f, 8), CarPlans.Rubber);
            for (int i = 0; i < 4; i++) Put(Tube(Bent(0.05f, 2, V(-0.07f + i * 0.1f, top + 0.045f, z - 0.02f), V(-0.07f + i * 0.1f, top + 0.07f, z - 0.06f), V(-0.18f, top + 0.05f, z - 0.17f - i * 0.012f)), 0.0045f, 5, false), CarPlans.Rubber);
            for (int i = 0; i < 4; i++) Put(Tube(Bent(0.08f, 3, V(-0.07f + i * 0.1f, top - 0.09f, z + 0.08f), V(-0.07f + i * 0.1f, top - 0.1f, z + 0.17f), V(0.02f + i * 0.04f, low + 0.14f, z + 0.18f)), 0.018f, 6, false), new Coat(CarStuff.Steel, 0.17f, 0.12f, 0.09f, 1f));
            // Air box and its hose, battery, bottles, dipstick, hoses.
            Put(Cushion(V(0.24f, 0.26f), V(0.21f, 0.23f), 0.18f, 0.025f, 0f).Moved(Set(V(0.4f, top - 0.2f, wall + 0.12f))), CarPlans.Black.Tinted(1.4f));
            Put(Tube(Bent(0.1f, 4, V(0.32f, top - 0.08f, wall + 0.14f), V(0.12f, top - 0.06f, wall + 0.12f), V(0.1f, top - 0.07f, z - 0.1f)), 0.034f, 8, false), CarPlans.Rubber.Tinted(1.4f));
            Put(Tube(Bent(0.05f, 3, V(-0.3f, top - 0.02f, wall + 0.14f), V(-0.24f, top + 0.01f, wall + 0.2f), V(-0.2f, low + 0.2f, z - 0.05f)), 0.009f, 6, false), new Coat(CarStuff.Rubber, 0.2f, 0.01f, 0.01f));
            Put(Tube(Bent(0.09f, 3, V(0.22f, low + 0.36f, nose - 0.08f), V(0.22f, low + 0.38f, nose - 0.2f), V(0.2f, top - 0.09f, z + 0.08f)), 0.02f, 8, false), CarPlans.Rubber);
            Put(Tube(new[] { V(0.26f, low + 0.24f, z + 0.12f), V(0.27f, top + 0.03f, z + 0.13f) }, 0.004f, 5), new Coat(CarStuff.Plastic, 0.5f, 0.3f, 0.01f));
        }

        private void Battery(Vector3 at)
        {
            CarPart body = _model.Body;
            body.Mesh.Add(Box(at, V(0.24f, 0.18f, 0.17f), 0.008f).Dress(CarPlans.Black));
            body.Mesh.Add(Box(at + V(0f, 0.095f, 0f), V(0.245f, 0.014f, 0.175f), 0.004f).Dress(new Coat(CarStuff.Plastic, 0.35f, 0.03f, 0.02f)));
            foreach (float x in new[] { -0.08f, 0.08f }) body.Mesh.Add(Rod(at + V(x, 0.1f, -0.02f), at + V(x, 0.125f, -0.02f), 0.011f, 6).Dress(CarPlans.Steel.Tinted(1.6f)));
        }

        /// <summary>The floor of the boot, or of the whole space behind the seats.</summary>
        private void Boot()
        {
            CarPlan p = _plan;
            if (p.Back == BackDoor.Drop) return;
            float front = p.CabinBack, back = p.Tail + 0.05f, floor = p.RearSeats ? p.SillLine.At(back) + 0.08f : p.FloorY, w = p.SideAt(0.6f, p.RearAxle - 0.5f) - 0.06f;
            var tray = new CarSheet();
            // The body curves forward at the corners. End the carpet before it reaches that curve.
            CarLoop foot = (p.Box ?? p.Lower).Foot;
            float round = foot.BackSide - foot.Back;
            float width = foot.HalfAt(foot.BackSide);
            if (round > 0f) width *= MathF.Sqrt(MathF.Min(1f, (back - foot.Back) / round));
            Lay(tray, floor, w, front, back, width - 0.04f);
            if (p.Back == BackDoor.Lid)
            {
                float belt = p.TopLine.At(front), narrow = p.Upper.Foot.HalfAt(front) - 0.06f;
                Stand(tray, front, floor, belt - 0.12f, w, -Vector3.UnitZ);
                Quad(tray, V(-w, belt - 0.12f, front), V(w, belt - 0.12f, front), V(narrow, belt, front), V(-narrow, belt, front), -Vector3.UnitZ);
            }
            else if (p.RearSeats) Stand(tray, front, floor, floor + 0.62f, w, -Vector3.UnitZ);
            _model.Body.Mesh.Add(tray.Dress(p.Carpet));
            if (p.RearSeats) return;
            // A working floor: ribs along it, and a wall behind the driver.
            for (int i = 0; i < 9; i++) _model.Body.Mesh.Add(Box(V(-w + 0.1f + i * (w * 2f - 0.2f) / 8f, floor + 0.004f, (front + back) * 0.5f), V(0.03f, 0.012f, front - back - 0.06f), 0.004f).Dress(new Coat(CarStuff.Steel, 0.13f, 0.13f, 0.135f, 0.6f)));
        }
    }
}
