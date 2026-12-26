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
        private bool _racket;
        private float _cracked, _nextCrack, _turned;

        /// <summary>
        /// A device set down or thrown (<c>DeviceSystem</c>): its own item model on the ground, then, once it has gone off,
        /// flames, a cloud of smoke or a racket until it is spent (<see cref="FireEffects"/>). Decoration: no collider.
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
                if (_racket) QuietDevice();
                return;
            }
            if (d.Effect == DeviceRules.Fire)
            {
                BurnGround(s, d);
                return;
            }
            if (d.Effect == DeviceRules.Smoke)
            {
                // What is seen is what the simulation reckons with: how far it reaches and what holds it in.
                DeviceSystem devices = Game.Session.Devices;
                SmokeField field = devices.SmokeOf(s);
                if (field != null) FireEffects.Here?.Clouds.Smoke((int)Id.Value, field, d.Seconds, devices.AgeOf(s, d));
                return;
            }
            if (d.Effect == DeviceRules.Blast)
            {
                // The blast itself belongs to nobody (FireEffects.Blast): of the device nothing is left.
                if (_deviceModel != null && _deviceModel.activeSelf) _deviceModel.SetActive(false);
                return;
            }
            Racket(d);
        }

        /// <summary>A racket: a cracker goes off bang by bang and hops; a clock rings and trembles; a noise maker rattles.</summary>
        private void Racket(DeviceStats d)
        {
            _racket = true;
            if (_deviceModel == null) return;
            Transform model = _deviceModel.transform;
            if (d.Trigger == DeviceRules.Clock)
            {
                float t = Time.time * 60f;
                model.localPosition = new Vector3(Mathf.Sin(t) * 0.006f, 0.02f + Mathf.Abs(Mathf.Sin(t * 0.7f)) * 0.008f, 0f);
                model.localRotation = Quaternion.Euler(0f, Mathf.Sin(t * 0.13f) * 6f, Mathf.Sin(t) * 3f);
                return;
            }
            float since = Time.time - _cracked, high = 0.09f;
            if (since >= _nextCrack)
            {
                _cracked = Time.time;
                _nextCrack = Random.Range(0.11f, 0.34f);
                _turned = Random.Range(0f, 360f);
                since = 0f;
                FireEffects.Here?.Crack(transform.position + new Vector3(Random.Range(-0.05f, 0.05f), 0.06f, Random.Range(-0.05f, 0.05f)));
            }
            // It hops with every bang and comes down before the next.
            float u = Mathf.Clamp01(since / Mathf.Min(_nextCrack, 0.2f));
            model.localPosition = new Vector3(0f, 0.02f + high * 4f * u * (1f - u), 0f);
            model.localRotation = Quaternion.Euler(u * 50f, _turned, 90f);
        }

        private void QuietDevice()
        {
            _racket = false;
            if (_deviceModel == null) return;
            _deviceModel.transform.localPosition = new Vector3(0f, 0.02f, 0f);
            _deviceModel.transform.localRotation = Quaternion.identity;
        }
    }
}
