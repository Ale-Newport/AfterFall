using Afterfall.Presentation;
using UnityEngine;
using UnityEngine.UIElements;

namespace Afterfall.Presentation.UI
{
    /// <summary>
    /// Marks round the crosshair in a fight: how far a shot can stray, ticks when a blow lands, arcs towards whatever hurt the survivor, and a ring that
    /// closes as a big weapon is drawn back. Drawn with the vector painter, and only while there is something to show.
    /// </summary>
    public sealed class CombatOverlay : VisualElement
    {
        private static readonly Color Ink = new Color(1f, 1f, 1f, 0.92f), Shade = new Color(0f, 0f, 0f, 0.45f);
        private static readonly Color Red = new Color(0.95f, 0.22f, 0.16f), Amber = new Color(0.98f, 0.8f, 0.35f);

        private readonly GameController _gc;
        private bool _drawn;

        /// <summary>Pixels from the crosshair to its brackets (-1: none), as shown and as wanted.</summary>
        private float _gap = -1f, _gapShown = -1f;

        public CombatOverlay(GameController gc)
        {
            _gc = gc;
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.left = style.top = style.right = style.bottom = 0f;
            generateVisualContent += Draw;
        }

        /// <summary>Redraws when there is something to show, and once more when it has gone.</summary>
        public void Refresh(bool visible)
        {
            RefreshGap(visible);
            bool any = visible && Busy(), moved = Mathf.Abs(_gap - _gapShown) > 0.4f;
            if (any || _drawn || moved) MarkDirtyRepaint();
            if (moved) _gapShown = _gap;
            _drawn = any;
        }

