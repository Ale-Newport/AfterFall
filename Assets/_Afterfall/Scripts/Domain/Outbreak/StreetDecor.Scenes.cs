using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.World;

namespace Afterfall.Domain.Outbreak
{
    /// <summary>
    /// The stories the streets tell. The things the fall leaves are not strewn evenly: every fifty metres of street has a
    /// scene of its own, with one house at the middle of it. Which scene, which house and which things follow from the seed
    /// and the place alone; the stage only decides how much of it has happened yet.
    /// </summary>
    public sealed partial class StreetDecor
    {
        private enum Scene
        {
            /// <summary>Nothing much happened here: papers in the wind.</summary>
            Quiet,

            /// <summary>The neighbours nailed up their windows, house after house.</summary>
            BoardedRow,

            /// <summary>People left on foot with more than they could carry.</summary>
            Flight,

            /// <summary>Windows broken from outside, and what nobody wanted on the pavement.</summary>
            Looting,

            /// <summary>The first sick were laid out behind police tape.</summary>
            Cordon,

            /// <summary>A car on the pavement, tape across on either side, and what was in it.</summary>
            Crash
        }

        /// <summary>The part of the stretches with each scene.</summary>
        private static readonly float[] SceneShare = { .22f, .2f, .18f, .16f, .1f, .14f };

        private const DecorKind P = DecorKind.Papers, T = DecorKind.PoliceTape, L = DecorKind.Luggage, B = DecorKind.BoardedWindow,
            W = DecorKind.Warning, G = DecorKind.BrokenGlass, D = DecorKind.Body;

        // What is seen first at each stage (uneasy, evacuated, falling, fallen), in front of the houses around and of the one in the middle.
        private static readonly DecorKind[][][] Around =
        {
            new[] { new[] { P }, new[] { P, L, P }, new[] { P, G, P }, new[] { P, W, P, B } },
            new[] { new[] { P }, new[] { P, W }, new[] { W, P, L }, new[] { P, D, W } },
            new[] { new[] { P }, new[] { L, L, P }, new[] { L, L, P, B }, new[] { P, L, D } },
            new[] { new[] { P, T }, new[] { B, P }, new[] { G, G, P }, new[] { G, P, L } },
            new[] { new[] { T, P }, new[] { P, T, W }, new[] { D, P, B }, new[] { P, G, D } },
            new[] { new[] { P }, new[] { L, P }, new[] { P, G, B }, new[] { P, L, G } }
        };

        private static readonly DecorKind[][][] Middle =
        {
            Around[0],
            Around[1],
            new[] { new[] { P }, new[] { L }, new[] { L }, new[] { L, P } },
            new[] { new[] { T }, new[] { B, P }, new[] { G }, new[] { G, G, D } },
            new[] { new[] { T }, new[] { T }, new[] { D }, new[] { D, D, P } },
            new[] { new[] { P }, new[] { L }, new[] { L, P }, new[] { P, L } }
        };

        /// <summary>How full a scene is, against the share of the stage: around, and in the middle.</summary>
        private static readonly float[] AroundFull = { .5f, .55f, .95f, .95f, .8f, .8f }, MiddleFull = { .5f, .55f, 1.6f, 1.6f, 1.7f, 1.2f };

        /// <summary>Stretches across a chunk.</summary>
        private const int Cells = 10;

        private struct Stretch
        {
            public Scene Scene;

            /// <summary>The house in the middle of it, by its number in the chunk.</summary>
            public int Centre;

            /// <summary>Where on the pavement people walked, between the houses (0) and the kerb (1).</summary>
            public float Line;
            public float Lowest;
        }

        private static int CellOf(ChunkContent c, Vec3 step)
        {
            const float size = WorldLayout.ChunkSize / (float)Cells;
            int x = (int)Math.Floor((step.X - c.X * WorldLayout.ChunkSize) / size), z = (int)Math.Floor((step.Z - c.Z * WorldLayout.ChunkSize) / size);
            return Math.Max(0, Math.Min(Cells - 1, x)) + Math.Max(0, Math.Min(Cells - 1, z)) * Cells;
        }

