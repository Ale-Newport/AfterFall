using System.Collections.Generic;
using Afterfall.Domain.AI;
using Afterfall.Domain.Audio;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Events;
using Afterfall.Domain.Industry;
using Afterfall.Domain.Items;
using Afterfall.Domain.World;
using UnityEngine;
using EntityId = Afterfall.Core.EntityId;

namespace Afterfall.Presentation
{
    /// <summary>
    /// Everything that is heard: turns what happens in the game into named sounds (docs/AUDIO.md), keeps the machines' loops
    /// going and writes captions for the sounds that matter (accessibility). The voices themselves are in
    /// <c>AudioDirector.Voices.cs</c>.
    /// </summary>
    public sealed partial class AudioDirector : MonoBehaviour
    {
        private GameController _gc;
        private readonly List<(float At, bool Near, float Volume)> _thunder = new List<(float, bool, float)>();
        private readonly Dictionary<EntityId, SoundVoice> _loops = new Dictionary<EntityId, SoundVoice>();
        private readonly HashSet<EntityId> _alive = new HashSet<EntityId>();
        private readonly List<EntityId> _ended = new List<EntityId>();
        private readonly List<System.IDisposable> _subs = new List<System.IDisposable>();
        private Dictionary<EntityId, StructureView> _structures;
        private float _loopScan;
        private readonly CaptionLine _line = new CaptionLine();

        public string Caption => _line.Text;
        public float CaptionUntil => _line.Until;

        public void Initialize(GameController gc)
        {
            _gc = gc;
            _structures = (Dictionary<EntityId, StructureView>)gc.Sync.Structures;
            InitializeVoices();
            InitializeLayers();

            var bus = gc.Session.Events;
            _subs.Add(bus.Subscribe<ItemsGathered>(OnGathered));
            _subs.Add(bus.Subscribe<PlayerDamaged>(_ =>
            {
                Vector3 chest = _gc.Player.transform.position + Vector3.up * 1.2f;
                PlayAt("hit_flesh", chest, 0.9f);
                PlayAt("player_hurt", chest + Vector3.up * 0.35f, 0.8f, 0.04f);
            }));
            _subs.Add(bus.Subscribe<Afterfall.Domain.Weather.LightningStruck>(e =>
            {
                // Sound travels 343 m/s: the further the strike, the longer the wait and the softer the roll.
                float d = Vector3.Distance(_ear, e.Position.ToUnity());
                _thunder.Add((Time.time + d / SpeedOfSound, d < 60f, Mathf.Clamp(1.2f - d / 250f, 0.25f, 1f)));
            }));
            _subs.Add(bus.Subscribe<SurvivorCoughs>(_ =>
            {
                PlayAt("cough", _gc.Player.transform.position + Vector3.up * 1.5f, 0.8f);
                SetCaption("[You cough]", CaptionRank.News, "cough");
            }));
            _subs.Add(bus.Subscribe<ZombieKilled>(e =>
            {
                bool crawled = _gc.Session.World.Zombies.TryGetValue(e.ZombieId, out ZombieState z) && _gc.Session.Content.Archetype(z.Archetype).Crawls;
                PlayAt("zombie_death", e.Position.ToUnity() + Vector3.up * (crawled ? InfectedVoiceRules.MouthHeight(true) : 1.2f), 0.9f);
            }));
            _subs.Add(bus.Subscribe<BuildingCompleted>(e =>
            {
                if (_gc.Session.World.Structures.TryGetValue(e.StructureId, out Structure s)) PlayAt("complete", s.Position.ToUnity(), 0.8f);
            }));
            _subs.Add(bus.Subscribe<ThreatWarningIssued>(e =>
            {
                Play2D("warning", 0.8f);
                SetCaption("[Ominous rumble — " + e.Message + "]", CaptionRank.Threat);
            }));
            _subs.Add(bus.Subscribe<Notification>(n =>
            {
                if (n.Severity == Severity.Danger) Play2D("alert", 0.5f);
                else if (n.Severity == Severity.Success) Play2D("pickup", 0.35f);
            }));
            _subs.Add(bus.Subscribe<BuildingRemoved>(e =>
            {
                if (!e.Reason.StartsWith("destroyed")) return;
                // Its view stands until the next look at the world; what has none is too far away to be heard.
                if (!_structures.TryGetValue(e.StructureId, out StructureView broken) || broken == null) return;
                Vector3 at = broken.transform.position + Vector3.up;
                if (!Carries("wood_break", at)) return;
                PlayAt("wood_break", at, 1f);
                SetCaption($"[Something breaks with a loud crack {Direction(at)}]", RankAt(at));
            }));
            _subs.Add(bus.Subscribe<DeviceWentOff>(OnDevice));
            _subs.Add(bus.Subscribe<ColonistDown>(e =>
            {
                if (!_gc.Session.World.Colonists.TryGetValue(e.ColonistId, out Afterfall.Domain.Colony.ColonistState c)) return;
                Vector3 at = c.Position.ToUnity() + Vector3.up;
                // The voice goes with the figure.
                string voice = PersonLook.Female(c.Outfit) ? "player_hurt_f" : "player_hurt";
                if (!Carries(voice, at)) return;
                PlayAt(voice, at, 1f, 0.12f);
                SetCaption($"[{e.Name} cries out {Direction(at)}]", CaptionRank.Threat);
            }));
        }

