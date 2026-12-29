using Afterfall.Presentation;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Afterfall.Tests.PlayMode
{
    /// <summary>Whoever stands where a body lies, infected or not, stands on its trunk and not in it.</summary>
    public class FeetOnBodiesTests
    {
        private GameObject _host, _dead;

        [SetUp]
        public void Prepare()
        {
            _host = new GameObject("Standing");
            _dead = new GameObject("Dead");
        }

        [TearDown]
        public void Gone()
        {
            LyingBodies.Remove(_dead.transform);
            Object.DestroyImmediate(_host);
            Object.DestroyImmediate(_dead);
        }

        private static float Ankles(HumanoidRig rig)
        {
            for (int i = 0; i < 45; i++) rig.Animate(0f, false, true, 1f / 30f);
            return Mathf.Min(rig.AnklePosition(false).y, rig.AnklePosition(true).y);
        }

        [TestCase("infected_f1", true)]
        [TestCase("survivor_m", false)]
        public void WhoeverStandsOnABody_StandsOnItsTrunk(string model, bool infected)
        {
            HumanoidRig rig = HumanoidRig.Create(_host.transform, new HumanoidRig.Palette
            {
                Model = model, Female = model.Contains("_f"), Skin = Color.gray, Shirt = Color.gray, Accent = Color.gray, Pants = Color.gray
            }, infected);
            float ground = Ankles(rig);

            // On its back with the feet 1.1 m ahead: the hips are under the shoes.
            _dead.transform.position = new Vector3(0f, 0f, 1.1f);
            LyingBodies.Add(_dead.transform, false);
            Assert.Greater(Ankles(rig), ground + 0.12f, "both feet on the trunk");
            Assert.Greater(rig.StandsOnBody, 0.12f, "and the whole body with them");

            // Beside it everything is as before. A body that lies is never moved: whoever drags it has it laid out anew.
            LyingBodies.Remove(_dead.transform);
            _dead.transform.position = new Vector3(0.9f, 0f, 1.1f);
            LyingBodies.Add(_dead.transform, false);
            Assert.AreEqual(ground, Ankles(rig), 0.03f, "beside the body, on the ground");
        }
    }
}
