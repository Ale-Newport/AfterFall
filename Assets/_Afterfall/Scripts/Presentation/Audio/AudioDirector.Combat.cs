using System.Collections.Generic;
using Afterfall.Domain.AI;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The sounds of fighting: blows by what strikes and what is struck, and shots and explosions, which carry much further
    /// than the rest and arrive as late as sound does.
    /// </summary>
    public sealed partial class AudioDirector
    {
        private const float SpeedOfSound = 343f, FarReach = 250f;

        /// <summary>A sound still on its way: when it is due, where, how loud, and whether it carries far.</summary>
        private struct Due
        {
            public float At;
            public string Clip;
            public Afterfall.Core.Vec3 Position;
            public float Volume;
            public bool Far;
        }

        private readonly List<Due> _due = new List<Due>();
        private readonly List<AudioSource> _far = new List<AudioSource>();
        private int _farIndex;

        private void InitializeCombatSounds()
        {
            CombatSounds.Prepare();
            for (int i = 0; i < 8; i++)
            {
                // Children of the world: a long rumble stays where it was when the floating origin moves.
                var go = new GameObject("Far sfx");
                go.transform.SetParent(_gc.WorldRoot, false);
                AudioSource s = go.AddComponent<AudioSource>();
                Configure3D(s, FarReach);
                s.minDistance = 8f;
                _far.Add(s);
            }
        }

        /// <summary>One of the two takes of <paramref name="clip"/>, a little higher or lower each time.</summary>
        public void PlayTake(string clip, Vector3 position, float volume) => PlayAt(clip + Random.Range(0, 2), position, volume, 0.06f);

        /// <summary>Plays <paramref name="clip"/> at <paramref name="position"/> after <paramref name="delay"/> seconds.</summary>
        public void PlayLater(string clip, Vector3 position, float volume, float delay) =>
            _due.Add(new Due { At = Time.time + delay, Clip = clip, Position = position.ToSim(), Volume = volume });

        /// <summary>A sound heard over hundreds of metres, as late as it takes to arrive.</summary>
        public void PlayFar(string clip, Vector3 position, float volume)
        {
            float late = Vector3.Distance(position, _gc.CameraRig.ViewTransform.position) / SpeedOfSound;
            if (late < 0.03f) PlayFarNow(clip, position, volume);
            else _due.Add(new Due { At = Time.time + late, Clip = clip, Position = position.ToSim(), Volume = volume, Far = true });
        }

        private void PlayFarNow(string clip, Vector3 position, float volume)
        {
            AudioSource s = _far[_farIndex];
            _farIndex = (_farIndex + 1) % _far.Count;
            if (s == null) return;
            s.transform.position = position;
            s.pitch = 1f + Random.Range(-0.06f, 0.06f);
            s.PlayOneShot(ProceduralAudio.Get(clip), volume);
        }

        private void PlayDue()
        {
            for (int i = _due.Count - 1; i >= 0; i--)
            {
                Due d = _due[i];
                if (Time.time < d.At) continue;
                _due.RemoveAt(i);
                if (d.Far) PlayFarNow(d.Clip, d.Position.ToUnity(), d.Volume);
                else PlayAt(d.Clip, d.Position.ToUnity(), d.Volume);
            }
        }

        /// <summary>The sound of the arms moving, by how the weapon strikes.</summary>
        public void Swing(ToolStats tool, Vector3 position)
        {
            HitKind kind = MeleeRules.Of(tool).Kind;
            bool heavy = tool != null && (tool.TwoHanded || tool.EffectiveSwing == SwingStyle.Heavy);
            PlayAt(heavy ? "swing_heavy" : kind == HitKind.Blade ? "swing_blade" : "swing_light", position, heavy ? 0.75f : 0.6f);
        }

        /// <summary>A shot of the family its round belongs to.</summary>
        public void Shot(ItemDefinition gun, Vector3 muzzle) => PlayFar("gunshot_" + ShotFamily(gun?.Firearm?.Ammo) + Random.Range(0, 2), muzzle, 1f);

        private static string ShotFamily(string ammo)
        {
            switch (ammo)
            {
                case "shotgun_shells": return "shotgun";
                case "357_rounds":
                case "44_rounds": return "magnum";
                case "556_rounds":
                case "308_rounds":
                case "3030_rounds": return "rifle";
                default: return "pistol";
            }
        }

        /// <summary>A blow or a shot landing on a body.</summary>
        public void Struck(InfectedStruck e, Vector3 at)
        {
            if (e.Kind == HitKind.Shove)
            {
                PlayTake("shove", at, 0.75f);
                return;
            }
            string clip = e.Kind == HitKind.Blade ? "hit_blade" : e.Kind == HitKind.Stab ? "hit_stab" : "hit_blunt";
            PlayTake(clip, at, e.Impact.Heavy ? 1f : 0.85f);
            if (e.Killed) PlayTake("hit_kill", at, 0.8f);
        }

        /// <summary>An explosion: a crack close by, a dull roll from further away.</summary>
        public void Explosion(Vector3 at)
        {
            float d = Vector3.Distance(at, _gc.CameraRig.ViewTransform.position);
            PlayFar(d < 70f ? "explosion" : "explosion_far", at, 1f);
            if (d < FarReach) SetCaption(d < 25f ? $"[Explosion {Direction(at)}]" : $"[Explosion in the distance, {Direction(at)}]");
        }

        /// <summary>What it sounds like to strike or shoot <paramref name="hit"/>: metal, wood, stone or something soft.</summary>
        public static string SurfaceClip(Collider hit)
        {
            int layer = hit.gameObject.layer;
            if (layer == Layers.Vehicle) return "hit_metal";
            if (layer == Layers.Terrain) return "impact_soft";
            if (!hit.TryGetComponent(out Renderer r)) r = hit.GetComponentInParent<Renderer>();
            if (r == null) r = hit.GetComponentInChildren<Renderer>();
            Material m = r != null ? r.sharedMaterial : null;
            if (m == null) return "hit_stone";
            // Materials are named for their surface ("srf:planks:…").
            string name = m.name;
            foreach (string s in MetalNames) if (name.Contains(s)) return "hit_metal";
            foreach (string s in WoodNames) if (name.Contains(s)) return "hit_wood";
            foreach (string s in SoftNames) if (name.Contains(s)) return "impact_soft";
            return "hit_stone";
        }

        private static readonly string[] MetalNames = { "metal", "rust", "corro", "corrugated", "rollup" };
        private static readonly string[] WoodNames = { "wood", "plank", "timber", "bark", "siding", "grain" };
        private static readonly string[] SoftNames = { "fabric", "carpet", "tarp", "leather", "soil", "grass", "foliage", "needles", "rubber" };
    }
}
