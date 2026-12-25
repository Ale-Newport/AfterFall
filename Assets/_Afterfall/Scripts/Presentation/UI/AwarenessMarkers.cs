using System.Collections.Generic;
using Afterfall.Domain.AI;
using UnityEngine;
using UnityEngine.UIElements;
using EntityId = Afterfall.Core.EntityId;

namespace Afterfall.Presentation.UI
{
    /// <summary>
    /// What nearby infected have noticed, over their heads: a question mark that fills as one makes the survivor out (full while it
    /// looks for the source of a noise), an exclamation mark when it starts to hunt them. Only over those in plain view of the camera.
    /// </summary>
    public sealed class AwarenessMarkers
    {
        public const float Range = 15f;
        private const int Most = 8;
        private const float LookEvery = 0.2f, AlarmSeconds = 1.2f, Head = 2.05f, Tall = 30f;

        private static readonly Color Dim = new Color(1f, 1f, 1f, 0.35f), Amber = new Color(1f, 0.78f, 0.25f), Red = new Color(0.98f, 0.27f, 0.2f);

        private sealed class Mark
        {
            public VisualElement Root, Fill;
            public Label Back, Front;
            public string Sign = "";
        }

        private readonly GameController _gc;
        private readonly Mark[] _marks = new Mark[Most];
        private readonly List<EntityId> _near = new List<EntityId>(Most);
        private float _lookAt;

        public VisualElement Root { get; }

        public AwarenessMarkers(GameController gc)
        {
            _gc = gc;
            Root = UiKit.Div("layer");
            Root.pickingMode = PickingMode.Ignore;
            for (int i = 0; i < Most; i++)
            {
                var m = new Mark { Root = Root.Put(UiKit.Div()) };
                m.Root.pickingMode = PickingMode.Ignore;
                m.Root.style.position = Position.Absolute;
                m.Root.style.width = 24f;
                m.Root.style.height = Tall;
                m.Back = m.Root.Put(Sign(Dim));
                // The bright sign shows through a window that rises from the bottom.
                m.Fill = m.Root.Put(UiKit.Div());
                m.Fill.pickingMode = PickingMode.Ignore;
                m.Fill.style.position = Position.Absolute;
                m.Fill.style.left = m.Fill.style.right = m.Fill.style.bottom = 0f;
                m.Fill.style.overflow = Overflow.Hidden;
                m.Front = m.Fill.Put(Sign(Amber));
                m.Root.style.display = DisplayStyle.None;
                _marks[i] = m;
            }
        }

        private static Label Sign(Color color)
        {
            Label l = UiKit.Text("?");
            l.pickingMode = PickingMode.Ignore;
            IStyle s = l.style;
            s.position = Position.Absolute;
            s.left = s.right = s.bottom = 0f;
            s.height = Tall;
            s.fontSize = 25f;
            s.unityFontStyleAndWeight = FontStyle.Bold;
            s.unityTextAlign = TextAnchor.MiddleCenter;
            s.color = color;
            s.textShadow = new TextShadow { offset = new Vector2(1f, 1f), blurRadius = 2f, color = new Color(0f, 0f, 0f, 0.85f) };
            return l;
        }

        public void Refresh(bool visible)
        {
            IPanel panel = Root.panel;
            if (!visible || !_gc.Settings.AwarenessMarkers || panel == null)
            {
                _near.Clear();
                _lookAt = 0f;
            }
            else if (Time.unscaledTime >= _lookAt)
            {
                _lookAt = Time.unscaledTime + LookEvery;
                Look();
            }
            for (int i = 0; i < Most; i++)
            {
                Mark m = _marks[i];
                bool shown = i < _near.Count && Place(m, _near[i], panel);
                DisplayStyle display = shown ? DisplayStyle.Flex : DisplayStyle.None;
                if (m.Root.style.display != display) m.Root.style.display = display;
            }
        }

        /// <summary>Which infected have something to show, and can be seen from the camera.</summary>
        private void Look()
        {
            _near.Clear();
            Vector3 me = _gc.Player.transform.position, eye = _gc.CameraRig.ViewTransform.position;
            foreach (KeyValuePair<EntityId, ZombieView> kv in _gc.Sync.Zombies)
            {
                if (_near.Count >= Most) break;
                if (kv.Value == null || (kv.Value.transform.position - me).sqrMagnitude > Range * Range) continue;
                if (!_gc.Session.World.Zombies.TryGetValue(kv.Key, out ZombieState z) || Level(z, out _) <= 0f) continue;
                if (Physics.Linecast(eye, kv.Value.transform.position + Vector3.up * 1.6f, Layers.SolidMask, QueryTriggerInteraction.Ignore)) continue;
                _near.Add(kv.Key);
            }
        }

        /// <summary>How full the mark is (0: none), and whether it is an alarm.</summary>
        private static float Level(ZombieState z, out bool alarm)
        {
            alarm = false;
            if (z.IsDead || z.IsDown) return 0f;
            switch (z.Mode)
            {
                case ZombieMode.Investigate:
                case ZombieMode.Search:
                    return 1f;
                case ZombieMode.Chase:
                    // Somebody else is running from this one.
                    if (StealthRules.HuntsAnother(z)) return 0f;
                    alarm = true;
                    return z.ModeTime < AlarmSeconds ? 1f : 0f;
                case ZombieMode.Idle:
                case ZombieMode.Wander:
                    return z.Awareness > 0.02f ? z.Awareness : 0f;
                default:
                    return 0f;
            }
        }

        private bool Place(Mark m, EntityId id, IPanel panel)
        {
            ZombieView view = _gc.Sync.ZombieViewOf(id);
            if (view == null || !_gc.Session.World.Zombies.TryGetValue(id, out ZombieState z)) return false;
            float level = Level(z, out bool alarm);
            if (level <= 0f) return false;
            Vector3 sp = _gc.CameraRig.Camera.WorldToScreenPoint(view.transform.position + Vector3.up * (view.Rig.Low ? 0.75f : Head));
            if (sp.z <= 0f) return false;
            Vector2 p = RuntimePanelUtils.ScreenToPanel(panel, new Vector2(sp.x, Screen.height - sp.y));
            m.Root.style.left = p.x - 12f;
            m.Root.style.top = p.y - Tall;
            string sign = alarm ? "!" : "?";
            if (m.Sign != sign)
            {
                m.Sign = m.Back.text = m.Front.text = sign;
                m.Front.style.color = alarm ? Red : Amber;
            }
            m.Fill.style.height = Tall * Mathf.Lerp(0.15f, 1f, level);
            return true;
        }
    }
}
