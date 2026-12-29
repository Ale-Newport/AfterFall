using Afterfall.Core;
using Afterfall.Domain.World;
using Afterfall.Presentation.Art;
using UnityEngine;

namespace Afterfall.Presentation
{
    // A transformer going up on its pole: an arc that lights the street, sparks, and the oil that burns off.
    internal sealed partial class CityEventViews
    {
        /// <summary>Seconds of the arc, how long the street is lit by it all, and how long the oil burns.</summary>
        private const float Arcs = .55f, Flashes = 1.7f, Burns = 26f;

        /// <summary>How high on its pole the transformer hangs, and how far from the camera the pole is taken away again (m).</summary>
        private const float CanAt = 5.9f, PoleSeen = 260f;

        private Light _flash;
        private float _flashAt = -1000f, _nextArc;
        private Vector3 _flashWorld;
        private Transform _pole;
        private GameObject _arc, _arcGlow, _oilGlow;
        private CitySmoke _oil;

        /// <summary>Where the transformer that went up last hangs (Unity metres), for the tour.</summary>
        internal Vector3 Can => Conversions.FromWorld(_flashWorld);

        /// <summary>
        /// Blows up the transformer over the pavement at <paramref name="at"/>. The simulation picks a place out of sight, so its
        /// pole can be put up together with the flash.
        /// </summary>
        internal void Blast(Vector3 at)
        {
            if (_flash == null) MakeTransformer();
            // The place is the pavement before a door: the pole stands beside it at the kerb and faces the road.
            Vector3 road = TowardsRoad(at);
            at += Vector3.Cross(Vector3.up, road) * 1.8f;
            _flashWorld = (at + Vector3.up * CanAt).ToWorld();
            _flashAt = Time.time;
            _nextArc = 0f;
            _pole.gameObject.SetActive(true);
            _pole.rotation = Quaternion.LookRotation(road);
            if (_oil != null) _oil.World = _flashWorld;
            WorldEffects.Smoke(at + Vector3.up * (CanAt + .6f), _gc.CameraRig.Camera.transform.position, 3f);
        }

        /// <summary>Which way the road lies from a place before a door: along the path that leads there from its step.</summary>
        private Vector3 TowardsRoad(Vector3 at)
        {
            Vec3 here = at.ToSim();
            WorldLayout layout = _gc.Session.World.Layout;
            ChunkContent street = layout.GetChunk(WorldLayout.ChunkOf(here.X), WorldLayout.ChunkOf(here.Z));
            Vec3 way = default;
            float nearest = 30f;
            if (street != null)
                foreach (RoadPath path in street.Streets)
                {
                    if (path.StreetClass != "entrance" || path.Points.Count < 2) continue;
                    Vec3 step = path.Points[0], road = path.Points[path.Points.Count - 1];
                    float d = WorldLayout.DistanceToSegmentXZ(here.X, here.Z, step, road, out _);
                    if (d >= nearest) continue;
                    nearest = d;
                    way = road - step;
                }
            way.Y = 0f;
            return way.Magnitude > .5f ? new Vector3(way.X, 0f, way.Z).normalized : Vector3.forward;
        }

