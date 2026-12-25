using System.Collections.Generic;
using Afterfall.Domain.AI;
using Afterfall.Domain.Animals;
using Afterfall.Domain.Colony;
using Afterfall.Domain.Construction;
using UnityEngine;
using EntityId = Afterfall.Core.EntityId;

namespace Afterfall.Presentation
{
    // While the survivor sleeps nobody sees the infected, the colonists and the animals, and their bodies could not keep up
    // with the clock: they are put away, and placed again where the simulation has them on waking.
    public sealed partial class WorldSync
    {
        /// <summary>Whether bodies are put away (<see cref="PutBodiesAway"/>).</summary>
        public bool BodiesAway { get; private set; }

        public void PutBodiesAway()
        {
            BodiesAway = true;
            _zombiesRoot.gameObject.SetActive(false);
            _colonistsRoot.gameObject.SetActive(false);
            _animalsRoot.gameObject.SetActive(false);
        }

        public void PlaceBodies()
        {
            if (!BodiesAway) return;
            foreach (KeyValuePair<EntityId, ZombieView> kv in _zombies)
                if (kv.Value != null && _gc.Session.World.Zombies.TryGetValue(kv.Key, out ZombieState z)) kv.Value.PlaceAt(z);
            foreach (KeyValuePair<EntityId, ColonistView> kv in _colonists)
                if (kv.Value != null && _gc.Session.World.Colonists.TryGetValue(kv.Key, out ColonistState c)) kv.Value.PlaceAt(c);
            foreach (KeyValuePair<EntityId, AnimalView> kv in _animals)
                if (kv.Value != null && _gc.Session.World.Animals.TryGetValue(kv.Key, out AnimalState a)) kv.Value.PlaceAt(a);
            _zombiesRoot.gameObject.SetActive(true);
            _colonistsRoot.gameObject.SetActive(true);
            _animalsRoot.gameObject.SetActive(true);
            BodiesAway = false;
            // Whoever came, died or was built in the night.
            Reconcile();
            _zombieScan = 0f;
        }

        private float _asleepReconcileAt;

        /// <summary>
        /// Doors still open and close and broken barricades still leave the NavMesh, so ways open and shut as they should;
        /// the rest waits until morning.
        /// </summary>
        private void LateUpdateAsleep()
        {
            if (_gc.Session.World.Version != _version && Time.unscaledTime >= _asleepReconcileAt)
            {
                _asleepReconcileAt = Time.unscaledTime + 0.25f;
                Reconcile();
            }
            float dt = Time.deltaTime;
            foreach (KeyValuePair<EntityId, StructureView> kv in _structures)
                if (kv.Value != null && kv.Value.Def.IsDoor && _gc.Session.World.Structures.TryGetValue(kv.Key, out Structure s))
                    kv.Value.RefreshVisualState(s, dt, kv.Value.transform.position, null);
        }
    }
}
