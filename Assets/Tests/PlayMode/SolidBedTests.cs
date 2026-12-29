using System.Linq;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Content;
using Afterfall.Persistence;
using Afterfall.Presentation;
using Afterfall.Presentation.Art;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Afterfall.Tests.PlayMode
{
    /// <summary>The simple bed is solid as high as it is lain on, and lower than a step: it closes no way, whoever is in a hurry walks over it.</summary>
    public class SolidBedTests
    {
        [TestCase("pitched_tent")]
        [TestCase("pitched_hide_tent")]
        public void AStandingSleeper_WalksAroundTheCanvas_InBothDirections(string id)
        {
            ContentDatabase content = ContentJson.Load(ContentJson.FromLookup(name => Resources.Load<TextAsset>("Content/" + name)?.text));
            BuildingDefinition tent = content.Building(id);
            Vector3 center = Vector3.up * 100f;
            var place = new BedPlace { At = center.ToSim(), Yaw = 37f, Berth = Berths.Of(tent, null) };
            Quaternion turn = Quaternion.Euler(0f, place.Yaw, 0f);
            var body = new GameObject("Sleeper");
            var shelter = new GameObject("Tent");
            try
            {
                shelter.transform.SetPositionAndRotation(center, turn);
                StructureVisuals.Colliders(shelter.transform, tent);
                var canvas = shelter.GetComponent<UnityEngine.AI.NavMeshObstacle>();
                Assert.IsNotNull(canvas);
                Assert.IsFalse(canvas.carving, "A ridge tent cannot close a route to the bed");
                Assert.AreEqual(new Vector3(tent.SizeX, tent.SizeY, tent.SizeZ), canvas.size);
                Assert.IsEmpty(shelter.GetComponentsInChildren<Collider>());
                HumanoidRig rig = HumanoidRig.Create(body.transform, PlayerCharacter.SurvivorPalette, false);
                var sleeper = new Sleeper(rig, body.transform, 1u);
                foreach (Vector3 side in new[] { Vector3.left, Vector3.forward, Vector3.back, Vector3.right })
                {
                    body.transform.position = center + turn * (side * 2.2f);
                    sleeper.GoTo(place, false);
                    foreach (bool entering in new[] { true, false })
                    {
                        int frames = 0;
                        while ((entering ? !sleeper.Lies : sleeper.Away) && frames++ < 900)
                        {
                            sleeper.Step(entering, false, !entering, 1f / 60f);
                            if (rig.Abed) continue;
                            Vector3 local = Quaternion.Inverse(turn) * (sleeper.Foot.position - center);
                            float clear = Mathf.Max(Mathf.Abs(local.x) - tent.SizeX * 0.5f, Mathf.Abs(local.z) - tent.SizeZ * 0.5f);
                            Assert.Greater(clear, 0.18f, $"Walking through {id} at {local}");
                        }
                        Assert.Less(frames, 900);
                    }
                    Assert.Less(Vector3.Distance(body.transform.position, sleeper.Foot.position), 0.01f);
                }
            }
            finally
            {
                Object.DestroyImmediate(shelter);
                Object.DestroyImmediate(body);
            }
        }

        [Test]
        public void TheSimpleBed_IsSolid_AndNoHigherThanAStep()
        {
            ContentDatabase content = ContentJson.Load(ContentJson.FromLookup(name => Resources.Load<TextAsset>("Content/" + name)?.text));
            BuildingDefinition bed = content.Building("bed");
            var built = new GameObject("Bed");
            try
            {
                StructureVisuals.Build(built.transform, bed, null, true);
                Physics.SyncTransforms();
                Collider[] solid = built.GetComponentsInChildren<Collider>().Where(c => !c.isTrigger).ToArray();
                Assert.AreEqual(1, solid.Length);
                Bounds box = solid[0].bounds;
                Assert.AreEqual(bed.SizeX, box.size.x, 1e-3f);
                Assert.AreEqual(bed.SizeZ, box.size.z, 1e-3f);
                Assert.AreEqual(Berths.Of(bed, null).Height, box.max.y, 0.02f, "as high as whoever sleeps there lies");
                Assert.Less(box.max.y, 0.45f, "the survivor steps on to it");
            }
            finally
            {
                Object.DestroyImmediate(built);
            }
        }
    }
}
