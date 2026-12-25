using Afterfall.Domain.AI;
using UnityEngine;

namespace Afterfall.Presentation
{
    // The uncommon infected: their looks, and what their bodies do that the others' do not.
    public sealed partial class ZombieView
    {
        private static readonly string[] BloatedBodies = { "infected_m2", "infected_m4", "infected_m1", "colonist_m2" }, ScreamerBodies = { "infected_f1", "infected_f2" };

        private string _archetype = "";
        private bool _crawls, _bursts;

        /// <summary>Between the body's place and its rig: a crawling one is counted under its chest, and its feet are behind that.</summary>
        private Transform _stage;

        public static HumanoidRig.BodyKind KindOf(string archetype)
        {
            switch (archetype)
            {
                case InfectedKinds.Crawler: return HumanoidRig.BodyKind.Crawler;
                case InfectedKinds.Bloated: return HumanoidRig.BodyKind.Bloated;
                case InfectedKinds.Screamer: return HumanoidRig.BodyKind.Screamer;
                case InfectedKinds.Police: return HumanoidRig.BodyKind.Police;
                case InfectedKinds.Soldier: return HumanoidRig.BodyKind.Soldier;
                case InfectedKinds.Fire: return HumanoidRig.BodyKind.Fire;
                default: return HumanoidRig.BodyKind.Usual;
            }
        }

        /// <summary>The look of one of a kind: crawlers are anybody, the others have the bodies that suit them.</summary>
        private static HumanoidRig.Palette AsKind(HumanoidRig.Palette p, string archetype)
        {
            p.Kind = KindOf(archetype);
            int pick = p.Variant / 3;
            switch (p.Kind)
            {
                case HumanoidRig.BodyKind.Bloated: p.Model = BloatedBodies[pick % BloatedBodies.Length]; break;
                case HumanoidRig.BodyKind.Screamer: p.Model = ScreamerBodies[pick % ScreamerBodies.Length]; break;
                // Overalls make the best uniform.
                case HumanoidRig.BodyKind.Police:
                case HumanoidRig.BodyKind.Soldier:
                case HumanoidRig.BodyKind.Fire: p.Model = "infected_m3"; break;
            }
            return p;
        }

        /// <summary>The body follows its infected into another kind (a walker shot in the legs), and a crawler's feet follow behind it.</summary>
        private void ShowKind(ZombieState z)
        {
            if (z.Archetype != _archetype)
            {
                _archetype = z.Archetype;
                _bursts = _archetype == InfectedKinds.Bloated;
                _crawls = _archetype == InfectedKinds.Crawler;
                // No way of one that crawls leads over a sill.
                Agent.areaMask = _crawls ? GameController.OnFoot : UnityEngine.AI.NavMesh.AllAreas;
                Rig.Become(KindOf(_archetype));
            }
            float back = _crawls ? -z.Ahead : 0f;
            if (_stage.localPosition.z != back)
            {
                _stage.localPosition = new Vector3(0f, 0f, back);
                if (_lying) LayBody(true);
            }
            if (_archetype == InfectedKinds.Screamer) Rig.DrawBreath(z.ScreamIn > 0f ? 1f - z.ScreamIn / ZombieSystem.BreathSeconds : 0f);
        }

        /// <summary>Seconds after which there is nothing left to see happen to a fallen body.</summary>
        private float Settled => _bursts ? HumanoidRig.FesterSeconds : SettleSeconds;
    }
}
