using System;

namespace Afterfall.Domain.World
{
    /// <summary>What is seen to hang at a window. The number is in the walls' vertex colours (Facades.Code), and AfterfallCloth in AfterfallFacade.hlsl reads it.</summary>
    public enum WindowCloth
    {
        /// <summary>What the bay's own dice say, for walls whose rooms nobody has asked about.</summary>
        ByTheBay,
        None,

        /// <summary>A pair of curtains, drawn back.</summary>
        Curtains,

        /// <summary>A blind, part of the way down.</summary>
        Blind,
        BlindDown,

        /// <summary>A pair of curtains across the window.</summary>
        CurtainsDrawn
    }

    /// <summary>What hangs at one window and how far it covers it: shares of the opening's width from either end, and of its height from the top.</summary>
    public readonly struct Hanging
    {
        public readonly WindowCloth Kind;

        /// <summary>From the end of the opening where the facade's metres begin, and from the other one.</summary>
        public readonly float Start, End;
        public readonly float Down;

        public Hanging(WindowCloth kind, float start, float end, float down)
        {
            Kind = kind;
            Start = start;
            End = end;
            Down = down;
        }
    }

    /// <summary>
    /// What hangs at the windows of a street: one rule for the panes the facades paint and for the cloth of a real window, so
    /// that nothing moves when one takes the other's place. How far, and of which colour, the dice of the window's bay say.
    /// AfterfallCloth and AfterfallDye in AfterfallFacade.hlsl are the same rule with the same numbers. Only what is drawn
    /// across a window hides anybody behind it (<see cref="WindowRules.Hides"/>): the rest leaves the sight of a standing person free.
    /// </summary>
    public static class WindowCloths
    {
        /// <summary>The least a curtain that is drawn back covers of the width, and how much more it may be.</summary>
        public const float Back = 0.1f, BackMore = 0.1f;

        /// <summary>The same for how far down a blind is.</summary>
        public const float Down = 0.2f, DownMore = 0.2f;

        /// <summary>How far one that is down reaches.</summary>
        public const float AllDown = 0.98f;

        /// <summary>The share of windows with curtains, and with curtains or a blind, where the dice say it; and that of an office's with a blind.</summary>
        public const float Curtained = 0.52f, Hung = 0.78f, OfficeBlinds = 0.45f;

        /// <summary>The share of rooms whose cloth is undyed.</summary>
        public const float Undyed = 0.55f;

        // Linear light: undyed, wine and a blue green.
        private static readonly float[] Cream = { 0.42f, 0.37f, 0.29f }, Wine = { 0.33f, 0.11f, 0.08f }, Teal = { 0.1f, 0.17f, 0.2f };

        // Which throw of the bay's dice says how the cloth hangs, and which throw of the room's (two bays) its colour.
        private const int BayThrow = 13, RoomThrow = 11;

        /// <summary>What the plan has at a window, as it was left when its people went.</summary>
        public static WindowCloth Of(WindowDress dress)
        {
            switch (dress)
            {
                case WindowDress.Curtains: return WindowCloth.Curtains;
                case WindowDress.Blind: return WindowCloth.Blind;
                case WindowDress.BlindDown: return WindowCloth.BlindDown;
                default: return WindowCloth.None;
            }
        }

        /// <summary>What is seen at a window as it is now. A plan that says nothing about its windows leaves it to the bay.</summary>
        public static WindowCloth Of(PlanWindow window, bool drawn)
        {
            if (!window.Plan.DomesticRevision) return window.Opening.Bottom < 0.75f ? WindowCloth.None : WindowCloth.ByTheBay;
            if (window.Dress == WindowDress.Curtains) return drawn ? WindowCloth.CurtainsDrawn : WindowCloth.Curtains;
            return window.Dress == WindowDress.None ? WindowCloth.None : drawn ? WindowCloth.BlindDown : WindowCloth.Blind;
        }

        /// <summary>How it hangs in a bay (WindowLamps.Of) of a storey.</summary>
        public static Hanging At(WindowCloth kind, int bay, int storey, bool office)
        {
            float which = FacadeDice.Throw(bay, storey, BayThrow, 0), one = FacadeDice.Throw(bay, storey, BayThrow, 1), other = FacadeDice.Throw(bay, storey, BayThrow, 2);
            if (kind == WindowCloth.ByTheBay)
                kind = office ? which < OfficeBlinds ? WindowCloth.Blind : WindowCloth.None : which < Curtained ? WindowCloth.Curtains : which < Hung ? WindowCloth.Blind : WindowCloth.None;
            switch (kind)
            {
                case WindowCloth.Curtains: return new Hanging(kind, Back + BackMore * one, Back + BackMore * other, 0f);
                case WindowCloth.CurtainsDrawn: return new Hanging(kind, 0.5f, 0.5f, 0f);
                case WindowCloth.Blind: return new Hanging(kind, 0f, 0f, Down + DownMore * one);
                case WindowCloth.BlindDown: return new Hanging(kind, 0f, 0f, AllDown);
                default: return new Hanging(WindowCloth.None, 0f, 0f, 0f);
            }
        }

        /// <summary>The colour of the cloth in a bay of a storey, in linear light: a room has one.</summary>
        public static void Dye(int bay, int storey, out float r, out float g, out float b)
        {
            float tone = FacadeDice.Throw(bay >> 1, storey, RoomThrow, 2);
            bool cream = FacadeDice.Throw(bay >> 1, storey, RoomThrow, 3) < Undyed;
            float Mixed(int i) => cream ? Cream[i] : Wine[i] + (Teal[i] - Wine[i]) * tone;
            r = Mixed(0);
            g = Mixed(1);
            b = Mixed(2);
        }
    }

    /// <summary>The dice of the city's facades: AfterfallCityHash and AfterfallCityRandom in AfterfallMains.hlsl, for what has to know what those paint.</summary>
    public static class FacadeDice
    {
        public static uint Hash(int x, int y, int z)
        {
            unchecked
            {
                uint h = ((uint)x * 73856093u) ^ ((uint)y * 19349663u) ^ ((uint)z * 83492791u);
                h = (h ^ (h >> 15)) * 2246822519u;
                h = (h ^ (h >> 13)) * 3266489917u;
                return h ^ (h >> 16);
            }
        }

        /// <summary>One of the four numbers from 0 to 1 that a throw gives.</summary>
        public static float Throw(int x, int y, int z, int which) => ((Hash(x, y, z) >> (8 * which)) & 255u) / 255f;
    }
}
