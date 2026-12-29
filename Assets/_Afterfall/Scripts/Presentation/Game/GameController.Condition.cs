using System.Diagnostics;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Animals;
using Afterfall.Domain.Colony;
using Afterfall.Domain.Events;
using Afterfall.Presentation.UI;
using Afterfall.Services;
using UnityEngine;

namespace Afterfall.Presentation
{
    // Sleeping: the same simulation, run faster behind a dark screen, with bodies put away and everyone walking by arithmetic;
    // and what panic feels like.
    public sealed partial class GameController
    {
        /// <summary>Simulated seconds in a real one: a night in about eight seconds.</summary>
        private const float SleepSpeed = 130f;

        /// <summary>The most of a frame the faster clock may take, and its steps (the longest one the session accepts).</summary>
        private const double SleepFrameMs = 12.0;

        private const float SleepStep = 0.25f;

        /// <summary>How much of the world's sound gets through to a sleeper.</summary>
        private const float SleepVolume = 0.15f;

        /// <summary>How long the survivor is seen going to bed before it gets dark, at most, and how long nightfall takes behind their lids (s).</summary>
        private const float ToBed = 2f, EyesClose = 1.2f;

        private readonly Stopwatch _sleepWatch = new Stopwatch();
        private SleepRoutes _sleepRoutes;
        private IZombieWorldAdapter _awakeInfected;
        private IColonistMovement _awakeColony;
        private IAnimalMovement _awakeAnimals;
        private SurvivorWoke _woke;
        private float _sleepDebt, _heartbeatAt, _toBed, _dark;

        /// <summary>The screen is dark, bodies are put away and everyone walks by arithmetic.</summary>
        private bool _deepAsleep;

        /// <summary>From lying down until waking up; the clock runs fast once the screen is dark.</summary>
        public bool Sleeping { get; private set; }

        /// <summary>Real seconds the last sleep took, and the slices it ran (for the scripted tour).</summary>
        public float LastSleepSeconds { get; private set; }

        partial void InitializeCondition()
        {
            _sleepRoutes = new SleepRoutes();
            // Whatever was asleep when the last game closed is not any more.
            AudioListener.volume = Settings.MasterVolume;
            _subscriptions.Add(Session.Events.Subscribe<SurvivorWoke>(w => _woke = w));
            _subscriptions.Add(Session.Events.Subscribe<InfectedPlaced>(e =>
            {
                ZombieView view = Sync.ZombieViewOf(e.ZombieId);
                if (view != null && Session.World.Zombies.TryGetValue(e.ZombieId, out ZombieState z)) view.PlaceAt(z);
            }));
        }

        partial void UpdateCondition()
        {
            if (Sleeping) RunSleep();
            Heartbeat();
        }

        /// <summary>Opens the choice of how long to sleep on a bed or sofa, in the seat, or on the floor.</summary>
        public void OpenSleep(SleepSpot spot) => Ui.OpenWindow(new SleepWindow(Ui, this, spot));

        /// <summary>Goes to sleep for some game hours (0: until rested); says why not.</summary>
        public OpResult StartSleep(SleepSpot spot, double hours)
        {
            if (Travelling || Teleporting || Player.Climbing || Busy()) return OpResult.Fail("busy", "Not right now.");
            OpResult r = Session.GoToSleep(spot, hours);
            if (!r.Ok) return r;
            Build.Cancel();
            if (CameraRig.TacticalActive) SetTactical(false);
            _woke = null;
            _sleepDebt = 0f;
            LastSleepSeconds = 0f;
            _toBed = _dark = 0f;
            Sleeping = true;
            Player.LieDown(spot);
            Ui.OpenWindow(new SleepOverlay(this));
            return r;
        }

        /// <summary>The survivor lies down and it gets dark around them, at the pace of the waking world.</summary>
        private void CloseEyes()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            _toBed += dt;
            if (Player.OnBed || Player.Vehicle != null || _toBed >= ToBed) _dark = Mathf.MoveTowards(_dark, 1f, dt / EyesClose);
            if (Ui.CurrentWindow is SleepOverlay overlay) overlay.Darken(_dark);
            AudioListener.volume = Settings.MasterVolume * Mathf.Lerp(1f, SleepVolume, _dark);
            if (_dark >= 1f) SinkIntoSleep();
        }

