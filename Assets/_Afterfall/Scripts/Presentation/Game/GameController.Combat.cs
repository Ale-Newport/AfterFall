using Afterfall.Domain.AI;
using Afterfall.Domain.Events;
using UnityEngine;
using EntityId = Afterfall.Core.EntityId;

namespace Afterfall.Presentation
{
    /// <summary>Fighting: what the player sees, hears and feels of blows given and taken.</summary>
    public sealed partial class GameController
    {
        partial void InitializeCombat()
        {
            _subscriptions.Add(Session.Events.Subscribe<InfectedStruck>(OnInfectedStruck));
        }

        private void OnInfectedStruck(InfectedStruck e)
        {
            ZombieView view = Sync.ZombieViewOf(e.ZombieId);
            float stagger = Session.World.Zombies.TryGetValue(e.ZombieId, out ZombieState z) ? z.Stagger : 0f;
            if (view != null) view.Struck(e, stagger);
        }
    }
}