        private Dictionary<int, Stretch> Stretches(ChunkContent c)
        {
            var found = new Dictionary<int, Stretch>();
            int lot = -1;
            foreach (RoadPath path in c.Streets)
            {
                if (path.StreetClass != "entrance" || path.Points.Count < 2) continue;
                lot++;
                Vec3 step = path.Points[0];
                int cell = CellOf(c, step);
                if (!found.TryGetValue(cell, out Stretch s))
                {
                    var rng = DeterministicRandom.Derive(_seed, "outbreak:scene:" + c.X + ":" + c.Z + ":" + cell);
                    float pick = rng.NextFloat();
                    int scene = 0;
                    while (scene < SceneShare.Length - 1 && pick >= SceneShare[scene]) pick -= SceneShare[scene++];
                    s = new Stretch { Scene = (Scene)scene, Line = rng.Range(.3f, .8f), Centre = -1, Lowest = float.MaxValue };
                }
                // Something with a car in the middle of it wants a wide pavement.
                float rank = DeterministicRandom.Derive(_seed, "outbreak:centre:" + Place(step)).NextFloat() +
                    (Vec3.DistanceXZ(step, path.Points[path.Points.Count - 1]) - RoadHalf < 3.6f ? 1f : 0f);
                if (rank < s.Lowest)
                {
                    s.Lowest = rank;
                    s.Centre = lot;
                }
                found[cell] = s;
            }
            return found;
        }

        private static string Place(Vec3 step) => (int)Math.Floor(step.X * 4) + ":" + (int)Math.Floor(step.Z * 4);

        /// <summary>Everything in front of one house, up to the stage its district has reached.</summary>
        private void Fill(Street street, Front front, Stretch here, int lot, Vec3 step, DistrictStage stage, bool wrecks, List<DecorPiece> pieces)
        {
            bool middle = here.Centre == lot;
            if (wrecks && (here.Scene != Scene.Crash || !middle)) return;
            int spots = Math.Max(1, Math.Min(MostSpots, (int)(front.Shape.Width / SpotLength))), number = lot * MostSpots;
            float Along(int spot) => ((spot + .5f) / spots - .5f) * front.Shape.Width;

            int crash = -1;
            if (here.Scene == Scene.Crash && middle && Crashed(street, front, step, spots, number, Along, out DecorPiece car))
            {
                crash = car.Spot - number;
                if (stage >= DistrictStage.Fallen)
                {
                    pieces.Add(car);
                    if (!wrecks) Spill(street, car, front, pieces);
                }
            }
            if (wrecks) return;
            if (here.Scene == Scene.BoardedRow) BoardUp(street, front, step, stage, number, pieces);

            DecorKind[][] kinds = (middle ? Middle : Around)[(int)here.Scene];
            float full = (middle ? MiddleFull : AroundFull)[(int)here.Scene];
            for (int i = 0; i < spots; i++)
            {
                if (i == crash) continue;
                var rng = DeterministicRandom.Derive(_seed, "outbreak:decor:" + Place(step) + ":" + i);
                float roll = rng.NextFloat() / full;
                int first = 1;
                while (first < Share.Length && roll >= Share[first]) first++;
                bool beside = crash >= 0 && Math.Abs(i - crash) == 1;
                // The tape goes up round the car when it is there.
                if (beside) first = (int)DistrictStage.Fallen;
                if (first > (int)stage) continue;
                var piece = new DecorPiece { Kind = kinds[first - 1][rng.Range(0, kinds[first - 1].Length)], Seed = rng.Range(1, 1 << 20), Spot = number + i };
                if (beside) piece.Kind = T;
                if (piece.Kind == B || piece.Kind == W || piece.Kind == G)
                {
                    // In a boarded row the windows are BoardUp's, whether the neighbours have got to them yet or not.
                    if (OnWall(street, front, Along(i), ref piece) && !(here.Scene == Scene.BoardedRow && piece.Kind == B))
                    {
                        pieces.Add(piece);
                        continue;
                    }
                    // No window there, or not for this: what blew against the wall instead.
                    piece.Kind = P;
                }
                Lie lie = Lie.Of(piece.Kind);
                if (piece.Kind == P)
                {
                    piece.Drift = rng.Chance(.8f);
                    if (piece.Drift) lie = Lie.Drift;
                }
                else if (beside) lie = Lie.Barrier(Math.Sign(crash - i));
                else if (here.Scene == Scene.Flight) lie.Out = middle ? .85f : here.Line;
                else if (here.Scene == Scene.Cordon) lie.Out = piece.Kind == T ? 1f : .15f;
                if (!OnPavement(street, front, Along(i), rng, lie, ref piece))
                {
                    if (piece.Kind == P && !piece.Drift) continue;
                    piece.Kind = P;
                    piece.Drift = false;
                    if (!OnPavement(street, front, Along(i), rng, Lie.Of(P), ref piece)) continue;
                }
                pieces.Add(piece);
                if (middle && (piece.Kind == D || (piece.Kind == L && here.Scene == Scene.Flight))) Beside(street, piece, front, rng, pieces);
            }
        }