        private void OnDestroy()
        {
            foreach (System.IDisposable s in _subs) s.Dispose();
            CloseLayers();
            CloseVoices();
        }

        /// <summary>
        /// Plays a sound at a place. A name with several versions gives a different one each time; if every voice is busy with
        /// something that matters more, nothing is heard.
        /// </summary>
        public void PlayAt(string clip, Vector3 position, float volume = 1f, float pitchJitter = 0.08f) =>
            Begin(clip, position, volume, 1f + Random.Range(-pitchJitter, pitchJitter));

        /// <summary>A sound in the player's ears and not in the world.</summary>
        public void Play2D(string clip, float volume = 1f) => Begin(clip, _ear, volume, 1f, true);

        /// <summary>The survivor has begun a motion whose effect comes after <paramref name="contact"/> seconds: what clothes and hands sound like.</summary>
        internal void Acted(BodyAction action, Vector3 target, float contact)
        {
            switch (action)
            {
                case BodyAction.Drink: PlayLater("drink", target, 0.7f, contact); break;
                case BodyAction.Dip: PlayLater(FootstepRules.Clip(Ground.Water, 1), target, 0.6f, contact * 0.8f); break;
                case BodyAction.Scoop:
                    // The hands go in, and what they hold is drunk.
                    PlayLater(FootstepRules.Clip(Ground.Water, 3), target, 0.45f, contact - BodyActions.Duration(action) * 0.36f);
                    PlayLater("drink", target, 0.7f, contact);
                    break;
                case BodyAction.Hammer: PlayLater("build", target, 0.8f, contact); break;
                case BodyAction.PickUp:
                case BodyAction.Search:
                case BodyAction.Harvest:
                case BodyAction.Treat:
                case BodyAction.EnterVehicle:
                case BodyAction.ExitVehicle: PlayLater("cloth", target, 0.6f, contact * 0.4f); break;
            }
        }

        /// <summary>A whistle or a bullhorn at the survivor's mouth.</summary>
        internal void Blown(string itemId, Vector3 mouth)
        {
            WhistleStats w = _gc.Session.Content.Items.Get(itemId)?.Whistle;
            PlayAt(w != null && w.Voice ? "bullhorn" : "whistle", mouth, 1f, 0.02f);
            SetCaption(w != null && w.Voice ? "[Your shout carries far]" : "[A shrill whistle]");
        }

        /// <summary>A vehicle ran into something with this change of speed (m/s).</summary>
        public void Crash(Vector3 at, float change)
        {
            string clip = EngineSoundRules.CrashClip(change);
            if (clip == null) return;
            PlayAt(clip, at, EngineSoundRules.CrashVolume(change), 0.05f);
            if (change > 7f) Disturb();
        }

