using Afterfall.Domain.Events;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// Where the larger gameplay areas plug into the running game: each implements the hooks it needs in its own
    /// <c>GameController.&lt;Area&gt;.cs</c>. Initialise runs once the world, player, cameras and audio exist; Update every frame
    /// after the simulation; Keys when no pausing window is open (check <see cref="GameplayInputActive"/> for actions in the world).
    /// </summary>
    public sealed partial class GameController
    {
        partial void InitializeCombat();
        partial void InitializeCondition();
        partial void InitializeSkills();
        partial void InitializeScavenging();
        partial void InitializeOutbreak();
        partial void InitializeHorde();
        partial void InitializeCityLights();
        partial void InitializeWetStreets();
        partial void InitializeCorpses();
        partial void InitializeMains();
        partial void InitializeCityEvents();
        partial void InitializeDriving();
        partial void InitializeSound();
        partial void InitializeRuns();
        partial void InitializeWindows();
        partial void InitializeFire();

        partial void UpdateCombat();
        partial void UpdateCondition();
        partial void UpdateSkills();
        partial void UpdateScavenging();
        partial void UpdateOutbreak();
        partial void UpdateHorde();
        partial void UpdateCityLights();
        partial void UpdateWetStreets();
        partial void UpdateCorpses();
        partial void UpdateMains();
        partial void UpdateCityEvents();
        partial void UpdateDriving();
        partial void UpdateSound();
        partial void UpdateRuns();
        partial void UpdateWindows();
        partial void UpdateFire();

        partial void CombatKeys();
        partial void SkillsKeys();
        partial void ScavengingKeys();
        partial void DrivingKeys();
        partial void SoundKeys();

        // The first words of a new game: the outbreak has the last say.
        partial void IntroScavenging(ref string text);
        partial void IntroOutbreak(ref string text);

        private string OpeningWords()
        {
            string text = "You wake up alone at a cold campfire. Search the crate, gather what you can, and survive. (F1 for controls)";
            IntroScavenging(ref text);
            IntroOutbreak(ref text);
            return text;
        }

        private void InitializeAreas()
        {
            _subscriptions.Add(Session.Events.Subscribe<SystemFailed>(e =>
            {
                // Once per system and then rarely: a fault must show in logs and tours without flooding them.
                if (e.Failures == 1 || e.Failures % 600 == 0) Debug.LogError($"[Afterfall] {e.System} failed ({e.Failures}): {e.Error}");
            }));
            InitializeCombat();
            InitializeCondition();
            InitializeSkills();
            InitializeScavenging();
            InitializeOutbreak();
            InitializeHorde();
            InitializeCityLights();
            InitializeWetStreets();
            InitializeCorpses();
            InitializeMains();
            InitializeCityEvents();
            InitializeDriving();
            InitializeSound();
            InitializeRuns();
            InitializeWindows();
            InitializeFire();
        }

        private void UpdateAreas()
        {
            UpdateCombat();
            UpdateCondition();
            UpdateSkills();
            UpdateScavenging();
            UpdateOutbreak();
            UpdateHorde();
            UpdateCityLights();
            UpdateWetStreets();
            UpdateCorpses();
            UpdateMains();
            UpdateCityEvents();
            UpdateDriving();
            UpdateSound();
            UpdateRuns();
            UpdateWindows();
            UpdateFire();
        }

        private void HandleAreaKeys()
        {
            CombatKeys();
            SkillsKeys();
            ScavengingKeys();
            DrivingKeys();
            SoundKeys();
        }
    }
}
