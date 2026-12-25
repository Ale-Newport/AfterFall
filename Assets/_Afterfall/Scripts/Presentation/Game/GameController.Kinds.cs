using System.Collections.Generic;
using Afterfall.Domain.AI;
using Afterfall.Domain.Events;
using UnityEngine;

namespace Afterfall.Presentation
{
    // What is seen and heard of the uncommon infected: a scream and the breath before it, a body that swells and bursts, a blow on a vest.
    public sealed partial class GameController
    {
        private readonly List<GasView> _gas = new List<GasView>();
        private float _coughAt;

        private void InitializeKinds()
        {
            KindSounds.Prepare();
            _subscriptions.Add(Session.Events.Subscribe<InfectedScreamed>(e =>
            {
                if (e.Out)
                {
                    ZombieView view = Sync.ZombieViewOf(e.Id);
                    if (view != null) view.Rig.Scream();
                }
                Audio.Screamer(e.Position.ToUnity() + Vector3.up * 1.6f, e.Out);
            }));
            _subscriptions.Add(Session.Events.Subscribe<BodySwells>(e => Audio.Swells(e.Position.ToUnity() + Vector3.up * 0.4f)));
            _subscriptions.Add(Session.Events.Subscribe<BodyBurst>(e =>
            {
                Vector3 at = e.Position.ToUnity();
                Audio.Bursts(at + Vector3.up * 0.4f);
                Blood.Pool(at + Vector3.up * 0.2f);
                for (int i = 0; i < 4; i++) Blood.Hit(at + Vector3.up * 0.4f, Quaternion.Euler(0f, 90f * i + 30f, 0f) * Vector3.forward, 0.9f);
            }));
        }

        /// <summary>Clouds are drawn for as long as the world has them; their views are kept for the next ones.</summary>
        private void UpdateKinds()
        {
            List<GasCloud> clouds = Session.World.GasClouds;
            if (clouds.Count == 0 && _gas.Count == 0) return;
            int shown = 0;
            foreach (GasCloud c in clouds)
            {
                if (!c.Hangs) continue;
                if (shown == _gas.Count) _gas.Add(GasView.Create(transform, this));
                _gas[shown++].Show(c);
            }
            for (int i = shown; i < _gas.Count; i++)
                if (_gas[i].gameObject.activeSelf) _gas[i].Show(null);
            if (!Session.InGas || Time.time < _coughAt) return;
            _coughAt = Time.time + Afterfall.Domain.Items.MaskRules.CoughEvery;
            Audio.PlayAt("cough" + Random.Range(0, 2), Player.transform.position + Vector3.up * 1.5f, 0.8f);
        }

        /// <summary>A blow or a round that a vest or a helmet took: it rings, and little comes of it.</summary>
        private void ShowGlance(InfectedStruck e, Vector3 at)
        {
            Audio.Glances(at);
            WorldEffects.Sparks(e.Impact.Zone == HitZone.Head ? at + Vector3.up * 0.4f : at, CameraRig.ViewTransform.position);
        }
    }
}
