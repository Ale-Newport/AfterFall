using System;
using System.Collections.Generic;
using Afterfall.Domain.Survival;
using Afterfall.Domain.World;
using Afterfall.Services;
using UnityEngine;
using UnityEngine.UIElements;

namespace Afterfall.Presentation.UI
{
    /// <summary>
    /// Who the survivor is (K): name, trade and traits; every skill with its progress and what it changes now; and the state of
    /// the body with the effect of everything together. The numbers are the ones the simulation uses, whatever adds to them.
    /// </summary>
    public sealed class CharacterWindow : WindowBase
    {
        private sealed class SkillRow
        {
            public SkillInfo Info;
            public Label Learning, Effects;
            public Bar Bar;
            public float Practice = -1f, Factor = -1f;
        }

        private static readonly Color SkillColor = new Color(0.62f, 0.5f, 0.24f);

        private readonly Label _facts, _needs, _wounds;
        private readonly VisualElement _effects;
        private readonly List<SkillRow> _skills = new List<SkillRow>();
        private string _effectsShown;

        public CharacterWindow(UiManager ui, GameController gc) : base(ui, gc, "Character")
        {
            GameSession s = gc.Session;
            CharacterState who = s.Player.Character;
            var body = Root.Put(UiKit.Div("character"));

            ScrollView left = Column(body, "character-side");
            left.Add(UiKit.Text(who.Name.Length > 0 ? who.Name : "Survivor", "character-name"));
            OccupationDefinition job = s.Content.Occupation(who.Occupation);
            if (job != null)
            {
                left.Add(UiKit.Text(job.Name, "subtitle"));
                left.Add(UiKit.Text(job.Description, "muted"));
            }
            _facts = left.Put(UiKit.Text("", "wrap", "character-facts"));
            bool any = false;
            foreach (string id in who.Traits)
            {
                if (!s.Content.Traits.TryGetValue(id, out TraitDefinition t)) continue;
                if (!any) left.Add(UiKit.Text("Traits", "subtitle"));
                any = true;
                var card = left.Put(UiKit.Div("character-trait"));
                card.Add(UiKit.Text(t.Name, "card-title"));
                card.Add(UiKit.Text(t.Description, "muted"));
                foreach (string line in CharacterRules.Describe(t)) card.Add(UiKit.Text(line, t.IsWeakness ? "warn" : "good", "character-line"));
            }

            ScrollView middle = Column(body, "character-skills");
            var columns = middle.Put(UiKit.Div("character-columns"));
            // Three columns of groups: the body and fighting, the trades, the land.
            var three = new VisualElement[3];
            for (int i = 0; i < three.Length; i++) three[i] = columns.Put(UiKit.Div("character-column"));
            var heads = new Dictionary<string, VisualElement>(StringComparer.Ordinal);
            foreach (SkillInfo skill in SkillRules.All)
            {
                if (!heads.TryGetValue(skill.Group, out VisualElement group))
                {
                    group = three[Mathf.Clamp(heads.Count - 1, 0, 2)].Put(UiKit.Div("col"));
                    group.Add(UiKit.Text(skill.Group, "subtitle"));
                    heads.Add(skill.Group, group);
                }
                _skills.Add(Row(group, skill));
            }

            // Of a survivor without a trade and traits (a game from before there were any) there is not enough to say for two columns.
            ScrollView right = any || job != null ? Column(body, "character-side") : left;
            right.Add(UiKit.Text("Condition", "subtitle"));
            _needs = right.Put(UiKit.Text("", "wrap"));
            right.Add(UiKit.Text("Wounds", "subtitle"));
            _wounds = right.Put(UiKit.Text("", "wrap"));
            right.Add(UiKit.Text("What it all comes to", "subtitle"));
            right.Add(UiKit.Text("Skills, traits and how you feel, taken together.", "muted"));
            _effects = right.Put(UiKit.Div("col"));

            var actions = Root.Put(UiKit.Div("row"));
            actions.Add(UiKit.Btn("", () => Ui.OpenInventory(false)).Keyed(() => $"Inventory ({gc.Input.Name(gc.Input.Inventory)})"));
        }

        private static ScrollView Column(VisualElement body, string cls)
        {
            var column = body.Put(new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden }.Reading());
            column.AddToClassList(cls);
            return column;
        }