        // Where the car stands: the first spot before the house with room for it, whatever has happened so far.
        private bool Crashed(Street street, Front front, Vec3 step, int spots, int number, Func<int, float> along, out DecorPiece car)
        {
            car = default;
            var rng = DeterministicRandom.Derive(_seed, "outbreak:crash:" + Place(step));
            int start = rng.Range(0, spots);
            for (int i = 0; i < spots; i++)
            {
                int spot = (start + i) % spots;
                car = new DecorPiece { Kind = DecorKind.Wreck, Seed = rng.Range(1, 1 << 20), Spot = number + spot };
                Lie lie = Lie.Of(DecorKind.Wreck);
                lie.Out = .7f;
                if (OnPavement(street, front, along(spot), rng, lie, ref car)) return true;
            }
            return false;
        }

        // What was in the boot, on the pavement round the car.
        private void Spill(Street street, DecorPiece car, Front front, List<DecorPiece> pieces)
        {
            var rng = DeterministicRandom.Derive(car.Seed, "outbreak:spill");
            int cases = 0;
            for (int i = 0; i < 12 && cases < 3; i++)
            {
                bool house = rng.Chance(.7f);
                float along = house ? rng.Range(-2.4f, 2.4f) : rng.Range(2.7f, 3.1f) * (rng.Chance(.5f) ? 1 : -1), aside = house ? -rng.Range(1.7f, 2.3f) : rng.Range(-.8f, .8f);
                if (Near(street, front, car, along, aside, cases == 2 ? P : L, rng, pieces)) cases++;
            }
        }

        // The dead side by side, and one case after another put down in the same place.
        private void Beside(Street street, DecorPiece first, Front front, DeterministicRandom rng, List<DecorPiece> pieces)
        {
            int more = rng.Range(1, 3), side = rng.Chance(.5f) ? 1 : -1;
            if (first.Kind == D)
            {
                // Laid out by somebody: square to the wall.
                DecorPiece turned = first;
                turned.Yaw = front.Yaw + (first.Seed % 9 - 4);
                pieces[pieces.Count - 1] = turned;
            }
            for (int i = 1; i <= more; i++)
            {
                float step = first.Kind == D ? 1.25f : 1.35f;
                if (!Near(street, front, first, side * i * step, first.Kind == D ? rng.Range(-.12f, .12f) : rng.Range(-.5f, .5f), first.Kind, rng, pieces)) return;
            }
        }

        // Another thing at a distance from the first along the house and out from it, if it lies clear there.
        private bool Near(Street street, Front front, DecorPiece by, float along, float outward, DecorKind kind, DeterministicRandom rng, List<DecorPiece> pieces)
        {
            Vec3 at = by.At + new Vec3(front.Z * along + front.X * outward, 0, -front.X * along + front.Z * outward);
            var piece = new DecorPiece { Kind = kind, Seed = rng.Range(1, 1 << 20), Spot = by.Spot, Yaw = kind == D ? front.Yaw + rng.Range(-5f, 5f) : front.Yaw + rng.Range(-180f, 180f) };
            if (!street.Free(_basin, at, Lie.Of(kind))) return false;
            piece.At = new Vec3(at.X, _basin.CoarseHeight(at.X, at.Z), at.Z);
            pieces.Add(piece);
            return true;
        }

        // Every window of the ground floor at once, as people do it; now and then they left one, and it did not last.
        private void BoardUp(Street street, Front front, Vec3 step, DistrictStage stage, int number, List<DecorPiece> pieces)
        {
            var rng = DeterministicRandom.Derive(_seed, "outbreak:boards:" + Place(step));
            float roll = rng.NextFloat();
            DistrictStage when = roll < .5f ? DistrictStage.Evacuation : roll < .85f ? DistrictStage.Falling : DistrictStage.Fallen + 1;
            if (stage < when) return;
            StreetFront ground = street.Ground(front.Block);
            int open = ground.Bays.Count > 2 && rng.Chance(.6f) ? rng.Range(0, ground.Bays.Count) : -1;
            for (int i = 0; i < ground.Bays.Count; i++)
            {
                var piece = new DecorPiece { Kind = i == open ? G : B, Seed = rng.Range(1, 1 << 20), Spot = number };
                if ((i == open && stage < DistrictStage.Fallen) || !OnWall(street, front, ground.Bays[i], ref piece)) continue;
                pieces.Add(piece);
            }
        }
    }
}
