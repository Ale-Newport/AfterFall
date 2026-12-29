using Afterfall.Presentation.Art;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>Road and rail infrastructure of the region: river bridges and the freight line's track.</summary>
    public static partial class PropBuilder
    {
        /// <summary>
        /// A concrete road bridge. The local origin is the middle of the deck's driving surface, the
        /// length runs along +Z from bank to bank. The deck and parapets are solid (people, vehicles and
        /// the NavMesh use the deck); girders, piers and abutments are render-only and reach down into the banks.
        /// </summary>
        private static void Bridge(Transform t, Vector3 s)
        {
            float w = s.x, len = s.z;
            PropKit.Spawn(t, PropKit.Cached($"prop:bridge:{w:0.##}x{len:0.##}", kit => BridgeKit(kit, w, len)));
            ColliderBox(t, "Deck", new Vector3(0f, -0.44f, 0f), new Vector3(w, 0.92f, len));
            for (int side = -1; side <= 1; side += 2)
                ColliderBox(t, "Parapet", new Vector3(side * (w * 0.5f - 0.15f), 0.55f, 0f), new Vector3(0.3f, 1.1f, len));
        }

        /// <summary>
        /// The shelter of a stop, open to the front (+Z) and to both sides. Its roof, posts and board are solid, for the camera
        /// as much as for people: without them the camera hangs right under the dark roof.
        /// </summary>
        private static void Interchange(Transform t, int mode)
        {
            float w = mode == 1 ? 6 : 4;
            PropKit.Spawn(t, PropKit.Cached("prop:exchange:" + mode, kit =>
            {
                MeshBuilder frame = kit[DarkMetal], trim = kit[WhitePaint], deck = kit[Concrete];
                var paint = kit[mode == 0 ? YellowPaint : mode == 1 ? RedPaint :
                    Mat(Surface.PaintedMetal, mode == 2 ? new Color(.09f, .37f, .55f) : new Color(.12f, .44f, .32f))];
                deck.Box(new Vector3(0, -.06f, 0), new Vector3(w, .14f, 3));
                for (int side = -1; side <= 1; side += 2)
                {
                    float x = side * (w * .5f - .25f);
                    frame.Box(new Vector3(x, 1.4f, -1), new Vector3(.13f, 2.8f, .13f));
                    frame.Box(new Vector3(x, 2.58f, 0), new Vector3(.12f, .18f, 2.85f));
                    paint.Box(new Vector3(x, 1.15f, -.99f), new Vector3(.15f, .44f, .15f));
                }
                frame.Box(new Vector3(0, 2.75f, 0), new Vector3(w, .17f, 3));
                paint.Box(new Vector3(0, 2.7f, 1.51f), new Vector3(w, .32f, .06f));
                for (int i = 0; i <= mode; i++) trim.Box(new Vector3((i - mode * .5f) * .29f, 2.7f, 1.55f), new Vector3(.16f, .21f, .03f));
                // The board is carried by two rails from post to post.
                foreach (float rail in new[] { 1.27f, 1.89f }) frame.Box(new Vector3(0, rail, -1.1f), new Vector3(w - .5f, .07f, .07f));
                frame.Box(new Vector3(0, 1.58f, -1.1f), new Vector3(2.2f, .95f, .13f));
                for (int i = 0; i < 5; i++)
                {
                    trim.Box(new Vector3(-.24f, 1.9f - i * .16f, -1.025f), new Vector3(1.36f, .045f, .03f));
                    paint.Box(new Vector3(.73f, 1.9f - i * .16f, -1.025f), new Vector3(.35f, .06f, .03f));
                }
                if (mode == 3)
                {
                    deck.Box(new Vector3(0, -.06f, -8), new Vector3(11, .15f, 11));
                    for (int i = -1; i <= 1; i += 2)
                        trim.Box(new Vector3(2 * i, .025f, -8), new Vector3(.5f, .02f, 6));
                    trim.Box(new Vector3(0, .025f, -8), new Vector3(4, .02f, .5f));
                }
            }));
            Shapes.NotWalkable(ColliderBox(t, "Roof", new Vector3(0, 2.75f, .02f), new Vector3(w, .2f, 3.04f)));
            for (int side = -1; side <= 1; side += 2)
                Shapes.NotWalkable(ColliderBox(t, "Post", new Vector3(side * (w * .5f - .25f), 1.4f, -1), new Vector3(.15f, 2.8f, .15f)));
            // The board with the rails that carry it.
            Shapes.NotWalkable(ColliderBox(t, "Board", new Vector3(0, 1.58f, -1.1f), new Vector3(w - .5f, .95f, .15f)));
        }

        // The landward end faces local +Z and the cargo berth faces -Z.
        private static void Landing(Transform t)
        {
            PropKit.Spawn(t, PropKit.Cached("prop:aldwater-landing", kit =>
            {
                MeshBuilder timber = kit[OldWood], metal = kit[DarkMetal], paint = kit[YellowPaint];
                MeshBuilder baseSlab = kit[Concrete], fender = kit[Rubber], stripe = kit[WhitePaint];
                baseSlab.Color = Tone(.64f);
                baseSlab.Box(new Vector3(0, -.42f, 0), new Vector3(10.85f, .52f, 41.9f));
                for (int i = 0; i < 105; i++)
                {
                    timber.Color = Vary(9211, i, .18f);
                    timber.Box(new Vector3(0, -.08f, -20.8f + i * .4f), new Vector3(11, .16f, .392f));
                }
                for (int side = -1; side <= 1; side += 2)
                {
                    float x = side * 5.2f;
                    for (int i = -5; i <= 4; i++)
                    {
                        float z = i * 4;
                        metal.Color = Vary(8403, i + 5, .12f);
                        metal.Cylinder(new Vector3(x, -10, z), new Vector3(x, .32f, z), .24f, .23f, 10);
                        paint.Cylinder(new Vector3(x, .32f, z), new Vector3(x, .41f, z), .28f, .28f, 10);
                        if (i < 1) fender.Box(new Vector3(side * 5.58f, -1.4f, z), new Vector3(.32f, 2.7f, .86f), null, .06f);
                    }
                    paint.Box(new Vector3(side * 4.58f, .012f, 0), new Vector3(.14f, .02f, 41));
                    for (int i = -1; i <= 4; i++)
                        metal.Box(new Vector3(x, .55f, i * 4), new Vector3(.12f, 1.1f, .12f));
                    foreach (float y in new[] { .62f, 1.06f })
                        metal.Box(new Vector3(x, y, 6), new Vector3(.12f, .09f, 20.1f));
                }
                // Fixed davit and its chain above the outer berth. Keep the central cart lane clear.
                metal.Cylinder(new Vector3(-3.65f, 0, -13), new Vector3(-3.65f, 5.5f, -13), .47f, .29f, 12);
                for (int i = 0; i < 5; i++)
                    paint.Cylinder(new Vector3(-3.65f, .25f + i * .45f, -13), new Vector3(-3.65f, .47f + i * .45f, -13), .48f, .48f, 12);
                paint.Box(new Vector3(-5.8f, 5.1f, -13), new Vector3(7, .43f, .48f));
                metal.Cylinder(new Vector3(-3.65f, 2.8f, -13), new Vector3(-7.4f, 5, -13), .1f, .1f, 8);
                metal.Cylinder(new Vector3(-9, 5, -13), new Vector3(-9, 2, -13), .04f, .04f, 6);
                stripe.Box(new Vector3(-9, 2, -13), new Vector3(.38f, .42f, .28f));
                // Covered waiting bench opposite the freight handling area.
                metal.Box(new Vector3(-3.7f, .42f, 3), new Vector3(.5f, .14f, 3.5f));
                foreach (int end in new[] { 1, 5 })
                    metal.Box(new Vector3(-4.1f, 1.4f, end), new Vector3(.14f, 2.8f, .14f));
                stripe.Box(new Vector3(-3.6f, 2.8f, 3), new Vector3(2.2f, .14f, 4.6f));
            }));
            ColliderBox(t, "Landing", new Vector3(0, -.35f, 0), new Vector3(11, .7f, 42));
            ColliderBox(t, "Davit", new Vector3(-3.65f, 2.7f, -13), new Vector3(.95f, 5.4f, .95f));
            for (int side = -1; side <= 1; side += 2)
                ColliderBox(t, "Guard", new Vector3(side * 5.2f, .55f, 6), new Vector3(.25f, 1.1f, 20));
            Shapes.NotWalkable(ColliderBox(t, "Roof", new Vector3(-3.6f, 2.8f, 3), new Vector3(2.2f, .14f, 4.6f)));
            foreach (int end in new[] { 1, 5 }) Shapes.NotWalkable(ColliderBox(t, "Post", new Vector3(-4.1f, 1.4f, end), new Vector3(.14f, 2.8f, .14f)));
            FittingView.Attach(ColliderBox(t, "Quayside seat", new Vector3(-3.7f, .25f, 3), new Vector3(.55f, .5f, 3.5f)), "bench");
        }

        internal static Material BridgeConcrete => Mat(Surface.Concrete, new Color(0.58f, 0.57f, 0.54f));
        internal static Material BridgeAsphalt => Mat(Surface.Asphalt, new Color(0.3f, 0.3f, 0.3f));
        internal static Material BridgeSteel => Mat(Surface.PaintedMetal, new Color(0.36f, 0.4f, 0.38f), 0.3f, 0.4f);

        /// <summary>How far in from its end a bridge stands on its piers.</summary>
        internal const float PierInset = 12f;

        private static void BridgeKit(PropKit kit, float w, float len)
        {
            MeshBuilder concrete = kit[BridgeConcrete], asphalt = kit[BridgeAsphalt], steel = kit[BridgeSteel];
            MeshBuilder paint = kit[WhitePaint];

            // Deck slab, asphalt and kerbs.
            concrete.Color = Tone(0.95f);
            concrete.Box(new Vector3(0f, -0.48f, 0f), new Vector3(w, 0.86f, len), null, 0.03f);
            asphalt.Color = Tone(1f);
            asphalt.Box(new Vector3(0f, -0.02f, 0f), new Vector3(w - 1.4f, 0.06f, len - 0.02f));
            for (int side = -1; side <= 1; side += 2)
            {
                concrete.Color = Tone(1f);
                concrete.Box(new Vector3(side * (w * 0.5f - 0.35f), 0.07f, 0f), new Vector3(0.7f, 0.24f, len), null, 0.02f);
                // Faded edge line.
                paint.Color = Tone(0.75f);
                paint.Box(new Vector3(side * (w * 0.5f - 0.9f), 0.012f, 0f), new Vector3(0.12f, 0.01f, len - 1f));
            }

            // Parapet: steel posts and two rails on each side.
            int posts = Mathf.Max(2, Mathf.CeilToInt(len / 2f) + 1);
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * (w * 0.5f - 0.15f);
                for (int i = 0; i < posts; i++)
                {
                    float z = -len * 0.5f + 0.2f + i * (len - 0.4f) / (posts - 1);
                    steel.Color = Vary(1301 + side, i, 0.15f);
                    steel.Box(new Vector3(x, 0.6f, z), new Vector3(0.1f, 1.0f, 0.1f));
                }
                steel.Color = Tone(1f);
                steel.Box(new Vector3(x, 1.05f, 0f), new Vector3(0.14f, 0.1f, len));
                steel.Box(new Vector3(x, 0.6f, 0f), new Vector3(0.08f, 0.12f, len));
            }

            // Girders under the deck, piers on each bank and abutments at the ends.
            concrete.Color = Tone(0.85f);
            for (int side = -1; side <= 1; side += 2)
                concrete.Box(new Vector3(side * w * 0.25f, -1.5f, 0f), new Vector3(0.7f, 1.3f, len - 0.4f), null, 0.03f);
            float pier = len * 0.5f - PierInset;
            for (int end = -1; end <= 1; end += 2)
            {
                concrete.Color = Tone(0.8f);
                concrete.Box(new Vector3(0f, -2.3f, end * pier), new Vector3(w * 0.75f, 0.6f, 1.6f), null, 0.03f);
                for (int c = -1; c <= 1; c += 2)
                    concrete.Cylinder(new Vector3(c * w * 0.22f, -12f, end * pier), new Vector3(c * w * 0.22f, -2.4f, end * pier), 0.55f, 0.5f, 14);
                concrete.Color = Tone(0.78f);
                concrete.Box(new Vector3(0f, -3.2f, end * (len * 0.5f - 0.6f)), new Vector3(w + 0.6f, 5.6f, 1.2f), null, 0.03f);
            }
        }

        /// <summary>
        /// A length of the old freight line along +Z: ballast, timber sleepers and two rusted rails at
        /// standard gauge. Render-only: people and vehicles cross it on the ground.
        /// </summary>
        private static void Rail(Transform t, Vector3 s, int variant)
        {
            float len = s.z;
            PropKit.Spawn(t, PropKit.Cached($"prop:rail:{len:0.##}:{variant}", kit => RailKit(kit, len, variant)));
        }

        private static void RailKit(PropKit kit, float len, int variant)
        {
            MeshBuilder ballast = kit[Mat(Surface.Gravel, new Color(0.5f, 0.48f, 0.45f))];
            MeshBuilder wood = kit[Mat(Surface.Wood, new Color(0.3f, 0.26f, 0.21f))];
            MeshBuilder rail = kit[Mat(Surface.Rust, new Color(0.45f, 0.33f, 0.25f), 0.25f, 0.5f)];
            int seed = 1401 + variant * 37;
            Vector3 On(System.Numerics.Vector3 p) => new Vector3(p.X, p.Y, p.Z);
            foreach (TrackShape.Face f in TrackShape.Bed(len, seed + 5))
            {
                ballast.Color = Tone(f.Tone);
                ballast.Face(Vector3.down, On(f.A), On(f.B), On(f.C), On(f.D));
            }

            int sleepers = Mathf.RoundToInt(len / 0.62f);
            for (int i = 0; i < sleepers; i++)
            {
                if (PropGeo.Hash(seed, i) < 0.04f) continue; // a rotted sleeper has gone
                float z = -len * 0.5f + (i + 0.5f) * len / sleepers;
                float skew = (PropGeo.Hash(seed + 1, i) - 0.5f) * 5f;
                wood.Color = Vary(seed + 2, i, 0.25f);
                wood.Box(new Vector3((PropGeo.Hash(seed + 3, i) - 0.5f) * 0.08f, 0.22f, z), new Vector3(2.5f, 0.13f, 0.24f), Quaternion.Euler(0f, skew, 0f), 0.01f);
            }
            const float gauge = 1.435f;
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * (gauge * 0.5f + 0.036f);
                rail.Color = Vary(seed + 4, side + 1, 0.1f);
                rail.Box(new Vector3(x, 0.3f, 0f), new Vector3(0.13f, 0.03f, len));   // foot
                rail.Box(new Vector3(x, 0.37f, 0f), new Vector3(0.025f, 0.11f, len)); // web
                rail.Box(new Vector3(x, 0.44f, 0f), new Vector3(0.07f, 0.04f, len));  // head
            }
        }

        /// <summary>
        /// The end of a track: a painted beam across the rails on two timber posts with struts behind them, and ballast heaped over
        /// the cut ends that runs out to the ground. The origin is the end of the rails, +Z away from them. Only the stop is solid.
        /// </summary>
        private static void RailEnd(Transform t)
        {
            PropKit.Spawn(t, PropKit.Cached("prop:rail_end", RailEndKit));
            ColliderBox(t, "Buffer stop", new Vector3(0f, 0.55f, -0.7f), new Vector3(2.36f, 1.1f, 0.44f));
        }

        // The heap from the track outwards: place along it, height, half its width on top and at its foot.
        private static readonly float[,] Heap =
        {
            { -1.15f, 0.14f, 0.95f, 1.32f }, { -0.55f, 0.47f, 0.95f, 1.98f }, { -0.05f, 0.54f, 1f, 1.98f }, { 0.65f, 0.27f, 0.9f, 1.8f }, { 1.4f, -0.06f, 0.6f, 1.15f }
        };

        private static void RailEndKit(PropKit kit)
        {
            MeshBuilder ballast = kit[Mat(Surface.Gravel, new Color(0.5f, 0.48f, 0.45f))];
            MeshBuilder wood = kit[Mat(Surface.Wood, new Color(0.3f, 0.26f, 0.21f))];
            MeshBuilder red = kit[RedPaint], white = kit[WhitePaint];
            var within = new Vector3(0f, -0.6f, 0f);
            for (int i = 0; i + 1 < Heap.GetLength(0); i++)
            {
                Vector3 Top(int row, float side) => new Vector3(side * Heap[row, 2], Heap[row, 1], Heap[row, 0]);
                Vector3 Foot(int row, float side) => new Vector3(side * Heap[row, 3], -0.12f, Heap[row, 0]);
                ballast.Color = Vary(1511, i, 0.08f);
                ballast.Face(within, Top(i, -1f), Top(i + 1, -1f), Top(i + 1, 1f), Top(i, 1f));
                for (int side = -1; side <= 1; side += 2)
                    ballast.Face(within, Top(i, side), Top(i + 1, side), Foot(i + 1, side), Foot(i, side));
            }
            // Stones that rolled off it.
            for (int i = 0; i < 16; i++)
            {
                float size = 0.05f + PropGeo.Hash(1512, i) * 0.05f, x = (PropGeo.Hash(1513, i) - 0.5f) * 3.6f, z = 0.7f + PropGeo.Hash(1514, i) * 1.2f;
                ballast.Color = Vary(1515, i, 0.2f);
                ballast.Sphere(new Vector3(x, size * 0.3f, z), new Vector3(size, size * 0.75f, size * 1.1f), 0, false);
            }

            const float front = -0.72f;
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * 0.98f;
                wood.Color = Vary(1516, side + 1, 0.2f);
                wood.Box(new Vector3(x, 0.42f, front + 0.12f), new Vector3(0.24f, 1.4f, 0.24f), null, 0.012f);
                Vector3 high = new Vector3(x, 0.92f, front + 0.2f), low = new Vector3(x, 0f, 0.62f);
                wood.Box((high + low) * 0.5f, new Vector3(0.17f, 0.17f, (high - low).magnitude), Quaternion.LookRotation(low - high), 0.01f);
            }
            // The beam stands at the height of the buffers, bolted to the track's side of the posts.
            red.Color = Tone(0.8f);
            red.Box(new Vector3(0f, 0.88f, front - 0.1f), new Vector3(1.36f, 0.32f, 0.2f), null, 0.015f);
            white.Color = Tone(0.78f);
            for (int side = -1; side <= 1; side += 2) white.Box(new Vector3(side * 0.93f, 0.88f, front - 0.1f), new Vector3(0.5f, 0.32f, 0.2f), null, 0.015f);
        }

        /// <summary>
        /// Where a lane stops at the sea: concrete blocks in a row across it, none quite in line, and a striped board on two posts
        /// behind them. +Z is towards the water; the drivers come from the other side.
        /// </summary>
        private static void LaneEnd(Transform t, Vector3 s)
        {
            PropKit.Spawn(t, PropKit.Cached($"prop:lane_end:{s.x:0.#}", kit => LaneEndKit(kit, s.x, s.y)));
            ColliderBox(t, "Blocks", new Vector3(0f, s.y * 0.5f - 0.1f, 0f), new Vector3(s.x, s.y + 0.2f, s.z));
        }

        private static void LaneEndKit(PropKit kit, float width, float height)
        {
            MeshBuilder concrete = kit[Mat(Surface.Concrete, new Color(0.6f, 0.59f, 0.55f))];
            MeshBuilder red = kit[RedPaint], white = kit[WhitePaint], steel = kit[Steel];
            int n = Mathf.Max(3, Mathf.RoundToInt(width / 1.25f));
            float step = width / n;
            for (int i = 0; i < n; i++)
            {
                float x = (i + 0.5f) * step - width * 0.5f, h = height * (0.92f + 0.08f * PropGeo.Hash(1521, i));
                var turn = Quaternion.Euler(0f, (PropGeo.Hash(1522, i) - 0.5f) * 11f, (PropGeo.Hash(1523, i) - 0.5f) * 3f);
                var at = new Vector3(x, h * 0.5f - 0.15f, (PropGeo.Hash(1524, i) - 0.5f) * 0.16f);
                concrete.Color = Vary(1525, i, 0.16f, 0.92f);
                concrete.Box(at, new Vector3(step - 0.17f, h + 0.3f, 0.56f), turn, 0.045f);
            }
            // The board stands on the far side and looks over the blocks to whoever drives up.
            const float board = 1.8f, middle = 1.12f, behind = 0.46f;
            for (int side = -1; side <= 1; side += 2)
            {
                steel.Color = Vary(1526, side + 1, 0.1f);
                steel.Box(new Vector3(side * board * 0.36f, 0.5f, behind), new Vector3(0.06f, 1.7f, 0.05f));
            }
            for (int i = 0; i < 6; i++)
            {
                MeshBuilder paint = i % 2 == 0 ? red : white;
                paint.Color = Tone(0.86f);
                paint.Box(new Vector3((i - 2.5f) * board / 6f, middle, behind - 0.045f), new Vector3(board / 6f, 0.3f, 0.03f));
            }
        }

        /// <summary>
        /// A station platform along +Z, its top at the local origin (level with the station's floor):
        /// a solid concrete slab reaching into the ground, a yellow safety line on the track's side
        /// (-X for variant 1, +X otherwise), and a canopy on posts over its middle (render-only).
        /// </summary>
        private static void Platform(Transform t, Vector3 s, int variant)
        {
            float w = s.x, len = s.z;
            PropKit.Spawn(t, PropKit.Cached($"prop:platform:{w:0.##}x{len:0.##}:{variant}", kit => PlatformKit(kit, w, len, variant == 1 ? -1f : 1f)));
            ColliderBox(t, "Platform", new Vector3(0f, -1.5f, 0f), new Vector3(w, 3f, len));
            int posts = Mathf.Max(2, Mathf.RoundToInt(len * .5f / 6f));
            for (int i = 1; i < posts; i += 2)
                FittingView.Seat(t, new Vector3((variant == 1 ? 1 : -1) * (w * .5f - 1.15f), .48f, -len * .25f + i * len * .5f / posts),
                    Quaternion.identity, new Vector3(.45f, .46f, 1.6f));
        }

        private static void PlatformKit(PropKit kit, float w, float len, float trackSide)
        {
            MeshBuilder concrete = kit[Mat(Surface.Concrete, new Color(0.6f, 0.59f, 0.56f))];
            MeshBuilder paving = kit[Mat(PropSurfaces.FloorTiles, new Color(0.52f, 0.5f, 0.47f))];
            MeshBuilder paint = kit[YellowPaint];
            MeshBuilder steel = kit[Mat(Surface.PaintedMetal, new Color(0.22f, 0.3f, 0.27f), 0.3f, 0.4f)];
            MeshBuilder roof = kit[Mat(Surface.Metal, new Color(0.5f, 0.52f, 0.52f), 0.3f, 0.6f)];
            concrete.Color = Tone(0.9f);
            concrete.Box(new Vector3(0f, -1.5f, 0f), new Vector3(w, 3f, len), null, 0.03f);
            paving.Color = Tone(1f);
            paving.Box(new Vector3(0f, 0.005f, 0f), new Vector3(w - 0.1f, 0.02f, len - 0.1f));
            // Edge coping and the safety line on the track side.
            concrete.Color = Tone(1.05f);
            concrete.Box(new Vector3(trackSide * (w * 0.5f - 0.25f), 0.01f, 0f), new Vector3(0.5f, 0.04f, len), null, 0.01f);
            paint.Color = Tone(0.95f);
            paint.Box(new Vector3(trackSide * (w * 0.5f - 0.75f), 0.022f, 0f), new Vector3(0.12f, 0.01f, len - 0.4f));

            // The canopy over the middle half, its posts along the far side, midway between the
            // station's doors (which are 6 m either side of its middle) so none stands in a doorway.
            float cl = len * 0.5f, back = -trackSide * (w * 0.5f - 0.6f);
            int posts = Mathf.Max(2, Mathf.RoundToInt(cl / 6f));
            for (int i = 0; i < posts; i++)
            {
                float z = -cl * 0.5f + (i + 0.5f) * cl / posts;
                steel.Color = Vary(1701, i, 0.1f);
                steel.Box(new Vector3(back, 1.65f, z), new Vector3(0.16f, 3.3f, 0.16f));
                steel.Box(new Vector3(back * 0.35f, 3.25f, z), new Vector3(w * 0.68f, 0.14f, 0.12f), Quaternion.Euler(0f, 0f, trackSide * -4f));
            }
            roof.Color = Tone(0.95f);
            roof.Box(new Vector3(back * 0.3f, 3.42f, 0f), new Vector3(w * 0.85f, 0.08f, cl + 0.6f), Quaternion.Euler(0f, 0f, trackSide * -4f), 0.01f);
            // Benches between the posts and a sign board at each end of the canopy.
            for (int i = 1; i < posts; i += 2)
            {
                float z = -cl * 0.5f + i * cl / posts;
                steel.Color = Tone(0.8f);
                steel.Box(new Vector3(back + trackSide * 0.55f, 0.45f, z), new Vector3(0.45f, 0.06f, 1.6f));
                steel.Box(new Vector3(back + trackSide * 0.35f, 0.75f, z), new Vector3(0.05f, 0.5f, 1.6f));
                steel.Box(new Vector3(back + trackSide * 0.55f, 0.22f, z - 0.7f), new Vector3(0.4f, 0.44f, 0.06f));
                steel.Box(new Vector3(back + trackSide * 0.55f, 0.22f, z + 0.7f), new Vector3(0.4f, 0.44f, 0.06f));
            }
            for (int end = -1; end <= 1; end += 2)
            {
                steel.Color = Tone(0.7f);
                steel.Box(new Vector3(back * 0.2f, 2.7f, end * (cl * 0.5f - 0.3f)), new Vector3(1.8f, 0.45f, 0.06f));
                paint.Color = Tone(0.9f);
                paint.Box(new Vector3(back * 0.2f, 2.7f, end * (cl * 0.5f - 0.27f)), new Vector3(1.6f, 0.3f, 0.02f));
            }
        }
    }
}
