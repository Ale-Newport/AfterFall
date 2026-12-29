using System.Collections;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.World;
using Afterfall.Presentation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Afterfall.Tests.PlayMode
{
    /// <summary>The shelters at the stops of buses, trains, ferries and helicopters: solid, and open to whoever waits in them.</summary>
    public class ShelterTests
    {
        // The survivor and the agents of the NavMesh.
        private const float Radius = 0.35f, Tall = 1.8f;

        [UnityTest]
        public IEnumerator AShelterStopsTheCamera_AndLetsPeopleIn([Values(0, 1, 2, 3)] int mode)
        {
            var at = new Vector3(3000f, 200f, 3000f);
            GameObject shelter = PropBuilder.Build(new PropPlacement { Kind = "interchange", Position = new Vec3(at.x, at.y, at.z), Variant = mode });
            try
            {
                yield return new WaitForFixedUpdate();
                Assert.IsTrue(Physics.Raycast(at + Vector3.up * 1.8f, Vector3.up, out RaycastHit roof, 2f), "a roof over whoever waits");
                Assert.IsTrue(roof.collider.GetComponents<Component>().Any(c => c.GetType().Name == "NavMeshModifier"), "nobody walks on it");
                Assert.IsTrue(Physics.SphereCast(at + new Vector3(0f, 4.5f, 4f), 0.25f, new Vector3(0f, -2.6f, -4f).normalized, out _, 5f), "the camera meets it from outside");

                bool Free(Vector3 from, Vector3 to) => !Physics.CapsuleCast(at + from + Vector3.up * (Radius + 0.05f), at + from + Vector3.up * (Tall - Radius), Radius, (to - from).normalized, (to - from).magnitude);
                var inside = new Vector3(0f, 0f, 0.3f);
                foreach (Vector3 from in new[] { new Vector3(0f, 0f, 4f), new Vector3(-0.8f, 0f, 4f), new Vector3(0.8f, 0f, 4f) }) Assert.IsTrue(Free(from, new Vector3(from.x, 0f, 0.3f)), "in from the front at " + from.x);
                foreach (float side in new[] { -5f, 5f }) Assert.IsTrue(Free(new Vector3(side, 0f, 0.3f), inside), "in from the side");
                Assert.IsFalse(Free(new Vector3(0f, 0f, -4f), inside), "not through the board");
                Assert.IsFalse(shelter.GetComponentsInChildren<Collider>().Any(c => c.isTrigger), "what is drawn is solid");
            }
            finally
            {
                Object.Destroy(shelter);
            }
        }
    }
}
