using System;
using System.Collections;
using System.IO;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Items;
using Afterfall.Domain.World;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Afterfall.Presentation
{
    /// <summary>
    /// Record the actual controller and both skinned bodies at 30 Hz. Use -afterfall-tour-scene motion with
    /// -afterfall-tour-motion hands,steps,traverse,treads,sill,actions,work,weapons,load and optionally -afterfall-tour-body survivor_f.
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
            // The recording uses the normal bindings with virtual devices. Do not lose
            // key releases when a different window becomes active between frames.
            InputSettings.BackgroundBehavior background = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            Keyboard keys = InputSystem.AddDevice<Keyboard>();
            Mouse mouse = InputSystem.AddDevice<Mouse>();
            var end = new WaitForEndOfFrame();
            float oldStep = Time.captureDeltaTime;
            var bones = rig.GetComponentsInChildren<Transform>();
            Transform Bone(string name) => bones.First(b => b.name == name);
            Transform left = Bone("foot_l"), right = Bone("foot_r"), lToe = Bone("ball_l"), rToe = Bone("ball_r");
            string folder = null;
            StreamWriter trace = null;
            int frame = 0, onStairs = 0;
            PlacedPlan stairs = null;
            bool weapons = false;
            Vector3 viewAxis = forward;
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
                    else if (shot == "treads")
                    {
                        side.fieldOfView = 57f;
                        Vector3 focus = body.position + Vector3.up * .74f;
                        Look(side, focus - viewAxis * 1.47f + Vector3.Cross(Vector3.up, viewAxis) * .46f - Vector3.up * .06f, focus);
                    }
                    else if (shot == "mechanism")
                    {
                        side.fieldOfView = 42f;
                        Vector3 focus = body.position + Vector3.up * 1.18f + body.forward * .3f;
                        Look(side, focus - body.right * .86f + body.forward * .17f + Vector3.up * .32f, focus);
                    }
                    else if (shot == "window") { /* The camera stays outside the frame. */ }
                    else if (side.enabled)
                    {
                        bool full = shot == "side";
                        // The axe head clears the raised fist by more than half a meter.
                        side.fieldOfView = full ? (rig.HeldItem == "metal_axe" ? 46f : 40f) : 33f;
                        Vector3 focus = body.position + Vector3.up * (full ? .97f : 1.21f) + body.forward * (full ? 0f : .22f);
                        Look(side, focus + Vector3.Cross(Vector3.up, viewAxis) * (full ? 3f : weapons ? 2f : -2f) + viewAxis * (full ? .82f : 1.12f) + Vector3.up * .2f, focus);
                    }
                    yield return end;
                    // The low camera is behind the brick wall before the first and after the last tread.
                    // Walk the entire path, but record only the part between those two cuts.
                    if (shot == "treads")
                    {
                        int tick = onStairs++;
                        if (tick < 10 || tick >= 190) continue;
                    }
                    var image = ScreenCapture.CaptureScreenshotAsTexture();
                    try { File.WriteAllBytes(Path.Combine(folder, $"{frame:D4}.jpg"), image.EncodeToJPG(94)); }
                    finally { Destroy(image); }
                    string Point(Vector3 v) => FormattableString.Invariant($",{v.x:F5},{v.y:F5},{v.z:F5}");
                    Camera view = side.enabled ? side : gc.CameraRig.Camera;
                    Vector3 bootL = view.WorldToViewportPoint(lToe.position);
                    Vector3 bootR = view.WorldToViewportPoint(rToe.position);
                    float gap = -1f;
                    if (StairRails.Find(stairs, player.transform.position, player.transform.forward, out HandHold rail, out bool rr) &&
                        rig.RailWeight(rr) > .95f) gap = Vector3.Distance(rig.GripPoint(rr), rail.Point);
                    trace.WriteLine($"{frame},{shot},{string.Join("+", held)},{aim},{shoot && i == 0},{player.IsGrounded},{rig.Action},{rig.HeldItem}" +
                        Point(body.position) + Point(left.position) + Point(right.position) + Point(lToe.position) + Point(rToe.position) +
                        Point(rig.GripPoint(false)) + Point(rig.GripPoint(true)) +
                        FormattableString.Invariant($",{rig.StepPhase:F4},{rig.Supporting(false)},{rig.Supporting(true)},{rig.SteppingOver},{gap:F5}") + Point(bootL) + Point(bootR) + Point(view.transform.position));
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
                    if (part != "hands" && part != "steps" && part != "actions" && part != "weapons" && part != "traverse" && part != "treads" && part != "sill" && part != "work" && part != "load")
                    {
                        Check(false, $"Unknown reel {part}");
                        continue;
                    }
                    folder = Path.Combine(_dir, part);
                    Directory.CreateDirectory(folder);
                    frame = onStairs = 0;
                    stairs = null;
                    weapons = part == "weapons";
                    viewAxis = forward;
                    StandAndLook(gc, spot, spot + forward * 10f);
                    Hold("");
                    InputFrame(true, false);
                    for (int i = 0; i < 20; i++) yield return null;
                    InputFrame(false, false);
                    yield return null;
                    using (trace = new StreamWriter(folder + ".csv"))
                    {
                        trace.WriteLine("frame,view,keys,aim,fire,grounded,action,item,x,y,z,lx,ly,lz,rx,ry,rz,ltx,lty,ltz,rtx,rty,rtz,lhx,lhy,lhz,rhx,rhy,rhz,phase,plantL,plantR,barrier,railGap,vlx,vly,vlz,vrx,vry,vrz,cx,cy,cz");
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
                        if (part == "traverse")
                        {
                            // A low barrier with a real collider. Keep the controller, gravity and stamina rules in charge.
                            var hurdle = GameObject.CreatePrimitive(PrimitiveType.Cube);
                            try
                            {
                                Vector3 basePoint = Ground(gc, spot + forward * 2.45f) - .05f * Vector3.up;
                                hurdle.layer = Layers.Prop;
                                hurdle.transform.SetPositionAndRotation(basePoint + .285f * Vector3.up, Quaternion.LookRotation(forward));
                                hurdle.transform.localScale = new Vector3(1.8f, .57f, .22f);
                                hurdle.GetComponent<Renderer>().sharedMaterial = MaterialLibrary.Surface(Art.Surface.Wood, new Color(.46f, .33f, .2f));
                                yield return Film(13, "side", false, false, Key.W);
                                yield return Film(1, "side", false, false, Key.W, Key.Space);
                                yield return Film(24, "side", false, false, Key.W);
                                yield return Film(18, "side");
                                Check(Vector3.Dot(player.transform.position - basePoint, forward) > .5f && player.IsGrounded, "Cleared the low barrier on foot");
                            }
                            finally { Destroy(hurdle); }
                        }
                        if (part == "traverse" || part == "treads")
                        {
                            string angle = part == "traverse" ? "player" : "treads";
                            PlacedPlan apt = stairs = session.World.Layout.Plans.First();
                            Vector3 At(float z, int floor) => apt.ToWorld(-6.9f, z, floor).ToUnity();
                            viewAxis = Quaternion.Euler(0, apt.Yaw, 0) * Vector3.forward;
                            StandAndLook(gc, At(-4.8f, 0), At(2f, 1));
                            yield return Seconds(.6f);
                            yield return Film(1, angle, false, false, Key.W, Key.LeftAlt);
                            yield return Film(95, angle, false, false, Key.W);
                            yield return Film(14, angle);
                            Check(player.transform.position.y > At(2f, 1).y - .3f, "Climbed to the landing with the walk binding");
                            StandAndLook(gc, At(2.15f, 1), At(-4.8f, 0));
                            yield return Seconds(.6f);
                            yield return Film(92, angle, false, false, Key.W);
                            yield return Film(1, angle, false, false, Key.LeftAlt);
                            yield return Film(15, angle);
                            Check(player.transform.position.y < At(-4.8f, 0).y + .45f, "Walked back down to the hall");
                        }
                        if (part == "sill")
                        {
                            var house = session.World.Layout.Plans.First();
                            Vector3 near = house.Origin.ToUnity();
                            StandAndLook(gc, Ground(gc, near + forward * 9f), near);
                            yield return Seconds(1f);
                            var candidates = session.World.Layout.Plans.OrderBy(h => (h.Origin.ToUnity() - near).sqrMagnitude)
                                .SelectMany(h => PlanWindows.On(h.Plan, 0).Where(w => !w.Fixed).Select(w => new WindowSite(h, w)))
                                .Where(w => WindowPane.At(w.Key) != null && session.Windows.TryWay(w, true, session.Windows.Ground, out _, out _, out _)).Take(1).ToArray();
                            Check(candidates.Length > 0, "A ground floor window has clear landings on both sides");
                            if (candidates.Length > 0)
                            {
                                WindowSite window = candidates[0];
                                yield return AtWindow(gc, window, true, .9f);
                                WindowPane pane = WindowPane.At(window.Key);
                                gc.UseWindow(pane);
                                for (int i = 0; i < 180 && !WindowRules.Open(session.World.WindowAt(window.Key)); i++)
                                {
                                    gc.EaseWindow(pane, Time.deltaTime);
                                    yield return null;
                                }
                                yield return Seconds(.75f);
                                PlaceInside(side, window, 2.6f, 1.15f);
                                yield return Film(8, "window");
                                Check(gc.ClimbWindow(pane), "Began climbing through " + window.Key);
                                yield return Film(62, "window");
                                Check(window.Outward(session.Player.Position) > 0f && player.IsGrounded, "Came down outside the window");
                            }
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
                        if (part == "work")
                        {
                            var dresser = new GameObject("Drawer study");
                            try
                            {
                                var def = session.Content.Buildings.Values.First(d => d.Id == "loot_drawers");
                                dresser.transform.SetPositionAndRotation(player.transform.position + forward * .84f, Quaternion.LookRotation(-forward));
                                StructureVisuals.Build(dresser.transform, def, null, true);
                                Shapes.SetLayerRecursive(dresser, Layers.Structure);
                                var piece = dresser.AddComponent<StructureView>();
                                piece.Game = gc;
                                piece.Def = def;
                                piece.BuiltComplete = true;
                                yield return Film(7, "side");
                                player.TakeFrom(piece, false);
                                yield return Film(38, "side");
                            }
                            finally { Destroy(dresser); }
                            StandAndLook(gc, spot, spot + forward * 5f);
                            Hold("jerrycan");
                            yield return Film(14, "side");
                            yield return Film(29, "side", false, false, Key.W);
                            yield return Film(15, "side");
                            Hold("");
                            PlacedPlan apt = stairs = session.World.Layout.Plans.First();
                            Structure door = session.World.Structures.Values.First(x => x.SeedKey == apt.Plan.Id + ":door:entrance");
                            viewAxis = Quaternion.Euler(0, apt.Yaw, 0) * Vector3.forward;
                            StandAndLook(gc, apt.ToWorld(-3f, apt.Plan.Depth * .5f + 1.2f, 0).ToUnity(), door.Position.ToUnity());
                            yield return Seconds(1.5f);
                            yield return Film(6, "side");
                            gc.Sync.StructureViewOf(door.Id).Interact(gc);
                            yield return Film(57, "side");
                            Check(door.DoorOpen, "The hand released the entrance latch");
                        }
                        if (part == "load")
                        {
                            foreach (string gun in new[] { "pistol", "shotgun", "assault_rifle" })
                            {
                                Hold(gun);
                                yield return Film(18, "mechanism");
                                yield return Film(1, "mechanism", false, false, Key.R);
                                yield return Film(49, "mechanism");
                                Hold("");
                                yield return Film(12, "mechanism");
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
                InputSystem.settings.backgroundBehavior = background;
                Instruments(gc, true);
                Destroy(side.gameObject);
                for (int i = 0; i < contents.Length; i++) bag.SetSlotRaw(i, contents[i]);
                session.SelectHotbar(selected);
            }
        }
    }
}
