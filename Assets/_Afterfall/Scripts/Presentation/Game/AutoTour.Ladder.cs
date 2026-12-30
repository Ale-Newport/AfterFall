using System.Collections;
using Afterfall.Core;
using Afterfall.Domain.World;
using Afterfall.Services;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>The scripted tour's ladder scene: up the farm silo's caged ladder to its landing and back down.</summary>
    public sealed partial class AutoTour
    {
        private static string Fmt3(Vector3 v) => $"({v.x:0.00}, {v.y:0.00}, {v.z:0.00})";

        private IEnumerator LadderScene(GameController gc) => LadderTrip(gc, null);

        private IEnumerator LadderMovie(GameController gc)
        {
            Check(gc.Player.Rig.ModelName == (SecondSurvivor ? "survivor_f" : "survivor_m"),
                $"Ladder motion with {gc.Player.Rig.ModelName} at {Screen.width} x {Screen.height}");
            float step = Time.captureDeltaTime;
            Camera side = SideCamera(gc);
            try
            {
                Instruments(gc, false);
                Time.captureDeltaTime = 1f / 30f;
                side.fieldOfView = 54f;
                yield return LadderTrip(gc, side);
            }
            finally
            {
                Time.captureDeltaTime = step;
                gc.Player.SetScriptedMove(Vector2.zero, false);
                Instruments(gc, true);
                Destroy(side.gameObject);
            }
        }

        private IEnumerator RungFrame(Ladder ladder, Camera view, float height, string reel, int frame)
        {
            Vector3 at = ladder.transform.TransformPoint(new Vector3(0, height + 1.45f, .12f));
            Look(view, at + ladder.transform.TransformDirection(new Vector3(reel == "up" ? -1.12f : 1.12f, .06f, .06f)), at);
            view.enabled = true;
            yield return new WaitForEndOfFrame();
            var image = ScreenCapture.CaptureScreenshotAsTexture();
            try
            {
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(_dir, $"{reel}-{frame:D3}.jpg"), image.EncodeToJPG(95));
            }
            finally { Destroy(image); }
        }

        private IEnumerator LadderTrip(GameController gc, Camera view)
        {
            GameSession s = gc.Session;
            Vector3 farm = new Vec3(284f, 0f, 124f).ToUnity();
            Ladder ladder = null;
            float best = float.MaxValue;
            foreach (Ladder l in FindObjectsByType<Ladder>(FindObjectsSortMode.None))
            {
                Vector3 d = l.transform.position - farm;
                d.y = 0f;
                if (d.magnitude < best)
                {
                    best = d.magnitude;
                    ladder = l;
                }
            }
            if (ladder == null)
            {
                Check(false, "Found the silo's ladder to climb");
                yield break;
            }
            // Bare hands, both for the rungs.
            int hotbarBefore = s.Player.SelectedHotbar;
            for (int i = 0; i < PlayerState.HotbarSize; i++)
                if (s.Player.Inventory.GetSlot(i).IsEmpty)
                {
                    s.SelectHotbar(i);
                    break;
                }
            Vector3 foot = ladder.Stance(0f) + ladder.transform.forward * 0.9f;
            StandAndLook(gc, foot, ladder.Stance(1.5f));
            yield return Seconds(0.4f);
            string prompt = ladder.Prompt(gc);
            ladder.Interact(gc);
            Check(gc.Player.Climbing, $"At the foot of the silo's ladder ({prompt}) the survivor gets on it");
            float side = ladder.transform.eulerAngles.y + 180f;
            gc.CameraRig.Look(side + 75f, 8f);

            gc.Player.SetScriptedMove(Vector2.up, false);
            float until = Time.realtimeSinceStartup + P(30f);
            float top = ladder.transform.TransformPoint(new Vector3(0f, ladder.TopY, 0f)).y;
            int upFrames = 0, downFrames = 0;
            float handGap = 0f, footGap = 0f, palm = 0f, topGap = 0f, folded = 9f;
            string handWorst = "", palmWorst = "", footWorst = "";
            int frames = 0;
            bool midShot = false, topShot = false;
            while (Time.realtimeSinceStartup < until && gc.Player.Climbing)
            {
                PlayerCharacter p = gc.Player;
                if (p.OnRungs && p.Rig.ClimbWeight >= .99f)
                {
                    frames++;
                    float up = p.transform.position.y - (top - ladder.TopY);
                    for (int h = 0; h < 2; h++)
                    {
                        bool right = h == 1;
                        HandHold hold = right ? p.ClimbHandR : p.ClimbHandL;
                        Vector3 ankle = right ? p.ClimbAnkleR : p.ClimbAnkleL;
                        float g = Vector3.Distance(p.Rig.GripPoint(right), hold.Point);
                        float a = Vector3.Angle(p.Rig.PalmDirection(right), hold.Palm);
                        float fg = Vector3.Distance(p.Rig.AnklePosition(right), ankle);
                        string which = $"{(right ? "right" : "left")} at {up:0.00} m up";
                        if (ladder.AtStiles(up) >= 1f)
                        {
                            topGap = Mathf.Max(topGap, g);
                            folded = Mathf.Min(folded, Vector3.Distance(p.Rig.ShoulderPosition(right), hold.Point));
                        }
                        if (g > handGap)
                        {
                            handGap = g;
                            handWorst = $"{which}: hold {Fmt3(ladder.transform.InverseTransformPoint(hold.Point))}, palm at {Fmt3(ladder.transform.InverseTransformPoint(p.Rig.GripPoint(right)))}, shoulder {Fmt3(ladder.transform.InverseTransformPoint(p.Rig.ShoulderPosition(right)))}";
                        }
                        if (a > palm)
                        {
                            palm = a;
                            palmWorst = $"{which}: wanted {Fmt3(ladder.transform.InverseTransformDirection(hold.Palm))}, got {Fmt3(ladder.transform.InverseTransformDirection(p.Rig.PalmDirection(right)))}";
                        }
                        if (fg > footGap)
                        {
                            footGap = fg;
                            footWorst = $"{which}: mark {Fmt3(ladder.transform.InverseTransformPoint(ankle))}, ankle {Fmt3(ladder.transform.InverseTransformPoint(p.Rig.AnklePosition(right)))}";
                        }
                    }
                    if (view != null && up >= ladder.TopY - 2.4f)
                        yield return RungFrame(ladder, view, up, "up", upFrames++);
                    if (view == null && !midShot && up > 4f)
                    {
                        midShot = true;
                        gc.CameraRig.Look(side + 75f, 8f);
                        yield return Capture("55a_climbing_the_silo_ladder");
                        continue;
                    }
                    if (view == null && !topShot && up > ladder.TopY - 0.35f)
                    {
                        topShot = true;
                        gc.CameraRig.Look(side - 60f, 18f);
                        yield return Capture("55b_top_of_the_silo_ladder");
                        continue;
                    }
                }
                yield return null;
            }
            gc.Player.SetScriptedMove(Vector2.zero, false);
            if (view != null) view.enabled = false;
            Line($"  worst hand {handWorst}; worst palm {palmWorst}; worst foot {footWorst} (ladder frame: x along the rungs, y up, z out)");
            Check(frames > 100 && handGap < .001f && footGap < .06f && palm < 1f,
                $"Climbed the silo's ladder hand over hand ({frames} frames on the rungs; worst grip {handGap * 1000f:F2} mm, palm {palm:F2}°, ankle {footGap * 1000f:F2} mm)");
            Check(topGap < .001f && folded > .3f && folded < 9f, $"Over the last rungs the hands close round the uprights (at worst {topGap * 1000f:F2} mm from their holds) with room for the arms (a shoulder never nearer than {folded:0.00} m to its hold)");
            yield return Seconds(0.6f);
            Vector3 at = gc.Player.transform.position;
            Check(!gc.Player.Climbing && gc.Player.IsGrounded && Mathf.Abs(at.y - top) < 0.15f,
                $"Stepped off onto the landing at the top ({at.y - (top - ladder.TopY):0.00} m up, the landing at {ladder.TopY:0.00} m; standing on it: {gc.Player.IsGrounded})");
            gc.CameraRig.Look(ladder.transform.eulerAngles.y + 200f, 22f);
            yield return Seconds(0.3f);
            yield return Capture("55c_on_the_silo_landing");

            // Down again from the landing.
            prompt = ladder.Prompt(gc);
            ladder.Interact(gc);
            Check(gc.Player.Climbing, $"On the landing ({prompt}) the survivor gets back on the ladder");
            gc.Player.SetScriptedMove(Vector2.down, false);
            until = Time.realtimeSinceStartup + P(30f);
            float downGap = 0f, downPalm = 0f;
            int samples = 0;
            while (Time.realtimeSinceStartup < until && gc.Player.Climbing)
            {
                PlayerCharacter p = gc.Player;
                if (p.OnRungs && p.Rig.ClimbWeight >= .99f)
                {
                    samples++;
                    for (int h = 0; h < 2; h++)
                    {
                        HandHold hold = h == 0 ? p.ClimbHandL : p.ClimbHandR;
                        downGap = Mathf.Max(downGap, Vector3.Distance(p.Rig.GripPoint(h != 0), hold.Point));
                        downPalm = Mathf.Max(downPalm, Vector3.Angle(p.Rig.PalmDirection(h != 0), hold.Palm));
                    }
                    float up = p.transform.position.y - (top - ladder.TopY);
                    if (view != null && up >= ladder.TopY - 2.4f)
                        yield return RungFrame(ladder, view, up, "down", downFrames++);
                    else if (view != null) view.enabled = false;
                }
                yield return null;
            }
            Check(samples > 100 && downGap < .001f && downPalm < 1f,
                $"Descending the ladder ({samples} frames, worst grip {downGap * 1000f:F2} mm, palm {downPalm:F2}°)");
            if (view != null) Check(upFrames > 100 && downFrames > 100, $"Recorded {upFrames} frames up and {downFrames} down");
            gc.Player.SetScriptedMove(Vector2.zero, false);
            yield return Seconds(0.4f);
            at = gc.Player.transform.position;
            float ground = gc.GroundHeight(at);
            Check(!gc.Player.Climbing && gc.Player.IsGrounded && Mathf.Abs(at.y - ground) < 0.3f && Vector3.Distance(Flat(at), Flat(ladder.Stance(0f))) < 0.5f,
                $"Climbed back down and stepped off at the foot ({at.y - ground:0.00} m above the ground, {Vector3.Distance(Flat(at), Flat(ladder.Stance(0f))):0.00} m from the foot)");
            s.SelectHotbar(hotbarBefore);
        }
    }
}