        private void OnGathered(ItemsGathered e)
        {
            if (!_gc.Session.World.ResourceNodes.TryGetValue(e.NodeId, out ResourceNodeState n)) return;
            ResourceNodeDefinition def = _gc.Session.Content.Node(n.DefId);
            string clip = def.Visual.StartsWith("tree") || def.Visual == "branches" || def.Visual == "log" || def.Visual == "stump" ? "impact_wood"
                : def.Visual == "rock" || def.Visual == "ore" || def.Visual == "boulder" ? "impact_stone"
                : def.Visual == "scrap" || def.Visual == "car" || def.Visual == "transformer" || def.Visual == "pump_gas" ? "impact_metal"
                : "impact_soft";
            PlayAt(clip, n.Position.ToUnity() + Vector3.up, 0.8f);
        }

        // What burns, smokes or shrieks when a device goes off; a blast is heard through Explosion.
        private void OnDevice(DeviceWentOff e)
        {
            Vector3 at = e.Position.ToUnity() + Vector3.up * 0.3f;
            if (e.Effect == DeviceRules.Fire)
            {
                PlayAt("glass_break", at, 0.9f);
                PlayAt("match_strike", at, 1f);
            }
            else if (e.Effect == DeviceRules.Smoke) PlayAt("extinguisher", at, 0.6f);
        }

        /// <summary>
        /// Writes a line for a sound; <paramref name="rank"/> is what it means for the survivor. What sounds again and again gets a
        /// name of its own (<paramref name="goesOn"/>), so that it does not keep the line from what is new (<see cref="CaptionLine"/>).
        /// False when something that matters more stands there: who has it to say again tries later.
        /// </summary>
        public bool SetCaption(string text, CaptionRank rank = CaptionRank.News, string goesOn = null) =>
            !_gc.Settings.Captions || _line.Offer(text, rank, goesOn, Time.unscaledTime);

        /// <summary>Whether a sound at a place reaches the survivor (<see cref="SoundCatalogue.Carries"/>).</summary>
        internal bool Carries(string clip, Vector3 at) => SoundCatalogue.Carries(clip, Metres(at));

        /// <summary>The rank of something that breaks, bursts or goes off at a place: a danger beside the survivor, news further away.</summary>
        internal CaptionRank RankAt(Vector3 at, float beside = CaptionLine.BesideMetres) => CaptionLine.At(Vector3.Distance(at, _gc.Player.transform.position), beside);

        /// <summary>What everything heard costs the main thread in a frame now, smoothed (ms).</summary>
        public float FrameMs { get; private set; }

        private void Update()
        {
            long began = System.Diagnostics.Stopwatch.GetTimestamp();
            Listen();
            float ms = (System.Diagnostics.Stopwatch.GetTimestamp() - began) * 1000f / System.Diagnostics.Stopwatch.Frequency;
            FrameMs += (ms - FrameMs) * 0.05f;
        }

        private void Listen()
        {
            if (_gc?.Session == null || _gc.Player == null) return;
            UpdateVoices();
            if (_gc.Session.Paused) return;
            float dt = Time.deltaTime;
            PlayDue();
            for (int i = _thunder.Count - 1; i >= 0; i--)
            {
                if (Time.time < _thunder[i].At) continue;
                Begin(_thunder[i].Near ? "thunder_crack" : "thunder", _ear, _thunder[i].Volume, Random.Range(0.94f, 1.06f), true);
                if (_thunder[i].Near) SetCaption("[Lightning strikes close by — a deafening crack]");
                else SetCaption("[Thunder rolls]", CaptionRank.Background, "thunder");
                _thunder.RemoveAt(i);
            }
            _loopScan -= dt;
            if (_loopScan <= 0f)
            {
                _loopScan = 0.25f;
                UpdateMachineLoops();
            }
            UpdateLayers(dt);
        }

        // ------------------------------------------------------------------ machines, fires and devices

        /// <summary>The loop a structure makes now, or null.</summary>
        private string LoopOf(Structure s, out float volume)
        {
            volume = 0.8f;
            if (s.Generator != null && s.Generator.Running && s.Generator.OutputWatts > 1f) return "loop_generator";
            if (s.Machine != null && s.Machine.Status == MachineStatus.Working) return s.Machine.Fuel != null ? "loop_fire" : "loop_workshop";
            if (s.Heater != null && s.Heater.Lit) return "loop_fire";
            if (s.EndsAt <= _gc.Session.Now) return null;
            // A device that went off and goes on: burning, smoking or making noise until it ends.
            DeviceStats d = DeviceRules.StatsOf(_gc.Session.Content, s);
            if (d == null) return null;
            volume = 1f;
            if (d.Effect == DeviceRules.Fire) return "loop_fire";
            if (d.Effect == DeviceRules.Smoke) return "loop_smoke";
            if (d.Effect == DeviceRules.Noise) return d.Trigger == DeviceRules.Clock ? "loop_alarm_clock" : "loop_noisemaker";
            return null;
        }

