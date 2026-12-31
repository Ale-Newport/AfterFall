using System.Linq;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Content;
using Afterfall.Persistence;
using Afterfall.Presentation;
using NUnit.Framework;
using UnityEngine;

namespace Afterfall.Tests.PlayMode
{
    public class HandlingTests
    {
        private ContentDatabase _content;
        private GameObject _body;
        private const float Step = 1f / 60;

        [OneTimeSetUp]
        public void Load() => _content = ContentJson.Load(ContentJson.FromLookup(name => Resources.Load<TextAsset>("Content/" + name)?.text));

        [TearDown]
        public void Clean() => Object.DestroyImmediate(_body);

        [Test]
        public void ASettledDoorLeavesTheTransformAloneUntilItMovesOrBreaks()
        {
            _body = new GameObject("Door");
            var leaf = new GameObject("Leaf").transform;
            leaf.SetParent(_body.transform, false);
            var view = _body.AddComponent<StructureView>();
            view.Def = _content.Buildings.Values.First(d => d.IsDoor);
            view.BuiltComplete = true;
            view.CacheParts();
            var s = new Structure { DefId = view.Def.Id, Health = view.Def.MaxHealth, State = StructureState.Complete };
            void Show() => view.RefreshVisualState(s, Step, Vector3.zero);
            Show();
            Assert.IsTrue(view.DoorBlocksNavigation);
            leaf.hasChanged = false;
            Show();
            Assert.IsFalse(leaf.hasChanged);
            s.DoorOpen = true;
            for (int i = 0; i < 30; i++) Show();
            Assert.AreEqual(95, view.LeafAngle);
            Assert.IsFalse(view.DoorBlocksNavigation);
            leaf.hasChanged = false;
            Show();
            Assert.IsFalse(leaf.hasChanged);
            s.DoorOpen = false;
            for (int i = 0; i < 30; i++) Show();
            Assert.IsTrue(view.DoorBlocksNavigation);
            Assert.AreEqual(0, view.LeafAngle);
            s.Health = 0;
            Show();
            Assert.IsFalse(view.DoorBlocksNavigation);
            Assert.IsFalse(leaf.GetComponentInChildren<BoxCollider>().enabled);
            s.Health = view.Def.MaxHealth;
            Show();
            Assert.IsTrue(view.DoorBlocksNavigation);
            Assert.IsTrue(leaf.GetComponentInChildren<BoxCollider>().enabled);
            view.SwingFor(38, true);
            Show();
            Assert.AreEqual(38, view.LeafAngle);
        }

        private HumanoidRig Make(bool woman, string item = null)
        {
            _body = new GameObject("Survivor");
            var palette = PlayerCharacter.SurvivorPalette;
            palette.Female = woman;
            var rig = HumanoidRig.Create(_body.transform, palette, false);
            if (item != null) rig.SetHeldItem(_content.Items.Get(item));
            for (int i = 0; i < 30; i++) rig.Animate(0f, false, true, Step);
            return rig;
        }