        private void Flash()
        {
            if (_flash == null || !_pole.gameObject.activeSelf) return;
            float t = Time.time - _flashAt;
            Vector3 at = Conversions.FromWorld(_flashWorld), eye = _gc.CameraRig.Camera.transform.position;
            _pole.position = at - Vector3.up * CanAt;
            // A glare is a disc square to the eye: at the can itself its lower part would lean behind the pole and be cut off by it.
            Vector3 towards = eye - at;
            _arcGlow.transform.position = _oilGlow.transform.position = at + towards.normalized * Mathf.Min(2.5f, towards.magnitude * .3f);
            bool lit = t < Flashes, arcs = t < Arcs, struck = arcs && Mathf.Repeat(t, .11f) < .07f;
            if (_flash.enabled != lit) _flash.enabled = lit;
            Set(_arc, struck);
            Set(_arcGlow, struck);
            Set(_oilGlow, !arcs && t < Burns * .6f);
            float fire = Mathf.Clamp01((t - .2f) * 3f) * Mathf.Clamp01((Burns - t) / (Burns * .7f));
            if (_oil != null) _oil.Show(eye, _gc.CameraRig.Camera.farClipPlane, fire);
            if (t > Burns && (at - eye).sqrMagnitude > PoleSeen * PoleSeen) _pole.gameObject.SetActive(false);
            if (!lit) return;
            _flash.transform.position = at + _pole.forward * .9f;
            // Arcs first, then the oil burns off.
            _flash.color = arcs ? new Color(.62f, .82f, 1f) : new Color(1f, .5f, .18f);
            _flash.intensity = arcs ? (struck ? 120f : 15f) : 70f * Mathf.Exp(-(t - Arcs) * 3.2f);
            if (t < _nextArc || t > 1.3f) return;
            _nextArc = t + .13f;
            Sparks sparks = _gc.Fires != null ? _gc.Fires.Sparks : null;
            if (sparks == null) return;
            sparks.Throw(at + _pole.forward * .45f, _pole.forward * .5f + Vector3.up * .3f, 14, 8.5f, 1.9f, .022f, arcs);
        }

        private static void Set(GameObject part, bool on)
        {
            if (part.activeSelf != on) part.SetActive(on);
        }

        private void MakeTransformer()
        {
            _flash = new GameObject("Transformer flash").AddComponent<Light>();
            _flash.transform.SetParent(transform, false);
            _flash.type = LightType.Point;
            _flash.range = 45f;
            _flash.shadows = LightShadows.None;
            _pole = new GameObject("Transformer pole").transform;
            _pole.SetParent(transform, false);
            PropBuilder.PoleTransformer(_pole);
            Vector3 can = Vector3.up * CanAt;
            _arc = Shapes.Mesh(_pole, "Arc", MeshFactory.Cached("transformer arc", Bolt), MaterialLibrary.Emissive(new Color(.8f, .9f, 1f), new Color(9f, 14f, 22f)), can, null, false);
            GameObject Glare(string name, Color colour, float size) => Shapes.Mesh(_pole, name, MeshFactory.Cached("transformer " + name, () =>
            {
                var b = new MeshBuilder { Color = colour };
                b.Halo(new Vector3(0f, 0f, .4f), Vector3.down, size);
                b.Halo(new Vector3(0f, 0f, .4f), Vector3.down, size * .35f);
                return b.Build(name);
            }), CityLights.CarGlow, can, null, false);
            _arcGlow = Glare("arc glare", new Color(.5f, .75f, 1f, 1f), 7f);
            _oilGlow = Glare("oil glare", new Color(1f, .38f, .08f, .8f), 2.6f);
            Set(_arc, false);
            Set(_arcGlow, false);
            Set(_oilGlow, false);
            var oil = new MeshFactory.SmokeBuilder(4711);
            oil.Flames(new Vector3(0f, .38f, .1f), 6, .5f, .62f);
            oil.Flames(new Vector3(0f, -.45f, .3f), 4, .3f, .5f);
            oil.Smoke(new Vector3(0f, .7f, 0f), 14, .75f, .55f, .9f);
            oil.Glow(new Vector3(0f, .5f, .3f), 3f, .6f);
            _oil = CitySmoke.Create(transform, oil.Build("Burning oil"), true);
        }

        /// <summary>The arc between two terminals and down over the tank: a few jagged bolts, thick enough to be seen across a street.</summary>
        private static Mesh Bolt()
        {
            var b = new MeshBuilder();
            var rng = Afterfall.Core.DeterministicRandom.Derive(4711, "arc");
            for (int k = 0; k < 3; k++)
            {
                var from = new Vector3((k - 1) * .24f, .95f, .1f);
                for (int i = 0; i < 6; i++)
                {
                    var to = new Vector3((k - 1) * .24f + rng.Range(-.22f, .22f), .95f - (i + 1) * .24f, .34f + rng.Range(-.08f, .12f));
                    b.Cylinder(from, to, .022f, .018f, 5);
                    from = to;
                }
            }
            b.Sphere(new Vector3(0f, .85f, .15f), new Vector3(.2f, .16f, .16f), 1);
            return b.Build("transformer arc");
        }
    }

