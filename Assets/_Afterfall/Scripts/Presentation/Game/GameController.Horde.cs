using Afterfall.Core;
using Afterfall.Domain.Events;
using Afterfall.Domain.Threats;
using UnityEngine;
using EntityId = Afterfall.Core.EntityId;

namespace Afterfall.Presentation
{
    /// <summary>The infected as a crowd: what the player can see of them, how many bodies the machine can take, and hearing them far off.</summary>
    public sealed partial class GameController
    {
        /// <summary>Most infected bodies at once, by the name of the graphics quality level (the one table for it).</summary>
        private static readonly (string Quality, int Bodies)[] BodiesByQuality = { ("Low", 40), ("Medium", 60), ("High", 90), ("Ultra", 90) };

        /// <summary>The picture is taken to be this much wider than it is (degrees each side), for a player who is just turning.</summary>
        private const float ViewMargin = 10f;

        /// <summary>How far the survivor can make out an infected with a clear view, for the strategic map.</summary>
        public const float SurvivorSight = 70f;

        private int _hordeQuality = -1, _viewFrame = -1;
        private float _viewTanX, _viewTanY, _hordeScan, _hordeCallAt, _hordeCaptionAt;
        private bool _hordeTactical;
        private Transform _view;

        partial void InitializeHorde()
        {
            Session.Threats.InView = InPlayersView;
            _subscriptions.Add(Session.Events.Subscribe<InfectedMoaned>(e => Audio.InfectedCall(e.Position.ToUnity())));
            ApplyHordeQuality();
        }

        partial void UpdateHorde()
        {
            bool tactical = CameraRig.TacticalActive;
            _hordeScan -= Time.unscaledDeltaTime;
            if (_hordeScan > 0f && tactical == _hordeTactical) return;
            _hordeScan = 0.2f;
            _hordeTactical = tactical;
            ApplyHordeQuality();
            // Seen from above, only those the survivor has seen: the strategic view knows no more than the survivor does.
            foreach (ZombieView z in Sync.Zombies.Values)
                if (z != null) z.Show(ShowsInfected(z.Id));
            HearHordes();
        }

        /// <summary>Whether an infected is drawn: always from the survivor's side; from above only when the survivor has seen it.</summary>
        public bool ShowsInfected(EntityId id) => CameraRig == null || !CameraRig.TacticalActive || Tactical == null || Tactical.SeenZombies.ContainsKey(id);

        /// <summary>Bodies allowed at once at a quality level.</summary>
        public static int BodiesFor(string quality)
        {
            foreach ((string name, int bodies) in BodiesByQuality)
                if (name == quality) return bodies;
            return InfectedPopulation.DefaultCap;
        }

        private void ApplyHordeQuality()
        {
            int level = QualitySettings.GetQualityLevel();
            if (level == _hordeQuality) return;
            _hordeQuality = level;
            string[] names = QualitySettings.names;
            Session.Population.ActiveCap = BodiesFor(level >= 0 && level < names.Length ? names[level] : "");
        }

        /// <summary>
        /// Whether an infected standing at a point would be in the picture: inside the camera's view (a little wider than it
        /// is) with nothing solid before its feet or its head. From the strategic view: whether the survivor could see it.
        /// </summary>
        private bool InPlayersView(Vec3 point)
        {
            Vector3 feet = point.ToUnity() + Vector3.up * 0.2f, head = feet + Vector3.up * 1.4f;
            if (CameraRig == null || CameraRig.Camera == null) return Session.Threats.InFrontOfSurvivor(point);
            if (CameraRig.TacticalActive)
            {
                Vector3 eye = Player.transform.position + Vector3.up * 1.6f;
                if ((head - eye).sqrMagnitude > SurvivorSight * SurvivorSight && !Session.Threats.InFrontOfSurvivor(point)) return false;
                return Clear(eye, feet) || Clear(eye, head);
            }
            if (_viewFrame != Time.frameCount)
            {
                _viewFrame = Time.frameCount;
                Camera camera = CameraRig.Camera;
                _view = camera.transform;
                float half = camera.fieldOfView * 0.5f * Mathf.Deg2Rad;
                _viewTanY = Mathf.Tan(Mathf.Min(half + ViewMargin * Mathf.Deg2Rad, 1.5f));
                _viewTanX = Mathf.Tan(Mathf.Min(Mathf.Atan(Mathf.Tan(half) * camera.aspect) + ViewMargin * Mathf.Deg2Rad, 1.5f));
            }
            Vector3 from = _view.position;
            return (InPicture(feet) && Clear(from, feet)) || (InPicture(head) && Clear(from, head));
        }

        private bool InPicture(Vector3 p)
        {
            Vector3 l = _view.InverseTransformPoint(p);
            return l.z > 0f && Mathf.Abs(l.x) <= l.z * _viewTanX && Mathf.Abs(l.y) <= l.z * _viewTanY;
        }

        private static bool Clear(Vector3 from, Vector3 to) => !Physics.Linecast(from, to, Layers.SolidMask, QueryTriggerInteraction.Ignore);

        /// <summary>A crowd on the move is heard long before it is seen: the nearest announced one groans from its side.</summary>
        private void HearHordes()
        {
            if (Session.Paused || Session.Player.Vitals.IsDead || Time.time < _hordeCallAt) return;
            Vec3 player = Session.Player.Position;
            InfectedGroup nearest = null;
            float best = HordeHeard;
            foreach (InfectedGroup g in Session.World.Population.Groups)
            {
                if (g.Count < InfectedPopulation.AnnouncedSize || !g.Warned || Session.Now < g.MovesAt) continue;
                float d = Vec3.DistanceXZ(g.Position, player);
                if (d >= best) continue;
                best = d;
                nearest = g;
            }
            if (nearest == null) return;
            float near = 1f - best / HordeHeard;
            _hordeCallAt = Time.time + Mathf.Lerp(7f, 2f, near) * Random.Range(0.7f, 1.3f);
            Vector3 way = nearest.Position.ToUnity() - Player.transform.position;
            way.y = 0f;
            bool say = Time.time >= _hordeCaptionAt;
            if (say) _hordeCaptionAt = Time.time + 15f;
            Audio.DistantHorde(Player.transform.position + way.normalized * Mathf.Min(way.magnitude, 22f), 0.25f + 0.5f * near, say);
        }

        /// <summary>How far a crowd is heard groaning (m).</summary>
        private const float HordeHeard = 240f;
    }
}
