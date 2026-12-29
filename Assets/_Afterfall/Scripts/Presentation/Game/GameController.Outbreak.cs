using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.World;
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
                ? "Three weeks since the fever came out of the hospital in St. Anne. The buses have stopped, the radio has gone quiet, and the streets belong to the infected. You are still here. "
                : "Your first morning on the Kessel Coast. The buses still run and the shops are open, but the hospital in St. Anne has been taking in people with a fever for three days. ";
            text += WhereToGo() + " (F1 for help)";
        }

        partial void InitializeOutbreak()
        {
            Session.PlaceInView = InView;
            _subscriptions.Add(Session.Events.Subscribe<StreetSound>(OnStreetSound));
            _subscriptions.Add(Session.Events.Subscribe<BulletinHeard>(OnBulletin));
            _subscriptions.Add(Session.Events.Subscribe<DistrictStageChanged>(e => _restless.Add(e.PlaceId)));
            _decorSince = Session.World.Outbreak.StartedAt;
        }

        /// <summary>The last bulletin heard and when it leaves the screen (unscaled time).</summary>
        public Bulletin OnAir { get; private set; }
        public float OnAirUntil { get; private set; }

        private void OnBulletin(BulletinHeard e)
        {
            OnAir = e.Bulletin;
            // Two lines take longer to read than one.
            OnAirUntil = Time.unscaledTime + (e.Bulletin.Text.Length > 90 ? 10f : 8f);
            // Read by the radio it is heard over, in the middle of whatever plays.
            if (Audio != null && !Audio.News(e.Bulletin)) Audio.Play2D(e.Bulletin.Silence ? "radio_static" : "radio_voice", .5f);
        }

        /// <summary>Street meshes nearer than this are not made again while the player looks on.</summary>
        private const float RedrawBeyond = 225f;

        private readonly HashSet<string> _restless = new HashSet<string>();
        private readonly List<long> _redraw = new List<long>();
        private float _nextRedraw;
        private double _decorSince;
        private bool _redrawNow;

        /// <summary>What the fall has left in a chunk's streets by a time, for the city meshes; null without an outbreak.</summary>
        internal System.Func<ChunkContent, double, List<DecorPiece>> StreetTraces()
        {
            if (Session.Outbreak == null) return null;
            return Session.StreetDecor.For;
        }

        partial void UpdateOutbreak()
        {
            if (Session.Outbreak == null || Chunks == null || Time.unscaledTime < _nextRedraw) return;
            _nextRedraw = Time.unscaledTime + 1f;
            Vec3 me = Session.Player.Position;
            // Begun or moved along from the creative menu: everything standing belongs to another day.
            bool begun = Chunks.Traces == null;
            if (begun)
            {
                Chunks.Traces = StreetTraces();
                FollowMains();
            }
            bool moved = !begun && _decorSince != Session.World.Outbreak.StartedAt;
            begun |= moved;
            _decorSince = Session.World.Outbreak.StartedAt;
            if (begun)
            {
                _redrawNow = true;
                CityBuildings?.FallAgain(moved);
            }
            else if (_redraw.Count == 0) _redrawNow = false;
            if (begun || _restless.Count > 0)
            {
                int reach = Mathf.CeilToInt(ChunkViews.CityDetailDrop / WorldLayout.ChunkSize), x0 = WorldLayout.ChunkOf(me.X), z0 = WorldLayout.ChunkOf(me.Z);
                for (int z = z0 - reach; z <= z0 + reach; z++)
                    for (int x = x0 - reach; x <= x0 + reach; x++)
                    {
                        long key = ChunkContent.ChunkKey(x, z);
                        if (Chunks.Detailed(key) && !_redraw.Contains(key) && (begun || Touches(x, z))) _redraw.Add(key);
                    }
                _restless.Clear();
            }
            // One at a time and only from a distance; a street the player stands in changes when they come back to it.
            for (int i = 0; i < _redraw.Count; i++)
            {
                if (Chunks.Detailed(_redraw[i]))
                {
                    ChunkContent.FromKey(_redraw[i], out int x, out int z);
                    float size = WorldLayout.ChunkSize, dx = Mathf.Max(0f, x * size - me.X, me.X - (x + 1) * size), dz = Mathf.Max(0f, z * size - me.Z, me.Z - (z + 1) * size);
                    if (!_redrawNow && dx * dx + dz * dz < RedrawBeyond * RedrawBeyond) continue;
                    Chunks.Rebuild(_redraw[i], true);
                }
                _redraw.RemoveAt(i);
                break;
            }
        }

        // Whether any part of a chunk belongs to a district whose stage has changed.
        private bool Touches(int x, int z)
        {
            float size = WorldLayout.ChunkSize;
            for (int i = 0; i < 9; i++)
                if (_restless.Contains(Session.Outbreak.PlaceAt((x + i % 3 * .5f) * size, (z + i / 3 * .5f) * size).Id)) return true;
            return false;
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

        /// <summary>Cars and buses sound alike, and both sound theirs.</summary>
        internal const string HornCaption = "[A horn honks]";

        private void OnStreetSound(StreetSound s)
        {
            if (Audio == null || Player == null) return;
            Vector3 at = s.At.ToUnity() + Vector3.up * 1.6f;
            float distance = Vector3.Distance(at, Player.transform.position);
            if (distance > 160f) return;
            Audio.PlayAt(s.Clip, at, 1f, .1f);
            if (s.Clip == StreetSound.Scream) Audio.SetCaption($"[Someone screams {Audio.Direction(at)}]");
            else if (s.Clip == StreetSound.Crowd) Audio.SetCaption("[People shouting and running]", goesOn: "crowd");
            else if (s.Clip == StreetSound.Horn && distance < 60f) Audio.SetCaption(HornCaption, goesOn: "horns");
        }
    }
}
