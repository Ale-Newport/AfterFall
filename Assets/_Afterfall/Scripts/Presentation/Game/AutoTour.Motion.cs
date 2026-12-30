using System;
using System.Collections;
using System.IO;
using System.Linq;
using Afterfall.Domain.Items;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Afterfall.Presentation
{
    /// <summary>
    /// Record the actual controller and both skinned bodies at 30 Hz. Use -afterfall-tour-scene motion with
    /// -afterfall-tour-motion hands,steps,actions,weapons and optionally -afterfall-tour-body survivor_f.
    /// Each reel has its own frame numbers and world-space trace. Time the scene separately from capture.
    /// </summary>
    public sealed partial class AutoTour
    {
        internal static bool SecondSurvivor => RequestedDirectory() != null && ArgumentOf("-afterfall-tour-body") == "survivor_f";

        private IEnumerator MotionScene(GameController gc)
        {
            string parts = ArgumentOf("-afterfall-tour-motion");
            if (string.IsNullOrEmpty(parts) || parts.StartsWith("-", StringComparison.Ordinal)) parts = "hands,steps,actions,weapons";
            var player = gc.Player;
            var rig = player.Rig;
            var session = gc.Session;
            var bag = session.Player.Inventory;
            int selected = session.Player.SelectedHotbar;
            var contents = Enumerable.Range(0, bag.SlotCount).Select(bag.GetSlot).ToArray();
            RemoveZombies(gc);
            SteadyBody(gc);
            SkipTo(gc, 10.0);
            OpenGround(gc, player.transform.position, out Vector3 spot, out Vector3 forward);
            StandAndLook(gc, spot, spot + forward * 10f);
            Instruments(gc, false);
            var side = SideCamera(gc);
            side.nearClipPlane = 0.015f;
            Keyboard keys = InputSystem.AddDevice<Keyboard>();
            Mouse mouse = InputSystem.AddDevice<Mouse>();
            var end = new WaitForEndOfFrame();
            float oldStep = Time.captureDeltaTime;
            var bones = rig.GetComponentsInChildren<Transform>();
            Transform Bone(string name) => bones.First(b => b.name == name);
            Transform left = Bone("foot_l"), right = Bone("foot_r"), lToe = Bone("ball_l"), rToe = Bone("ball_r");
            string folder = null;
            StreamWriter trace = null;
            int frame = 0;
            void InputFrame(bool aim, bool shoot, params Key[] held)
            {
                InputSystem.QueueStateEvent(keys, new KeyboardState(held));
                InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Right, aim).WithButton(MouseButton.Left, shoot));
            }
            IEnumerator Film(int count, string shot, bool aim = false, bool shoot = false, params Key[] held)
            {
                for (int i = 0; i < count; i++)
                {
                    InputFrame(aim, shoot && i == 0, held);
                    yield return null;
                    side.enabled = shot != "player";
                    bool support = shot == "left";
                    Transform body = rig.transform;
                    if (shot == "right" || support)
                    {
                        side.fieldOfView = 34f;
                        Vector3 focus = rig.GripPoint(!support);
                        Look(side, focus + body.right * (support ? -.39f : .39f) + body.forward * .32f + Vector3.up * .09f, focus);
                    }
                    else if (side.enabled)
                    {
                        bool full = shot == "side";
                        side.fieldOfView = full ? 40f : 33f;
                        Vector3 focus = body.position + Vector3.up * (full ? .97f : 1.21f) + body.forward * (full ? 0f : .22f);
                        Look(side, focus + Vector3.Cross(Vector3.up, forward) * (full ? 3f : -2f) + forward * (full ? .82f : 1.12f) + Vector3.up * .2f, focus);
                    }
                    yield return end;
                    var image = ScreenCapture.CaptureScreenshotAsTexture();
                    try { File.WriteAllBytes(Path.Combine(folder, $"{frame:D4}.jpg"), image.EncodeToJPG(94)); }
                    finally { Destroy(image); }
                    string Point(Vector3 v) => FormattableString.Invariant($",{v.x:F5},{v.y:F5},{v.z:F5}");
                    trace.WriteLine($"{frame},{shot},{string.Join("+", held)},{aim},{shoot && i == 0},{player.IsGrounded},{rig.Action},{rig.HeldItem}" +
                        Point(body.position) + Point(left.position) + Point(right.position) + Point(lToe.position) + Point(rToe.position) +
                        Point(rig.GripPoint(false)) + Point(rig.GripPoint(true)));
                    frame++;
                }
            }
            void Hold(string id)
            {
                var gun = id == "" ? null : session.Content.Items.Get(id).Firearm;
                TakeInHand(session, id, gun == null ? default : new ItemState(rounds: 2, magazine: gun.Magazine));
                if (gun == null) return;
                if (string.IsNullOrEmpty(gun.Magazine)) Grant(bag, gun.Ammo, 6);
                else bag.TryAdd(gun.Magazine, 1, -1, new ItemState(rounds: 5));
            }
            try
            {
                yield return Seconds(1f);
                Check(rig.ModelName == (SecondSurvivor ? "survivor_f" : "survivor_m"), $"Motion study of {rig.ModelName} at {Screen.width} x {Screen.height}");
                Hold("water_bottle");
                yield return Seconds(.6f);
                yield return MeasureFrames("motion, bottle in the field", 4f);
                Time.captureDeltaTime = 1f / 30;
                foreach (string part in parts.Split(','))
                {
                    if (part != "hands" && part != "steps" && part != "actions" && part != "weapons")
                    {
                        Check(false, $"Unknown reel {part}");
                        continue;
                    }
                    folder = Path.Combine(_dir, part);
                    Directory.CreateDirectory(folder);
                    frame = 0;
                    StandAndLook(gc, spot, spot + forward * 10f);
                    Hold("");
                    InputFrame(true, false);
                    for (int i = 0; i < 20; i++) yield return null;
                    InputFrame(false, false);
                    yield return null;
                    using (trace = new StreamWriter(folder + ".csv"))
                    {
                        trace.WriteLine("frame,view,keys,aim,fire,grounded,action,item,x,y,z,lx,ly,lz,rx,ry,rz,ltx,lty,ltz,rtx,rty,rtz,lhx,lhy,lhz,rhx,rhy,rhz");
                        if (part == "hands")
                        {
                            yield return Film(24, "right");
                            foreach (string id in new[] { "water_bottle", "metal_axe", "jerrycan", "book_carpentry", "canned_potato", "key", "pistol", "shotgun" })
                            {
                                Hold(id);
                                yield return Film(30, "right", id == "shotgun" || id == "pistol");
                            }
                            yield return Film(30, "left", true);
                            Hold("canned_potato");
                            yield return Film(14, "upper");
                            Vector3 counter = player.transform.position + rig.transform.forward * .44f + Vector3.up * .95f;
                            player.Act(BodyAction.Reach, counter, () => new HandHold(counter, Vector3.down, rig.transform.forward));
                            yield return Film(34, "upper");
                        }
                        if (part == "steps")
                        {
                            yield return Film(14, "side");
                            yield return Film(1, "side", false, false, Key.LeftAlt, Key.W);
                            yield return Film(42, "side", false, false, Key.W);
                            yield return Film(1, "side", false, false, Key.LeftAlt, Key.W);
                            yield return Film(29, "side", false, false, Key.W);
                            yield return Film(20, "side", false, false, Key.W, Key.LeftShift);
                            Check(player.IsSprinting, "Sprint binding active");
                            yield return Film(1, "side", false, false, Key.W, Key.LeftShift, Key.Space);
                            yield return Film(17, "side", false, false, Key.W, Key.LeftShift);
                            yield return Film(26, "side");
                            yield return Film(1, "side", false, false, Key.Space);
                            yield return Film(38, "side");
                            yield return Film(30, "player", true, false, Key.S);
                            yield return Film(20, "player", true, false, Key.A);
                            yield return Film(20, "player", true, false, Key.D);
                            yield return Film(1, "side", false, false, Key.C);
                            yield return Film(39, "side", false, false, Key.S);
                            Check(player.IsCrouching, "Crouch binding active");
                            yield return Film(1, "side", false, false, Key.C);
                            yield return Film(18, "side");
                        }
                        if (part == "actions")
                        {
                            foreach (float height in new[] { .07f, .9f, 1.82f })
                            {
                                Vector3 target = player.transform.position + forward * .47f + Vector3.up * height;
                                player.Act(BodyAction.PickUp, target);
                                yield return Film(44, "side");
                            }
                            foreach (var use in new[] { ("water_bottle", BodyAction.Drink), ("canned_potato", BodyAction.Eat), ("metal_axe", BodyAction.Chop) })
                            {
                                Hold(use.Item1);
                                player.Act(use.Item2, player.transform.position + forward * .75f + Vector3.up);
                                yield return Film(46, use.Item2 == BodyAction.Chop ? "side" : "upper");
                            }
                        }
                        if (part == "weapons")
                        {
                            foreach (string gun in new[] { "pistol", "shotgun", "assault_rifle" })
                            {
                                Hold(gun);
                                yield return Film(18, "upper");
                                yield return Film(19, "upper", true, false, Key.D);
                                yield return Film(19, "upper", true, true);
                                yield return Film(8, "upper");
                                yield return Film(1, "upper", false, false, Key.R);
                                yield return Film(61, "upper");
                                Hold("");
                                yield return Film(12, "upper");
                            }
                        }
                        Line($"{part}: {frame} frames, 30 Hz");
                    }
                }
            }
            finally
            {
                Time.captureDeltaTime = oldStep;
                InputSystem.RemoveDevice(mouse);
                InputSystem.RemoveDevice(keys);
                Instruments(gc, true);
                Destroy(side.gameObject);
                for (int i = 0; i < contents.Length; i++) bag.SetSlotRaw(i, contents[i]);
                session.SelectHotbar(selected);
            }
        }
    }
}
