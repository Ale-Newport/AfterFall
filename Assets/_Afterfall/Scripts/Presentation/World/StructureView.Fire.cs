using Afterfall.Domain.Construction;
using Afterfall.Domain.Industry;
using Afterfall.Domain.Items;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>The fire in a campfire, a fireplace, a furnace, or a brazier, grill or stove set down from the backpack.</summary>
    public sealed partial class StructureView
    {
        private FlameView _flames;
        private bool _stove;

        /// <summary>
        /// Flames on the "Fire" part, which is only the bed of coals of the model. They burn as the fuel lets them
        /// (<see cref="RefreshFire"/>).
        /// </summary>
        private void SetUpFire()
        {
            switch (Def.Visual)
            {
                case "fireplace":
                    // Its light comes from inside the opening: before the front it would light the bricks round it.
                    _flames = FlameView.Create(_fire, FireShape.Hearth, new Vector3(0f, 0.02f, 0f), new Vector3(0f, 0.42f, 0.3f), Def.Heater?.LightRange ?? 8f);
                    // The clay pipe stands behind the fire and ends at the model's height.
                    _flames.Through(new Vector3(0f, Def.SizeY - _fire.localPosition.y + 0.15f, -0.15f));
                    break;
                case "furnace":
                    // Light spills out of its mouth onto the ground in front of it, not onto its own face.
                    _flames = FlameView.Create(_fire, FireShape.Furnace, Vector3.zero, new Vector3(0f, 0.2f, 0.1f), 4.5f);
                    _flames.Through(new Vector3(0f, Def.SizeY - _fire.localPosition.y + 0.1f, -_fire.localPosition.z));
                    _furnace = new Vector3(0f, Def.SizeY + 0.1f, 0f);
                    break;
                default:
                    _flames = FlameView.Create(_fire, FireShape.Campfire, new Vector3(0f, 0.03f, 0f), new Vector3(0f, 0.72f, 0f), Def.Heater?.LightRange ?? 9f);
                    break;
            }
        }

        /// <summary>The flames in a brazier's basket, over a grill's coals or behind the glass of a stove.</summary>
        private void FireFurniture(FurnitureStats f)
        {
            Transform model = _furnitureModel.transform;
            float reach = Def.Heater.LightRange;
            _stove = f.Fire == FurnitureRules.Stove;
            if (_stove)
            {
                // Just proud of the face of its door, as large as the window in it; its light falls out from behind that.
                _flames = FlameView.Create(model, FireShape.StoveWindow, new Vector3(0f, f.Height * 0.32f, f.Depth * 0.5f + 0.012f), new Vector3(0f, 0.12f, -0.05f), reach);
                _flames.transform.localScale = new Vector3(f.Width * 0.42f / 0.34f, f.Height * 0.2f / 0.18f, 1f);
                return;
            }
            bool grill = f.Fire == FurnitureRules.Grill;
            _flames = FlameView.Create(model, grill ? FireShape.Grill : FireShape.Brazier, new Vector3(0f, f.Height * (grill ? 0.8f : 0.9f), 0f), new Vector3(0f, 0.5f, 0f), reach);
            float wide = f.Width / 0.6f;
            _flames.transform.localScale = new Vector3(wide, 1f, wide);
        }

        /// <summary>Flames go straight up from a fire that lies on a slope.</summary>
        internal void KeepUpright()
        {
            if (_flames != null) _flames.transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
        }

        /// <summary>How far the feet of whoever works at a fire are from the side of it that is before them (m).</summary>
        private const float BeforeFire = 0.44f;

        /// <summary>The same before the door of a stove or a fireplace that is being lit: down there the head is bowed, and it must not go into them (m).</summary>
        private const float BeforeHearth = 0.66f;

        /// <summary>Half the width of a campfire's ring of stones as a share of its place, and how far from its middle the kindling is, at the foot of the logs (m).</summary>
        private const float RingHalf = 0.4f, KindlingIn = 0.36f;

        /// <summary>
        /// Where a flame is held to this fire by somebody who comes from <paramref name="from"/>, and where they stand for it (world).
        /// A fireplace and a stove are lit from the front, the others from any side. False when nothing burns in it.
        /// </summary>
        public bool Kindling(Vector3 from, out Vector3 at, out Vector3 stand) => FireSide(from, false, out at, out stand);

        /// <summary>
        /// As <see cref="Kindling"/>, for a pan or a pot that is held over the flames, or over the top of a range or a microwave, on
        /// which none are seen.
        /// </summary>
        public void OverFire(Vector3 from, out Vector3 at, out Vector3 stand)
        {
            if (FireSide(from, true, out at, out stand)) return;
            at = TakePoint(from);
            Vector3 way = from - at;
            way.y = 0f;
            stand = way.sqrMagnitude > BeforeFire * BeforeFire ? at + way.normalized * BeforeFire : from;
            at.y += 0.08f;
        }

        private bool FireSide(Vector3 from, bool over, out Vector3 at, out Vector3 stand)
        {
            Vector3 here = transform.position, up = Vector3.up, side = from - here;
            at = stand = here;
            if (_flames == null || Def.Heater == null) return false;
            side.y = 0f;
            Vector3 front = _furnitureModel != null ? _furnitureModel.transform.forward : transform.forward;
            float flame = _flames.transform.position.y - here.y, half = Mathf.Min(Def.SizeX, Def.SizeZ) * 0.5f;
            if (_stove || Def.Visual == "fireplace")
            {
                half = Def.SizeZ * 0.5f;
                // A stove is cooked on and lit at its door, a fireplace is cooked and lit in.
                at = here + front * (over ? half - 0.14f : _stove ? half + 0.05f : half - 0.05f) + up * (!over ? flame + 0.05f : _stove ? Def.SizeY + 0.08f : flame + 0.4f);
                // Whoever comes to it from behind or from beside it reaches round it from there.
                stand = Vector3.Dot(side, front) > half ? here + front * (half + (over ? BeforeFire : BeforeHearth)) : new Vector3(from.x, here.y, from.z);
                return true;
            }
            Vector3 way = side.sqrMagnitude > 0.01f ? side.normalized : front;
            bool open = Def.Visual == "campfire";
            if (open) half = Mathf.Min(Def.SizeX, Def.SizeZ) * RingHalf;
            at = here + way * (open ? over ? 0.25f : KindlingIn : half - 0.1f) + up * (open ? over ? 0.62f : 0.13f : flame + (over ? 0.16f : 0.02f));
            stand = here + way * (half + (open ? 0.3f : BeforeFire));
            return true;
        }

        /// <summary>Burning at its height, for a picture of the model.</summary>
        internal void ShowBurning()
        {
            if (_flames != null) _flames.Drive(1f, 1f);
        }

        /// <summary>Seconds before the last of the fuel is gone in which the flames get lower.</summary>
        private const float RunsLow = 90f;

        private void RefreshFire(Structure s)
        {
            if (_flames == null) return;
            float wanted = 0f;
            if (s.Heater != null && s.Heater.Lit)
                wanted = s.Heater.Fuel != null && !s.Heater.Fuel.IsEmpty ? 1f : Mathf.Lerp(0.5f, 1f, s.Heater.BurnRemaining / RunsLow);
            else if (s.Heater == null && s.Machine != null && s.Machine.FuelBurnRemaining > 0f && s.Machine.Status == MachineStatus.Working) wanted = 1f;
            // It stopped with fuel left that was burning: an extinguisher or the rain put it out.
            if (wanted <= 0f && s.Heater != null && s.Heater.BurnRemaining > 0f) _flames.Quench();
            _flames.Burn(wanted);
            // Now and then a furnace blows sparks out of its flue.
            if (_furnace == null || _flames.Strength < 0.5f || Time.time < _nextGlint) return;
            _nextGlint = Time.time + Random.Range(0.6f, 2.6f);
            FireEffects here = FireEffects.Here;
            if (here != null && (transform.position - here.Eye).sqrMagnitude < 50f * 50f) here.Sparks.Throw(transform.TransformPoint(_furnace.Value), Vector3.up * 1.6f, Random.Range(2, 6), 2.6f, 1f, 0.007f);
        }

        private Vector3? _furnace;
        private float _nextGlint;

        private int _scorch = -1;
        private bool _burning;

        /// <summary>
        /// Fuel from a bottle or a trap burns on the ground: it spreads in a moment, and the last flames die in its middle as
        /// the simulation ends it. The ground under it stays burnt.
        /// </summary>
        private void BurnGround(Structure s, DeviceStats d)
        {
            FireEffects here = FireEffects.Here;
            if (here == null) return;
            double left = s.EndsAt - Game.Session.World.Clock.ElapsedSeconds, age = d.Seconds - left;
            if (!_burning)
            {
                _burning = true;
                if (_deviceModel != null && d.Trigger != DeviceRules.Sensor) _deviceModel.SetActive(false);
                _flames = here.BurnGround(transform.position, d.Radius, unchecked((int)(Id.Value * 2654435761u >> 8)), age < 0.6, out _scorch);
            }
            if (_flames == null) return;
            // The edge burns out first: the last seconds belong to a few flames in the middle.
            _flames.Burn(Mathf.Clamp01(0.12f + (float)left / 4f), age < 0.6);
            here.Scorches.Heat(_scorch, 0.7f * _flames.Strength);
        }
    }
}