        [Test]
        public void PullingTheTopDrawerLetsTheElbowFold([Values(false, true)] bool woman, [Values(30, 90)] int rate,
            [Values(-1f, 1f)] float side)
        {
            var rig = Make(woman);
            float dt = 1f / rate;
            float contact = BodyActions.Duration(BodyAction.Reach) * BodyActions.Contact(BodyAction.Reach);
            var chest = new GameObject("Chest of drawers").AddComponent<StructureView>();
            chest.transform.SetParent(_body.transform);
            chest.Def = _content.Buildings.Values.First(d => d.Id == "loot_drawers");
            chest.transform.localPosition = Vector3.forward * .84f;
            chest.transform.localRotation = Quaternion.Euler(0, 180f, 0);
            HandHold handle = chest.DrawerKnob(side);
            Vector3 face = Vector3.ProjectOnPlane(handle.Point, Vector3.up).normalized;
            handle.Point = face * .45f + Vector3.up * handle.Point.y;
            Vector3 knob = handle.Point;
            _body.transform.forward = face;
            rig.Animate(0, false, true, dt);
            rig.PlayAction(BodyAction.Reach, knob, () => handle);
            Vector3 left = rig.GripPoint(false), right = rig.GripPoint(true);
            float peak = 0f, gap = 0f;
            for (int i = 1; i <= rate; ++i)
            {
                float t = i * dt - contact;
                if (t > dt) handle.Point = knob - handle.Palm * StructureView.DrawerTravel(0f, t - dt);
                rig.Animate(0, false, true, dt);
                Vector3 l = rig.GripPoint(false), r = rig.GripPoint(true);
                if (t >= 0f && t < dt) gap = Vector3.Distance(r, knob);
                float travel = Mathf.Max(Vector3.Distance(left, l), Vector3.Distance(right, r));
                if (t > 0) peak = Mathf.Max(peak, travel);
                left = l;
                right = r;
            }
            TestContext.WriteLine($"{rig.ModelName} side {side} {rate} Hz, drawer peak {peak * 100:F1} cm, gap {gap * 100:F1} cm");
            Assert.Less(gap, .015f);
            Assert.Less(peak, rate == 30 ? .14f : .06f);
        }

        [Test]
        public void AReachComesToRestAtTheGameplayContact([Values(false, true)] bool woman, [Values(.07f, .9f, 1.82f)] float height)
        {
            var rig = Make(woman);
            _body.transform.position = new Vector3(166, 19, 210);
            var point = _body.transform.position + new Vector3(.04f, height, .34f);
            var pelvis = rig.GetComponentsInChildren<Transform>().First(b => b.name == "pelvis");
            float standing = pelvis.position.y;
            rig.PlayAction(BodyAction.PickUp, point);
            float peak = 0f, gap = 1f, drop = 0f;
            Vector3 last = rig.GripPoint(true);
            float hit = BodyActions.Duration(BodyAction.PickUp) * BodyActions.Contact(BodyAction.PickUp);
            for (int i = 1; i < 75; i++)
            {
                rig.Animate(0f, false, true, Step);
                Vector3 now = rig.GripPoint(true);
                if (Vector3.Distance(last, now) > .143f) TestContext.WriteLine($"pickup spike {i} {last} {now}");
                peak = Mathf.Max(peak, Vector3.Distance(last, now));
                last = now;
                if (i != Mathf.CeilToInt(hit / Step)) continue;
                gap = Vector3.Distance(point, now);
                drop = standing - pelvis.position.y;
            }
            TestContext.WriteLine($"{rig.ModelName} pickup {height} m, gap {gap * 1000f:F1} mm, peak {peak * 1000f:F1} mm, drop {drop * 1000f:F1} mm");
            Assert.Less(gap, .01f);
            Assert.Less(peak, .12f);
            if (height > 1.3f) Assert.Less(drop, .048f);
            if (height < .2f) Assert.Greater(drop, .3f);
        }

        [Test]
        public void AHandReachesTheSurfaceBelowTheTopOfTheCollider([Values(false, true)] bool woman,
            [Values("armchair", "desk", "sideboard", "bench", "prep", "workbench", "bathtub", "toilet")] string kind)
        {
            var rig = Make(woman);
            var d = new Afterfall.Domain.World.PlanDecor { Kind = kind };
            Assert.IsTrue(d.TryVolume(out var size));
            var owner = new GameObject(kind);
            try
            {
                owner.transform.SetPositionAndRotation(new Vector3(3, size.Y * .5f, 4), Quaternion.Euler(0, -90, 0));
                var hit = owner.AddComponent<BoxCollider>();
                hit.size = new Vector3(size.X, size.Y, size.Z);
                FittingView.Attach(owner, kind);
                var from = owner.transform.TransformPoint(0, -size.Y * .5f, size.Z * .5f + .38f);
                Vector3 target = owner.GetComponent<FittingView>().TakePoint(from);
                float y = kind switch
                {
                    "armchair" => .47f, "desk" => .78f, "sideboard" => .83f, "bench" => .5f,
                    "prep" => .944f, "workbench" => .8875f, "bathtub" => .63f, _ => .49f
                };
                Assert.AreEqual(y, target.y, .002f);
                Vector3 forward = -owner.transform.forward;
                _body.transform.SetPositionAndRotation(from, Quaternion.LookRotation(forward));
                rig.PlayAction(BodyAction.Reach, target, () => new HandHold(target, Vector3.down, forward));
                float hitTime = BodyActions.Duration(BodyAction.Reach) * BodyActions.Contact(BodyAction.Reach);
                for (int i = 0; i < Mathf.CeilToInt(hitTime / Step); i++) rig.Animate(0, false, true, Step);
                float gap = Vector3.Distance(target, rig.GripPoint(true));
                TestContext.WriteLine($"{rig.ModelName} {kind} grip {gap * 1000f:F1} mm");
                Assert.Less(gap, .03f);
                Assert.Less(Vector3.Angle(rig.PalmDirection(true), Vector3.down), 20);
            }
            finally { Object.DestroyImmediate(owner); }
        }

