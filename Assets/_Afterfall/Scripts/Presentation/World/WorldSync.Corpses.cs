using System;
using System.Collections.Generic;
using Afterfall.Domain.AI;
using Afterfall.Domain.Corpses;
using Afterfall.Domain.World;
using UnityEngine;
using EntityId = Afterfall.Core.EntityId;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The dead around the survivor. The body an infected fell with is copied where it lies; one that comes back into view is
    /// posed on a figure kept for that, copied from it, and lies the same. Nothing of it runs afterwards.
    /// </summary>
    public sealed partial class WorldSync
    {
        /// <summary>Bodies are drawn within this distance, and the nearest this many of them.</summary>
        public const float CorpseViewRadius = 110f;

        private const float CorpseKeepMargin = 12f;
        private const int MostCorpseViews = 64, LaidPerFrame = 2;

        /// <summary>A body this near is there in the frame it is needed, whatever it costs.</summary>
        private const float CorpseUrgentRange = 12f;

        private Transform _corpsesRoot;
        private readonly Dictionary<EntityId, CorpseView> _corpses = new Dictionary<EntityId, CorpseView>();
        private readonly List<(float Distance, EntityId Id)> _unlaid = new List<(float, EntityId)>();
        private readonly List<EntityId> _corpsesDone = new List<EntityId>();
        private readonly List<CorpseView> _corpseViews = new List<CorpseView>();

        /// <summary>A figure of each model that bodies are posed on, with its own place to lie at.</summary>
        private readonly Dictionary<string, HumanoidRig> _moulds = new Dictionary<string, HumanoidRig>();

        private int _corpseVersion = -1, _nextUnlaid, _litCorpse;
        private float _corpseScan;

        public CorpseView CorpseViewOf(EntityId id) => _corpses.TryGetValue(id, out CorpseView v) ? v : null;

        /// <summary>Bodies drawn, and those near enough that are not yet (diagnostics).</summary>
        public int CorpseViews => _corpses.Count;

        public int CorpsesWaiting => Mathf.Max(0, _unlaid.Count - _nextUnlaid);

        /// <summary>An infected has become a body, and its own figure is still wanted to copy it from.</summary>
        private bool AwaitsStillness(EntityId id) =>
            _gc.Session.World.Corpses.ContainsKey(id) && !_corpses.ContainsKey(id) && (_corpseVersion != _gc.Session.World.CorpseVersion || Listed(id));

        private bool Listed(EntityId id)
        {
            for (int i = _nextUnlaid; i < _unlaid.Count; i++)
                if (_unlaid[i].Id == id) return true;
            return false;
        }

        private void SyncCorpses(bool all = false)
        {
            WorldState w = _gc.Session.World;
            _corpseScan -= Time.deltaTime;
            if (all || _corpseVersion != w.CorpseVersion || _corpseScan <= 0f) ScanCorpses(w);
            LayCorpses(w, all);
            if (_corpseViews.Count == 0) return;
            EntityId towed = _gc.Session.DraggedBody;
            if (towed.IsValid && _corpses.TryGetValue(towed, out CorpseView behind) && behind.InTow && w.Corpses.TryGetValue(towed, out CorpseState t)) behind.Follow(t, _gc.Player.transform, Time.deltaTime);
            if (++_litCorpse >= _corpseViews.Count) _litCorpse = 0;
            if (_corpseViews[_litCorpse] != null) _corpseViews[_litCorpse].Light();
        }

        /// <summary>Takes away the views of bodies that are gone or far, and lists the nearest without one.</summary>
        private void ScanCorpses(WorldState w)
        {
            _corpseVersion = w.CorpseVersion;
            _corpseScan = 1f;
            ScanGraves(w);
            _unlaid.Clear();
            _nextUnlaid = 0;
            if (w.Corpses.Count == 0 && _corpses.Count == 0) return;
            Vector3 player = w.Player.Position.ToUnity();
            foreach (CorpseState c in w.Corpses.Values)
            {
                float d = Vector3.Distance(c.Position.ToUnity(), player);
                if (d <= CorpseViewRadius + (_corpses.ContainsKey(c.Id) ? CorpseKeepMargin : 0f)) _unlaid.Add((d, c.Id));
            }
            _unlaid.Sort(NearestBody);
            if (_unlaid.Count > MostCorpseViews) _unlaid.RemoveRange(MostCorpseViews, _unlaid.Count - MostCorpseViews);
            _corpsesDone.Clear();
            foreach (KeyValuePair<EntityId, CorpseView> kv in _corpses)
            {
                bool wanted = false;
                for (int i = 0; i < _unlaid.Count && !wanted; i++) wanted = _unlaid[i].Id == kv.Key;
                if (!wanted) _corpsesDone.Add(kv.Key);
            }
            foreach (EntityId id in _corpsesDone) DropCorpseView(id);
            foreach (KeyValuePair<EntityId, CorpseView> kv in _corpses)
                if (w.Corpses[kv.Key].Burning) kv.Value.Burn(_gc, w.Corpses[kv.Key]);
            _unlaid.RemoveAll(u => _corpses.TryGetValue(u.Id, out CorpseView v) && !v.Outdated(w.Corpses[u.Id]));
        }

        private void DropCorpseView(EntityId id)
        {
            if (!_corpses.TryGetValue(id, out CorpseView view)) return;
            _corpses.Remove(id);
            _corpseViews.Remove(view);
            if (view != null) Destroy(view.gameObject);
        }

        private void LayCorpses(WorldState w, bool all)
        {
            for (int laid = 0; _nextUnlaid < _unlaid.Count; _nextUnlaid++)
            {
                (float distance, EntityId id) = _unlaid[_nextUnlaid];
                if (!w.Corpses.TryGetValue(id, out CorpseState c)) continue;
                if (!all && laid >= LaidPerFrame && distance > CorpseUrgentRange) return;
                CorpseView view = Lay(c);
                DropCorpseView(id);
                _corpses[id] = view;
                _corpseViews.Add(view);
                if (c.Burning) view.Burn(_gc, c);
                laid++;
            }
        }

        private CorpseView Lay(CorpseState c)
        {
            // The very body that fell, where it has come to rest.
            if (!c.Held && _zombies.TryGetValue(c.Id, out ZombieView fallen) && fallen != null && fallen.Rig.LiesStill)
            {
                CorpseView copy = CorpseView.Create(_corpsesRoot, c, fallen.Rig);
                Pool(fallen);
                _zombies.Remove(c.Id);
                return copy;
            }
            HumanoidRig mould = MouldFor(c);
            Transform place = mould.transform.parent;
            place.SetPositionAndRotation(c.Position.ToUnity(), Quaternion.Euler(0f, c.Yaw, 0f));
            place.gameObject.SetActive(true);
            mould.LayOut(c);
            CorpseView view = CorpseView.Create(_corpsesRoot, c, mould);
            place.gameObject.SetActive(false);
            return view;
        }

        private readonly Dictionary<GraveState, GraveView> _graves = new Dictionary<GraveState, GraveView>();
        private readonly List<GraveState> _gravesDone = new List<GraveState>();

        /// <summary>Graves and ashes drawn (diagnostics).</summary>
        public int GraveViews => _graves.Count;

        private void ScanGraves(WorldState w)
        {
            if (w.Graves.Count == 0 && _graves.Count == 0) return;
            Vector3 player = w.Player.Position.ToUnity();
            _gravesDone.Clear();
            foreach (KeyValuePair<GraveState, GraveView> kv in _graves)
                if (kv.Value == null || kv.Value.Shown != kv.Key.Kind || !w.Graves.Contains(kv.Key) || Vector3.Distance(kv.Key.Position.ToUnity(), player) > CorpseViewRadius + CorpseKeepMargin)
                    _gravesDone.Add(kv.Key);
            foreach (GraveState g in _gravesDone)
            {
                if (_graves[g] != null) Destroy(_graves[g].gameObject);
                _graves.Remove(g);
            }
            foreach (GraveState g in w.Graves)
                if (!_graves.ContainsKey(g) && Vector3.Distance(g.Position.ToUnity(), player) <= CorpseViewRadius) _graves[g] = GraveView.Create(_corpsesRoot, g);
        }

        private HumanoidRig MouldFor(CorpseState c)
        {
            HumanoidRig.Palette look;
            if (c.WasInfected)
            {
                var z = new ZombieState { Id = c.Id, Archetype = c.Kind, Look = c.Look };
                look = ZombieView.PaletteOf(z);
                string model = ZombieView.ModelOf(z);
                if (_moulds.TryGetValue(model, out HumanoidRig ready) && ready != null && model.Length > 0)
                {
                    ready.Restyle(look);
                    return ready;
                }
                if (ready != null) Destroy(ready.transform.parent.gameObject);
                return _moulds[model] = NewMould(look, true);
            }
            // People keep what they wore, hats and bags too: one figure, made again for each.
            look = TransitFleet.StreetLook(c.Look);
            if (_moulds.TryGetValue("person", out HumanoidRig last) && last != null) Destroy(last.transform.parent.gameObject);
            return _moulds["person"] = NewMould(look, false);
        }

        private HumanoidRig NewMould(HumanoidRig.Palette look, bool infected)
        {
            var place = new GameObject("Mould");
            place.transform.SetParent(_corpsesRoot, false);
            return HumanoidRig.Create(place.transform, look, infected);
        }
    }
}
