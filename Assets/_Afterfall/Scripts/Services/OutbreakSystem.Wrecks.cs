using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Content;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.Vehicles;
using Afterfall.Domain.World;

namespace Afterfall.Services
{
    // Burnt-out cars of the fallen streets. Like every wreck they are salvage nodes; the street decor says where they stand.
    internal sealed partial class OutbreakSystem
    {
        /// <summary>
        /// Wrecks stand within this distance of the survivor. In streets already loaded a new one turns up no nearer than
        /// the second distance, and nearer than the third (where their models are drawn) only where nobody looks.
        /// </summary>
        private const float WreckReach = 420f, WreckNear = 230f, WreckDrawn = 310f;

        /// <summary>A step longer than this in one second was a journey: the streets around are new again.</summary>
        private const float Leap = 150f;

        private const string WreckNode = "wreck_car", WreckMark = ":fall";

        private readonly Dictionary<long, (int Fallen, List<DecorPiece> Wrecks)> _wrecks = new Dictionary<long, (int, List<DecorPiece>)>();
        private static readonly List<DecorPiece> NoWrecks = new List<DecorPiece>();
        private readonly HashSet<long> _burnt = new HashSet<long>();
        private Vec3 _burntFrom;
        private double _burntSince = double.NaN;

        private void BurnCars()
        {
            PlayerState player = World.Player;
            ResourceNodeDefinition def = _s.Content.Node(WreckNode);
            if (player == null || def == null) return;
            Vec3 me = player.Position;
            if (Vec3.DistanceXZ(me, _burntFrom) > Leap) _burnt.Clear();
            _burntFrom = me;
            if (_burntSince != State.StartedAt) Restart();
            int x0 = WorldLayout.ChunkOf(me.X - WreckReach), x1 = WorldLayout.ChunkOf(me.X + WreckReach);
            int z0 = WorldLayout.ChunkOf(me.Z - WreckReach), z1 = WorldLayout.ChunkOf(me.Z + WreckReach);
            // Cars burn last: a chunk's list only changes when another place has fallen.
            int fallen = 0;
            foreach (KeyValuePair<string, DistrictStage> kv in State.Announced)
                if (kv.Value == DistrictStage.Fallen) fallen++;
            bool looked = false;
            for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                {
                    ChunkContent c = World.Layout.GetChunk(x, z);
                    if (c == null || c.Blocks.Count == 0 || !World.SeededChunks.Contains(c.Key)) continue;
                    // Streets that have only just been loaded had them all along.
                    bool fresh = _burnt.Add(c.Key);
                    if (!_wrecks.TryGetValue(c.Key, out var known) || known.Fallen != fallen)
                    {
                        // Elsewhere one a second is soon enough.
                        if (!fresh && looked) continue;
                        looked = true;
                        if (_wrecks.Count > 32) _wrecks.Clear();
                        _wrecks[c.Key] = known = (fallen, fallen == 0 ? NoWrecks : _s.StreetDecor.Wrecks(c, _s.Now));
                    }
                    foreach (DecorPiece p in known.Wrecks) Burn(c, p, me, def, fresh);
                }
        }

        // The timeline was moved by hand, perhaps back to before anything burned.
        private void Restart()
        {
            _burntSince = State.StartedAt;
            _burnt.Clear();
            _wrecks.Clear();
            var gone = new List<EntityId>();
            foreach (ResourceNodeState n in World.ResourceNodes.Values)
                if (!n.Touched && !n.Depleted && n.SeedKey != null && n.SeedKey.IndexOf(WreckMark, StringComparison.Ordinal) > 0) gone.Add(n.Id);
            foreach (EntityId id in gone) World.RemoveNode(id);
        }

        private void Burn(ChunkContent c, DecorPiece p, Vec3 me, ResourceNodeDefinition def, bool fresh)
        {
            float d = Vec3.DistanceXZ(p.At, me);
            if (d > WreckReach || (!fresh && d < WreckNear)) return;
            // Named after its chunk, so it is put away and brought back with the chunk's other nodes.
            string key = $"c{c.X}_{c.Z}{WreckMark}{p.Spot}";
            if (World.HasNodeKey(key) || (!fresh && d < WreckDrawn && Seen(p.At))) return;
            Vec3 at = World.Layout.Ground(p.At.X, p.At.Z);
            if (d < 6f || _s.Streets.Inside(at, 1.2f)) return;
            foreach (VehicleState v in World.Vehicles.Values)
                if (Vec3.DistanceXZ(v.Position, at) < 5.5f) return;
            foreach (Structure s in World.StructuresNear(at, 5f))
                if (Vec3.DistanceXZ(s.Position, at) < 5f) return;
            World.AddNode(new ResourceNodeState
            {
                Id = World.Ids.Allocate(), DefId = WreckNode, Position = at, Yaw = p.Yaw, Scale = 1f, RemainingHarvests = def.Harvests, SeedKey = key
            });
        }
    }
}