    public static partial class PropBuilder
    {
        /// <summary>A transformer on a wooden pole beside the pavement, blackened by its own fire. It faces the street (+Z).</summary>
        internal static void PoleTransformer(Transform root) => PropKit.Spawn(root, PropKit.Cached("prop:pole transformer", kit =>
        {
            const float can = 5.9f;
            MeshBuilder wood = kit[Mat(Surface.Wood, new Color(.3f, .24f, .18f))], steel = kit[Steel], tank = kit[Mat(Surface.PaintedMetal, new Color(.38f, .44f, .4f))];
            MeshBuilder black = kit[DarkMetal], porcelain = kit[Mat(Surface.Plain, new Color(.45f, .25f, .16f), .7f)];
            wood.Color = Tone(.95f);
            wood.Cylinder(new Vector3(0f, -.3f, 0f), new Vector3(0f, 8.3f, 0f), .16f, .115f, 12);
            wood.Box(new Vector3(0f, 7.75f, .14f), new Vector3(1.9f, .12f, .1f), null, .01f);
            steel.Color = Tone(.85f);
            for (int s = -1; s <= 1; s += 2) PropGeo.Rod(steel, new Vector3(.75f * s, 7.7f, .14f), new Vector3(0f, 7.1f, .13f), .018f);
            for (int i = -1; i <= 1; i++)
            {
                var at = new Vector3(i * .8f, 7.81f, .14f);
                porcelain.Cylinder(at, at + Vector3.up * .2f, .055f, .04f, 10);
                porcelain.Cylinder(at + Vector3.up * .08f, at + Vector3.up * .11f, .085f, .085f, 10);
                // The leads down to the terminals.
                PropGeo.Rod(black, at + Vector3.up * .16f, new Vector3(i * .2f, can + .98f, .5f), .012f);
            }
            // The tank with its ribs, scorched from the top down.
            var middle = new Vector3(0f, can, .5f);
            tank.Color = Tone(.8f);
            tank.Cylinder(middle - Vector3.up * .52f, middle - Vector3.up * .05f, .33f, .33f, 18);
            tank.Color = Tone(.34f);
            tank.Cylinder(middle - Vector3.up * .05f, middle + Vector3.up * .5f, .33f, .33f, 18);
            for (int i = 0; i < 12; i++)
            {
                Quaternion turn = Quaternion.Euler(0f, i * 30f + 15f, 0f);
                tank.Color = Tone(.55f);
                tank.Box(middle + turn * Vector3.forward * .37f, new Vector3(.02f, .72f, .1f), turn);
            }
            // The lid has lifted.
            black.Color = Tone(.7f);
            black.Cylinder(middle + new Vector3(0f, .52f, 0f), middle + new Vector3(.05f, .59f, .03f), .37f, .34f, 18);
            for (int i = -1; i <= 1; i++) porcelain.Cylinder(middle + new Vector3(i * .2f, .56f, 0f), middle + new Vector3(i * .2f, .95f, 0f), .05f, .03f, 8);
            for (int s = -1; s <= 1; s += 2) steel.Box(new Vector3(0f, can + .3f * s, .2f), new Vector3(.3f, .08f, .36f));
            // The cable goes down the pole and into the ground.
            PropGeo.Rod(black, new Vector3(.16f, 0f, .06f), new Vector3(.15f, can - .45f, .1f), .03f);
            steel.Box(new Vector3(.17f, 1.1f, .06f), new Vector3(.1f, 2.2f, .1f), null, .01f);
            Warning(kit, new Vector3(0f, 2.3f, .165f), Quaternion.identity, .26f);
        }));
    }
}
