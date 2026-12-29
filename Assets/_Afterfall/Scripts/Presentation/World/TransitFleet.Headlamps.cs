using UnityEngine;

namespace Afterfall.Presentation
{
    public sealed partial class TransitFleet
    {
        /// <summary>Between these distances from the camera a passing car's real light gives way to a drawn one (metres).</summary>
        internal const float HeadlampStart = 24f, HeadlampReach = 38f;

        private const int Beams = 4;

        private Light[] _beams;
        private readonly Transform[] _lit = new Transform[Beams];
        private readonly Vector3[] _litLamp = new Vector3[Beams];
        private readonly float[] _litAt = new float[Beams];
        private int _beamLevel = -1;

        /// <summary>Real headlights for the nearest few of the traffic; all of them have lit lenses (Commuter, BusLights).</summary>
        private void HeadlampSpots(Vector3 eye)
        {
            int count = 0, level = QualitySettings.GetQualityLevel();
            if (level != _beamLevel)
            {
                _beamLevel = level;
                CityLights.RealHeadlights(level > 0);
            }
            if (CityLights.Night > 0f && level > 0)
            {
                foreach (VehicleView.Commuter car in _local) Offer(car, eye, ref count);
                foreach (var pair in _drivers) Offer(pair.Value, eye, ref count);
                foreach (BusLights bus in _busLights)
                    if (bus != null && bus.Lit) Offer(bus.Root, PropBuilder.BusHeadlight, eye, ref count);
            }
            if (_beams == null)
            {
                if (count == 0) return;
                _beams = new Light[Beams];
                for (int i = 0; i < Beams; i++)
                {
                    Light l = _beams[i] = new GameObject("Headlights").AddComponent<Light>();
                    l.transform.SetParent(transform, false);
                    l.type = LightType.Spot;
                    l.range = 30f;
                    l.spotAngle = 74f;
                    l.innerSpotAngle = 30f;
                    l.color = new Color(1f, 0.93f, 0.8f);
                    l.shadows = LightShadows.None;
                    l.enabled = false;
                }
            }
            for (int i = 0; i < Beams; i++)
            {
                Light l = _beams[i];
                bool on = i < count;
                if (l.enabled != on) l.enabled = on;
                if (!on) continue;
                l.transform.SetPositionAndRotation(_lit[i].TransformPoint(_litLamp[i]), _lit[i].rotation * Quaternion.Euler(5f, 0f, 0f));
                l.intensity = 11f * CityLights.Night * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(HeadlampStart, HeadlampReach, _litAt[i])));
                _lit[i] = null;
            }
        }

        private void Offer(VehicleView.Commuter car, Vector3 eye, ref int count)
        {
            if (car != null) Offer(car.Root, car.Headlight, eye, ref count);
        }

        private void Offer(Transform root, Vector3 lamp, Vector3 eye, ref int count)
        {
            if (root == null || !root.gameObject.activeSelf) return;
            float d = Vector3.Distance(root.position, eye);
            if (d > HeadlampReach || count == Beams && d >= _litAt[Beams - 1]) return;
            int at = count < Beams ? count++ : Beams - 1;
            for (; at > 0 && _litAt[at - 1] > d; at--)
            {
                _litAt[at] = _litAt[at - 1];
                _lit[at] = _lit[at - 1];
                _litLamp[at] = _litLamp[at - 1];
            }
            _litAt[at] = d;
            _lit[at] = root;
            _litLamp[at] = lamp;
        }
    }
}
