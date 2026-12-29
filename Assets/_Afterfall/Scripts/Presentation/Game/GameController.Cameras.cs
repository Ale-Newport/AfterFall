using System.Collections;
using Afterfall.Core;
using UnityEngine;

namespace Afterfall.Presentation
{
    // Cameras: raised to the eye; the shutter clicks, with a flash, at the contact moment.
    public sealed partial class GameController
    {
        private bool _photoPending;

        /// <summary>
        /// Takes a photograph with the camera in <paramref name="slot"/>: the survivor raises it to the eye
        /// (<see cref="BodyAction.Reach"/>) and <see cref="Services.GameSession.TakePhoto"/> happens at the contact moment.
        /// </summary>
        public OpResult TakePhoto(int slot)
        {
            if (Busy() || _photoPending) return OpResult.Fail("busy", "");
            string problem = Session.CameraProblem(slot);
            if (problem.Length > 0) return OpResult.Fail("camera", problem);
            string itemId = Session.Player.Inventory.GetSlot(slot).ItemId;
            Transform t = Player.transform;
            // To the eye wherever the head is, however tall the survivor and whether they crouch.
            HumanoidRig rig = Player.Rig;
            float contact = Player.ActWith(itemId, BodyAction.Reach, t.position + t.forward * 0.5f + Vector3.up * 1.5f, rig.CameraHold);
            StartCoroutine(ShutterAt(itemId, slot, contact));
            return OpResult.Success("");
        }

        private IEnumerator ShutterAt(string itemId, int slot, float delay)
        {
            _photoPending = true;
            if (delay > 0f) yield return new WaitForSeconds(delay);
            _photoPending = false;
            OpResult r = Session.Player.Inventory.GetSlot(slot).ItemId != itemId ? OpResult.Fail("moved", "It is no longer in that slot.") : Session.TakePhoto(slot);
            if (!r.Ok)
            {
                Warn(r);
                yield break;
            }
            // The flash: a short burst of white light in front of the camera.
            var go = new GameObject("Camera flash");
            go.transform.position = Player.Rig.CameraHold().Point + Player.transform.forward * 0.2f;
            Light flash = go.AddComponent<Light>();
            flash.type = LightType.Point;
            flash.range = 9f;
            flash.color = new Color(0.95f, 0.97f, 1f);
            flash.shadows = LightShadows.None;
            const float life = 0.18f;
            float start = Time.time;
            while (Time.time - start < life)
            {
                flash.intensity = 7f * (1f - (Time.time - start) / life);
                yield return null;
            }
            Destroy(go);
        }
    }
}
