using System.Collections;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;
using Afterfall.Services;
using UnityEngine;
using EntityId = Afterfall.Core.EntityId;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The survivor's gear in the world: shooting the held firearm (the body raises it, the shot happens at its
    /// contact), reloading, the light key and lighting fires. The rules are in <see cref="GameSession"/> (Gear).
    /// </summary>
    public sealed partial class GameController
    {
        /// <summary>The light the survivor carries (a torch, a lantern, a weapon light), shown while one is on.</summary>
        public CarriedLight CarriedLight { get; private set; }

        /// <summary>Shots fired from the presentation (the tour checks them).</summary>
        public int ShotsFired { get; private set; }

        private void InitializeGear()
        {
            CarriedLight = gameObject.AddComponent<CarriedLight>();
            CarriedLight.Initialize(this);
        }

        /// <summary>Says why a command did nothing (a busy body says nothing).</summary>
        private void Warn(OpResult r)
        {
            if (!r.Ok) ToastThrottled(r.Message, Severity.Warning);
        }

        /// <summary>The trigger: a loaded (or jammed) firearm shoots; an empty one is swung as a club and says so.</summary>
        private bool TriggerHeldFirearm()
        {
            if (Session.HeldFirearm == null) return false;
            if (Session.HeldFirearmLoaded)
            {
                ShootHeld();
                return true;
            }
            ToastThrottled($"The {Session.HeldFirearm.Name} is empty: [R] to reload. Without rounds it is a club.", Severity.Info);
            return false;
        }

        /// <summary>Raises the held firearm and fires at the contact moment along the crosshair.</summary>
        public void ShootHeld()
        {
            if (Session.Now < Session.Player.NextActionTime || _strikePending) return;
            if (!Session.CanFire(out string why))
            {
                ToastThrottled(why, Severity.Warning);
                return;
            }
            Player.FaceAim(1.0f);
            float contact = Player.Act(BodyAction.Shoot, Player.transform.position + Vector3.up * 1.45f + CameraForwardFlat() * 4f);
            StartCoroutine(ShotAt(contact));
        }

        private IEnumerator ShotAt(float delay)
        {
            _strikePending = true;
            if (delay > 0f) yield return new WaitForSeconds(delay);
            _strikePending = false;
            if (Session.Player.Vitals.IsDead || Session.HeldFirearm == null) yield break;
            ShotStats stats = Session.HeldShotStats;
            Ray ray = CameraRig.AimRay(false);
            List<EntityId> targets = InLineOfFire(ray, stats);
            var health = new Dictionary<EntityId, float>();
            foreach (EntityId id in targets)
                if (Session.World.Zombies.TryGetValue(id, out Afterfall.Domain.AI.ZombieState z)) health[id] = z.Health;
            Vector3 muzzle = Muzzle();
            OpResult r = Session.Fire(targets);
            if (r.Code == "busy") yield break;
            if (!r.Ok)
            {
                Audio.PlayAt("click", muzzle, 0.8f);
                ToastThrottled(r.Message, Severity.Warning);
                yield break;
            }
            ShotsFired++;
            Audio.Shot(Session.HeldFirearm, muzzle);
            CameraRig.Shake(0.3f);
            StartCoroutine(MuzzleFlash(muzzle));
            foreach (KeyValuePair<EntityId, float> kv in health)
            {
                if (!Session.World.Zombies.TryGetValue(kv.Key, out Afterfall.Domain.AI.ZombieState z) || z.Health >= kv.Value) continue;
                ZombieView v = Sync.ZombieViewOf(kv.Key);
                if (v == null) continue;
                v.Rig.Flash();
                Audio.PlayAt("hit_flesh", v.transform.position + Vector3.up * 1.2f, 0.9f);
            }
            if (!Session.HeldFirearmLoaded) ToastThrottled($"The {Session.HeldFirearm.Name} is empty: [R] to reload.", Severity.Info);
        }

        /// <summary>
        /// The infected along the crosshair, nearest first: within twice the weapon's range, in front of the survivor,
        /// not behind a wall. A shotgun's spread takes in a wider cone.
        /// </summary>
        public List<EntityId> InLineOfFire(Ray ray, ShotStats stats)
        {
            var found = new List<KeyValuePair<float, EntityId>>();
            Vector3 me = Player.transform.position + Vector3.up * 1.4f;
            float reach = stats.Range * FirearmRules.MaxRangeFactor;
            float camToPlayer = Vector3.Distance(ray.origin, me);
            float wall = float.MaxValue;
            if (Physics.Raycast(ray, out RaycastHit block, camToPlayer + reach, Layers.SolidMask | Layers.Mask(Layers.Vehicle), QueryTriggerInteraction.Ignore))
                wall = block.distance;
            float radius = stats.Pellets > 1 ? 1.1f : 0.45f;
            foreach (RaycastHit h in Physics.SphereCastAll(ray, radius, camToPlayer + reach, Layers.Mask(Layers.Zombie), QueryTriggerInteraction.Ignore))
            {
                if (h.distance > wall + 0.3f) continue;
                ZombieView z = h.collider.GetComponentInParent<ZombieView>();
                if (z == null || found.Exists(f => f.Value == z.Id)) continue;
                Vector3 to = z.transform.position - Player.transform.position;
                if (Vector3.Dot(to, ray.direction) <= 0f) continue; // between the camera and the survivor
                found.Add(new KeyValuePair<float, EntityId>(to.magnitude, z.Id));
            }
            found.Sort((a, b) => a.Key.CompareTo(b.Key));
            var ids = new List<EntityId>(found.Count);
            foreach (KeyValuePair<float, EntityId> f in found) ids.Add(f.Value);
            return ids;
        }

        private Vector3 Muzzle()
        {
            Transform hand = Player.Rig != null ? Player.Rig.Hand : null;
            Vector3 fwd = CameraForwardFlat();
            return (hand != null ? hand.position : Player.transform.position + Vector3.up * 1.45f) + fwd * 0.45f;
        }

        private IEnumerator MuzzleFlash(Vector3 at)
        {
            var go = new GameObject("Muzzle flash");
            go.transform.SetParent(transform, false);
            go.transform.position = at;
            Light l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.range = 7f;
            l.intensity = 5f;
            l.color = new Color(1f, 0.78f, 0.45f);
            l.shadows = LightShadows.None;
            yield return new WaitForSeconds(0.06f);
            Destroy(go);
        }

        /// <summary>Reloads the firearm (or loads the magazine) in <paramref name="slot"/> (-1: the held one): the hands do it and it happens at their contact.</summary>
        public OpResult Reload(int slot = -1)
        {
            if (_strikePending || Session.Now < Session.Player.NextActionTime) return OpResult.Fail("busy", "");
            OpResult can = Session.CanReload(slot);
            if (!can.Ok) return can;
            float contact = Player.Act(BodyAction.Reload, Player.transform.position + Vector3.up * 1.1f + Player.transform.forward * 0.4f);
            StartCoroutine(ReloadAt(slot, contact));
            return OpResult.Success("");
        }

        private IEnumerator ReloadAt(int slot, float delay)
        {
            _strikePending = true;
            if (delay > 0f) yield return new WaitForSeconds(delay);
            _strikePending = false;
            OpResult r = Session.Reload(slot);
            if (r.Code == "busy") yield break;
            if (r.Ok) Audio.PlayAt("reload", Player.transform.position + Vector3.up * 1.2f, 0.8f);
            ToastThrottled(r.Message, r.Ok ? Severity.Info : Severity.Warning);
        }

        /// <summary>The light key: the carried light on or off (lighting a flame light takes a match).</summary>
        public void ToggleCarriedLight()
        {
            OpResult r = Session.ToggleCarriedLight();
            Toast(r.Message, r.Ok ? Severity.Info : Severity.Warning);
            if (r.Ok) Audio.PlayAt(Session.LightSlot >= 0 && Session.Content.Items.Get(Session.Player.Inventory.GetSlot(Session.LightSlot).ItemId).Light?.NeedsFlame == true ? "match_strike" : "click",
                Player.transform.position + Vector3.up * 1.3f, 0.6f);
        }

        /// <summary>
        /// Crouches at the fire and strikes a flame (from <paramref name="starterSlot"/>, or the best one carried); it
        /// catches or not at the contact moment.
        /// </summary>
        public OpResult LightFire(EntityId fireId, int starterSlot = -1)
        {
            if (_strikePending || Session.Now < Session.Player.NextActionTime) return OpResult.Fail("busy", "");
            if (!Session.World.Structures.TryGetValue(fireId, out Structure fire) || fire.Heater == null) return OpResult.Fail("missing", "There is no fire to light.");
            if (Vector3.Distance(Player.transform.position, fire.Position.ToUnity()) > GameSession.LightFireRange + 1.5f) return OpResult.Fail("too_far", "Move closer to light it.");
            if (FireStartRules.FindFlame(Session.Player.Inventory, Session.Content.Items, starterSlot) < 0)
                return OpResult.Fail("no_flame", "You need matches, a lighter or another flame to light it.");
            float contact = Player.Act(BodyAction.Kindle, fire.Position.ToUnity() + Vector3.up * 0.25f);
            StartCoroutine(LightFireAt(fireId, starterSlot, contact));
            return OpResult.Success("");
        }

        private IEnumerator LightFireAt(EntityId fireId, int starterSlot, float delay)
        {
            _strikePending = true;
            if (delay > 0f) yield return new WaitForSeconds(delay);
            _strikePending = false;
            Audio.PlayAt("match_strike", Player.transform.position + Vector3.up * 0.6f + Player.transform.forward * 0.4f, 0.8f);
            OpResult r = Session.LightFire(fireId, starterSlot);
            // A fire that caught says so through its notification; a failure says why.
            if (!r.Ok) ToastThrottled(r.Message, Severity.Warning);
        }
    }
}
