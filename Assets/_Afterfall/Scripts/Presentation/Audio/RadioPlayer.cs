using Afterfall.Core;
using Afterfall.Domain.Audio;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Items;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.Vehicles;
using UnityEngine;
using EntityId = Afterfall.Core.EntityId;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The one radio that is listened to: the one in the car the survivor sits in, else the one carried (in the ear, so nobody
    /// else hears it), else a television set or a parked car close by. News interrupt whatever plays.
    /// </summary>
    internal sealed class RadioPlayer
    {
        public enum Set
        {
            None,
            Car,
            Carried,
            Television,

            /// <summary>A car somebody left with its radio on.</summary>
            Parked
        }

        private const float LookEvery = 0.25f, ParkedReach = 30f;

        private readonly AudioDirector _audio;
        private readonly GameController _gc;
        private SoundVoice _voice, _hiss;
        private float _look, _newsAt, _newsEnds, _said;
        private string _news = "", _playing = "", _announced = "";
        private EntityId _source;

        public RadioPlayer(AudioDirector audio, GameController gc)
        {
            _audio = audio;
            _gc = gc;
        }

        /// <summary>Which radio plays now, and what is on the air (<see cref="RadioItem.Clip"/> "" = only the hiss).</summary>
        public Set Playing { get; private set; }

        public int Station { get; private set; }
        public RadioItem Item { get; private set; }

        /// <summary>Somebody speaks: other things make room.</summary>
        public bool Speaks => Playing != Set.None && Playing != Set.Parked && (Item.Content == RadioContent.Speech || Item.Content == RadioContent.Attention);

        /// <summary>The clip that is heard of the programme now ("" while it is computed).</summary>
        public string Clip => _voice != null && _voice.Playing ? _voice.Clip : "";

        public string Dial => RadioStations.All[Station].Dial;

        /// <summary>News the survivor hears over this radio. Returns false when none is on.</summary>
        public bool Interrupt(Bulletin b)
        {
            Look();
            if (Playing == Set.None || Playing == Set.Parked) return false;
            _news = b.Silence ? "" : b.Text;
            _newsAt = Time.time;
            // Two tones first, then the words; silence is a silence that lasts.
            _newsEnds = _newsAt + (b.Silence ? 4f : 3.2f + Speech.Seconds(b.Text));
            if (!b.Silence) SoundBank.Ask(SoundCatalogue.SpeechClip(b.Text, b.Survivor ? 2 : 0));
            _survivor = b.Survivor;
            _look = 0f;
            return true;
        }

        private bool _survivor;

        /// <summary>The next station was chosen: a sweep over the dial.</summary>
        public void Tune()
        {
            _look = 0f;
            Look();
            if (Playing == Set.Car && _gc.Player.Vehicle != null) _audio.PlayAt("radio_tune", _gc.Player.Vehicle.transform.TransformPoint(Dash), 0.8f, 0.03f);
            else _audio.Play2D("radio_tune", 0.6f);
        }

        private static readonly Vector3 Dash = new Vector3(0f, 0.85f, 0.55f);

        /// <summary>The audio device is a new one: the programme comes in again where it is by now.</summary>
        internal void Renew()
        {
            _audio.Drop(ref _voice, 0.05f);
            _audio.Drop(ref _hiss, 0.05f);
            _look = 0f;
        }

        public void Update(float dt)
        {
            _look -= dt;
            if (_look > 0f) return;
            _look = LookEvery;
            Look();
            if (Playing == Set.None)
            {
                Item = default;
                Quiet();
                return;
            }
            Item = OnAir();
            Hear();
        }

        // Which set is heard, and what it is tuned to.
        private void Look()
        {
            Services.GameSession s = _gc.Session;
            Playing = Set.None;
            _source = EntityId.None;
            if (_gc.IsDead || _gc.Sleeping) return;
            VehicleView at = _gc.Player.Vehicle;
            if (at != null && s.World.Vehicles.TryGetValue(at.Id, out VehicleState car) && car.RadioStation > 0)
            {
                Playing = Set.Car;
                Station = RadioStations.Tuned(car.RadioStation);
                _source = at.Id;
                return;
            }
            if (RadioRules.Listening(s.Player.Inventory, s.Content.Items))
            {
                Playing = Set.Carried;
                Station = RadioStations.Tuned(s.Player.RadioStation);
                return;
            }
            Structure tv = s.TelevisionNear();
            if (tv != null)
            {
                Playing = Set.Television;
                Station = RadioStations.Emergency;
                _source = tv.Id;
                return;
            }
            Vec3 me = s.Player.Position;
            float best = ParkedReach;
            foreach (VehicleState v in s.World.Vehicles.Values)
            {
                if (v.RadioStation == 0) continue;
                float d = Vec3.Distance(v.Position, me);
                if (d >= best) continue;
                best = d;
                Playing = Set.Parked;
                Station = RadioStations.Tuned(v.RadioStation);
                _source = v.Id;
            }
        }

        private RadioItem OnAir()
        {
            float now = Time.time;
            if (now < _newsEnds && Playing != Set.Parked)
            {
                const string who = "County Emergency";
                if (_news.Length == 0) return new RadioItem { Content = RadioContent.Static, Clip = "", Text = "", Who = "" };
                if (now < _newsAt + 3f) return new RadioItem { Content = RadioContent.Attention, Clip = "radio_attention", Into = now - _newsAt, Length = 3f, Text = "", Who = who };
                return new RadioItem
                {
                    Content = RadioContent.Speech, Clip = SoundCatalogue.SpeechClip(_news, _survivor ? 2 : 0), Into = now - _newsAt - 3.2f, Length = Speech.Seconds(_news), Text = _news,
                    Who = _survivor ? "Another survivor" : who
                };
            }
            return RadioStations.Playing(Station, _gc.Session.RadioNow());
        }

        private void Place(SoundVoice v)
        {
            Transform on = null;
            Vector3 offset = Dash;
            if (Playing == Set.Car || Playing == Set.Parked)
            {
                VehicleView car = _gc.Sync.VehicleViewOf(_source);
                on = car != null ? car.transform : null;
            }
            else if (Playing == Set.Television && _gc.Sync.Structures.TryGetValue(_source, out StructureView set) && set != null)
            {
                on = set.transform;
                offset = Vector3.up * 0.7f;
            }
            v.Follows = on;
            v.Offset = offset;
            // From outside a closed car only the lower half comes through; a radio in the ear is thin.
            v.Muffle = Playing == Set.Parked ? 1100f : Playing == Set.Carried ? 5200f : Occlusion.OpenHz;
        }

        private float Volume => Playing == Set.Carried ? 0.42f : Playing == Set.Parked ? 0.6f : Playing == Set.Television ? 0.55f : 0.8f;

        private void Hear()
        {
            bool flat = Playing == Set.Carried;
            // The hiss lies under everything and is all there is when nobody sends.
            if (_hiss != null && _hiss.Flat != flat) _audio.Drop(ref _hiss, 0.1f);
            if (_voice != null && _voice.Flat != flat) _audio.Drop(ref _voice, 0.1f);
            if (_hiss == null)
            {
                _hiss = _audio.Hold("loop_radio_static", null, Vector3.zero, 0f, flat);
                _hiss.Fade = 3f;
            }
            Place(_hiss);
            _hiss.Wanted = Volume * (Item.Content == RadioContent.Static ? 0.55f : Item.Content == RadioContent.Pause ? 0.07f : 0.03f);
            string clip = Item.Clip ?? "";
            if (clip != _playing)
            {
                _audio.Drop(ref _voice, 0.12f);
                _playing = clip;
            }
            if (clip.Length == 0) return;
            if (_voice == null)
            {
                // Late is better than never: it comes in where the programme is by now.
                if (!SoundBank.IsReady(clip) || Item.Length - Item.Into < 0.4f) return;
                _voice = _audio.Hold(clip, null, Vector3.zero, Volume, flat);
                if (_voice == null) return;
                _voice.Volume = _voice.Wanted;
                _voice.Fade = 6f;
                _voice.Source.time = Mathf.Clamp(Item.Into, 0f, _voice.Source.clip.length - 0.05f);
            }
            Place(_voice);
            _voice.Wanted = Volume;
            Caption(clip);
        }

        // On the panel there is room for everything (HudView.Sound.cs); a parked car or a television has only the caption.
        private void Caption(string clip)
        {
            if (Playing != Set.Parked || _announced == clip || Item.Content == RadioContent.Attention) return;
            if (Time.time >= _said)
            {
                string says = Item.Content == RadioContent.Song ? "plays music" : "talks";
                // Nothing of it is lost if the line is taken: a radio goes on.
                if (!_audio.SetCaption($"[A car radio {says} {_audio.Direction(_voice.Position)}]", CaptionRank.Background, "radio")) return;
                _said = Time.time + 12f;
            }
            _announced = clip;
        }

        private void Quiet()
        {
            _audio.Drop(ref _voice, 0.15f);
            _audio.Drop(ref _hiss, 0.15f);
            _playing = "";
        }

        public void Close() => Quiet();
    }
}
