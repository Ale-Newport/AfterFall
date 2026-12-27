using Afterfall.Domain.Content;
using Afterfall.Domain.Items;
using Afterfall.Domain.Vehicles;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The light bar a police car and an ambulance leave the factory with, on the ones that drive past. A vehicle of the world
    /// has it among its fitted parts (VehicleView.Fitted), from the same definition.
    /// </summary>
    internal static class FactoryParts
    {
        /// <summary>Mounts it if the kind has one. Returns the height of the roof (m).</summary>
        internal static float Mount(Transform car, VehicleDefinition def, ContentDatabase content)
        {
            float roof = Roof(car);
            if (def.Factory == null || !def.Factory.TryGetValue(VehicleFitRules.Lightbar, out string id) ||
                !content.Items.TryGet(id, out ItemDefinition bar) || !(ItemModelMeshes.For(bar) is ItemModelMeshes.Built built)) return roof;
            var mount = new GameObject("Lightbar") { layer = Layers.Vehicle };
            mount.transform.SetParent(car, false);
            mount.transform.localPosition = new Vector3(0f, roof - 0.01f, -0.1f);
            mount.AddComponent<MeshFilter>().sharedMesh = built.Mesh;
            mount.AddComponent<MeshRenderer>().sharedMaterials = built.Materials;
            return roof;
        }

        private static float Roof(Transform car)
        {
            Transform body = car.Find("Through traffic");
            return body != null && body.TryGetComponent(out MeshFilter f) && f.sharedMesh != null ? f.sharedMesh.bounds.max.y : 1.4f;
        }
    }
}
