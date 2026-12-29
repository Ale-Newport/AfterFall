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
