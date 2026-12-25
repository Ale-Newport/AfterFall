using System.Collections;
using Afterfall.Domain.Items;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>The gallery's fighting poses: six moments of every blow, seen from the side, and an infected struck, falling and rising.</summary>
    public sealed partial class ModelGallery
    {
        /// <summary>A blow, what is held for it, and whether it is the one that comes back.</summary>
        private static readonly (BodyAction Action, string Item, bool Backhand)[] Blows =
        {
            (BodyAction.Punch, null, false), (BodyAction.Punch, null, true), (BodyAction.Stab, "hunting_knife", false), (BodyAction.Slash, "machete", false),
            (BodyAction.Slash, "machete", true), (BodyAction.Club, "lead_pipe", false), (BodyAction.Club, "lead_pipe", true), (BodyAction.Chop, "metal_axe", false), (BodyAction.Bat, "baseball_bat", false),
            (BodyAction.Bat, "baseball_bat", true), (BodyAction.Thrust, "spear_crafted", false), (BodyAction.Overhead, "sledgehammer", false),
            (BodyAction.Shove, "metal_axe", false), (BodyAction.Stomp, "metal_axe", false), (BodyAction.Takedown, "hunting_knife", false)
        };

        private IEnumerator FightPoses()
        {
            const float step = 0.01f;
            foreach ((BodyAction action, string item, bool backhand) in Blows)
            {
                GameObject strip = Subject("blow_" + action);
                // With the one it is meant for: as far away as a blow reaches, on the ground, or held from behind.
                bool onGround = action == BodyAction.Stomp, fromBehind = action == BodyAction.Takedown;
                float contact = BodyActions.Contact(action);
                float[] moments = { contact * 0.35f, contact * 0.7f, contact * 0.9f, contact, contact + 0.12f, contact + (1f - contact) * 0.6f };
                for (int i = 0; i < moments.Length; i++)
                {
                    HumanoidRig rig = InRow(strip.transform, i, 2.4f, PlayerCharacter.SurvivorPalette, false);
                    if (item != null && _boot.Content.Items.TryGet(item, out ItemDefinition held)) rig.SetHeldItem(held);
                    for (int k = 0; k < 40; k++) rig.Animate(0f, fromBehind, true, 0.02f);
                    rig.Backhand = backhand;
                    Transform at = rig.transform.parent;
                    HumanoidRig foe = InRow(at, 0, 0f, ZombieView.PaletteFor(5), true);
                    foe.transform.parent.localPosition = onGround ? new Vector3(-0.85f, 0f, 0.55f) : new Vector3(0f, 0f, fromBehind ? 0.74f : 1.2f);
                    foe.transform.parent.localRotation = Quaternion.Euler(0f, onGround ? -90f : fromBehind ? 0f : 180f, 0f);
                    foe.Animate(0f, false, true, 0.02f);
                    if (onGround)
                    {
                        foe.FallTowards(-foe.transform.parent.forward);
                        foe.SetDown(true, 1f);
                    }
                    for (int k = 0; k < 80; k++) foe.Animate(0f, false, true, 0.02f);
                    float lands = contact * BodyActions.Duration(action);
                    if (fromBehind) foe.Grab(lands - 0.4f, 0.45f);
                    Vector3 target = onGround ? foe.StruckLying(at.position) : foe.StruckAt(action, at.position);
                    if (fromBehind) rig.PlayAction(action, foe.NeckPosition, () => new HandHold(foe.NeckPosition, Vector3.zero, Vector3.zero));
                    else rig.PlayAction(action, target);
                    for (float t = 0f; t < moments[i] * BodyActions.Duration(action); t += step)
                    {
                        if (fromBehind)
                        {
                            if (t >= lands)
                            {
                                foe.FallTowards(at.forward);
                                foe.SetDead(true);
                            }
                            foe.Animate(0f, false, true, step);
                        }
                        rig.Animate(0f, fromBehind, true, step);
                    }
                }
                yield return Shoot($"characters/_blow_{action.ToString().ToLowerInvariant()}{(backhand ? "_back" : "")}", strip, 90f, 4f, 1.45f);
                Destroy(strip);
            }

            // Firearms on the line of aim: level, up and down.
            foreach (string gun in new[] { "pistol", "shotgun", "assault_rifle" })
            {
                if (!_boot.Content.Items.TryGet(gun, out ItemDefinition held)) continue;
                GameObject strip = Subject("aim_" + gun);
                for (int i = 0; i < 5; i++)
                {
                    HumanoidRig rig = InRow(strip.transform, i, 1.9f, PlayerCharacter.SurvivorPalette, false);
                    rig.SetHeldItem(held);
                    Vector3 line = Quaternion.Euler(i < 3 ? 0f : i == 3 ? -35f : 30f, 0f, 0f) * Vector3.forward;
                    for (int k = 0; k < 60; k++)
                    {
                        // The first is at rest, the second takes the kick of a shot.
                        if (i > 0) rig.AimGun(rig.transform.parent.TransformDirection(line));
                        if (i == 1 && k == 58) rig.Recoil(1f);
                        rig.Animate(0f, false, true, 0.02f);
                    }
                }
                yield return Shoot("characters/_aim_" + gun, strip, 90f, 4f);
                Destroy(strip);
            }

            GameObject fall = Subject("struck");
            for (int i = 0; i < 7; i++)
            {
                HumanoidRig rig = InRow(fall.transform, i, 2.1f, ZombieView.PaletteFor(i % 3), true);
                for (int k = 0; k < 40; k++) rig.Animate(0f, false, true, 0.02f);
                Vector3 back = -rig.transform.parent.forward;
                // Arms up, reeling back, then going down and getting up again.
                if (i == 0) rig.PlaySwing(0.5f);
                else if (i == 1) rig.Reel(back, 0.8f);
                else rig.FallTowards(i == 6 ? -back : back);
                float until = i == 0 ? 0.35f : i == 1 ? 0.25f : i == 2 ? 0.3f : i == 4 ? 2.3f : i == 5 ? 2.6f : 1.5f;
                for (float t = 0f; t < until; t += step)
                {
                    if (i > 1) rig.SetDown(i != 4 && i != 5 || t < 2f, 0.8f);
                    rig.Animate(0f, false, true, step);
                }
            }
            yield return Shoot("characters/_infected_struck", fall, 90f, 8f);
            Destroy(fall);

            // Dead: on their backs and on their faces, each fallen its own way.
            GameObject lying = Subject("lying");
            for (int i = 0; i < 8; i++)
            {
                HumanoidRig rig = InRow(lying.transform, 0, 0f, ZombieView.PaletteFor(i * 5), true);
                rig.transform.parent.localPosition = new Vector3(i * 1.6f, 0f, i % 2 * 0.4f);
                rig.Animate(0f, false, true, 0.02f);
                rig.FallTowards(rig.transform.parent.forward * (i < 4 ? -1f : 1f));
                rig.SetDead(true);
                for (int k = 0; k < 100; k++) rig.Animate(0f, false, true, 0.02f);
            }
            yield return Shoot("characters/_lying", lying, 0f, 28f, 1.45f);
            yield return Shoot("characters/_lying_above", lying, 0f, 75f, 1.45f);
            Destroy(lying);
        }

        private static HumanoidRig InRow(Transform strip, int i, float apart, HumanoidRig.Palette palette, bool infected)
        {
            var holder = new GameObject("moment" + i).transform;
            holder.SetParent(strip, false);
            holder.localPosition = new Vector3(0f, 0f, i * apart);
            return HumanoidRig.Create(holder, palette, infected);
        }
    }
}
