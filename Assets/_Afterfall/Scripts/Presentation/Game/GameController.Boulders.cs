using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.World;
using UnityEngine;
using UnityEngine.AI;

namespace Afterfall.Presentation
{
    // Nobody walks over the rocks: agents climb as high as a boulder is, and would stand on it.
    public sealed partial class GameController
    {
        /// <summary>What lies about up to this high is stepped over (m); anything higher is walked round.</summary>
        internal const float StepsOver = 0.4f;

        /// <summary>The second of the areas every project has.</summary>
        internal const int NotWalkable = 1;

        /// <summary>Rocks, ore, scrap, trunks and wrecks stand in the way, but their tops are no ground.</summary>
        private static void KeepOffTheRocks(List<NavMeshBuildSource> sources)
        {
            for (int i = 0; i < sources.Count; i++)
            {
                NavMeshBuildSource s = sources[i];
                if (!(s.component is Collider c) || c.gameObject.layer != Layers.Resource || c.bounds.max.y - c.transform.position.y <= StepsOver) continue;
                s.area = NotWalkable;
                sources[i] = s;
            }
        }

        /// <summary>How many of the rocks and scrap heaps near the survivor have walkable ground on top (for the scripted tour), of how many looked at.</summary>
        public int RocksWalkedOn(float radius, out int seen)
        {
            seen = 0;
            int walked = 0;
            Vector3 me = Player.transform.position;
            foreach (ResourceNodeState n in Session.World.ResourceNodes.Values)
            {
                if (n.Depleted) continue;
                string looks = Session.Content.Node(n.DefId)?.Visual;
                if (looks != "rock" && looks != "ore" && looks != "scrap" && looks != "boulder") continue;
                Vector3 at = n.Position.ToUnity();
                if (Vector3.Distance(at, me) > radius) continue;
                seen++;
                if (NavMesh.SamplePosition(at + Vector3.up * 0.8f, out NavMeshHit hit, 0.45f, NavMesh.AllAreas) && hit.position.y > at.y + StepsOver) walked++;
            }
            return walked;
        }
    }
}
