using System;
using Afterfall.Domain.World;
using Afterfall.Presentation.Art;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The front of a building in the far mesh, which on the lowest quality stands from one block away: what gives a street its colours
    /// (corners, bands, shutters, balconies, awnings) in as few triangles as it takes, most of it single faces as far out as the real pieces.
    /// </summary>
    internal static partial class HillsideArchitecture
    {
        // Single faces before the walls, open at the back: nobody gets behind them at that distance.
        private readonly struct Faces
        {
            private readonly MeshBuilder _mesh;
            private readonly float _x, _z;

            public Faces(MeshBuilder mesh, float x, float z)
            {
                _mesh = mesh;
                _x = x;
                _z = z;
            }

            /// <summary>A face <paramref name="off"/> metres before a wall (0 front, 1 right, 2 back, 3 left), from u0 to u1 along it.</summary>
            public void On(int side, Color colour, float u0, float u1, float y0, float y1, float off)
            {
                _mesh.Color = colour;
                float w = ((side & 1) == 0 ? _z : _x) + off;
                bool turned = side == 1 || side == 2;
                Vector3 At(float u, float y) => side == 0 ? new Vector3(u, y, w) : side == 1 ? new Vector3(w, y, u) : side == 2 ? new Vector3(u, y, -w) : new Vector3(-w, y, u);
                if (turned) _mesh.Quad(At(u1, y0), At(u0, y0), At(u0, y1), At(u1, y1));
                else _mesh.Quad(At(u0, y0), At(u1, y0), At(u1, y1), At(u0, y1));
            }

            /// <summary>An upright on a side wall, <paramref name="off"/> metres deep.</summary>
            public void Pier(int side, Color colour, float u, float width, float y0, float y1, float off)
            {
                float h = width * .5f, sign = side == 1 ? 1f : -1f, foot = sign * _x, face = sign * (_x + off);
                On(side, colour, u - h, u + h, y0, y1, off);
                for (int end = -1; end <= 1; end += 2)
                {
                    // Seen along the wall from before (end 1) and from behind.
                    float a = end > 0 == side > 1 ? foot : face, b = end > 0 == side > 1 ? face : foot, w = u + end * h;
                    _mesh.Quad(new Vector3(b, y0, w), new Vector3(a, y0, w), new Vector3(a, y1, w), new Vector3(b, y1, w));
                }
            }
        }

        /// <summary>The far mesh of a building whose walls have the colour <paramref name="wall"/> as a whole (<see cref="Frontage.Wall"/>).</summary>
        internal static void FromAfar(MeshBuilder mesh, int style, float width, float depth, float top, int floors, bool pitched, Programme use, WallWindows windows, Color wall)
        {
            Build(mesh, style, width, depth, top, floors, pitched, use, windows, true, wall);
            float x = width * .5f, z = depth * .5f;
            var faces = new Faces(mesh, x, z);
            Color accent = Frontage.Trim(style);
            if (floors >= 2 && floors < 9) Trim(faces, style, x, z, top, floors, pitched, use, windows, wall);
            if (pitched) return;

            // The cornice of a block of flats, or the bands or the fire escape at its back.
            int finish = (style >> 8) & 7;
            if (floors >= 3 && floors <= 8 && (use == Programme.Flats || use == Programme.Hotel))
            {
                if (finish >= 6)
                    for (int f = 1; f < floors; f++) faces.On(2, Copper, -x, x, f * BuildingPlans.CityFloorHeight + .04f, f * BuildingPlans.CityFloorHeight + .4f, .455f);
                else if (finish >= 3) faces.On(0, Bronze, -x - .26f, x + .26f, top - .59f, top - .35f, .45f);
                else
                    for (int level = 1; level < floors; level++)
                    {
                        // A landing at every floor and the flight up from it (RearIronwork), as light as its bars and gaps are together.
                        float y = level * BuildingPlans.CityFloorHeight + .11f, way = level % 2 == 1 ? 1f : -1f, back = -z - 1.42f, u0 = way * -2.31f - .71f, u1 = u0 + 1.42f;
                        faces.On(2, Rail, u0, u1, y - .06f, y + .06f, 1.465f);
                        mesh.Quad(new Vector3(u0, y + .06f, back), new Vector3(u0, y + .06f, -z), new Vector3(u1, y + .06f, -z), new Vector3(u1, y + .06f, back));
                        mesh.Quad(new Vector3(u1, y - .06f, back), new Vector3(u1, y - .06f, -z), new Vector3(u0, y - .06f, -z), new Vector3(u0, y - .06f, back));
                        if (level == floors - 1) break;
                        mesh.Color = Color.Lerp(Rail, wall, .4f);
                        float left = way > 0f ? BuildingPlans.CityFloorHeight : 0f, right = BuildingPlans.CityFloorHeight - left;
                        mesh.Quad(new Vector3(1.6f, y + left - .1f, back), new Vector3(-1.6f, y + right - .1f, back), new Vector3(-1.6f, y + right + .2f, back), new Vector3(1.6f, y + left + .2f, back));
                    }
            }

            // Balconies: the slab, and the face and the sides of the parapet; a railing is as light as its bars and gaps are together.
            Color front = finish % 2 != 0 ? Color.Lerp(Rail, wall, .55f) : accent;
            foreach ((float bay, float y) in Balconies(style, width, floors, use, windows))
            {
                mesh.Color = Limestone;
                mesh.Box(new Vector3(bay, y, z + .59f), new Vector3(3.18f, .18f, 1.24f));
                faces.On(0, front, bay - 1.54f, bay + 1.54f, y + .1f, y + 1.06f, 1.2f);
                mesh.Color = accent;
                for (int side = -1; side <= 1; side += 2)
                {
                    float u = bay + side * 1.56f, near = z + (side > 0 ? 1.14f : .04f), away = z + (side > 0 ? .04f : 1.14f);
                    mesh.Quad(new Vector3(u, y + .1f, near), new Vector3(u, y + .1f, away), new Vector3(u, y + 1.06f, away), new Vector3(u, y + 1.06f, near));
                }
            }
            if (!HasAwning(use)) return;
            Color striped = Stripe(use, accent);
            mesh.Color = Color.Lerp(striped, Limestone, .5f);
            mesh.Box(new Vector3(0f, 3.13f, z + .78f), new Vector3(width, .085f, 1.68f), Quaternion.Euler(17f, 0f, 0f));
            mesh.Box(new Vector3(0f, 2.76f, z + 1.54f), new Vector3(width, .26f, .085f));
            HangingSign(mesh, use, style, striped, x, z, true);
        }

        /// <summary>
        /// The street doors in the far mesh (<see cref="Doorstep"/>): the leaf, darker by its glass, the surround of a home, and the canopy
        /// with the board on it. The facade is blank there, so without them a house had no way in until one stood a block from it.
        /// </summary>
        internal static void DoorsFromAfar(MeshBuilder mesh, StreetFront front, int style, float width, float depth, bool dressed, Func<float, int> leaf, Color wall)
        {
            var faces = new Faces(mesh, width * .5f, depth * .5f);
            float z = depth * .5f;
            foreach (float x in front.Doors)
            {
                bool home = dressed && Doorstep.Own(front, x);
                Color paint = Doorstep.Timber(style, x, width) * Timbering, door = StructureModels.EntrancePaint(leaf(x)).linear * .8f;
                paint.a = door.a = 1f;
                if (home) faces.On(0, Frontage.Faint(paint, wall, .4f), x - 1.05f, x + 1.05f, .15f, 2.75f, .1f);
                faces.On(0, door, x - .8f, x + .8f, .15f, 2.42f, .12f);
                faces.On(0, home ? paint : Canopy, x - 1.3f, x + 1.3f, home ? 2.645f : 2.75f, home ? 2.96f : 2.9f, home ? 1.23f : 1.2f);
                mesh.Color = Canopy;
                mesh.Quad(new Vector3(x - 1.3f, 2.9f, z), new Vector3(x - 1.3f, 2.9f, z + 1.2f), new Vector3(x + 1.3f, 2.9f, z + 1.2f), new Vector3(x + 1.3f, 2.9f, z));
            }
        }

        // The concrete of the canopies, and what the painted timber round a door takes from its paint.
        private static readonly Color Canopy = new Color(.247f, .237f, .21f), Timbering = new Color(.477f, .448f, .367f);

        // The trim of a building of two to eight floors, as Build and Frontage.Accents make it nearby.
        private static void Trim(Faces faces, int style, float x, float z, float top, int floors, bool pitched, Programme use, WallWindows windows, Color wall)
        {
            bool boarded = Boarded(use);
            const float pitch = BuildingPlans.CityFloorHeight;
            int form = (style >> 12) & 3, finish = (style >> 8) & 7, profile = (style >> 6) & 3, sides = (style >> 16) & 3;
            Color accent = Frontage.Trim(style), stone = Color.Lerp(Limestone, accent, .36f), lime = PaleStone, clay = new Color(.48f, .17f, .09f);
            Color Strip(Color c, float across) => Frontage.Faint(c, wall, across);
            bool Window(int side, float at) => windows == null || windows.Has(side, 1, WallWindows.BayAt((side & 1) == 0 ? x * 2f : z * 2f, at));
            float eave = top - (pitched ? 1f : .2f), parapet = top - (pitched ? .89f : .21f);

            // The corners. Two faces that meet at the edge.
            bool stones = pitched && finish >= 6, broad = !pitched && HasCornerBoards(style), post = Frontage.HasPosts(style, floors);
            Color corner = stones ? Color.Lerp(Limestone, clay, .35f) : Strip(accent, .4f), flank = broad ? form == 0 ? stone : accent : corner;
            for (int side = -1; side <= 1; side += 2)
            {
                int right = side > 0 ? 1 : 3;
                if (stones || post) Across(0, corner, side * (x + .13f), side * (x - (stones ? .55f : .3f)), .13f);
                if (broad)
                {
                    Across(right, flank, z + .11f, z - .71f, .23f);
                    Across(right, flank, -z - .11f, -z + .71f, .23f);
                }
                else
                {
                    if (stones || post) Across(right, corner, z + .13f, z - .25f, .13f);
                    if (floors >= 5) Across(right, corner, -z, -z + .36f, .13f);
                }
            }
            void Across(int side, Color c, float u0, float u1, float off) => faces.On(side, c, Mathf.Min(u0, u1), Mathf.Max(u0, u1), 0f, eave, off);

            // The base, the band between the floors, and that under the roof.
            for (int side = 0; side < 4; side++)
            {
                bool flankSide = (side & 1) != 0;
                float half = flankSide ? z : x;
                if (side > 0 || !boarded) faces.On(side, Strip(stone, .27f), -half - .18f, half + (boarded && flankSide ? .1f : .18f), pitch - .15f, pitch + .15f, .185f);
                if (flankSide)
                {
                    if (floors > 2) faces.On(side, sides % 2 == 0 ? Bronze : Copper, -half - .2f, half + (boarded ? .18f : .2f), -.3f, .75f, .3f);
                    else faces.On(side, stone, -half - .17f, half + .17f, -.3f, .5f, .18f);
                    faces.On(side, Strip(accent, .3f), -half - .13f, half + .13f, parapet - .15f, parapet + .1f, .218f);
                    if (!pitched && (form == 1 || form == 2))
                        for (int i = 2; i < floors; i++) faces.On(side, Strip(form == 1 ? stone : accent, .36f), -half - (post ? .13f : .01f), half + (post ? .13f : .01f), i * pitch - .18f, i * pitch + .18f, .2f);
                }
                else if (side == 0 && (pitched || profile != 2)) faces.On(side, Strip(accent, .3f), -half - .1f, half + .1f, parapet - .12f, parapet + .12f, .22f);
            }
            // The piers of a side wall, with their pale fillet.
            if (sides == 3)
                for (int side = 1; side < 4; side += 2)
                    for (float u = -z + BuildingPlans.BayOffset(z * 2f) + .5f * pitch; u + 2.1f < z; u += pitch)
                        faces.Pier(side, Color.Lerp(Color.Lerp(new Color(.41f, .088f, .036f), accent, .27f), lime, .12f), u + 1.8f, .61f, .87f, top - .87f, .37f);
            if (!pitched) return;

            // Timber over a pale belt, or boards.
            if (finish < 3)
            {
                faces.On(0, lime, -x, x, pitch + .1f, pitch + .52f, .235f);
                for (float u = -x + BuildingPlans.BayOffset(x * 2f) + BuildingPlans.CityBay; u < x - .68f; u += BuildingPlans.CityBay)
                    faces.On(0, Strip(Bronze, .4f), u - .12f, u + .12f, pitch + .52f, pitch + 3.6f, .24f);
            }
            else if (finish < 6)
                for (int side = 0; side < 4; side += 2)
                    faces.On(side, Color.Lerp(accent, lime, .32f), -x, x, pitch - .82f, pitch + .76f, .22f);

            // The shutters of the upper floor.
            for (int side = 0; side < 4; side++)
            {
                if (side == 2 || form < 2 || (side == 0 && !PlainShutters(style, use))) continue;
                float half = (side & 1) == 0 ? x : z, off = side == 0 ? .11f : .17f, foot = side == 0 ? 1.05f : .95f, head = side == 0 ? 2.45f : 2.56f;
                for (float bay = -half + BuildingPlans.BayOffset(half * 2f) + 1.8f; bay < half - 1f; bay += pitch)
                    if (Window(side, bay))
                        for (int leaf = -1; leaf <= 1; leaf += 2)
                            faces.On(side, accent, bay + leaf * ShutterAt - .18f, bay + leaf * ShutterAt + .18f, pitch + foot, pitch + head, off);
            }
        }
    }
}
