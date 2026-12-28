using System.Collections;
using System.Linq;
using Afterfall.Domain.Vehicles;
using UnityEngine;

namespace Afterfall.Presentation
{
    // Every vehicle from the front, the side and behind, open, worn out, and at each level of detail; and the wrecks.
    public sealed partial class ModelGallery
    {
        private IEnumerator Vehicles()
        {
            int n = 0;
            foreach (VehicleDefinition def in _boot.Content.Vehicles.Values.OrderBy(v => v.Id))
            {
                Color paint = Color.grey;
                if (def.Paints != null && def.Paints.Length > 0) ColorUtility.TryParseHtmlString(def.Paints[n % def.Paints.Length], out paint);
                GameObject go = Subject(def.Id);
                string number = NumberPlates.Of(new VehicleState { SeedKey = "gallery:" + def.Id });
                var body = new Bodywork(go.transform, VehicleKit.Of(def.Visual), "Whole", number) { Bits = CarBits.Of(paint, 100f, 0.1f, n) };
                body.Tick(0f);
                body.Bar(true);
                yield return Shoot("vehicles/" + def.Id, go, 35f, 12f, 1.3f);
                yield return Shoot("vehicles/" + def.Id + "_side", go, 90f, 6f, 1.3f);
                yield return Shoot("vehicles/" + def.Id + "_back", go, 215f, 16f, 1.3f);
                body.Bits = CarBits.Of(paint, 5f, 0.9f, n);
                yield return Shoot("vehicles/" + def.Id + "_worn", go, 35f, 12f, 1.3f);
                body.Bits = CarBits.Of(paint, 100f, 0.1f, n) | CarBits.Lamps | CarBits.TurnRight | CarBits.BarLeft;
                foreach (Bodywork.Flap flap in body.Doors.Concat(body.Lids)) body.Stand(flap, 1f);
                if (body.Bonnet != null) body.Stand(body.Bonnet, 1f);
                yield return Shoot("vehicles/" + def.Id + "_open", go, 40f, 22f, 1.2f);
                Destroy(go);

                GameObject levels = Subject(def.Id + "_levels");
                for (int i = 0; i < VehicleKit.Levels; i++)
                {
                    var one = new GameObject("Level " + i);
                    one.transform.SetParent(levels.transform, false);
                    one.transform.localPosition = new Vector3(i * -(def.SizeX + 0.7f), 0f, 0f);
                    var at = new Bodywork(one.transform, VehicleKit.Of(def.Visual), "Whole", number) { Bits = CarBits.Of(paint, 100f, 0.1f, n) };
                    at.Tick(0f);
                    at.Root.GetComponent<LODGroup>().ForceLOD(i);
                }
                yield return Shoot("vehicles/" + def.Id + "_levels", levels, 25f, 14f, 1.5f);
                Destroy(levels);
                n++;
            }
            GameObject row = Subject("wrecks");
            for (int i = 0; i < Art.CarForge.Wrecks * 2; i++)
            {
                var one = new GameObject("Wreck");
                one.transform.SetParent(row.transform, false);
                one.transform.localPosition = new Vector3(i % 4 * 3f, 0f, i / 4 * -6f);
                _ = new Bodywork(one.transform, VehicleKit.Wreck(i, i >= Art.CarForge.Wrecks), "Wreck") { Bits = CarBits.Of(NodeVisuals.WreckPaint(i), 0f, 1f, i) | CarBits.Burnt };
            }
            yield return Shoot("vehicles/_wrecks", row, 20f, 35f, 1.4f);
            Destroy(row);
            Line($"Vehicles: {n} models");
        }
    }
}