        [Test]
        public void LeftHandSeatsTheRoundBeforeReturningToSupport([Values(false, true)] bool woman,
            [Values("pistol", "shotgun", "assault_rifle")] string id)
        {
            var rig = Make(woman, id);
            var gun = rig.Hand.Find("Held_" + id);
            var model = gun.GetChild(0);
            Vector3 seat = id == "shotgun" ? new Vector3(.107f, -.017f, 0f) :
                id == "assault_rifle" ? new Vector3(.096f, -.048f, 0f) : new Vector3(-.013f, -.052f, 0f);
            Vector3 support = model.InverseTransformPoint(rig.GripPoint(false));
            Vector3 last = rig.GripPoint(false);
            float hip = 2f, gap = 1f, peak = 0f;
            float butt = model.TransformPoint(new Vector3(-.36f, -.018f, 0f)).z;
            for (int i = 0; i < 28; i++)
            {
                rig.AimGun(Vector3.forward);
                rig.Animate(0f, false, true, Step);
                if (Vector3.Distance(last, rig.GripPoint(false)) > .14f) TestContext.WriteLine($"raise spike {i} {last} {rig.GripPoint(false)}");
                peak = Mathf.Max(peak, Vector3.Distance(last, rig.GripPoint(false)));
                last = rig.GripPoint(false);
            }
            Assert.Greater(rig.GunRaised, .99f);
            float aim = Vector3.Angle(model.right, Vector3.forward);
            rig.PlayAction(BodyAction.Reload);
            float hit = BodyActions.Duration(BodyAction.Reload) * BodyActions.Contact(BodyAction.Reload);
            for (int i = 1; i < 98; i++)
            {
                rig.Animate(0f, false, true, Step);
                Vector3 hand = rig.GripPoint(false);
                if (Vector3.Distance(last, hand) > .14f) TestContext.WriteLine($"loading spike {i} {last} {hand}");
                peak = Mathf.Max(peak, Vector3.Distance(last, hand));
                last = hand;
                if (i > 12 && i < 34) hip = Mathf.Min(hip, hand.y);
                if (i == 28) Assert.IsTrue(gun.Find("Loading").gameObject.activeInHierarchy);
                if (i == Mathf.CeilToInt(hit / Step))
                {
                    gap = Vector3.Distance(hand, model.TransformPoint(seat));
                    butt = Mathf.Min(butt, model.TransformPoint(new Vector3(-.36f, -.018f, 0f)).z);
                    TestContext.WriteLine($"seat {model.InverseTransformPoint(hand)}");
                }
            }
            TestContext.WriteLine($"{rig.ModelName} load {id}, gap {gap * 1000f:F1} mm, peak {peak * 1000f:F1} mm, hip {hip:F2} m, barrel {aim:F1} deg, heel {butt:F3}");
            Assert.Less(gap, .03f);
            if (id != "pistol") Assert.Greater(butt, .03f);
            Assert.Less(hip, 1.08f);
            Assert.Less(aim, 6f);
            Assert.Less(peak, .12f);
            Assert.IsFalse(gun.Find("Loading").gameObject.activeSelf);
            Assert.Less(Vector3.Distance(support, model.InverseTransformPoint(last)), .05f);
        }

