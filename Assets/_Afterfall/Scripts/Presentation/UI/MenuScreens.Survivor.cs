using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Content;
using Afterfall.Domain.Items;
using Afterfall.Domain.Survival;
using Afterfall.Domain.World;
using UnityEngine;
using UnityEngine.UIElements;

namespace Afterfall.Presentation.UI
{
    // The Survivor page of the New Game screen: a name, a trade, and traits that have to add up.
    public static partial class MenuScreens
    {
        static partial void SurvivorSection(VisualElement column, NewGameSetup setup)
        {
            ContentDatabase content = UiManager.Current != null ? UiManager.Current.App.Content : null;
            if (content == null || content.Occupations.Count == 0) return;
            column.Add(new SurvivorPicker(content, setup));
        }
    }

    /// <summary>Puts a survivor together: name, occupation, strengths and weaknesses, with the points left and what it all comes to beside them.</summary>
    public sealed class SurvivorPicker : VisualElement
    {
        private readonly ContentDatabase _content;
        private readonly TextField _name;
        private readonly Label _points, _why;
        private readonly VisualElement _outcome;
        private readonly Dictionary<string, Button> _jobs = new Dictionary<string, Button>();
        private readonly Dictionary<string, Button> _traits = new Dictionary<string, Button>();
        private readonly List<(SurvivorChoice Choice, Button Button)> _presets = new List<(SurvivorChoice, Button)>();
        private SurvivorChoice _choice = new SurvivorChoice { Occupation = CharacterRules.NoOccupation };

        public SurvivorPicker(ContentDatabase content, NewGameSetup setup)
        {
            _content = content;
            var top = this.Put(UiKit.Div("row", "wrap-row"));
            top.Add(UiKit.Text("Name", "muted"));
            _name = top.Put(new TextField { value = SurvivorSeeds.AnyName(Dice()), maxLength = CharacterRules.MaxNameLength });
            _name.AddToClassList("newgame-name");
            top.Add(UiKit.Btn("Another name", () => _name.value = SurvivorSeeds.AnyName(Dice()), "btn--small"));
            top.Add(UiKit.Div("spacer"));
            foreach ((string label, SurvivorChoice preset) in CharacterRules.Presets)
            {
                SurvivorChoice p = preset;
                _presets.Add((p, top.Put(UiKit.Btn(label, () => Take(p), "btn--small"))));
            }
            top.Add(UiKit.Btn("Random", () => Take(CharacterRules.AnySurvivor(Dice(), _content.Occupations, _content.Traits)), "btn--small"));
            top.Add(UiKit.Btn("Start over", () => Take(new SurvivorChoice { Occupation = CharacterRules.NoOccupation }), "btn--small"));

            var points = this.Put(UiKit.Div("row"));
            _points = points.Put(UiKit.Text("", "newgame-points"));
            _why = points.Put(UiKit.Text("", "muted", "grow"));
            _why.style.flexShrink = 1;

            var columns = this.Put(UiKit.Div("newgame-columns"));
            var jobs = columns.Put(UiKit.Div("newgame-column"));
            jobs.Add(UiKit.Text("What you did before", "subtitle"));
            foreach (OccupationDefinition o in content.Occupations.Values)
            {
                OccupationDefinition job = o;
                Button card = jobs.Put(NewGameScreen.Card(o.Name, Signed(o.Points), () =>
                {
                    _choice.Occupation = job.Id;
                    Refresh();
                }));
                card.Add(NewGameScreen.Quiet(UiKit.Text(o.Description, "card-text")));
                _jobs.Add(o.Id, card);
            }
            var strengths = columns.Put(UiKit.Div("newgame-column"));
            strengths.Add(UiKit.Text("Strengths (cost points)", "subtitle"));
            var weaknesses = columns.Put(UiKit.Div("newgame-column"));
            weaknesses.Add(UiKit.Text("Weaknesses (give points)", "subtitle"));
            foreach (TraitDefinition t in content.Traits.Values)
            {
                TraitDefinition trait = t;
                Button card = (t.IsWeakness ? weaknesses : strengths).Put(NewGameScreen.Card(t.Name, Signed(-t.Cost), () => Toggle(trait)));
                Label lines = card.Put(NewGameScreen.Quiet(UiKit.Text(string.Join("\n", CharacterRules.Describe(t)), "card-text")));
                lines.AddToClassList(t.IsWeakness ? "warn" : "good");
                card.RegisterCallback<PointerEnterEvent>(e => UiManager.Current?.ShowTooltip(trait.Description, e.position));
                card.RegisterCallback<PointerLeaveEvent>(e => UiManager.Current?.HideTooltip());
                _traits.Add(t.Id, card);
            }
            var outcome = columns.Put(UiKit.Div("newgame-column", "newgame-outcome"));
            outcome.Add(UiKit.Text("You start with", "subtitle"));
            _outcome = outcome.Put(UiKit.Div("col"));

            setup.Checks.Add(() => Problem());
            setup.Survivor.Add(session =>
            {
                SurvivorChoice who = _choice.Copy();
                who.Name = _name.value;
                OpResult r = session.BeginAs(who);
                if (!r.Ok) Debug.LogWarning("[Afterfall] The chosen survivor was not used: " + r.Message);
            });
            Refresh();
        }