        private void UpdateMachineLoops()
        {
            _alive.Clear();
            foreach (KeyValuePair<EntityId, StructureView> kv in _structures)
            {
                if (kv.Value == null || !_gc.Session.World.Structures.TryGetValue(kv.Key, out Structure s) || !s.IsComplete) continue;
                string clip = LoopOf(s, out float volume);
                if (clip == null) continue;
                _alive.Add(kv.Key);
                if (!_loops.TryGetValue(kv.Key, out SoundVoice v))
                {
                    v = Hold(clip, kv.Value.transform, Vector3.up * 0.6f, volume);
                    _loops[kv.Key] = v;
                    if (clip == "loop_generator" && v != null && v.Near > 0.1f) SetCaption("[Generator running]", CaptionRank.Background);
                    else if (clip == "loop_alarm_clock" && Carries(clip, kv.Value.transform.position)) SetCaption($"[An alarm clock rings {Direction(kv.Value.transform.position)}]");
                }
                Change(v, clip);
            }
            if (_loops.Count == _alive.Count) return;
            _ended.Clear();
            foreach (KeyValuePair<EntityId, SoundVoice> kv in _loops)
                if (!_alive.Contains(kv.Key)) _ended.Add(kv.Key);
            foreach (EntityId id in _ended)
            {
                SoundVoice v = _loops[id];
                Drop(ref v, 0.5f);
                _loops.Remove(id);
            }
        }

        /// <summary>One of the infected strikes out: at a door or a window with its fists, at somebody with a cry.</summary>
        public void InfectedStrikes(ZombieState z, in ZombieDecision d, Vector3 position)
        {
            if (d.Breaks)
            {
                bool window = z.AtWindow.Length > 0;
                Vector3 at = d.FacePosition.ToUnity() + (window ? Vector3.zero : Vector3.up * 1.1f);
                // A window sounds of what the blow meets there, planks or glass (GameController.OnWindowChanged).
                string blow = !window ? "door_bang" : WindowRules.Planks(_gc.Session.World.WindowAt(z.AtWindow)) > 0 ? "impact_wood" : "glass_tap";
                if (!Carries(blow, at)) return;
                if (!window) PlayLater(blow, at, 1f, 0.15f);
                SetCaption($"[Pounding on a {(window ? "window" : "door")} — {Direction(at)}, {InfectedVoiceRules.Distance(Vector3.Distance(at, _gc.Player.transform.position))}]", CaptionRank.Threat, "breach");
                return;
            }
            PlayAt("zombie_attack", position + Vector3.up * InfectedVoiceRules.MouthHeight(_gc.Session.Zombies.LiesLow(z)), 0.9f);
            if (!InfectedVoiceRules.StrikesAnother(z)) SetCaption($"[An infected lunges — {Direction(position)}]", CaptionRank.Danger, "lunge");
            else if (Metres(position) < InfectedVoiceRules.Reach) SetCaption($"[An infected attacks somebody {Direction(position)}]", CaptionRank.News, "others");
        }

        /// <summary>Where a sound comes from as the survivor would say it, facing where the player looks.</summary>
        internal string Direction(Vector3 source)
        {
            Transform cam = _gc.CameraRig.ViewTransform;
            // From where the survivor stands: what is between them and the camera is behind them.
            Vector3 to = source - _head;
            to.y = 0f;
            Vector3 fwd = Vector3.ProjectOnPlane(cam.forward, Vector3.up);
            float angle = Vector3.SignedAngle(fwd, to, Vector3.up);
            if (Mathf.Abs(angle) < 45f) return "ahead";
            if (Mathf.Abs(angle) > 135f) return "behind you";
            return angle > 0 ? "to your right" : "to your left";
        }
    }
}
