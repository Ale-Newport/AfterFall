using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Events;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.Threats;
using Afterfall.Domain.Vehicles;
using Afterfall.Domain.World;

namespace Afterfall.Services
{
    /// <summary>
    /// Runs the evacuation posts (<see cref="EvacuationRules"/>): tells of them, puts them up and lets them be overrun. What
    /// stands there are keyed fixtures like the furniture of a building, made once the survivor is near enough and not looking.
    /// </summary>
    internal sealed class EvacuationSystem : ISimulationSystem
    {
        /// <summary>A post is made within this distance of the survivor, and where they look only beyond the second one (m).</summary>
        private const float MadeWithin = 420f, Plain = 260f;

        /// <summary>The infected about an abandoned post are there before the survivor is this near.</summary>
        private const float StrayNear = 45f, StrayFar = 130f;

        /// <summary>One thing at a time: a bulletin is read out for this long.</summary>
        private const double BulletinSeconds = 25;

        private readonly GameSession _s;

        public EvacuationSystem(GameSession session, List<EvacuationPost> posts)
        {
            _s = session;
            Posts = posts;
        }

        public string Name => "Evacuation";
        internal List<EvacuationPost> Posts { get; }

        private WorldState World => _s.World;
        private EvacuationState State => _s.World.Evacuation;

        public void Tick(double dt)
        {
            if (World.Player == null) return;
            double hours = _s.Outbreak.Hours(_s.Now);
            foreach (EvacuationPost post in Posts)
            {
                PostStage stage = post.StageAt(hours);
                if (stage == PostStage.Planned && hours < post.OpensAt - EvacuationRules.ToldAhead) continue;
                float far = Vec3.DistanceXZ(World.Player.Position, post.At);
                Tell(post, hours, stage, far);
                if (stage >= PostStage.Open && far < MadeWithin) PutUp(post, stage, far);
                if (stage == PostStage.Abandoned && far < StrayFar) Haunt(post, far);
            }
        }

        // ------------------------------------------------------------------ the news

        private void Tell(EvacuationPost post, double hours, PostStage stage, float far)
        {
            State.Told.TryGetValue(post.Name, out PostNews told);
            if (told == PostNews.Gone || stage == PostStage.Abandoned || World.Player.Vitals.IsDead) return;
            // Whoever stands beside the tents needs no radio.
            bool there = far < EvacuationRules.Noticed && State.Built.ContainsKey(post.Name);
            if (stage == PostStage.Closed)
            {
                // Nobody is told that a bus has gone which they are looking at: it is taken away when they turn round.
                if (told == PostNews.None || (there ? Seen(post) : !Hears())) return;
                bool last = post == Posts[Posts.Count - 1];
                Say(post, PostNews.Gone, $"The last bus from {post.Name} has left." + (last ? " Nobody else is taken out of the region. Whoever is still here must look after themselves." : ""), Severity.Warning, there);
                return;
            }
            string leaves = On(_s.Outbreak.When(_s.Outbreak.TimeOf(post.LeavesAt)));
            if (hours >= post.LeavesAt - EvacuationRules.LastCall)
            {
                if (told >= PostNews.LastCall || (!there && !Hears())) return;
                Say(post, PostNews.LastCall, $"Last call: the last bus out of {post.Name} leaves {leaves}. It will not wait.", Severity.Warning, there);
            }
            else if (told == PostNews.None && (there || Hears()))
            {
                string opens = stage == PostStage.Open ? "is open" : "opens " + On(_s.Outbreak.When(_s.Outbreak.TimeOf(post.OpensAt)));
                Say(post, PostNews.Opening, $"The army takes people out of the region by bus. The post at {post.Name} {opens}; its last bus leaves {leaves}. Put your name down at the table.", Severity.Info, there);
            }
        }

        /// <summary>On the air, and not in the middle of another bulletin.</summary>
        private bool Hears()
        {
            List<HeardBulletin> log = World.Outbreak.Radio;
            return (log.Count == 0 || _s.Now - log[log.Count - 1].At > BulletinSeconds) && _s.HearsNews();
        }

        private static string On(string when) => when.StartsWith("day", StringComparison.Ordinal) ? "on " + when : when;

        private void Say(EvacuationPost post, PostNews news, string text, Severity severity, bool there)
        {
            if (!State.Told.ContainsKey(post.Name))
                World.Navigation.AddMarker(World.Ids.Allocate(), $"Evacuation: {post.Name}", post.At, MarkerKind.Custom, out _);
            State.Told[post.Name] = news;
            if (there)
            {
                _s.Events.Publish(new Notification(text, severity));
                return;
            }
            var b = new Bulletin { Text = text };
            World.Outbreak.Radio.Add(new HeardBulletin { At = _s.Now, Text = text });
            while (World.Outbreak.Radio.Count > OutbreakState.LogSize) World.Outbreak.Radio.RemoveAt(0);
            _s.Events.Publish(new BulletinHeard(b));
        }

        // ------------------------------------------------------------------ the place

        private void PutUp(EvacuationPost post, PostStage stage, float far)
        {
            PostStage want = stage == PostStage.Abandoned ? PostStage.Abandoned : PostStage.Open;
            State.Built.TryGetValue(post.Name, out PostStage built);
            if (built >= want || far < 14f || !Standing(post) || (far < Plain && Seen(post))) return;
            if (built < PostStage.Open) Place(post, EvacuationRules.Camp);
            if (want == PostStage.Abandoned) Place(post, EvacuationRules.Stores);
            State.Built[post.Name] = want;
        }

