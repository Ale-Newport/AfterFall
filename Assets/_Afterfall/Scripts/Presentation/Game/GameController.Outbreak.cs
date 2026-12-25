using Afterfall.Core;
using Afterfall.Domain.Outbreak;
using UnityEngine;

namespace Afterfall.Presentation
{
    // The fall of Kessel Coast as the player meets it: the opening words, the sounds of the street, what is in view.
    public sealed partial class GameController
    {
        /// <summary>Beyond this nobody notices a person or a parked car come or go.</summary>
        private const float NoticeDistance = 320f;

        partial void IntroOutbreak(ref string text)
        {
            if (Session.Outbreak == null) return;
            text = Session.World.Settings.Outbreak == OutbreakMode.WeeksLater
                ? "Three weeks since the fever came out of the hospital in St Anne. The buses have stopped, the radio has gone quiet, and the streets belong to the infected. You are still here. (F1 for controls)"
                : "Your first morning on the Kessel Coast. The bus still ran and the shops are open, but the hospital in St Anne has been taking in people with a fever for three days. Find food, water and a door that locks before it spreads. (F1 for controls)";
        }

        partial void InitializeOutbreak()
        {
            Session.PlaceInView = InView;
            _subscriptions.Add(Session.Events.Subscribe<StreetSound>(OnStreetSound));
            _subscriptions.Add(Session.Events.Subscribe<BulletinHeard>(OnBulletin));
        }

        /// <summary>The last bulletin heard and when it leaves the screen (unscaled time).</summary>
        public Bulletin OnAir { get; private set; }
        public float OnAirUntil { get; private set; }

        private void OnBulletin(BulletinHeard e)
        {
            OnAir = e.Bulletin;
            // Two lines take longer to read than one.
            OnAirUntil = Time.unscaledTime + (e.Bulletin.Text.Length > 90 ? 10f : 8f);
            if (Audio != null) Audio.Play2D(e.Bulletin.Silence ? "radio_static" : "radio_voice", .5f);
        }

        private bool InView(Vec3 at)
        {
            Camera cam = CameraRig != null ? CameraRig.Camera : null;
            if (cam == null) return false;
            Vector3 p = at.ToUnity();
            if ((p - cam.transform.position).sqrMagnitude > NoticeDistance * NoticeDistance) return false;
            Vector3 v = cam.WorldToViewportPoint(p);
            // A margin on every side: a turn of the head must not catch it either.
            return v.z > -2f && v.x > -.15f && v.x < 1.15f && v.y > -.3f && v.y < 1.3f;
        }

        private void OnStreetSound(StreetSound s)
        {
            if (Audio == null || Player == null) return;
            Vector3 at = s.At.ToUnity() + Vector3.up * 1.6f;
            float distance = Vector3.Distance(at, Player.transform.position);
            if (distance > 160f) return;
            // The pooled sources fade out at 40 m: play far voices nearer, in their direction and quieter.
            if (distance > 22f) at = Vector3.Lerp(Player.transform.position, at, 22f / distance);
            float volume = Mathf.Lerp(1f, .25f, distance / 160f);
            Audio.PlayAt(s.Clip, at, volume, .1f);
            if (s.Clip == StreetSound.Scream) Audio.SetCaption("[Someone screams]");
            else if (s.Clip == StreetSound.Crowd) Audio.SetCaption("[People shouting and running]");
            else if (s.Clip == StreetSound.Horn && distance < 60f) Audio.SetCaption("[A car horn]");
        }
    }
}