        /// <summary>The brackets stand where the edge of the next shot's spread is, on the screen as it is now.</summary>
        private void RefreshGap(bool visible)
        {
            float spread = visible ? _gc.CrosshairSpread : -1f;
            if (spread < 0f)
            {
                _gap = -1f;
                return;
            }
            float half = contentRect.height * 0.5f, view = Mathf.Tan(_gc.CameraRig.Camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float gap = Mathf.Clamp(half * Mathf.Tan(spread * Mathf.Deg2Rad) / Mathf.Max(0.05f, view), 4f, half * 0.6f);
            _gap = _gap < 0f ? gap : Mathf.Lerp(_gap, gap, 1f - Mathf.Exp(-18f * Time.unscaledDeltaTime));
        }

        private bool Busy()
        {
            CombatFeedback f = _gc.Feedback;
            if (_gc.Drawn >= 0f || HitLeft(f) > 0f) return true;
            foreach (CombatFeedback.Hurt h in f.Hurts)
                if (Time.time - h.At < CombatFeedback.HurtSeconds) return true;
            return false;
        }

        /// <summary>1 when a hit has just landed, 0 when its ticks are gone.</summary>
        private float HitLeft(CombatFeedback f)
        {
            if (!_gc.Settings.HitMarkers) return 0f;
            float hit = 1f - (Time.time - f.HitAt) / CombatFeedback.HitSeconds, kill = 1f - (Time.time - f.KillAt) / CombatFeedback.KillSeconds;
            return Mathf.Clamp01(Mathf.Max(hit, kill));
        }

        private void Draw(MeshGenerationContext ctx)
        {
            if (!_drawn && _gapShown < 0f) return;
            Painter2D p = ctx.painter2D;
            Vector2 c = contentRect.center;
            p.lineCap = LineCap.Round;
            if (_gapShown >= 0f) DrawBrackets(p, c, _gapShown);
            if (!_drawn) return;
            CombatFeedback f = _gc.Feedback;
            foreach (CombatFeedback.Hurt h in f.Hurts) DrawHurt(p, c, h);
            if (_gc.Drawn >= 0f) DrawCharge(p, c, _gc.Drawn);
            float hit = HitLeft(f);
            if (hit > 0f) DrawHit(p, c, hit, Time.time - f.KillAt < CombatFeedback.KillSeconds, f.Critical);
        }

        private static void DrawBrackets(Painter2D p, Vector2 c, float gap)
        {
            for (int pass = 0; pass < 2; pass++)
            {
                p.strokeColor = pass == 0 ? Shade : Ink;
                p.lineWidth = pass == 0 ? 3.6f : 1.8f;
                p.BeginPath();
                for (int i = 0; i < 4; i++)
                {
                    var d = new Vector2(i == 0 ? 1f : i == 1 ? -1f : 0f, i == 2 ? 1f : i == 3 ? -1f : 0f);
                    p.MoveTo(c + d * gap);
                    p.LineTo(c + d * (gap + 7f));
                }
                p.Stroke();
            }
        }

        private static void DrawHit(Painter2D p, Vector2 c, float left, bool killed, bool critical)
        {
            // The ticks jump outwards a little as they fade.
            float from = (killed ? 9f : 7f) + (1f - left) * 3f, to = from + (killed ? 10f : critical ? 9f : 7f);
            Color ink = killed ? Red : critical ? Amber : Ink;
            ink.a = Mathf.Sqrt(left);
            Color shade = Shade;
            shade.a *= ink.a;
            for (int pass = 0; pass < 2; pass++)
            {
                p.strokeColor = pass == 0 ? shade : ink;
                p.lineWidth = (killed ? 3f : 2.2f) + (pass == 0 ? 2f : 0f);
                p.BeginPath();
                for (int i = 0; i < 4; i++)
                {
                    float a = (45f + 90f * i) * Mathf.Deg2Rad;
                    var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                    p.MoveTo(c + d * from);
                    p.LineTo(c + d * to);
                }
                p.Stroke();
            }
        }

        private static void DrawCharge(Painter2D p, Vector2 c, float k)
        {
            p.lineWidth = k >= 1f ? 3.5f : 2.5f;
            p.strokeColor = k >= 1f ? Amber : new Color(1f, 1f, 1f, 0.6f);
            p.BeginPath();
            p.Arc(c, 17f, Angle.Degrees(-90f), Angle.Degrees(-90f + 359.9f * k));
            p.Stroke();
        }

        private void DrawHurt(Painter2D p, Vector2 c, CombatFeedback.Hurt h)
        {
            float age = Time.time - h.At;
            if (age >= CombatFeedback.HurtSeconds || _gc.Player == null) return;
            Vector3 to = h.From.ToUnity() - _gc.Player.transform.position, ahead = _gc.CameraRig.ViewTransform.forward;
            to.y = ahead.y = 0f;
            if (to.sqrMagnitude < 0.01f || ahead.sqrMagnitude < 1e-4f) return;
            // Up on the screen is where the camera looks.
            float angle = Vector3.SignedAngle(ahead, to, Vector3.up) - 90f;
            float fade = 1f - Mathf.Clamp01((age - 0.5f) / (CombatFeedback.HurtSeconds - 0.5f)), half = Mathf.Lerp(16f, 26f, h.Strength), r = 118f + (1f - fade) * 8f;
            Color ink = Red;
            ink.a = 0.85f * fade;
            p.strokeColor = ink;
            p.lineWidth = Mathf.Lerp(5f, 10f, h.Strength);
            p.lineCap = LineCap.Butt;
            p.BeginPath();
            p.Arc(c, r, Angle.Degrees(angle - half), Angle.Degrees(angle + half));
            p.Stroke();
            // A point on the arc shows which way.
            var d = new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad));
            var n = new Vector2(-d.y, d.x);
            p.fillColor = ink;
            p.BeginPath();
            p.MoveTo(c + d * (r + 18f));
            p.LineTo(c + d * (r + 4f) + n * 9f);
            p.LineTo(c + d * (r + 4f) - n * 9f);
            p.ClosePath();
            p.Fill();
            p.lineCap = LineCap.Round;
        }
    }
}
