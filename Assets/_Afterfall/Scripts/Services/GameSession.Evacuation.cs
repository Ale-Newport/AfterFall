using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Items;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.Progress;

namespace Afterfall.Services
{
    // The way out: putting a name down at an evacuation post, and leaving the region for good.
    public sealed partial class GameSession
    {
        private EvacuationSystem _evacuation;

        /// <summary>The evacuation posts of this world in the order they close; empty in a game without an outbreak.</summary>
        public IReadOnlyList<EvacuationPost> EvacuationPosts => _evacuation != null ? _evacuation.Posts : (IReadOnlyList<EvacuationPost>)Array.Empty<EvacuationPost>();

        /// <summary>The post the survivor left the region from, which ended the run; null while they are here.</summary>
        public EvacuationPost LeftFrom => World.Evacuation.Left;

        private void CreateEvacuation()
        {
            _evacuation = new EvacuationSystem(this, EvacuationRules.Posts(World.Layout, Outbreak));
            if (_evacuation.Posts.Count > 0) Scheduler.Register(_evacuation, 1);
        }

        /// <summary>The post whose table a fixture is, or null.</summary>
        public EvacuationPost PostOf(string seedKey)
        {
            if (!EvacuationRules.IsTable(seedKey)) return null;
            foreach (EvacuationPost post in EvacuationPosts)
                if (seedKey == post.Key + EvacuationRules.Table) return post;
            return null;
        }

        public PostStage StageOf(EvacuationPost post) => post.StageAt(Outbreak.Hours(Now));

        /// <summary>Whether the player could be looking at a post. Nothing comes or goes there while they do.</summary>
        public bool PostInView(EvacuationPost post) => _evacuation.Seen(post);

        /// <summary>Whether a bus out of the region leaves now or later, from any post.</summary>
        public bool BusesToCome()
        {
            foreach (EvacuationPost post in EvacuationPosts)
                if (StageOf(post) <= PostStage.Open) return true;
            return false;
        }

        private OpResult AtTable(EvacuationPost post)
        {
            if (Player.Vitals.IsDead) return OpResult.Fail("dead", DeadReason);
            Structure table = World.StructureAtKey(post.Key + EvacuationRules.Table);
            if (table == null || Vec3.Distance(Player.Position, table.Position) > 4.5f) return OpResult.Fail("far", "Stand at the table of the evacuation post.");
            if (StageOf(post) != PostStage.Open) return OpResult.Fail("closed", $"Nobody else is taken. The last bus left {Outbreak.When(Outbreak.TimeOf(post.LeavesAt))}.");
            // They look at everyone who comes to the table, and a bite is a bite.
            if (Player.Condition != null && Player.Condition.Infected) return OpResult.Fail("bitten", "The medic sees the bite and steps back. The infected are not taken aboard.");
            return OpResult.Success();
        }

        /// <summary>Whether the survivor's name is on the army's list. One list serves every post.</summary>
        public bool Registered => World.Evacuation.Registered.Length > 0;

        /// <summary>Puts the survivor's name on the list, which holds a seat for them on any bus, and hands out a ration pack once.</summary>
        public OpResult Register(EvacuationPost post)
        {
            OpResult check = AtTable(post);
            if (!check.Ok) return check;
            if (Registered) return OpResult.Fail("listed", "Your name is on the list already.");
            World.Evacuation.Registered = post.Name;
            var left = new List<ItemStack>();
            foreach ((string item, int count) in EvacuationRules.Rations)
            {
                if (!Content.Items.Contains(item)) continue;
                int rest = count - Player.Inventory.AddUpTo(item, count);
                if (rest > 0) left.AddRange(SplitStacks(new ItemAmount(item, rest)));
            }
            if (left.Count > 0) Construction.CreateDrop(left, Player.Position, "Ration pack", false);
            Did(Deeds.Register);
            World.MarkChanged();
            return OpResult.Success("Your name is on the list. They hand you food, water and bandages" + (left.Count > 0 ? "; what you cannot carry lies at your feet." : "."));
        }

        /// <summary>Whether the survivor could board a bus out of the region now.</summary>
        public OpResult CheckLeave(EvacuationPost post)
        {
            OpResult check = AtTable(post);
            if (!check.Ok) return check;
            if (!Registered) return OpResult.Fail("unlisted", "Put your name down first. Only those on the list get a seat.");
            return CanWaitHere();
        }

        /// <summary>Leaves the region for good. The run is over, and nothing that was built here goes along.</summary>
        public OpResult LeaveRegion(EvacuationPost post)
        {
            OpResult check = CheckLeave(post);
            if (!check.Ok) return check;
            World.Evacuation.Left = post;
            GameOver = true;
            Events.Publish(new SurvivorEvacuated(post));
            return OpResult.Success("You are on the bus. You got out.");
        }
    }
}