        private void SinkIntoSleep()
        {
            _deepAsleep = true;
            Player.SleepNow();
            _sleepRoutes.Clear();
            _awakeInfected = Session.Zombies.Adapter;
            _awakeColony = Session.Colony.Movement;
            _awakeAnimals = Session.Animals.Movement;
            Session.Zombies.Adapter = new SleepZombieAdapter(this, _sleepRoutes);
            Session.Colony.Movement = new SleepColonistMovement(this, _sleepRoutes);
            Session.Animals.Movement = new SleepAnimalMovement(this, _sleepRoutes);
            Sync.PutBodiesAway();
        }

        /// <summary>While asleep only waking up is possible: true when the other keys are to be ignored.</summary>
        private bool SleepKeys()
        {
            if (!Sleeping) return false;
            if (Input.Pause.WasPressedThisFrame() || Input.Back.WasPressedThisFrame()) Session.WakeUp("You wake up.", false);
            return true;
        }

        /// <summary>The open water the camera looks at, within reach.</summary>
        private bool LooksAtWater(out string name, out bool sea)
        {
            Vector3 view = CameraRig.ViewTransform.forward;
            return Session.WaterMeant(Session.Player.Position, Mathf.Atan2(view.x, view.z) * Mathf.Rad2Deg, Mathf.Asin(Mathf.Clamp(view.y, -1f, 1f)) * Mathf.Rad2Deg, out name, out sea);
        }

        /// <summary>What the open water before the survivor offers; nothing when they look away from it.</summary>
        private string WaterPrompt()
        {
            if (!LooksAtWater(out string name, out bool sea)) return null;
            return sea ? "Sea water: too salty to drink" : name == "river" ? "[E] Drink from the river" : "[E] Drink from the lake";
        }

        private void RunSleep()
        {
            LastSleepSeconds += Time.unscaledDeltaTime;
            if (Session.Asleep && !Session.Paused && !_deepAsleep) CloseEyes();
            else if (Session.Asleep && !Session.Paused)
            {
                // A slow frame is not made up for: the night only takes a little longer.
                _sleepDebt = Mathf.Min(_sleepDebt + Mathf.Min(Time.unscaledDeltaTime, 0.1f) * SleepSpeed, SleepSpeed * 0.1f);
                _sleepWatch.Restart();
                while (_sleepDebt >= SleepStep && Session.Asleep && _sleepWatch.Elapsed.TotalMilliseconds < SleepFrameMs)
                {
                    Session.Update(SleepStep);
                    _sleepDebt -= SleepStep;
                }
            }
            if (!Session.Asleep) EndSleep();
        }

        private void EndSleep()
        {
            Sleeping = false;
            if (_deepAsleep)
            {
                Session.Zombies.Adapter = _awakeInfected;
                Session.Colony.Movement = _awakeColony;
                Session.Animals.Movement = _awakeAnimals;
                _sleepRoutes.Clear();
                Sync.PlaceBodies();
            }
            _deepAsleep = false;
            AudioListener.volume = Settings.MasterVolume;
            if (Ui.CurrentWindow is SleepOverlay) Ui.CloseWindow();
            bool alarmed = _woke != null && _woke.Disturbed;
            // The lids open wide at once when something is wrong.
            Ui.LiftCurtain(alarmed ? _dark * 0.4f : _dark);
            Player.GetUp(alarmed);
            if (IsDead) return;
            if (_woke != null) Toast(_woke.Reason, _woke.Disturbed ? Severity.Danger : Severity.Success);
            // Waking in danger is no moment to save over the evening before.
            if (Session.DangerNear(out _)) _autosave = Mathf.Max(_autosave, 30f);
            else
            {
                _autosave = AutosaveInterval;
                SaveInBackground(SaveService.AutoSlot);
            }
        }

        /// <summary>The survivor hears their own heart when they panic, faster the worse it is.</summary>
        private void Heartbeat()
        {
            float panic = Session.Player.Condition?.Panic ?? 0f;
            if (panic < Afterfall.Domain.Survival.ConditionRules.PanicSteps[1] || IsDead || Session.Paused || Settings.PanicEffects <= 0.01f || Time.time < _heartbeatAt) return;
            // Badly hurt, the heart is already heard (UpdateCombat): there is only one.
            if (Feedback.Faint > 0f) return;
            float k = Mathf.InverseLerp(35f, 100f, panic);
            _heartbeatAt = Time.time + Mathf.Lerp(0.95f, 0.5f, k);
            HeartbeatTime = Time.time;
            Audio.Play2D("heartbeat", Mathf.Lerp(0.35f, 0.9f, k) * Settings.PanicEffects);
        }

        /// <summary>When the heart last beat (<see cref="Time.time"/>), for the edges of the screen to beat with it.</summary>
        public float HeartbeatTime { get; private set; } = -10f;
    }
}
