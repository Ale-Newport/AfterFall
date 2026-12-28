using Afterfall.Domain.Vehicles;
using UnityEngine;
using UnityEngine.UIElements;

namespace Afterfall.Presentation.UI
{
    /// <summary>
    /// The instruments of the vehicle the survivor drives: revs round the edge with the red at the end, speed and gear in the
    /// middle, fuel below, and lamps for what the driver should know (engine, battery, handbrake, headlights).
    /// </summary>
    public sealed class DriveDial : VisualElement
    {
        private const float From = 140f, Sweep = 260f, Radius = 68f;
        private static readonly Color Face = new Color(0.05f, 0.055f, 0.06f, 0.78f), Track = new Color(1f, 1f, 1f, 0.16f), Ink = new Color(0.96f, 0.93f, 0.84f);
        private static readonly Color Red = new Color(0.9f, 0.25f, 0.18f), Amber = new Color(0.98f, 0.72f, 0.24f), Green = new Color(0.5f, 0.85f, 0.45f);

        /// <summary>The red of the words: the red of the dial is too dark for letters this small.</summary>
        private static readonly Color RedWord = new Color(1f, 0.45f, 0.36f);

        private readonly Label _speed, _gear, _engine, _battery, _brake, _lights;
        private float _revs, _fuel, _redFrom = 0.88f;
        private int _kmh = -1, _ticks = 6;
        private string _shown = "";

        public DriveDial()
        {
            AddToClassList("drive-dial");
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
            _speed = this.Put(UiKit.Text("0", "drive-speed"));
            this.Put(UiKit.Text("km/h", "drive-unit"));
            _gear = this.Put(UiKit.Text("N", "drive-gear"));
            VisualElement lamps = this.Put(UiKit.Div("drive-lamps"));
            _engine = lamps.Put(UiKit.Text("ENGINE", "drive-lamp"));
            _battery = lamps.Put(UiKit.Text("BATTERY", "drive-lamp"));
            _brake = lamps.Put(UiKit.Text("BRAKE", "drive-lamp"));
            _lights = lamps.Put(UiKit.Text("LIGHTS", "drive-lamp"));
        }

        /// <summary>Shows a vehicle as it is now; repaints only what has changed.</summary>
        public void Set(VehicleView car, VehicleState v, float capacity)
        {
            bool on = v.EngineOn;
            float redline = DrivetrainRules.Redline(car.Def), revs = car.Rpm / redline, fuel = Mathf.Clamp01(v.Fuel / Mathf.Max(1f, capacity));
            if (Mathf.Abs(revs - _revs) > 0.004f || Mathf.Abs(fuel - _fuel) > 0.004f)
            {
                _revs = Mathf.Clamp01(revs);
                _fuel = fuel;
                _ticks = Mathf.RoundToInt(redline / 1000f);
                MarkDirtyRepaint();
            }
            int kmh = Mathf.RoundToInt(Mathf.Abs(car.ForwardSpeed) * 3.6f);
            if (kmh != _kmh)
            {
                _kmh = kmh;
                _speed.text = kmh.ToString();
            }
            string gear = !on ? "-" : car.Gear < 0 ? "R" : car.Speed < 0.4f && Mathf.Abs(car.Throttle) < 0.05f ? "N" : GearNames[Mathf.Clamp(car.Gear, 0, GearNames.Length - 1)];
            if (gear != _shown)
            {
                _shown = gear;
                _gear.text = gear;
            }
            Lamp(_engine, v.Engine < 15f ? RedWord : Amber, v.Engine < 35f);
            Lamp(_battery, v.Battery < 8f ? RedWord : Amber, v.Battery < 20f || !on);
            Lamp(_brake, RedWord, car.Handbrake);
            Lamp(_lights, Green, car.HeadlightsOn);
        }

        private static readonly string[] GearNames = { "N", "1", "2", "3", "4", "5" };

        private static void Lamp(Label lamp, Color c, bool lit)
        {
            // Like in a real car: dark until there is something to say.
            UiKit.Show(lamp, lit);
            if (lit && lamp.resolvedStyle.color != c) lamp.style.color = c;
        }

        private void Draw(MeshGenerationContext ctx)
        {
            Painter2D p = ctx.painter2D;
            var c = new Vector2(contentRect.width * 0.5f, Radius + 8f);
            p.fillColor = Face;
            p.BeginPath();
            p.Arc(c, Radius + 7f, Angle.Degrees(0f), Angle.Degrees(360f));
            p.Fill();
            p.lineCap = LineCap.Butt;
            Arc(p, c, Radius, 0f, _redFrom, 6f, Track);
            Arc(p, c, Radius, _redFrom, 1f, 6f, new Color(Red.r, Red.g, Red.b, 0.5f));
            if (_revs > 0.005f) Arc(p, c, Radius, 0f, _revs, 6f, _revs > _redFrom ? Red : Ink);
            p.strokeColor = new Color(1f, 1f, 1f, 0.5f);
            p.lineWidth = 1.5f;
            for (int i = 0; i <= _ticks; i++)
            {
                float a = (From + Sweep * i / _ticks) * Mathf.Deg2Rad;
                var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                p.BeginPath();
                p.MoveTo(c + d * (Radius - 5f));
                p.LineTo(c + d * (Radius - 11f));
                p.Stroke();
            }
            // Fuel: a bar in the gap below, red when it is nearly gone.
            float y = c.y + Radius - 12f, half = 30f;
            Bar(p, c.x - half, c.x + half, y, Track);
            if (_fuel > 0.01f) Bar(p, c.x - half, c.x - half + 2f * half * _fuel, y, _fuel < 0.12f ? Red : Amber);
        }

        private static void Arc(Painter2D p, Vector2 c, float r, float from, float to, float width, Color ink)
        {
            p.strokeColor = ink;
            p.lineWidth = width;
            p.BeginPath();
            p.Arc(c, r, Angle.Degrees(From + Sweep * from), Angle.Degrees(From + Sweep * to));
            p.Stroke();
        }

        private static void Bar(Painter2D p, float x0, float x1, float y, Color ink)
        {
            p.strokeColor = ink;
            p.lineWidth = 5f;
            p.BeginPath();
            p.MoveTo(new Vector2(x0, y));
            p.LineTo(new Vector2(x1, y));
            p.Stroke();
        }
    }
}
