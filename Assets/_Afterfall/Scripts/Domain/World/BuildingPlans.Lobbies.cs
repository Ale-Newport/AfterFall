using System;
using Afterfall.Core;

namespace Afterfall.Domain.World
{
    public static partial class BuildingPlans
    {
        /// <summary>
        /// The public ground floor of a hotel or an office tower, furnished once everything else of the building is
        /// settled: what is added here comes last in the plan, from its own stream, so no older piece changes its number.
        /// The older coasts keep the halls they were saved with.
        /// </summary>
        private static void FurnishLobby(BuildingPlan p)
        {
            if (!p.Hillside) return;
            PlanRoom lobby = p.Rooms.Find(r => r.Floor == 0 && r.Name == "Lobby"), hall = p.Rooms.Find(r => r.Floor == 0 && r.Name == "Entrance hall");
            if (lobby == null) return;
            new RoomFit(p, lobby, "f0:lounge:").Lounge(p.Use == Programme.Hotel || p.Use == Programme.Hostel);
            if (hall != null) new RoomFit(p, hall, "f0:lifts:").LiftLobby(lobby.X0 - Part);
        }

        private sealed partial class RoomFit
        {
            private const float WallGap = 0.13f;

            // Takes the pieces that stand in the room already, and the stairs and the lift, for given.
            private void KeepWhatStands()
            {
                void Reserve(int floor, string id, float x, float z, float yaw)
                {
                    if (floor != _room.Floor || x < _room.X0 || x > _room.X1 || z < _room.Z0 || z > _room.Z1) return;
                    int side = (int)Math.Round(yaw / 90) & 3;
                    var (width, depth) = FurnitureBox.Dimensions(id);
                    var body = FurnitureBox.Body(x, z, width, depth, side);
                    _solids.Add(body);
                    if (id != "plant") _standing.Add(body.Approach(side));
                }
                foreach (PlanFixture fx in _plan.Fixtures)
                    if (!fx.DefId.StartsWith("door", StringComparison.Ordinal)) Reserve(fx.Floor, fx.DefId, fx.X, fx.Z, fx.Yaw);
                foreach (PlanDecor d in _plan.Decor)
                    if (d.TryBody(out _)) Reserve(d.Floor, d.Kind, d.X, d.Z, d.Yaw);
                    else if (d.Kind == "lift" && d.Floor == _room.Floor) _standing.Add(new FurnitureBox(d.X + 0.9f, d.Z, 2f, 2f));
                foreach (PlanStair s in _plan.Stairs)
                    if (s.FromFloor == _room.Floor)
                        _standing.Add(new FurnitureBox((s.X0 + s.X1) * 0.5f, (s.ZStart + s.ZEnd) * 0.5f, Math.Abs(s.X1 - s.X0) + 0.2f, Math.Abs(s.ZEnd - s.ZStart) + 2.4f));
            }

            private bool Fits(string id, int side, float x, float z)
            {
                var (width, depth) = FurnitureBox.Dimensions(id);
                var body = FurnitureBox.Body(x, z, width, depth, side);
                if (!body.Inside(_room, .1f)) return false;
                foreach (FurnitureBox solid in _solids)
                    if (body.Hits(solid, .045f)) return false;
                foreach (FurnitureBox point in _standing)
                    if (body.Hits(point)) return false;
                return true;
            }

