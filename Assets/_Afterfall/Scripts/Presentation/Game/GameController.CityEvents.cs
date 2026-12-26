using Afterfall.Domain.Outbreak;
using Afterfall.Services;
using UnityEngine;

namespace Afterfall.Presentation
{
    // The events of the city as the player sees and hears them.
    public sealed partial class GameController
    {
        internal CityEventViews CityEvents { get; private set; }

        partial void InitializeCityEvents()
        {
            if (!OutbreakTimeline.Supports(Session.World)) return;
            CityEvents = gameObject.AddComponent<CityEventViews>();
            CityEvents.Initialize(this);
            _subscriptions.Add(Session.Events.Subscribe<CityEventHeard>(OnCityEvent));
            InitializeEvacuation();
        }

        private void OnCityEvent(CityEventHeard e)
        {
            if (Audio == null || Player == null) return;
            Vector3 at = e.At.ToUnity();
            if (e.Kind == CityEventKind.Transformer) CityEvents.Blast(at);
            Audio.CityEventAt(e.Kind, at, e.First);
        }

        partial void UpdateCityEvents()
        {
            if (CityEvents == null || Audio == null) return;
            CityEvent e = Session.World.CityEvents.Active;
            Vector3? helicopter = null, siren = null, fire = null;
            if (e != null && e.Kind == CityEventKind.Helicopter) helicopter = CityEventRules.Fly(e, Session.Now).ToUnity();
            if (Session.Traffic.Sirens.Count > 0 && e != null && Session.Now < e.Until) siren = Session.Traffic.Sirens[0].Vehicle.Position.ToUnity();
            float near = float.MaxValue;
            foreach (CityFire f in Session.World.CityEvents.Fires)
            {
                Vector3 at = f.At.ToUnity();
                float d = (at - Player.transform.position).sqrMagnitude;
                if (d >= near) continue;
                near = d;
                fire = at;
            }
            Audio.CityLoops(helicopter, siren, fire);
        }
    }
}
