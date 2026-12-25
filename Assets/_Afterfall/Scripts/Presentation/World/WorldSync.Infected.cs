using System;
using System.Collections.Generic;
using Afterfall.Domain.AI;
using Afterfall.Domain.World;
using UnityEngine;
using EntityId = Afterfall.Core.EntityId;

namespace Afterfall.Presentation
{
    /// <summary>
    /// Bodies for the infected near the survivor: the nearest first, a few in a frame, and used again once they are no
    /// longer needed, so a horde coming into view costs no long frame.
    /// </summary>
    public sealed partial class WorldSync
    {
        /// <summary>
        /// Infected have a body within this distance. The simulation lets one step out in the open beyond it whatever the
        /// camera faces (<see cref="Afterfall.Domain.Threats.InfectedPopulation.DrawnDistance"/>).
        /// </summary>
        public const float ZombieViewRadius = Afterfall.Domain.Threats.InfectedPopulation.DrawnDistance;

        private const float ZombieKeepMargin = 10f;

        /// <summary>New bodies in one frame (each is a skinned model, a rig and an agent), and bodies woken from the pool.</summary>
        private const int BuiltPerFrame = 1, WokenPerFrame = 3;

        /// <summary>Anyone missing a body this near gets it at once, whatever it costs.</summary>
        private const float UrgentRange = 25f;

        private const int MostPooled = 40;

        private readonly List<(float Distance, EntityId Id)> _bodiless = new List<(float, EntityId)>();
        private readonly List<EntityId> _bodiesDone = new List<EntityId>();
        private readonly Dictionary<string, List<ZombieView>> _pooledZombies = new Dictionary<string, List<ZombieView>>();
        private int _nextBodiless, _pooled;

        private static readonly Comparison<(float Distance, EntityId Id)> NearestBody =
            (a, b) => a.Distance != b.Distance ? a.Distance.CompareTo(b.Distance) : a.Id.Value.CompareTo(b.Id.Value);

        /// <summary>Bodies waiting to be used again (diagnostics).</summary>
        public int PooledZombies => _pooled;

        /// <summary>Infected near enough for a body that do not have theirs yet (diagnostics).</summary>
        public int ZombiesWaiting => Mathf.Max(0, _bodiless.Count - _nextBodiless);

        /// <summary>Takes bodies away from whoever is gone or far off, and lists who needs one. With <paramref name="now"/> they are all made at once.</summary>
        private void SyncZombieViews(bool now = false)
        {
            if (BodiesAway) return;
            WorldState w = _gc.Session.World;
            Vector3 player = w.Player.Position.ToUnity();
            _bodiesDone.Clear();
            foreach (KeyValuePair<EntityId, ZombieView> kv in _zombies)
                if (kv.Value == null || !w.Zombies.TryGetValue(kv.Key, out ZombieState z) ? !AwaitsStillness(kv.Key) : Vector3.Distance(z.Position.ToUnity(), player) > ZombieViewRadius + ZombieKeepMargin)
                    _bodiesDone.Add(kv.Key);
            foreach (EntityId id in _bodiesDone)
            {
                Pool(_zombies[id]);
                _zombies.Remove(id);
            }
            _bodiless.Clear();
            _nextBodiless = 0;
            foreach (ZombieState z in w.Zombies.Values)
            {
                if (_zombies.ContainsKey(z.Id)) continue;
                float d = Vector3.Distance(z.Position.ToUnity(), player);
                if (d <= ZombieViewRadius) _bodiless.Add((d, z.Id));
            }
            _bodiless.Sort(NearestBody);
            GiveBodies(now);
        }

        /// <summary>The next few of those waiting, nearest first.</summary>
        private void GiveBodies(bool all = false)
        {
            int built = 0, woken = 0;
            while (_nextBodiless < _bodiless.Count)
            {
                (float distance, EntityId id) = _bodiless[_nextBodiless];
                if (_gc.Session.World.Zombies.TryGetValue(id, out ZombieState z) && !_zombies.ContainsKey(id))
                {
                    if (!all && distance > UrgentRange && (built >= BuiltPerFrame || woken >= WokenPerFrame)) return;
                    ZombieView view = FromPool(ZombieView.ModelOf(z));
                    if (view != null)
                    {
                        view.Reuse(z);
                        woken++;
                    }
                    else
                    {
                        view = ZombieView.Create(_zombiesRoot, z, _gc);
                        built++;
                    }
                    _zombies[id] = view;
                }
                _nextBodiless++;
            }
        }

        private ZombieView FromPool(string model)
        {
            if (model.Length == 0 || !_pooledZombies.TryGetValue(model, out List<ZombieView> free) || free.Count == 0) return null;
            ZombieView view = free[free.Count - 1];
            free.RemoveAt(free.Count - 1);
            _pooled--;
            return view != null ? view : FromPool(model);
        }

        private void Pool(ZombieView view)
        {
            if (view == null) return;
            string model = view.Rig.ModelName;
            if (model.Length == 0 || _pooled >= MostPooled)
            {
                Destroy(view.gameObject);
                return;
            }
            view.Rest();
            if (!_pooledZombies.TryGetValue(model, out List<ZombieView> free)) _pooledZombies[model] = free = new List<ZombieView>();
            free.Add(view);
            _pooled++;
        }
    }
}