            /// <summary>
            /// A lobby: pillars on the bay lines, a reception desk before its pigeonholes, lounges between the pillars,
            /// planters under the front windows and the board that says who is on which floor.
            /// </summary>
            public void Lounge(bool hotel)
            {
                KeepWhatStands();
                float x0 = _room.X0, x1 = _room.X1, z0 = _room.Z0, z1 = _room.Z1;
                float lineX = -_plan.Width * .5f + BayOffset(_plan.Width), lineZ = -_plan.Depth * .5f + BayOffset(_plan.Depth);

                // From the door in the west wall a way leads along the front, wide enough for two.
                _standing.Add(new FurnitureBox((x0 + x1) * .5f, z1 - 1.6f, x1 - x0, 1.7f));

                // Reception: on a line between two of the back wall's windows, a quarter of the way in.
                float desk = float.NaN;
                for (float want = x0 + (x1 - x0) * .3f, best = float.MaxValue, line = lineX; line < x1 - 1.8f; line += CityBay)
                    if (line > x0 + 1.8f && Math.Abs(line - want) < best && Fits("reception", 0, line, z0 + 2.05f) && Fits("loot_drawers", 0, line - .55f, z0 + .4f))
                    {
                        best = Math.Abs(line - want);
                        desk = line;
                    }
                if (!float.IsNaN(desk))
                {
                    At("reception", 0, desk, z0 + 2.05f);
                    At("loot_drawers", 0, desk - .55f, z0 + .4f, "office", "drawers");
                    At("loot_cabinet", 0, desk + .55f, z0 + .4f, "counter", "cupboard");
                    Decor(_plan, _room.Floor, "pigeonholes", desk, z0 + .02f, 0f, hotel ? 1 : 0);
                    At("plant", 0, desk - 2f, z0 + 2.05f, use: false);
                    if (hotel) At("luggage", 0, desk + 2.35f, z0 + 2.2f);
                }

                // Pillars every second bay, clear of the way in and of everything that stands.
                for (float x = lineX; x < x1 - 1.5f; x += CityBay * 2f)
                    for (float z = lineZ; z < z1 - 1.5f; z += CityBay * 2f)
                        if (x > x0 + 1.5f && z > z0 + 1.5f) At("pillar", 0, x, z, use: false);

                // A lounge in the middle of each square between them, no two neighbours alike.
                int n = _random.Range(0, 4);
                for (float x = lineX - CityBay; x < x1; x += CityBay * 2f, n++)
                    for (float z = lineZ - CityBay; z < z1; z += CityBay * 2f, n++)
                    {
                        if (x < x0 + 1.5f || x > x1 - 1.5f || z < z0 + 1.2f || z > z1 - 1.2f) continue;
                        Seats(x, z, n & 3);
                    }

                // Under the front windows, at the bays' middles, and in the corners.
                for (float x = lineX + CityBay * .5f; x < x1 - 1f; x += CityBay)
                    if (x > x0 + 1f) At("planter", 2, x, z1 - WallGap - .23f, use: false);
                At("plant", 0, x1 - .5f, z1 - .5f, use: false);
                At("plant", 0, x0 + .5f, z0 + .5f, use: false);

                // Beside the door, on the wall towards the stairs.
                Decor(_plan, _room.Floor, "directory", x0 + .02f, z1 - 3.4f, 90f, hotel ? 1 : 0);
                float along = z1 - 5.2f;
                if (!At("bench", 1, x0 + WallGap + .21f, along)) Add("bench", 1);
                for (float z = along - 2.6f; z > z0 + 1f; z -= CityBay * 2f)
                {
                    At("sideboard", 1, x0 + WallGap + .225f, z);
                    Decor(_plan, _room.Floor, "picture", x0 + .02f, z, 90f, _random.Range(0, 12));
                }
            }

            private void Seats(float x, float z, int kind)
            {
                void Rug() => Decor(_plan, _room.Floor, "rug", x, z, 0f, _random.Range(0, 6));
                switch (kind)
                {
                    case 0:
                        if (!Fits("sofa", 1, x - 1.95f, z) || !Fits("sofa", 3, x + 1.95f, z)) return;
                        Rug();
                        At("sofa", 1, x - 1.95f, z);
                        At("sofa", 3, x + 1.95f, z);
                        At("coffee_table", 0, x, z);
                        At("plant", 0, x - 1.95f, z - 1.45f, use: false);
                        break;
                    case 1:
                        if (!Fits("sofa", 0, x, z - 1.75f)) return;
                        Rug();
                        At("sofa", 0, x, z - 1.75f);
                        At("armchair", 1, x - 1.85f, z);
                        At("armchair", 3, x + 1.85f, z);
                        At("coffee_table", 0, x, z);
                        break;
                    case 2:
                        // Two tables to write or wait at.
                        At("reading", 0, x - 1.6f, z);
                        At("reading", 0, x + 1.6f, z);
                        At("plant", 0, x, z, use: false);
                        break;
                    default:
                        if (!Fits("planter", 0, x, z)) return;
                        At("planter", 0, x, z, use: false);
                        At("bench", 0, x, z + .62f);
                        At("bench", 2, x, z - .62f);
                        break;
                }
            }

            /// <summary>The hall before the lifts: a bench across from them, a notice board, something green.</summary>
            public void LiftLobby(float wall)
            {
                KeepWhatStands();
                PlanDecor lift = _plan.Decor.Find(d => d.Floor == _room.Floor && d.Kind == "lift");
                float at = lift?.Z ?? (_room.Z0 + _room.Z1) * .5f, face = _room.X1 - WallGap;
                if (At("bench", 3, face - .21f, at)) Decor(_plan, _room.Floor, "notice", _room.X1 - .02f, at, 270f, _random.Range(0, 6));
                At("plant", 3, face - .25f, at - 1.3f, use: false);
                if (lift != null) Decor(_plan, _room.Floor, "directory", lift.X + .02f, at + 1.35f, 90f, 2);
            }
        }
    }
}
