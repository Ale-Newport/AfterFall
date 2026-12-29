using System.Collections.Generic;
using Afterfall.Domain.World;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The ground floor of a city building towards the street: stall risers, framed display windows, pilasters and a
    /// fascia with the shop's name; a hotel's or tower's lobby; and the band and pillars of a public building. The street's stand-in and the real building use the same pieces, so nothing changes when
    /// one replaces the other: only the panes of each bay give way to the real window.
    /// All in the building's frame, front towards +Z. Safe on worker threads.
    /// </summary>
    internal static class Shopfront
    {
        // A bay's glass: a pane of 1.6 m in the middle, with a side light on either hand. The real window behind it takes in
        // all three, or where a door or a wall is too near the middle one only (BuildingPlans.OpenDisplays).
        private const float Half = 1.62f, Opening = 0.8f, Sill = 0.78f, Head = 3.05f;

        /// <summary>How far a shop's glass stands out of the wall (its posts reach out to 0.12 m).</summary>
        internal const float Lift = 0.07f;

        // The real windows of a floor that is not glazed (BuildingPlans.Windows, 0.15 m floor).
        private const float LowSill = 1.05f, LowHead = 2.45f;

        private static readonly Color[] Paints =
        {
            new Color(.014f, .075f, .05f), new Color(.13f, .02f, .016f), new Color(.016f, .032f, .095f), new Color(.018f, .018f, .02f),
            new Color(.36f, .3f, .2f), new Color(.016f, .09f, .095f), new Color(.2f, .095f, .03f), new Color(.075f, .03f, .06f)
        };

        // The bronze of a lobby's front: nearly black, its posts tore the pale glass behind them into shapes like broken letters from the next street on.
        private static readonly Color Bronze = new Color(.105f, .083f, .064f);

        private static Color Paint(StreetFront front, int style) => front.Trade == GroundTrade.Lobby ? Bronze : Paints[(style >> 11) & 7];

        private static readonly Color[] Letters =
        {
            new Color(1f, .84f, .56f), new Color(1f, .93f, .8f), new Color(1f, .6f, .16f), new Color(1f, .3f, .16f), new Color(.45f, .95f, .85f)
        };

        private static readonly string[] Families = { "HART", "FENTON", "BELL", "WEST", "BLAKE", "MOSS", "TURNER", "ASHBY", "COLE", "MARSH", "PIKE", "LUNN" };
        private static readonly string[] ShopTrades = { "PROVISIONS", "GENERAL STORE", "GROCERS", "HOUSEHOLD GOODS", "MINI MARKET", "FOOD AND WINE" };
        private static readonly string[] CafeNames = { "CORNER CAFE", "TEA ROOMS", "STATION CAFE", "GOOD COFFEE", "BLUE KETTLE CAFE", "THE BREAD OVEN" };
        private static readonly string[] PubNames = { "THE HERON", "OLD ANCHOR", "THE LAMPLIGHTER", "KING'S HEAD", "THE FERRYMAN", "RED LION" };

        /// <summary>True for a trade behind display windows.</summary>
        internal static bool Displays(GroundTrade t) => t != GroundTrade.None && t != GroundTrade.Public;

        /// <summary>The name over the door: the trade is what the shop inside sells.</summary>
        internal static string Title(StreetFront front, int style)
        {
            int n = (style >> 9) & 0xffff;
            switch (front.Trade)
            {
                case GroundTrade.Shop: return (n & 1) == 0 ? Families[n / 2 % Families.Length] + (n % 3 == 0 ? " AND SONS" : "") + "  " + ShopTrades[n / 7 % ShopTrades.Length] : ShopTrades[n / 2 % ShopTrades.Length];
                case GroundTrade.Cafe: return CafeNames[n % CafeNames.Length];
                case GroundTrade.Pub: return PubNames[n % PubNames.Length];
                case GroundTrade.Market: return "PUBLIC MARKET";
                default: return front.Name;
            }
        }

        /// <summary>What the board that hangs out over the pavement says, on two lines: a pub's name, or what the shop sells, as over its door.</summary>
        internal static (string First, string Second) Hanging(Programme use, int style)
        {
            int n = (style >> 9) & 0xffff;
            string text = use == Programme.Pub ? PubNames[n % PubNames.Length] : use == Programme.MarketHall ? "PUBLIC MARKET" : ShopTrades[((n & 1) == 0 ? n / 7 : n / 2) % ShopTrades.Length];
            int gap = text.LastIndexOf(' ');
            return gap < 0 ? (text, "") : (text.Substring(0, gap), text.Substring(gap + 1));
        }

        // When the lights go out: 0 long shut, 1 late in the evening, 2 never, 3 at closing time (AfterfallFacade.hlsl).
        private static int Hours(StreetFront front, int style)
        {
            if (front.Trade == GroundTrade.Pub || front.Trade == GroundTrade.Lobby) return 2;
            int n = ((style >> 5) ^ (style >> 13)) & 31;
            return n < 4 ? 0 : n < 10 ? 3 : n < 27 ? 1 : 2;
        }

        /// <summary>
        /// Whether a steel shutter is down over a window (<see cref="Build"/>): over every one of a shop that has shut for good.
        /// One stuck half way still covers what a body would climb through.
        /// </summary>
        internal static bool ShutterDown(PlanWindow window)
        {
            if (window.Floor != 0 || window.OutZ <= 0f || !PlanBuilder.StreetFacade(window.Plan)) return false;
            return ShutterDown(BuildingPlans.FrontOf(window.Plan), Frontage.Style(window.Plan), window.X);
        }

        /// <summary>The same for a place along a front.</summary>
        internal static bool ShutterDown(StreetFront front, int style, float x)
        {
            if (front == null || !Displays(front.Trade) || front.Trade == GroundTrade.Lobby || Hours(front, style) != 0) return false;
            foreach (float bay in front.Bays)
                if (Within(front, bay) && Mathf.Abs(bay - x) < 1.4f) return true;
            return false;
        }

        /// <summary>Whether a place along a front is behind a shop's glass.</summary>
        internal static bool Behind(StreetFront front, float x) => front != null && Displays(front.Trade) && Within(front, x);

        private static float LampCode(int hours) => hours == 0 ? CityLights.Dead : hours == 1 ? CityLights.Evening : hours == 3 ? CityLights.ShopHours : 0.85f;

        /// <summary>The code of the lamps inside (<see cref="CityLights.LampStrength"/>): when the shop shuts one stays on, and the sign burns low.</summary>
        internal static float InsideLamps(StreetFront front, int style) => ShopCode(Hours(front, style));

        private static float ShopCode(int hours) => hours == 1 ? CityLights.EveningShop : hours == 3 ? CityLights.DayShop : LampCode(hours);

        private static int Trade(StreetFront front) =>
            front.Trade == GroundTrade.Cafe ? 1 : front.Trade == GroundTrade.Pub ? 2 : front.Trade == GroundTrade.Lobby ? 3 : front.Trade == GroundTrade.Market ? 4 : 0;

        // papers: old posters on some of the panes, which only those have that never give way to a real window.
        private static float GlassCode(StreetFront front, int hours, bool papers = false) => ((Trade(front) << 3) | (hours << 6) | (papers ? 2 : 0)) / 255f;

        private static void Pane(MeshBuilder glass, int style, float width, float depth, float x0, float x1, float y0, float y1) =>
            Facades.Piece(glass, style, false, width, depth, 0, x0, x1, y0, y1, Lift);

        /// <summary>
        /// The panes of each bay, while the ground floor behind it is not built. What the finished plan has no window
        /// behind keeps its pane in <see cref="Build"/>.
        /// </summary>
        internal static void Panes(MeshBuilder glass, StreetFront front, int style, float width, float depth)
        {
            if (!Displays(front.Trade)) return;
            glass.Color = new Color(1f, 1f, 1f, GlassCode(front, Hours(front, style)));
            foreach (float bay in front.Bays)
                if (Within(front, bay) && front.HasWindow(bay)) Panes(glass, front, style, width, depth, bay);
        }

        private static void Panes(MeshBuilder glass, StreetFront front, int style, float width, float depth, float bay)
        {
            if (Wide(front, bay)) SideLights(glass, style, width, depth, bay);
            Pane(glass, style, width, depth, bay - Opening + 0.03f, bay + Opening - 0.03f, front.TallFront ? Sill : LowSill, front.TallFront ? Head : LowHead);
        }

        /// <summary>The same panes of one bay before its real window, in the mesh of <see cref="CityLook.Pane"/>: they give way to it nearer the eye.</summary>
        internal static void Before(MeshBuilder pane, StreetFront front, int style, float width, float depth, float along)
        {
            pane.Color = new Color(1f, 1f, 1f, Facades.ShopPane(Trade(front), Hours(front, style)));
            foreach (float bay in front.Bays)
                if (Mathf.Abs(bay - along) < 0.1f) Panes(pane, front, style, width, depth, bay);
        }

        /// <summary>The outer face of the glass that takes their place, <paramref name="lift"/> metres out of the wall: each piece of it hangs as they do.</summary>
        internal static void Glass(MeshBuilder glass, StreetFront front, int style, float width, float depth, float x0, float x1, float y0, float y1, float lift)
        {
            glass.Color = new Color(1f, 1f, 1f, Facades.ShopPane(Trade(front), Hours(front, style)));
            Facades.Piece(glass, style, false, width, depth, 0, x0, x1, y0, y1, lift);
        }

        /// <summary>The same where the glass is gone, <paramref name="lift"/> metres out of the wall: the shop without a pane before it.</summary>
        internal static void BeforeHole(MeshBuilder pane, StreetFront front, int style, float width, float depth, float x, float across, float low, float high, float lift)
        {
            pane.Color = new Color(1f, 1f, 1f, Facades.ShopPane(Trade(front), Hours(front, style), true));
            Facades.Piece(pane, style, false, width, depth, 0, x - across * 0.5f, x + across * 0.5f, low, high, lift);
        }

        /// <summary>A window whose glass is gone, over the panes that show it whole: what stands in the shop, without a reflection.</summary>
        internal static void KnockedOut(MeshBuilder glass, StreetFront front, int style, float width, float depth, float x, float across, float low, float high)
        {
            glass.Color = new Color(1f, 1f, 1f, GlassCode(front, Hours(front, style)) + 1f / 255f);
            Facades.Piece(glass, style, false, width, depth, 0, x - across * 0.5f, x + across * 0.5f, low, high, Lift + 0.006f);
        }

        private static void SideLights(MeshBuilder glass, int style, float width, float depth, float bay)
        {
            Pane(glass, style, width, depth, bay - 1.55f, bay - 0.835f, Sill, Head);
            Pane(glass, style, width, depth, bay + 0.835f, bay + 1.55f, Sill, Head);
        }

        /// <summary>Whether the real window behind a bay takes in its side lights too.</summary>
        private static bool Wide(StreetFront front, float bay)
        {
            foreach (float x in front.Wide)
                if (Mathf.Abs(x - bay) < 0.1f) return true;
            return false;
        }

        private static bool Within(StreetFront front, float x) => x > front.From && x < front.To;

        /// <summary>Everything but the middle panes and the doors (<see cref="Doorstep"/>).</summary>
        internal static void Build(MeshBuilder trim, MeshBuilder signs, MeshBuilder glass, StreetFront front, int style, Programme use, float width, float depth, bool hillside)
        {
            float z = depth * 0.5f;
            void Box(Color c, float x0, float x1, float y0, float y1, float d0, float d1)
            {
                trim.Color = c;
                trim.Box(new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, z + (d0 + d1) * 0.5f), new Vector3(x1 - x0, y1 - y0, d1 - d0));
            }
            if (front.Trade == GroundTrade.Public)
            {
                Public(Box, signs, front, use, width, z);
                return;
            }
            if (front.Trade == GroundTrade.None) return;

            bool lobby = front.Trade == GroundTrade.Lobby;
            int hours = Hours(front, style);
            Color paint = Paint(front, style);
            Color light = Color.Lerp(paint, new Color(.62f, .55f, .42f), lobby ? .16f : .24f), dark = Tone(paint, .6f);
            float a = front.From + 0.04f, b = front.To - 0.04f;
            glass.Color = new Color(1f, 1f, 1f, GlassCode(front, hours));
            float low = front.TallFront ? Sill : LowSill, high = front.TallFront ? Head : LowHead;
            int number = 0;
            foreach (float bay in front.Bays)
            {
                if (!Within(front, bay)) continue;
                // The riser under the glass, with two sunk panels, and its sill.
                Box(paint, bay - Half, bay + Half, -0.2f, Sill - 0.06f, -0.02f, 0.14f);
                for (int s = -1; s <= 1; s += 2)
                {
                    Box(light, bay + s * 0.8f - 0.68f, bay + s * 0.8f + 0.68f, 0.17f, Sill - 0.17f, 0.12f, 0.158f);
                    Box(dark, bay + s * 0.8f - 0.62f, bay + s * 0.8f + 0.62f, 0.23f, Sill - 0.23f, 0.15f, 0.164f);
                }
                Box(light, bay - Half, bay + Half, Sill - 0.06f, Sill, -0.02f, 0.19f);
                // The frame: posts, a transom at the height of the real window's, the head.
                foreach ((float from, float to) in Posts) Box(paint, bay + from, bay + to, Sill, Head, 0f, 0.12f);
                Box(paint, bay - Half, bay + Half, 2.6f, 2.66f, 0f, 0.11f);
                Box(paint, bay - Half, bay + Half, Head, 3.13f, 0f, 0.13f);
                // The side lights.
                if (!Wide(front, bay))
                {
                    // The newest coast has real windows behind these as well, which from afar is not known here.
                    glass.Color = new Color(1f, 1f, 1f, GlassCode(front, hours, !hillside));
                    SideLights(glass, style, width, depth, bay);
                    glass.Color = new Color(1f, 1f, 1f, GlassCode(front, hours));
                }
                if (!front.HasWindow(bay)) Pane(glass, style, width, depth, bay - 0.77f, bay + 0.77f, Sill, Head);
                else if (!front.TallFront)
                {
                    Pane(glass, style, width, depth, bay - 0.77f, bay + 0.77f, Sill, low);
                    Pane(glass, style, width, depth, bay - 0.77f, bay + 0.77f, high, Head);
                }
                // A shop that has shut for good has its shutters down, one of them stuck half way.
                if (hours == 0)
                {
                    float hem = ((style >> 7) + number) % 3 == 0 ? 1.7f : Sill + 0.02f;
                    var steel = new Color(.2f, .21f, .21f);
                    for (float y = hem; y < Head - 0.05f; y += 0.15f) Box((int)(y * 100f) % 2 == 0 ? steel : Tone(steel, .82f), bay - 1.58f, bay + 1.58f, y, y + 0.14f, 0.1f, 0.135f);
                    Box(Tone(steel, .5f), bay - 1.58f, bay + 1.58f, hem - 0.05f, hem, 0.1f, 0.16f);
                }
                number++;
            }

            // Panelling round the doors.
            foreach (float door in front.Doors)
            {
                if (!Within(front, door)) continue;
                float left = a, right = b;
                foreach (float bay in front.Bays)
                {
                    if (bay < door) left = Mathf.Max(left, bay + Half);
                    else right = Mathf.Min(right, bay - Half);
                }
                if (door - 0.9f > left) Box(paint, left, door - 0.9f, -0.2f, 3.13f, -0.02f, 0.06f);
                if (right > door + 0.9f) Box(paint, door + 0.9f, right, -0.2f, 3.13f, -0.02f, 0.06f);
                Box(paint, door - 0.9f, door + 0.9f, 2.53f, 3.13f, -0.02f, 0.06f);
                for (int s = -1; s <= 1; s += 2) Box(light, door + s * 0.98f - 0.09f, door + s * 0.98f + 0.09f, -0.2f, 2.72f, 0f, 0.16f);
            }

            // Pilasters between the bays, clear of the doors.
            float first = -width * 0.5f + BuildingPlans.BayOffset(width);
            for (float x = first; x < b + 0.3f; x += BuildingPlans.CityBay)
            {
                float at = Mathf.Clamp(x, a + 0.17f, b - 0.17f);
                bool clear = x > a - 0.3f;
                foreach (float door in front.Doors) clear &= Mathf.Abs(door - at) > 1.26f;
                if (!clear) continue;
                Box(light, at - 0.16f, at + 0.16f, -0.2f, 3.13f, 0f, 0.2f);
                Box(paint, at - 0.19f, at + 0.19f, -0.2f, 0.34f, 0f, 0.24f);
                Box(paint, at - 0.19f, at + 0.19f, 2.92f, 3.13f, 0f, 0.26f);
            }

            // The fascia. Behind an awning it stands above it (HillsideArchitecture).
            string title = Title(front, style);
            bool awning = hillside && HillsideArchitecture.HasAwning(use);
            float bottom = awning ? 3.45f : 3.13f, top = awning ? 4.2f : 3.62f, face = awning ? 0.3f : 0.25f;
            if (awning) Box(paint, a, b, 3.13f, bottom, 0f, 0.16f);
            Box(light, a, b, bottom, top, 0f, face - 0.05f);
            Box(dark, a + 0.12f, b - 0.12f, bottom + 0.07f, top - 0.07f, 0.02f, face);
            Box(light, a - 0.03f, b + 0.03f, top, top + 0.09f, 0f, face + 0.1f);
            Sign(signs, title, new Vector3((a + b) * 0.5f, (bottom + top) * 0.5f, z + face + 0.012f), b - a - 0.7f, top - bottom, SignColour(front, style), ShopCode(hours));
        }

        // From where to where the posts of a bay stand. The outer ones reach the pilasters: a slit of 2 cm there was a bright thread from afar.
        // The inner ones are 11 cm wide, over the edges of the panes: one of 7 cm is less than a pixel from 55 m on.
        private static readonly (float From, float To)[] Posts = { (-1.65f, -1.55f), (-0.855f, -0.745f), (0.745f, 0.855f), (1.55f, 1.65f) };

        private delegate void Slab(Color c, float x0, float x1, float y0, float y1, float d0, float d1);

        // The top of that band: well below the sills of the first floor.
        private const float BandTop = 3.83f;

        // A public building: a painted band with its name over the ground floor and brick pillars between the bays. Without "signs" as it is seen a block away.
        private static void Public(Slab box, MeshBuilder signs, StreetFront front, Programme use, float width, float z)
        {
            bool civic = use == Programme.Hospital || use == Programme.Clinic;
            Color colour = civic ? new Color(.03f, .19f, .2f) : use == Programme.FireStation ? new Color(.34f, .03f, .012f) : new Color(.03f, .085f, .17f);
            float half = width * 0.5f;
            box(colour, -half - 0.07f, half + 0.07f, 3.05f, BandTop, -0.03f, 0.32f);
            // The rail on it ends within the slab of the cross, where there is one: past it, its end stood out of the slab's face.
            if (signs != null) box(Color.Lerp(colour, Color.white, .3f), -half - 0.1f, civic ? half - 0.07f : half + 0.1f, BandTop, BandTop + 0.07f, -0.03f, 0.37f);
            for (float x = -half; x <= half + 0.01f; x += BuildingPlans.CityBay)
            {
                bool clear = true;
                foreach (float door in front.Doors) clear &= Mathf.Abs(door - x) > 1.12f;
                if (!clear) continue;
                box(new Color(.24f, .085f, .05f), x - 0.195f, x + 0.195f, 0.3f, 3.05f, -0.03f, 0.27f);
                if (signs != null) box(new Color(.3f, .28f, .24f), x - 0.23f, x + 0.23f, -0.2f, 0.3f, -0.03f, 0.31f);
            }
            if (civic)
            {
                box(colour, half - 0.08f, half + 0.08f, 3.65f, 5.13f, 0f, 1.42f);
                if (signs == null) return;
                signs.Color = new Color(1f, 1f, 1f, 0.85f);
                signs.Box(new Vector3(half, 4.39f, z + 0.68f), new Vector3(0.19f, 1.05f, 0.3f));
                signs.Box(new Vector3(half, 4.39f, z + 0.68f), new Vector3(0.19f, 0.3f, 1.05f));
            }
            if (signs == null) return;
            // Read from across a wide street and along the wall: large, and with less light than a shop's name.
            Sign(signs, front.Name, new Vector3(0f, (3.05f + BandTop) * 0.5f, z + 0.332f), width - 1f, BandTop - 3.05f, SignColour(front, 0), 0.7f);
        }

        // Lit letters, as large as the fascia allows and bold: seen along the street, thin uprights break up into dots.
        private static void Sign(MeshBuilder signs, string title, Vector3 centre, float width, float height, Color colour, float code)
        {
            if (title.Length == 0) return;
            colour.a = code;
            PlanBuilder.Lettering(signs, title, centre, Vector3.forward, Art.SignLetters.Fit(title, width, height * 0.62f, true), colour, true);
        }

        // The letters over a shop, in linear light.
        private static Color SignColour(StreetFront front, int style) =>
            front.Trade == GroundTrade.Lobby ? Letters[0] : front.Trade == GroundTrade.Public ? Letters[1] : Letters[((style >> 14) & 0xff) % Letters.Length];

        /// <summary>The light of a lobby behind its glass, unlike that of a shop.</summary>
        internal static readonly Color LobbyLight = new Color(1f, .8f, .55f);

        /// <summary>About how high a lit sign hangs over the pavement (m).</summary>
        internal const float SignHeight = 3.5f;

        /// <summary>
        /// The light a shop throws on the pavement: a real one inside its front while the camera is near
        /// (<see cref="StreetLightPool"/>), a drawn pool farther off, and that of its sign in the sign's colour. The builder's matrix
        /// places the building.
        /// </summary>
        internal static void Spill(MeshBuilder glow, List<StreetLamp> lamps, StreetFront front, int style, float depth)
        {
            int hours = front.Trade == GroundTrade.Public ? 2 : Hours(front, style);
            if (front.Trade == GroundTrade.None || hours == 0) return;
            if (Title(front, style).Length > 0) lamps.Add(new StreetLamp
            {
                Position = glow.Matrix.MultiplyPoint3x4(new Vector3(front.Trade == GroundTrade.Public ? 0f : (front.From + front.To) * 0.5f, SignHeight, depth * 0.5f + 0.3f)),
                Towards = glow.Matrix.MultiplyVector(Vector3.forward), Colour = SignColour(front, style).gamma, Code = ShopCode(hours), Kind = LampKind.Sign
            });
            if (!Displays(front.Trade)) return;
            Color colour = front.Trade == GroundTrade.Cafe || front.Trade == GroundTrade.Pub ? new Color(1f, .66f, .34f) : front.Trade == GroundTrade.Lobby ? LobbyLight : new Color(1f, .87f, .68f);
            float z = depth * 0.5f, code = LampCode(hours);
            for (int i = 0; i < front.Bays.Count; i += 2)
            {
                float x = front.Bays[i], pair = i + 1 < front.Bays.Count ? front.Bays[i + 1] : x;
                if (!Within(front, x)) continue;
                bool two = pair > x && Within(front, pair) && pair - x < 3.7f;
                if (two) x = (x + pair) * 0.5f;
                lamps.Add(new StreetLamp { Position = glow.Matrix.MultiplyPoint3x4(new Vector3(x, 2.95f, z - 2.3f)), Towards = glow.Matrix.MultiplyVector(Vector3.forward), Colour = colour, Code = code, Kind = LampKind.Shop, Half = two ? WetStreak.WindowHalf : WetStreak.BayHalf });
                glow.Color = new Color(colour.r * .8f, colour.g * .8f, colour.b * .8f, code);
                glow.LightPool(new Vector3(x, 0.08f, z + 1.6f), Vector3.right * (two ? 4.4f : 2.9f), Vector3.forward * 3.2f);
            }
        }

        /// <summary>What still shows of a shopfront from the end of the street.</summary>
        internal static void Far(MeshBuilder trim, StreetFront front, int style, Programme use, float width, float depth, bool hillside)
        {
            if (front.Trade == GroundTrade.Public)
                Public((c, x0, x1, y0, y1, d0, d1) =>
                {
                    trim.Color = c;
                    trim.Box(new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, depth * 0.5f + (d0 + d1) * 0.5f), new Vector3(x1 - x0, y1 - y0, d1 - d0));
                }, null, front, use, width, depth * 0.5f);
            if (!Displays(front.Trade)) return;
            bool awning = hillside && HillsideArchitecture.HasAwning(use);
            Color paint = Paint(front, style), light = Color.Lerp(paint, new Color(.62f, .55f, .42f), front.Trade == GroundTrade.Lobby ? .16f : .24f);
            float bottom = awning ? 3.13f : 3.05f, top = awning ? 4.29f : 3.7f, z = depth * 0.5f;
            trim.Color = paint;
            trim.Box(new Vector3((front.From + front.To) * 0.5f, (bottom + top) * 0.5f, z + 0.14f), new Vector3(front.To - front.From - 0.1f, top - bottom, 0.3f));
            void Face(Color c, float x0, float x1, float y0, float y1, float off)
            {
                trim.Color = c;
                trim.Quad(new Vector3(x0, y0, z + off), new Vector3(x1, y0, z + off), new Vector3(x1, y1, z + off), new Vector3(x0, y1, z + off));
            }
            // The riser under each window, its two inner posts, and the pilaster to the right of it with the posts beside that.
            for (int i = 0; i < front.Bays.Count; i++)
            {
                float bay = front.Bays[i];
                if (!Within(front, bay)) continue;
                Face(paint, bay - Half, bay + Half, -0.2f, Sill, 0.14f);
                for (int s = 1; s < 3; s++) Face(paint, bay + Posts[s].From, bay + Posts[s].To, Sill, bottom, 0.12f);
                bool first = i == 0 || bay - front.Bays[i - 1] > BuildingPlans.CityBay + 0.1f || !Within(front, front.Bays[i - 1]), last = i + 1 == front.Bays.Count || front.Bays[i + 1] - bay > BuildingPlans.CityBay + 0.1f;
                if (first) Face(light, bay - 1.96f, bay - 1.55f, -0.2f, bottom, 0.2f);
                Face(light, bay + 1.55f, bay + (last ? 1.96f : BuildingPlans.CityBay - 1.55f), -0.2f, bottom, 0.2f);
            }
        }

        private static Color Tone(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, 1f);
    }
}
