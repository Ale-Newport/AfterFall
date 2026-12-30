using System.Collections.Generic;
using UnityEngine;

namespace Afterfall.Presentation
{
    public sealed partial class SkinnedBody
    {
        internal enum Contact { None, Plane, Handle, Vessel, Trigger, Press, Support, ForeEnd, Edge, Pinch, Cradle }

        /// <summary>The hand closes from the little finger inwards. Solve on the skin's actual joint lengths, after the arm IK.</summary>
        internal void Articulate(bool right, Contact kind, float curl, float weight, Vector3 center, Vector3 axis, float radius)
        {
            Transform wrist = right ? _wristR : _wristL;
            if (wrist == null) return;
            List<Finger> fingers = right ? _fingersR : _fingersL;
            Vector3 f = wrist.TransformDirection(right ? FingersR : FingersL);
            Vector3 n = wrist.TransformDirection(right ? PalmR : PalmL);
            Vector3 t = right ? Vector3.Cross(n, f) : Vector3.Cross(f, n);
            if (Vector3.Dot(axis, t) < 0f) axis = -axis;
            for (int digit = 0; digit < fingers.Count; digit++)
            {
                Finger finger = fingers[digit];
                if (finger.Bones.Length < 3) continue;
                bool thumb = finger.Thumb;
                float k = Mathf.Clamp01(curl * (.77f + digit * .095f) + (right ? .012f : -.012f));
                float amount = Mathf.SmoothStep(0f, 1f, weight + (digit - 2) * weight * (1f - weight) * .32f);
                for (int i = 0; i < 3; i++)
                {
                    Transform joint = finger.Bones[i];
                    joint.localRotation = finger.Rest[i];
                    float bend = (thumb ? ThumbBend : KnuckleBend)[i] * k;
                    joint.rotation = Quaternion.AngleAxis(bend, Vector3.Cross(f, n)) * joint.rotation;
                    if (thumb)
                    {
                        Vector3 soft = i == 0 ? t * .6f + f * .65f + n * .28f : f + n * .55f + t * .24f;
                        Vector3 fist = ThumbAcross[i];
                        Direct(joint, Vector3.Lerp(soft, f * fist.x + n * fist.y + t * fist.z, k * 1.4f), .85f);
                    }
                    if (thumb && (kind == Contact.Vessel || kind == Contact.Handle))
                        Direct(joint, n * .88f + t * .44f + f * .12f, 1f - amount);
                    if (amount <= .001f || kind == Contact.None) continue;
                    Vector3 direction;
                    if (kind == Contact.Plane)
                    {
                        // Splay on a support. The thumb lies alongside the palm, not underneath it.
                        direction = thumb ? f * .74f + t * .64f + n * .1f :
                            f + t * ((2.3f - digit) * .072f) + n * (i == 0 ? .14f : -.016f);
                    }
                    else if (kind == Contact.Edge && thumb)
                    {
                        direction = f * (i == 0 ? .45f : 1f) + t * (i == 0 ? .9f : .13f) + n * (i == 0 ? .28f : -.02f);
                    }
                    else if (kind == Contact.Pinch)
                    {
                        if (digit > 1) continue;
                        Vector3 target = center + n * (thumb ? .009f : -.008f);
                        direction = i < 2 ? target - joint.position + n * (thumb ? .012f : -.01f) : target - joint.position;
                    }
                    else if (kind == Contact.Support)
                    {
                        // Cup the shooting hand, keeping the support thumb beside the slide.
                        direction = thumb ? f + t * .45f - n * .15f : f * (1f - .62f * i) + n * (.29f + .46f * i);
                    }
                    else if (kind == Contact.ForeEnd && thumb)
                    {
                        Vector3 side = Vector3.Cross(n, axis).normalized;
                        if (Vector3.Dot(side, f) < 0f) side = -side;
                        Vector3 target = center - side * (radius + .016f) + axis * .024f + n * .003f;
                        direction = target - joint.position - side * (i == 0 ? .022f : 0f);
                    }
                    else if (kind == Contact.Cradle)
                    {
                        direction = thumb ? f * .58f + n * .81f + t * .28f : f * (1f - .54f * i) + n * (.3f + .32f * i);
                    }
                    else if ((kind == Contact.Trigger || kind == Contact.Press) && digit == 1)
                    {
                        direction = kind == Contact.Press ? f * (1f - .43f * i) + n * (.53f + .27f * i) : f + n * (i == 0 ? .5f : .14f) + t * .042f;
                    }
                    else
                    {
                        Vector3 radial = Vector3.ProjectOnPlane(joint.position - center, axis);
                        float distance = radial.magnitude;
                        if (distance < .0001f) continue;
                        radial /= distance;
                        Vector3 tangent = Vector3.Cross(axis, radial) * (right == thumb ? 1f : -1f);
                        // Tangent to the section inflated by the thickness of this pad. The last phalanx
                        // meets the surface at the pad rather than leaving its tip sticking out along the tangent.
                        float pad = (i == 0 ? .0095f : .008f) + (thumb ? .002f : digit == 4 ? -.0015f : 0f);
                        float reach = (thumb ? .022f : digit == 4 ? .014f : .019f);
                        if (kind == Contact.Vessel || kind == Contact.Trigger || kind == Contact.Press) pad += .003f;
                        if (kind == Contact.ForeEnd) pad += digit == 4 ? .0005f : .0055f;
                        if (kind == Contact.Trigger && i == 0) pad += .002f;
                        if (kind == Contact.Handle) pad += .002f;
                        float clearance = radius + pad;
                        float c = Mathf.Clamp01(clearance / distance);
                        float s = clearance > distance ? Mathf.Max(-.68f, (distance - clearance) / .018f) : Mathf.Sqrt(Mathf.Max(0f, 1f - c * c));
                        if (i == 2)
                        {
                            s = Mathf.Clamp((distance * distance + reach * reach - clearance * clearance) / (2f * distance * reach), -.4f, .98f);
                            c = Mathf.Sqrt(1f - s * s);
                        }
                        direction = tangent * c - radial * s;
                        if (kind == Contact.Edge && i == 2) direction = (center - joint.position) + n * (radius + pad) - f * .008f;
                        if (kind == Contact.Edge) direction = Vector3.ProjectOnPlane(direction, axis);
                        if (thumb) direction += axis * (i == 0 ? .38f : i == 1 ? .07f : -.28f);
                    }
                    Direct(joint, direction, amount);
                }
            }
        }

        private static void Direct(Transform joint, Vector3 direction, float amount)
        {
            if (direction.sqrMagnitude < 1e-10f) return;
            Quaternion delta = Quaternion.FromToRotation(joint.up, direction);
            joint.rotation = Quaternion.Slerp(Quaternion.identity, delta, amount) * joint.rotation;
        }
    }
}
