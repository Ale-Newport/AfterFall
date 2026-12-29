using System.Collections.Generic;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The living on duty, to be told from everybody else at a glance: a soldier in camouflage with helmet and vest, and a
    /// volunteer with a bright safety vest over her own clothes.
    /// </summary>
    public sealed partial class HumanoidRig
    {
        private void PutOnDuty(BodyKind kind, Transform model, List<Renderer> clothes)
        {
            if (kind != BodyKind.Aid)
            {
                TakePegs(model);
                PutOn(MeshFactory.InfectedKit(kind));
                return;
            }
            var gear = new GameObject("Vest").transform;
            gear.SetParent(_chest, false);
            gear.SetParent(_skin.Chest, true);
            Dress(gear, MeshFactory.SafetyVest(TorsoShape.Of(ModelName, gear, _skin.Chest, clothes)), "Chest");
        }
    }
}
