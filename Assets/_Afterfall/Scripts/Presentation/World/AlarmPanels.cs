using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Events;
using Afterfall.Domain.World;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>The burglar alarms that are ringing: a bell box on the wall for each, heard as far as the infected hear it.</summary>
    public sealed class AlarmPanels : MonoBehaviour
    {
        private GameController _gc;
        private readonly Dictionary<string, AlarmPanel> _panels = new Dictionary<string, AlarmPanel>();
        private readonly List<string> _gone = new List<string>();

        public void Initialize(GameController gc) => _gc = gc;

        /// <summary>
        /// A building whose alarm still works wears its bell box over the street door, so breaking in is a risk one can see.
        /// </summary>
        public static void HangBells(Transform building, BuildingPlan plan, Services.GameSession session)
        {
            WorldState w = session.World;
            if (w.Clock.Day > AlarmRules.LastDay || w.SpentAlarms.Contains(plan.Id) || !AlarmRules.Armed(w.Seed, plan.Id, AlarmRules.IsShop(plan, true))) return;
            foreach (PlanFixture f in plan.Fixtures)
            {
                if (f.DefId != "door_entrance" || f.Floor != 0) continue;
                Quaternion turn = Quaternion.Euler(0f, f.Yaw, 0f);
                // Outside is whichever side of the door has no room behind it.
                Vector3 ahead = turn * Vector3.forward;
                float side = plan.RoomAt(0, f.X + ahead.x * 0.8f, f.Z + ahead.z * 0.8f) == null ? 1f : -1f;
                // Between the head of the door (2.3 m) and the canopy (from 2.6 m), which would hide it from the street.
                Vector3 at = new Vector3(f.X, plan.FloorY(0) + 2.45f, f.Z) + ahead * (side * 0.24f);
                Material box = MaterialLibrary.Surface(Art.Surface.PaintedMetal, new Color(0.86f, 0.78f, 0.3f));
                Material lens = MaterialLibrary.Surface(Art.Surface.Plain, new Color(0.2f, 0.34f, 0.62f), 0.75f);
                GameObject bell = Shapes.BevelBox(building, "Alarm bell", box, at, new Vector3(0.3f, 0.26f, 0.11f), 0.015f, false, turn);
                Shapes.Part(building, "Alarm lens", MeshFactory.Sphere(1), lens, at + ahead * (side * 0.055f) + Vector3.down * 0.09f, Vector3.one * 0.06f, null, false);
                bell.layer = Layers.Prop;
            }
        }

        private void Update()
        {
            if (_gc == null || !_gc.Running) return;
            List<BuildingAlarm> ringing = _gc.Session.World.Alarms;
            if (ringing.Count == 0 && _panels.Count == 0) return;
            for (int i = 0; i < ringing.Count; i++)
                if (!_panels.ContainsKey(ringing[i].Key)) _panels[ringing[i].Key] = AlarmPanel.Create(transform, ringing[i]);
            _gone.Clear();
            foreach (KeyValuePair<string, AlarmPanel> kv in _panels)
                if (_gc.Session.AlarmAt(kv.Key) == null) _gone.Add(kv.Key);
            foreach (string key in _gone)
            {
                Destroy(_panels[key].gameObject);
                _panels.Remove(key);
            }
            bool quiet = _gc.Session.Paused;
            foreach (AlarmPanel p in _panels.Values) p.Ring(quiet);
        }
    }

    /// <summary>One ringing alarm's box: hold E at it to silence it.</summary>
    public sealed class AlarmPanel : MonoBehaviour, IInteractable
    {
        private string _key = "";
        private AudioSource _bell;
        private Material _lamp;

        public static AlarmPanel Create(Transform parent, BuildingAlarm alarm)
        {
            var go = new GameObject("Alarm");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(alarm.Position.X, alarm.Position.Y, alarm.Position.Z);
            go.transform.localRotation = Quaternion.Euler(0f, alarm.Yaw, 0f);
            var panel = go.AddComponent<AlarmPanel>();
            panel._key = alarm.Key;
            Material box = MaterialLibrary.Surface(Art.Surface.PaintedMetal, new Color(0.86f, 0.85f, 0.8f));
            Material dark = MaterialLibrary.Surface(Art.Surface.Plain, new Color(0.13f, 0.14f, 0.15f), 0.4f);
            Shapes.BevelBox(go.transform, "Box", box, Vector3.zero, new Vector3(0.24f, 0.32f, 0.08f), 0.01f, false);
            Shapes.BevelBox(go.transform, "Keys", dark, new Vector3(0f, -0.05f, 0.042f), new Vector3(0.13f, 0.14f, 0.012f), 0.004f, false);
            panel._lamp = MaterialLibrary.EmissiveInstance(new Color(0.4f, 0.05f, 0.03f), Color.black);
            Shapes.Part(go.transform, "Lamp", MeshFactory.Sphere(1), panel._lamp, new Vector3(0f, 0.1f, 0.045f), Vector3.one * 0.045f, null, false);
            Shapes.SetLayerRecursive(go, Layers.Interactable);
            var hit = go.AddComponent<BoxCollider>();
            hit.size = new Vector3(0.6f, 0.7f, 0.5f);
            hit.isTrigger = true;
            panel._bell = go.AddComponent<AudioSource>();
            panel._bell.clip = ProceduralAudio.Get("loop_alarm");
            panel._bell.loop = true;
            panel._bell.spatialBlend = 1f;
            panel._bell.rolloffMode = AudioRolloffMode.Linear;
            panel._bell.minDistance = 3f;
            panel._bell.maxDistance = AlarmRules.Loudness;
            panel._bell.dopplerLevel = 0f;
            panel._bell.volume = 0.6f;
            panel._bell.Play();
            return panel;
        }

        internal void Ring(bool paused)
        {
            _bell.mute = paused;
            MaterialLibrary.SetEmission(_lamp, Mathf.Repeat(Time.time * 2.5f, 1f) < 0.5f ? new Color(3f, 0.25f, 0.15f) : Color.black);
        }

        private void OnDestroy()
        {
            if (_lamp != null) Destroy(_lamp);
        }

        public string Prompt(GameController gc) => gc.Session.HeldWork01 > 0f && gc.Input.Interact.IsPressed()
            ? $"Silencing the alarm… {gc.Session.HeldWork01 * 100f:0}%" : "[Hold E] Silence the alarm";

        public void Interact(GameController gc) => InteractHeld(gc, 0.05f);
        public bool HoldToInteract => true;

        public void InteractHeld(GameController gc, float dt)
        {
            OpResult r = gc.Session.SilenceAlarm(_key, dt);
            if (!r.Ok)
            {
                gc.ToastThrottled(r.Message, Severity.Warning);
                return;
            }
            if (gc.Player.Rig.Action != BodyAction.Reach) gc.Player.Act(BodyAction.Reach, FocusPoint);
            if (r.Message.Length == 0) return;
            gc.Toast(r.Message, Severity.Success);
            gc.Audio.PlayAt("impact_metal", FocusPoint, 0.8f);
        }

        public bool PrimaryHarvests => false;
        public Vector3 FocusPoint => transform.position;
    }
}