        // Which survivor is offered is not part of any world, so it need not repeat.
        private static DeterministicRandom Dice() => new DeterministicRandom((ulong)UnityEngine.Random.Range(1, int.MaxValue));

        private static string Signed(int points) => points > 0 ? "+" + points : points < 0 ? "−" + -points : "0";

        private string Problem()
        {
            string why = CharacterRules.Problem(_choice, _content.Occupations, _content.Traits);
            return why.Length > 0 ? "Survivor: " + why : null;
        }

        /// <summary>Takes over a whole survivor (a preset, or a random one); the name stays.</summary>
        internal void Take(SurvivorChoice choice)
        {
            _choice = choice.Copy();
            Refresh();
        }

        private void Toggle(TraitDefinition t)
        {
            if (_choice.Traits.Remove(t.Id))
            {
                Refresh();
                return;
            }
            TraitDefinition against = Against(t);
            if (against == null) _choice.Traits.Add(t.Id);
            Refresh();
            if (against != null) _why.text = $"{against.Name} and {t.Name} do not go together: drop {against.Name} first.";
        }

        private TraitDefinition Against(TraitDefinition t)
        {
            foreach (string id in _choice.Traits)
                if (_content.Traits.TryGetValue(id, out TraitDefinition o) && CharacterRules.Excludes(o, t)) return o;
            return null;
        }

        private void Refresh()
        {
            OccupationDefinition job = _content.Occupation(_choice.Occupation);
            var traits = new List<TraitDefinition>();
            foreach (string id in _choice.Traits) traits.Add(_content.Traits[id]);
            int left = CharacterRules.PointsLeft(job, traits);
            _points.text = left == 1 ? "1 point left" : left < 0 ? $"{-left} {(left == -1 ? "point" : "points")} over" : $"{left} points left";
            UiKit.SetTone(_points, left < 0 ? "bad" : left > 0 ? "good" : null);
            _why.text = left < 0 ? "Drop a strength, take a weakness, or choose another trade." : "Points left over are lost.";
            foreach (KeyValuePair<string, Button> kv in _jobs) UiKit.SetClass(kv.Value, "btn--selected", kv.Key == _choice.Occupation);
            foreach (KeyValuePair<string, Button> kv in _traits)
            {
                bool on = _choice.Traits.Contains(kv.Key);
                UiKit.SetClass(kv.Value, "btn--selected", on);
                UiKit.SetClass(kv.Value, "btn--disabled", !on && Against(_content.Traits[kv.Key]) != null);
            }
            foreach ((SurvivorChoice choice, Button button) in _presets) UiKit.SetClass(button, "btn--selected", Same(choice, _choice));
            Outcome(job, traits);
        }

        private static bool Same(SurvivorChoice a, SurvivorChoice b) => a.Occupation == b.Occupation && new HashSet<string>(a.Traits).SetEquals(b.Traits);

        /// <summary>What the choice comes to: skills, things, knowledge, and the traits' effects taken together.</summary>
        private void Outcome(OccupationDefinition job, List<TraitDefinition> traits)
        {
            _outcome.Clear();
            if (job != null)
            {
                foreach (SkillInfo skill in SkillRules.All)
                {
                    if (!job.Skills.TryGetValue(skill.Id, out int level)) continue;
                    _outcome.Add(UiKit.Text($"{skill.Name} {level}", "outcome-skill"));
                    foreach (SkillEffect e in SkillRules.Effects)
                        if (e.Skill == skill.Id) _outcome.Add(UiKit.Text(ModText.Describe(e.Target, e.At(level), ModText.LabelFor(e)), "outcome-line", "good"));
                    _outcome.Add(UiKit.Text($"{skill.Name} is learnt ×{CharacterRules.TradeLearning:0.##} as fast", "outcome-line", "good"));
                }
                foreach (string id in job.Techs)
                    if (_content.Techs.TryGetValue(id, out var tech)) _outcome.Add(UiKit.Text("Knows " + tech.Name, "outcome-skill"));
                foreach (ItemAmount a in job.Items)
                {
                    if (!_content.Items.TryGet(a.ItemId, out ItemDefinition item)) continue;
                    var row = _outcome.Put(UiKit.Div("row"));
                    row.Add(UiKit.ItemIcon(item, "icon-28"));
                    row.Add(UiKit.Text(a.Quantity > 1 ? $"{item.Name} ×{a.Quantity}" : item.Name, "outcome-item"));
                }
            }
            Dictionary<string, float> all = CharacterRules.Combine(traits);
            float learning = 1f;
            foreach (TraitDefinition t in traits) learning *= t.Learning;
            if (all.Count > 0 || Math.Abs(learning - 1f) > 0.001f) _outcome.Add(UiKit.Text("Who you are", "outcome-skill"));
            foreach (string name in ModText.Names)
                if (all.TryGetValue(name, out float value))
                {
                    string line = ModText.Describe(name, value);
                    if (line.Length > 0) _outcome.Add(UiKit.Text(line, "outcome-line", ModText.Helps(name, value) ? "good" : "warn"));
                }
            if (Math.Abs(learning - 1f) > 0.001f) _outcome.Add(UiKit.Text(ModText.Describe("", learning, "Everything you learn"), "outcome-line", learning > 1f ? "good" : "warn"));
            if (_outcome.childCount == 0) _outcome.Add(UiKit.Text("Nothing but what the camp has: no practice, no things, no quirks.", "muted"));
        }
    }
}