        [Test]
        public void DrawingAndLoweringKeepBothWristsMoving([Values(false, true)] bool woman,
            [Values("pistol", "shotgun", "assault_rifle")] string id, [Values(false, true)] bool aim)
        {
            var rig = Make(woman);
            Vector3 l = rig.GripPoint(false), r = rig.GripPoint(true);
            float peak = 0f;
            for (int i = 0; i < 36; i++)
            {
                if (i == 0) rig.SetHeldItem(_content.Items.Get(id));
                if (i == 18) rig.SetHeldItem(null);
                if (aim && i < 18) rig.AimGun(Vector3.forward);
                rig.Animate(0f, false, true, 1f / 30f);
                if (aim && i == 3) Assert.Greater(rig.GunRaised, .9f);
                Vector3 left = rig.GripPoint(false), right = rig.GripPoint(true);
                peak = Mathf.Max(peak, Mathf.Max(Vector3.Distance(l, left), Vector3.Distance(r, right)));
                l = left;
                r = right;
            }
            TestContext.WriteLine($"{rig.ModelName} switch {id} aimed {aim} peak {peak * 1000f:F1} mm");
            Assert.Less(peak, .17f);
        }

        [Test]
        public void TheFreeHandJoinsTheAxeFromItsPreviousPosition([Values(false, true)] bool woman,
            [Values(0, 13, 30, 47, 62, 79, 91, 108)] int phase)
        {
            var rig = Make(woman, "canned_potato");
            _body.transform.SetPositionAndRotation(new Vector3(166, 19, 210), Quaternion.Euler(0, phase * 7f, 0));
            for (int i = 0; i < phase + 1; i++) rig.Animate(0f, false, true, 1f / 30f);
            Vector3 last = rig.GripPoint(false), fist = rig.GripPoint(true);
            rig.PlayAction(BodyAction.Chop, _body.transform.TransformPoint(new Vector3(0f, 1f, .75f)));
            rig.SetHeldItem(_content.Items.Get("metal_axe"));
            float peak = 0f;
            for (int i = 0; i < 7; i++)
            {
                rig.Animate(0f, false, true, 1f / 30f);
                Vector3 next = rig.GripPoint(false);
                peak = Mathf.Max(peak, Vector3.Distance(last, next), Vector3.Distance(fist, rig.GripPoint(true)));
                last = next;
                fist = rig.GripPoint(true);
            }
            TestContext.WriteLine($"{rig.ModelName} axe rise peak {peak * 1000f:F1} mm");
            Assert.Less(peak, .205f);
        }

        [Test]
        public void RimComesToTheMouth([Values(false, true)] bool woman, [Values("water_bottle", "canned_potato")] string id)
        {
            var rig = Make(woman, id);
            var model = rig.Hand.Find("Held_" + id).GetChild(0);
            var bounds = model.GetComponent<MeshFilter>().sharedMesh.bounds;
            var head = rig.GetComponentsInChildren<Transform>().First(b => b.name == "head");
            BodyAction action = id == "water_bottle" ? BodyAction.Drink : BodyAction.Eat;
            rig.PlayAction(action);
            int steps = Mathf.CeilToInt(BodyActions.Duration(action) * BodyActions.Contact(action) / Step);
            for (int i = 0; i < steps; i++) rig.Animate(0f, false, true, Step);
            Vector3 rim = model.TransformPoint(new Vector3(bounds.center.x, bounds.max.y, bounds.center.z));
            TestContext.WriteLine($"{rig.ModelName} {id} rim {rim} head {head.position} pitch {Vector3.Angle(model.up, Vector3.up):F1} deg");
            Assert.That(Vector3.Distance(head.position, rim), Is.InRange(.072f, .2f));
            Assert.Greater(Vector3.Angle(model.up, Vector3.up), action == BodyAction.Drink ? 90f : 45f);
        }
    }
}
