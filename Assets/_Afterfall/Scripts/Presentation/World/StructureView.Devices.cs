using System.Collections.Generic;
using Afterfall.Domain;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Content;
using Afterfall.Domain.Items;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>A device set down or thrown, and what it does once it has gone off.</summary>
    public sealed partial class StructureView
    {
        private string _deviceItem = "";
        private GameObject _deviceModel;
        private Transform _deviceFx;
        private readonly List<Transform> _devicePuffs = new List<Transform>();
        private Material _deviceFxMat;
        private Light _deviceLight;
        private float _deviceAge;
        private bool _deviceFxOwnsMaterial;

        /// <summary>
        /// A device set down or thrown (<c>DeviceSystem</c>): its own item model on the ground, then, once it has gone off,
        /// a flash, flames, a smoke cloud or sparks the size of its radius until it is spent. Decoration: no collider.
        /// </summary>
        public void RefreshDevice(Structure s, ContentDatabase content, float dt)
        {
            if (Def.Id != DeviceRules.PlacedDevice || s == null) return;
            if (_deviceItem != (s.SourceItem ?? ""))
            {
                _deviceItem = s.SourceItem ?? "";
                if (_deviceModel != null) Destroy(_deviceModel);
                _deviceModel = null;
                ItemModelMeshes.Built built = content.Items.TryGet(_deviceItem, out ItemDefinition item) ? ItemModelMeshes.For(item) : null;
                if (built != null)
                {
                    _deviceModel = new GameObject("Device");
                    _deviceModel.transform.SetParent(transform, false);
                    _deviceModel.transform.localPosition = new Vector3(0f, 0.02f, 0f);
                    // Lying on its side, as it landed or was set down; an alarm clock stands on its feet.
                    bool clock = item?.Device?.Trigger == DeviceRules.Clock;
                    _deviceModel.transform.localRotation = clock ? Quaternion.identity : Quaternion.Euler(0f, 0f, 90f);
                    _deviceModel.AddComponent<MeshFilter>().sharedMesh = built.Mesh;
                    _deviceModel.AddComponent<MeshRenderer>().sharedMaterials = built.Materials;
                }
            }
            DeviceStats d = DeviceRules.StatsOf(content, s);
            if (d == null) return;
            if (s.EndsAt < 0.0)
            {
                // An alarm clock that has stopped ringing waits, still, to be picked up.
                if (_deviceFx != null) StopDeviceFx();
                return;
            }
            if (d.Effect == DeviceRules.Fire)
            {
                BurnGround(s, d);
                return;
            }
            if (_deviceFx == null) StartDeviceFx(d);
            _deviceAge += dt;
            float n = Mathf.PerlinNoise(Time.time * 6f, Id.Value * 0.31f);
            switch (d.Effect)
            {
                case DeviceRules.Blast:
                {
                    // A fireball that swells to the blast's size and fades in half a second.
                    float u = Mathf.Clamp01(_deviceAge / 0.45f);
                    _deviceFx.localScale = Vector3.one * Mathf.Lerp(0.4f, d.Radius * 1.6f, Mathf.Sqrt(u));
                    MaterialLibrary.SetColor(_deviceFxMat, new Color(1f, 0.78f - u * 0.4f, 0.35f - u * 0.3f, 0.85f * (1f - u)));
                    _deviceLight.intensity = 9f * (1f - u);
                    break;
                }
                case DeviceRules.Smoke:
                    // The cloud swells to its size in a few seconds and drifts slowly.
                    float grow = Mathf.Clamp01(_deviceAge / 3f);
                    for (int i = 0; i < _devicePuffs.Count; i++)
                    {
                        Transform p = _devicePuffs[i];
                        float m = Mathf.PerlinNoise(Time.time * 0.4f + i * 2.3f, Id.Value * 0.07f);
                        p.localScale = Vector3.one * (d.Radius * (0.55f + m * 0.35f) * grow + 0.3f);
                    }
                    break;
                default:
                    // A racket: the device jumps and sparks.
                    if (_deviceModel != null) _deviceModel.transform.localPosition = new Vector3((n - 0.5f) * 0.06f, 0.02f + Mathf.Abs(Mathf.Sin(Time.time * 23f)) * 0.05f, (0.5f - n) * 0.06f);
                    MaterialLibrary.SetEmission(_deviceFxMat, new Color(1f, 0.85f, 0.4f) * (Mathf.Sin(Time.time * 31f) > 0.2f ? 6f : 0f));
                    _deviceLight.intensity = Mathf.Sin(Time.time * 31f) > 0.2f ? 2.5f : 0f;
                    break;
            }
        }

        private void StopDeviceFx()
        {
            Destroy(_deviceFx.gameObject);
            _deviceFx = null;
            _deviceLight = null;
            _devicePuffs.Clear();
            if (_deviceFxOwnsMaterial && _deviceFxMat != null) Destroy(_deviceFxMat);
            _deviceFxMat = null;
            if (_deviceModel != null) _deviceModel.transform.localPosition = new Vector3(0f, 0.02f, 0f);
        }

        private void StartDeviceFx(DeviceStats d)
        {
            _deviceAge = 0f;
            _deviceFxOwnsMaterial = d.Effect == DeviceRules.Noise;
            _deviceFx = new GameObject("Device effect").transform;
            _deviceFx.SetParent(transform, false);
            var lgo = new GameObject("Device light");
            lgo.transform.SetParent(_deviceFx, false);
            lgo.transform.localPosition = new Vector3(0f, 0.8f, 0f);
            _deviceLight = lgo.AddComponent<Light>();
            _deviceLight.type = LightType.Point;
            _deviceLight.range = Mathf.Max(4f, d.Radius * 2.5f);
            _deviceLight.color = new Color(1f, 0.6f, 0.25f);
            _deviceLight.shadows = LightShadows.None;
            _deviceLight.intensity = 0f;
            switch (d.Effect)
            {
                case DeviceRules.Blast:
                    _deviceFxMat = MaterialLibrary.UnlitTransparent(new Color(1f, 0.8f, 0.4f, 0.85f));
                    Shapes.Mesh(_deviceFx, "Fireball", MeshFactory.Sphere(2), _deviceFxMat, new Vector3(0f, 0.3f, 0f), null, false);
                    if (_deviceModel != null) _deviceModel.SetActive(false);
                    break;
                case DeviceRules.Smoke:
                {
                    _deviceFxMat = MaterialLibrary.UnlitTransparent(new Color(0.72f, 0.73f, 0.72f, 0.55f));
                    for (int i = 0; i < 7; i++)
                    {
                        float a = i * 2.399f, r = i == 0 ? 0f : d.Radius * 0.45f;
                        GameObject p = Shapes.Mesh(_deviceFx, "Smoke", MeshFactory.Sphere(2), _deviceFxMat, new Vector3(Mathf.Cos(a) * r, 0.6f + i * 0.12f, Mathf.Sin(a) * r), null, false);
                        _devicePuffs.Add(p.transform);
                    }
                    break;
                }
                default:
                    _deviceFxMat = MaterialLibrary.EmissiveInstance(new Color(0.9f, 0.8f, 0.4f), Color.black);
                    Shapes.Mesh(_deviceFx, "Sparks", MeshFactory.Sphere(1), _deviceFxMat, new Vector3(0f, 0.12f, 0f), null, false).transform.localScale = Vector3.one * 0.12f;
                    break;
            }
        }
    }
}