        /// <summary>Whether the ground of a post and everything the world has on it is there already.</summary>
        private bool Standing(EvacuationPost post)
        {
            for (int i = -1; i <= 1; i++)
                for (int j = -1; j <= 1; j++)
                    if (!World.SeededChunks.Contains(ChunkContent.ChunkKey(WorldLayout.ChunkOf(post.At.X + i * 9f), WorldLayout.ChunkOf(post.At.Z + j * 9f)))) return false;
            return true;
        }

        /// <summary>Whether the player could be looking at any part of a post, from the queue to the bus behind the tents.</summary>
        internal bool Seen(EvacuationPost post)
        {
            if (_s.PlaceInView == null) return false;
            for (int i = -1; i <= 1; i++)
                for (int j = -1; j <= 1; j++)
                    if (_s.PlaceInView(post.At + WorldGenerator.Rotate(new Vec3(i * BasinWorld.PostHalfWidth, 1f, j * BasinWorld.PostHalfDepth), post.Yaw))) return true;
            return false;
        }

        private void Place(EvacuationPost post, EvacuationRules.Piece[] pieces)
        {
            var fixtures = new List<FixtureSeed>();
            foreach (EvacuationRules.Piece piece in pieces)
            {
                Vec3 p = post.At + WorldGenerator.Rotate(new Vec3(piece.X, 0f, piece.Z), post.Yaw);
                Vec3 at = World.Layout.Ground(p.X, p.Z);
                // A street tree or a parked car was here first. The table finds room beside it.
                if (piece.Key == EvacuationRules.Table)
                    for (int i = 1; i <= 4 && Taken(at, .9f); i++)
                    {
                        p = post.At + WorldGenerator.Rotate(new Vec3((i % 2 == 0 ? 1 : -1) * 1.1f * ((i + 1) / 2), 0f, piece.Z), post.Yaw);
                        at = World.Layout.Ground(p.X, p.Z);
                    }
                else if (Taken(at, piece.Def == "loot_crate" ? .7f : 1.4f)) continue;
                var f = new FixtureSeed { Key = post.Key + piece.Key, DefId = piece.Def, Position = at, Yaw = post.Yaw + piece.Yaw, PoiId = post.Place.Id, LootTable = piece.Loot };
                foreach (string item in piece.Inside) f.ItemsInside.Add(item);
                fixtures.Add(f);
            }
            // It was packed when the post closed.
            WorldSeeding.SeedFixtures(World, _s.Content, fixtures, new List<VehicleSeed>(), f => _s.Outbreak.TimeOf(post.LeavesAt) / World.Clock.SecondsPerGameHour);
        }

        private bool Taken(Vec3 at, float room)
        {
            ChunkContent c = World.Layout.GetChunk(WorldLayout.ChunkOf(at.X), WorldLayout.ChunkOf(at.Z));
            if (c != null)
                foreach ((Vec3 point, float _, ChunkContent.Kerb _) in c.StreetSides)
                    if (Vec3.DistanceXZ(point, at) < room + .4f) return true;
            foreach (Structure s in World.StructuresNear(at, room + 1.5f))
                if (Vec3.DistanceXZ(s.Position, at) < room + .6f) return true;
            foreach (ResourceNodeState n in World.ResourceNodes.Values)
                if (!n.Depleted && Vec3.DistanceXZ(n.Position, at) < room + .5f) return true;
            foreach (VehicleState v in World.Vehicles.Values)
                if (Vec3.DistanceXZ(v.Position, at) < room + 2.4f) return true;
            return false;
        }

        // ------------------------------------------------------------------ what came after

        /// <summary>
        /// The infected who were drawn to the crowd are still about: a few of them, there before the survivor comes near and
        /// announced, never where they look.
        /// </summary>
        private void Haunt(EvacuationPost post, float far)
        {
            if (State.Overrun.Contains(post.Name) || !State.Built.TryGetValue(post.Name, out PostStage built) || built != PostStage.Abandoned) return;
            if (far < StrayNear)
            {
                // They came too quickly, or never looked away.
                State.Overrun.Add(post.Name);
                return;
            }
            if (!_s.Threats.SpawningEnabled || World.Player.Vitals.IsDead || _s.Asleep || Seen(post)) return;
            var rng = DeterministicRandom.Derive(World.Seed, "evacuation:strays:" + post.Name);
            State.Overrun.Add(post.Name);
            int came = 0;
            for (int i = 0; i < EvacuationRules.Strays; i++)
            {
                Vec3 p = post.At + WorldGenerator.Rotate(new Vec3(rng.Range(-6f, 6f), 0f, rng.Range(-4f, 6f)), post.Yaw), at = World.Layout.Ground(p.X, p.Z);
                if (!_s.Threats.IsValidSpawn(at, StrayNear - 8f) || Taken(at, .2f) || _s.Streets.Inside(at, .6f)) continue;
                _s.Zombies.Spawn(at, rng.Chance(.2f) ? "runner" : "wanderer", rng);
                came++;
            }
            if (came == 0) return;
            string warning = $"Something moves between the tents of the evacuation post to the {ThreatDirector.Compass(post.At - World.Player.Position)}.";
            _s.Events.Publish(new ThreatWarningIssued(warning));
            _s.Events.Publish(new Notification(warning, Severity.Warning));
        }
    }
}
