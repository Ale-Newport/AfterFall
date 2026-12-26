using Afterfall.Domain.Audio;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.World;
using UnityEngine;

namespace Afterfall.Presentation
{
    // The nearest engines of the traffic, and the bus, train, ferry and helicopter that pass.
    public sealed partial class TransitFleet
    {
        /// <summary>Engines of the traffic that sound at once.</summary>
        internal const int Engines = 6;

        private const float CityTop = 13f;

        private readonly SoundVoice[] _hum = new SoundVoice[Engines];
        private readonly Transform[] _humOf = new Transform[Engines];
        private readonly Transform[] _near = new Transform[Engines];
        private readonly StreetTraffic.Car[] _nearCar = new StreetTraffic.Car[Engines];
        private readonly float[] _nearAt = new float[Engines];
        private SoundVoice[] _service;
        private int _nearest;

        /// <summary>Engines of passing cars heard now (for the scripted tour).</summary>
        internal int EnginesHeard
        {
            get
            {
                int n = 0;
                foreach (SoundVoice v in _hum)
                    if (v != null && v.Playing) n++;
                return n;
            }
        }

        private void TrafficSound(Vector3 player)
        {
            AudioDirector audio = _game.Audio;
            if (audio == null) return;
            _nearest = 0;
            var cars = _game.Session.Traffic.Cars;
            for (int i = 0; i < cars.Count; i++)
            {
                VehicleView.Commuter view = _local[cars[i].Slot];
                if (view != null) Near(view.Root, cars[i], player);
            }
            foreach (var pair in _drivers) Near(pair.Value.Root, pair.Key, player);
            // Who no longer belongs to the nearest falls silent; the others keep their voice.
            for (int k = 0; k < Engines; k++)
            {
                if (_hum[k] == null) continue;
                bool stays = false;
                for (int i = 0; i < _nearest; i++) stays |= _near[i] == _humOf[k];
                if (!stays) audio.Drop(ref _hum[k], 0.6f);
            }
            for (int i = 0; i < _nearest; i++)
            {
                int at = -1, free = -1;
                for (int k = 0; k < Engines; k++)
                {
                    if (_hum[k] == null) free = k;
                    else if (_humOf[k] == _near[i]) at = k;
                }
                if (at < 0)
                {
                    if (free < 0) continue;
                    at = free;
                    _humOf[at] = _near[i];
                    _hum[at] = audio.Hold("loop_engine", _near[i], new Vector3(0f, 0.6f, 1.2f), 0f);
                    if (_hum[at] == null) continue;
                    _hum[at].Doppler = 0.5f;
                    _hum[at].Fade = 1.5f;
                }
                // Town traffic is in second or third gear: a little over idle at a crawl, a hum at speed.
                float share = Mathf.Clamp01(_nearCar[i].Speed / CityTop);
                _hum[at].Wanted = 0.34f + 0.42f * share;
                // A big engine turns more slowly.
                float big = EngineSoundRules.KindOf(_game.Session.Content.Vehicle(_nearCar[i].Vehicle.DefId)) == "six" ? 0.86f : 1f;
                _hum[at].Pitch = Mathf.MoveTowards(_hum[at].Pitch, (0.92f + 1.25f * share) * big, Time.deltaTime * 1.2f);
            }
        }

        private void Near(Transform body, StreetTraffic.Car car, Vector3 player)
        {
            // Abandoned and parked cars have their engines off.
            if (body == null || !body.gameObject.activeSelf || !car.OnDuty) return;
            float d = (body.position - player).sqrMagnitude;
            if (d > 60f * 60f || (_nearest == Engines && d >= _nearAt[Engines - 1])) return;
            int i = _nearest < Engines ? _nearest++ : Engines - 1;
            for (; i > 0 && _nearAt[i - 1] > d; i--)
            {
                _near[i] = _near[i - 1];
                _nearCar[i] = _nearCar[i - 1];
                _nearAt[i] = _nearAt[i - 1];
            }
            _near[i] = body;
            _nearCar[i] = car;
            _nearAt[i] = d;
        }

        /// <summary>One of the scheduled services, shown (or gone from sight) at a speed from 0 to 1.</summary>
        private void ServiceSound(int line, string mode, bool shown, float speed)
        {
            AudioDirector audio = _game.Audio;
            if (audio == null) return;
            _service ??= new SoundVoice[Vehicles.Length];
            if (!shown || (speed <= 0f && mode == "Rail"))
            {
                audio.Drop(ref _service[line], 1f);
                return;
            }
            bool six = mode != "Air" && mode != "Rail";
            ref SoundVoice v = ref _service[line];
            if (v == null)
            {
                v = audio.Hold(mode == "Air" ? "loop_rotor" : mode == "Rail" ? "loop_train" : ServiceEngine, _body[line], new Vector3(0f, 1.5f, 0f), 0f, reach: mode == "Ferry" ? 160f : mode == "Bus" ? 90f : 0f);
                if (v == null) return;
                v.Fade = 0.8f;
                v.Doppler = 0.6f;
            }
            v.Wanted = six ? 0.55f + 0.35f * speed : mode == "Rail" ? 0.3f + 0.7f * speed : 0.85f;
            v.Pitch = six ? (mode == "Ferry" ? 0.5f : 0.68f) * (0.8f + 0.7f * speed) : mode == "Rail" ? 0.6f + 0.4f * speed : 1f;
        }

        private static readonly string ServiceEngine = SoundCatalogue.EngineLoop("six", 0, true);

        private void StopSound()
        {
            AudioDirector audio = _game != null ? _game.Audio : null;
            if (audio == null) return;
            for (int i = 0; i < Engines; i++) audio.Drop(ref _hum[i]);
            if (_service == null) return;
            for (int i = 0; i < _service.Length; i++) audio.Drop(ref _service[i]);
        }
    }
}
