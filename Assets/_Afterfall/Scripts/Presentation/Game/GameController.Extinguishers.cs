using System.Collections;
using Afterfall.Core;
using UnityEngine;

namespace Afterfall.Presentation
{
    // Fire extinguishers: the nozzle pointed and squeezed; the fires go out at the contact moment, in a cloud of powder.
    public sealed partial class GameController
    {
        private bool _sprayPending;

        /// <summary>
        /// Sprays the extinguisher in <paramref name="slot"/> ahead: the survivor points it (<see cref="BodyAction.Reach"/>)
        /// and <see cref="Services.GameSession.Extinguish"/> happens at the contact moment. A burst that cannot happen says
        /// why at once, without the motion.
        /// </summary>
        public OpResult Extinguish(int slot)
        {
            if (Busy() || _sprayPending) return OpResult.Fail("busy", "");
            string problem = Session.ExtinguisherProblem(slot);
            if (problem.Length > 0) return OpResult.Fail("extinguish", problem);
            string itemId = Session.Player.Inventory.GetSlot(slot).ItemId;
            Transform t = Player.transform;
            float contact = Player.Act(BodyAction.Reach, t.position + t.forward * 0.6f + Vector3.up * 1.1f);
            StartCoroutine(SprayAt(itemId, slot, contact));
            return OpResult.Success("");
        }

        private IEnumerator SprayAt(string itemId, int slot, float delay)
        {
            _sprayPending = true;
            if (delay > 0f) yield return new WaitForSeconds(delay);
            _sprayPending = false;
            OpResult r = Session.Player.Inventory.GetSlot(slot).ItemId != itemId ? OpResult.Fail("moved", "It is no longer in that slot.") : Session.Extinguish(slot);
            if (!r.Ok)
            {
                Warn(r);
                yield break;
            }
            Audio.PlayAt("extinguisher", Player.transform.position + Player.transform.forward * 0.6f + Vector3.up, 1f);
            // The powder: a white cloud rolling out along the burst, thinning as it settles.
            Transform t = Player.transform;
            Vector3 forward = t.forward, right = t.right;
            Vector3 from = t.position + forward * 0.6f + Vector3.up * 1.0f;
            var cloud = new GameObject("Extinguisher powder");
            cloud.transform.position = from;
            Material powder = MaterialLibrary.Surface(Art.Surface.Plaster, new Color(0.95f, 0.95f, 0.93f));
            var puffs = new Transform[9];
            for (int i = 0; i < puffs.Length; i++)
            {
                GameObject p = Shapes.Mesh(cloud.transform, "Puff", MeshFactory.Sphere(1), powder, Vector3.zero, null, false);
                puffs[i] = p.transform;
            }
            const float life = 1.6f;
            float start = Time.time;
            while (Time.time - start < life)
            {
                float u = (Time.time - start) / life;
                for (int i = 0; i < puffs.Length; i++)
                {
                    float k = (i + 1f) / puffs.Length;
                    float reach = Mathf.Min(u * 2.2f, 1f) * 3.6f * k;
                    puffs[i].position = from + forward * reach + Vector3.up * (-0.8f * k * Mathf.Min(u * 2f, 1f)) + right * (Mathf.Sin(i * 2.3f) * 0.25f * k);
                    puffs[i].localScale = Vector3.one * (0.25f + 0.9f * k * u) * (1f - u * u * 0.6f);
                }
                yield return null;
            }
            Destroy(cloud);
        }
    }
}
