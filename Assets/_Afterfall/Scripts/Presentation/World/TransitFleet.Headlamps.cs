using UnityEngine;

namespace Afterfall.Presentation
{
    public sealed partial class TransitFleet
    {
        /// <summary>Between these distances from the camera a passing car's real light gives way to a drawn one (metres).</summary>
        internal const float HeadlampStart = 24f, HeadlampReach = 38f;

        private const int Beams = 4;

        // How far a car's lamps want the road free, and where they look for it: ahead and a little to both sides.
        private const float GlareClear = 14f;
        private static readonly Vector2[] GlareRays = { Vector2.zero, new Vector2(-0.12f, 0f), new Vector2(0.12f, 0f) };

        private Light[] _beams;
        private readonly IHeadlamps[] _lit = new IHeadlamps[Beams];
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
                    if (bus != null && bus.Lit) Offer(bus, eye, ref count);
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
                    // The beam of the survivor's own car: even on the road, neither a white patch before the bumper nor a dark one.
                    l.range = Art.CarBeam.TrafficRange;
                    l.spotAngle = Art.CarBeam.Angle;
                    l.innerSpotAngle = Art.CarBeam.Inner;
                    l.cookie = VehicleView.BeamCookie();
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
                Transform root = _lit[i].Root;
                Vector3 lamp = root.TransformPoint(_lit[i].Headlight);
                l.transform.SetPositionAndRotation(lamp + root.up * Art.CarBeam.Raise, root.rotation * Quaternion.Euler(Art.CarBeam.Dip, 0f, 0f));
                // Behind another car or before a wall the eye gets used to the glare. One of them looks ahead each frame.
                if (Time.frameCount % Beams == i) _lit[i].Glare = Mathf.Lerp(_lit[i].Glare, LampGlare.Open(lamp + root.forward * 0.6f, root.forward, GlareRays, GlareClear, 0.004f, 2), 1f - Mathf.Exp(-6f * Beams * Time.deltaTime));
                l.intensity = Art.CarBeam.TrafficStrength * _lit[i].Glare * CityLights.Night * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(HeadlampStart, HeadlampReach, _litAt[i])));
                _lit[i] = null;
            }
        }

        private void Offer(IHeadlamps car, Vector3 eye, ref int count)
        {
            Transform root = car?.Root;
            if (root == null || !root.gameObject.activeSelf) return;
            float d = Vector3.Distance(root.position, eye);
            if (d > HeadlampReach || count == Beams && d >= _litAt[Beams - 1]) return;
            int at = count < Beams ? count++ : Beams - 1;
            for (; at > 0 && _litAt[at - 1] > d; at--)
            {
                _litAt[at] = _litAt[at - 1];
                _lit[at] = _lit[at - 1];
            }
            _litAt[at] = d;
            _lit[at] = car;
        }
    }

    /// <summary>Something of the traffic whose headlights are real ones near the camera.</summary>
    internal interface IHeadlamps
    {
        Transform Root { get; }

        /// <summary>Between its two lamps, in its own space.</summary>
        Vector3 Headlight { get; }

        /// <summary>How much of their light they give, less right behind another car or before a wall (<see cref="LampGlare"/>).</summary>
        float Glare { get; set; }
    }
}