        private static SkillRow Row(VisualElement parent, SkillInfo skill)
        {
            var root = parent.Put(UiKit.Div("skill"));
            var head = root.Put(UiKit.Div("row"));
            head.Add(UiKit.Text(skill.Name, "skill-name"));
            head.Add(UiKit.Div("spacer"));
            var row = new SkillRow { Info = skill, Learning = head.Put(UiKit.Text("", "skill-learning")), Bar = root.Put(new Bar(SkillColor)) };
            row.Effects = root.Put(UiKit.Text("", "skill-effects"));
            root.RegisterCallback<PointerEnterEvent>(e => UiManager.Current?.ShowTooltip("Practice: " + skill.TrainedBy, e.position));
            root.RegisterCallback<PointerLeaveEvent>(e => UiManager.Current?.HideTooltip());
            return row;
        }

        public override void Refresh()
        {
            GameSession s = Gc.Session;
            PlayerState p = s.Player;
            PlaythroughMetrics m = s.World.Metrics;
            _facts.text = $"Day {s.World.Clock.Day}\n{Count(m.ZombiesKilled, "infected killed", "infected killed")}\n{Count(m.StructuresBuilt, "structure built", "structures built")}\n" +
                Count(m.ItemsCrafted, "thing made", "things made") + (m.Deaths > 0 ? $"\nDied {(m.Deaths == 1 ? "once" : m.Deaths + " times")}" : "");
            foreach (SkillRow row in _skills) Refresh(row, s);

            SurvivalState v = p.Vitals;
            var needs = new List<string>
            {
                $"Health {v.Health:0} / {v.MaxHealth:0}",
                $"Food {v.Hunger:0} % · water {v.Thirst:0} %",
                $"Warmth {v.Warmth:0} %{(SurvivalRules.IsCold(v, s.Content.Survival) ? " (cold)" : "")}",
                UiKit.Whole($"Carrying {s.CarriedWeight:0.0} kg: easy to {s.CarryComfort:0} kg, {s.CarryMax:0} kg at most")
            };
            if (v.Sickness > 0f) needs.Add($"Food poisoning {v.Sickness:0} %");
            _needs.text = string.Join("\n", needs);
            if (v.Wounds.Count == 0) _wounds.text = "None.";
            else
            {
                var wounds = new List<string>();
                foreach (Wound w in v.Wounds) wounds.Add("• " + WoundRules.Describe(w));
                _wounds.text = string.Join("\n", wounds);
            }
            UiKit.SetTone(_wounds, WoundRules.NeedsCare(v) ? "warn" : null);
            RefreshEffects(s);
        }

        private static string Count(int n, string one, string many) => $"{n} {(n == 1 ? one : many)}";

        private static void Refresh(SkillRow row, GameSession s)
        {
            SkillBook book = s.Player.Character.Skills;
            string id = row.Info.Id;
            float practice = book.Practice(id), factor = s.LearningFactor(id);
            if (Mathf.Abs(factor - row.Factor) > 0.001f)
            {
                row.Factor = factor;
                row.Learning.text = Mathf.Abs(factor - 1f) < 0.005f ? "" : $"learnt ×{factor:0.##}";
            }
            if (practice == row.Practice) return;
            row.Practice = practice;
            int level = book.Level(id);
            bool top = level >= SkillRules.MaxLevel;
            float from = SkillRules.PracticeFor(level);
            row.Bar.Set(SkillRules.Progress(practice), top ? $"Level {level}" : $"Level {level}  ·  {practice - from:0} / {SkillRules.PracticeFor(level + 1) - from:0}");
            var lines = new List<string>();
            foreach (SkillEffect e in SkillRules.Effects)
                if (e.Skill == id) lines.Add(UiKit.Whole(ModText.Describe(e.Target, e.At(Math.Max(1, level)), ModText.LabelFor(e))));
            row.Effects.text = (level == 0 ? "At level 1: " : "") + string.Join(" · ", lines);
            UiKit.SetTone(row.Effects, level == 0 ? null : "good");
        }

        /// <summary>Everything that differs from an ordinary survivor on an ordinary day, whoever causes it.</summary>
        private void RefreshEffects(GameSession s)
        {
            var lines = new List<(string Text, bool Helps)>();
            foreach (string name in ModText.Names)
            {
                float value = ModText.IsBonus(name) ? s.Bonus(name) : s.Modifier(name);
                string text = ModText.Describe(name, value);
                if (text.Length > 0) lines.Add((text, ModText.Helps(name, value)));
            }
            var key = new System.Text.StringBuilder();
            foreach ((string text, bool _) in lines) key.Append(text).Append('|');
            string shown = key.ToString();
            if (shown == _effectsShown) return;
            _effectsShown = shown;
            _effects.Clear();
            foreach ((string text, bool helps) in lines) _effects.Add(UiKit.Text(text, helps ? "good" : "warn", "character-line"));
            if (lines.Count == 0) _effects.Add(UiKit.Text("Nothing changes the ordinary numbers.", "muted"));
        }
    }
}
