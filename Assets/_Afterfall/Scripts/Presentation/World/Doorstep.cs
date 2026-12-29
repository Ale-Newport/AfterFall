using System;
using Afterfall.Core;
using Afterfall.Domain.World;
using Afterfall.Presentation.Art;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// What is about a street door of a city building: the canopy and the step, the painted surround of a home with its address,
    /// the path through a front garden, and the shut door itself where no real one hangs. The street's stand-in and the outside
    /// of the real building have the same pieces, so nothing changes at a door while somebody walks up to it.
    /// All in the building's frame, front towards +Z. Safe on worker threads.
    /// </summary>
    internal static class Doorstep
    {
        /// <summary>A block of concrete, or of painted timber.</summary>
        internal delegate void Block(bool timber, Vector3 centre, Vector3 size);

        // The front of the board over a door that has the address on it, and its height; the letters fill it, to be read from across the street.
        private const float Board = 1.2325f, BoardAt = 2.8025f, BoardHigh = 0.315f, Letters = 0.24f, LettersWide = 2.44f;

        // Linear, as the mains-lit and textured originals look on a plain surface.
        private static readonly Color Concrete = new Color(.247f, .237f, .21f), Painted = new Color(.477f, .448f, .367f), Casing = new Color(.453f, .426f, .349f),
            // The metal of the kick plate and the push bar mirrors the dark street.
            Frame = new Color(.084f, .107f, .113f), Steel = new Color(.08f, .084f, .088f), Glass = new Color(.06f, .07f, .074f);

        // The real leaf hangs back in the wall and is worn: what a plain surface out in the light has to be darker by.
        private const float Recessed = 0.85f;

        private static readonly Color Porcelain = new Color(1f, .98f, .89f);

        /// <summary>The paint of a home's door surround, over the grey of painted metal; neighbours differ.</summary>
        internal static Color Timber(int style, float x, float width) => Frontage.Trim(style + 8 * Mathf.FloorToInt((x + width * 0.5f) / BuildingPlans.CityBay));

        /// <summary>Whether a door has a surround of its own and its address over it: a shopfront goes round its door and has the name in large letters.</summary>
        internal static bool Own(StreetFront front, float x) => !front.Displays || x < front.From || x > front.To;

        /// <summary>All that is built about a door. <paramref name="home"/>: with a painted surround; <paramref name="garden"/>: metres to the pavement, 0 without a path.</summary>
        internal static void Surround(Block block, float x, float depth, bool home, float garden)
        {
            float z = depth * 0.5f;
            void Box(bool timber, float middle, float width, float y0, float y1, float d0, float d1) =>
                block(timber, new Vector3(x + middle, (y0 + y1) * 0.5f, z + (d0 + d1) * 0.5f), new Vector3(width, y1 - y0, d1 - d0));
            Box(false, 0f, 2.6f, 2.75f, 2.9f, 0f, 1.2f);
            Box(false, 0f, 2.2f, -0.3f, 0.145f, 0f, 0.9f);
            if (home)
            {
                Box(true, 0f, 2.6f, BoardAt - BoardHigh * 0.5f, BoardAt + BoardHigh * 0.5f, Board - 0.055f, Board);
                for (int side = -1; side <= 1; side += 2)
                {
                    Box(true, side * 0.96f, 0.17f, 0.15f, 2.75f, 0f, 0.16f);
                    Box(false, side * 0.96f, 0.23f, 0.15f, 0.51f, -0.015f, 0.215f);
                }
            }
            for (int i = 0; FrontPaths.SlabAt(garden, i, out float from, out float to); i++) Box(false, 0f, FrontPaths.Width, -0.18f, 0.035f, from, to);
        }

        /// <summary>The address on the board over a door.</summary>
        internal static void Address(MeshBuilder letters, string address, float x, float depth) =>
            PlanBuilder.Lettering(letters, address, new Vector3(x, BoardAt, depth * 0.5f + Board + 0.0055f), Vector3.forward, SignLetters.Fit(address, LettersWide, Letters, true), Porcelain, true);

        /// <summary>
        /// The street doors of a building nobody has walked up to: all that is about them, and the doors shut. <paramref name="dressed"/>
        /// as for its windows; <paramref name="garden"/>: metres to the pavement at a door, null without gardens; <paramref name="leaf"/> says which of the real doors' colours one has.
        /// <paramref name="walls"/> and <paramref name="lamp"/>: as for <see cref="Leaf"/>.
        /// </summary>
        internal static void FromAfar(MeshBuilder trim, StreetFront front, int style, float width, float depth, bool dressed, Func<float, float> garden, Func<float, int> leaf, MeshBuilder walls = null, Func<float, int> lamp = null)
        {
            foreach (float x in front.Doors)
            {
                Color paint = Timber(style, x, width) * Painted;
                paint.a = 1f;
                bool home = dressed && Own(front, x);
                Surround((timber, centre, size) =>
                {
                    trim.Color = timber ? paint : Concrete;
                    trim.Box(centre, size);
                }, x, depth, home, garden?.Invoke(x) ?? 0f);
                if (home)
                {
                    // As much of the letters as can be made out from there.
                    trim.Color = Color.Lerp(paint, new Color(.75f, .72f, .6f), 0.38f);
                    trim.Box(new Vector3(x, BoardAt, depth * 0.5f + Board), new Vector3(1.7f, Letters * 0.9f, 0.012f));
                }
                Leaf(trim, x, depth, leaf(x), walls, lamp?.Invoke(x) ?? 0);
            }
        }

        /// <summary>
        /// A shut street door on the face of the wall, as the real one looks from the street (StructureModels.Door). Through its panes one
        /// sees the hall: they are in the mesh of the facades, <paramref name="walls"/> (null: plain dark glass), lit as the hall is
        /// (<paramref name="lamp"/>: <see cref="WindowLamps.OfDoor"/>).
        /// </summary>
        internal static void Leaf(MeshBuilder trim, float x, float depth, int variant, MeshBuilder walls, int lamp)
        {
            float z = depth * 0.5f;
            void Box(Color c, float x0, float x1, float y0, float y1, float d)
            {
                trim.Color = c;
                trim.Box(new Vector3(x + (x0 + x1) * 0.5f, (y0 + y1) * 0.5f, z + d * 0.5f - 0.02f), new Vector3(x1 - x0, y1 - y0, d + 0.04f));
            }
            void Flat(Color c, float x0, float x1, float y0, float y1, float d)
            {
                trim.Color = c;
                trim.Quad(new Vector3(x + x1, y0, z + d), new Vector3(x + x1, y1, z + d), new Vector3(x + x0, y1, z + d), new Vector3(x + x0, y0, z + d));
            }
            Color steel = StructureModels.EntrancePaint(variant).linear * Recessed, bead = steel * 1.12f, panel = steel * 1.18f;
            steel.a = bead.a = panel.a = 1f;
            Box(Casing, -0.87f, 0.87f, 0.15f, 2.52f, 0.012f);
            Box(Frame, -0.8f, 0.8f, 0.15f, 2.45f, 0.022f);
            Box(steel, -0.73f, 0.745f, 0.17f, 2.38f, 0.032f);
            if (walls == null) Box(Glass, -0.435f, 0.45f, 1.33f, 2.17f, 0.042f);
            else Facades.DoorPane(walls, lamp, depth, x, -0.435f, 0.45f, 1.33f, 2.17f, 0.042f);
            // Six panes, and two panels under them.
            Flat(bead, -0.0055f, 0.0205f, 1.33f, 2.17f, 0.052f);
            for (int n = 1; n < 3; n++) Flat(bead, -0.435f, 0.45f, 1.318f + n * 0.288f, 1.342f + n * 0.288f, 0.052f);
            for (int n = 0; n < 2; n++) Flat(panel, -0.635f + n * 0.7375f, -0.0875f + n * 0.7375f, 0.44f, 1f, 0.042f);
            Box(Steel, -0.68f, 0.695f, 0.19f, 0.34f, 0.042f);
            Box(Steel, -0.61f, 0.645f, 1.13f, 1.19f, 0.07f);
        }

        /// <summary>Where the real door hangs at a place along the front of a block (<see cref="StructureVisuals.VariantAt"/> goes by it).</summary>
        internal static Vector3 Hinges(PropPlacement block, BuildingPlans.CityShape shape, float x)
        {
            Vec3 o = BuildingPlans.CityOrigin(block, shape) + WorldGenerator.Rotate(new Vec3(x, 0f, shape.Depth * 0.5f - 0.15f), block.Yaw);
            return new Vector3(o.X, o.Y + 0.15f, o.Z);
        }
    }
}
