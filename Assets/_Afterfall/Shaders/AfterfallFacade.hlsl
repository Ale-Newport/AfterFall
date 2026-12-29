#ifndef AFTERFALL_FACADE_INCLUDED
#define AFTERFALL_FACADE_INCLUDED

// The city's walls in Afterfall/Surface: windows with rooms behind them (traced against a box, so they need
// neither geometry nor textures), shop windows, weathering, and everything the mains light up after dark.
// _ObjectSpace selects what a material draws:
//   3 facade with the window grid, 4 the same wall where the openings are real, 5 its pane alone, before a real
//   window (HousePane.shader), 6 shop glass, 7 lamps and lit signs,
//   7.25 embers, by day too.
// Meshes give metres along and up the wall as UVs (MeshBuilder.FacadeQuad). The constants repeat
// BuildingPlans.CityBay and its window sizes, Facades.cs and WindowCloths (WindowClothTests compares them).

#include "AfterfallMains.hlsl"

#define AF_GLASS_DEPTH 0.13

// What a pane mirrors, whoever draws it, and what stands behind one with no room to show.
#define AF_PANE_F0 half3(0.085h, 0.092h, 0.095h)
#define AF_PANE_SMOOTH 0.92h

// The glass laid onto the walls of churches and sheds, whose windows no shader paints (CityMesher.LaidWindows), and the pane before the
// real ones: as light by day as the room that shows nearer the eye, and as dark as that by night, for no lamp is seen to burn there.
void AfterfallLaidGlass(inout SurfaceData s)
{
    s.albedo = lerp(half3(0.15h, 0.171h, 0.194h), half3(0.0265h, 0.0376h, 0.0476h), (half)_AfterfallCity.x);
    s.metallic = 0.0h;
    s.smoothness = 0.9h;
    s.occlusion = 1.0h;
}

half AfterfallMirrored(half facing)
{
    return 0.09h + 0.91h * pow(1.0h - facing, 5.0h);
}

// What hangs at a window: the rule and the numbers of WindowCloths, by which the real cloth is cut too.
#define AF_CLOTH_DEPTH 0.17
#define AF_CLOTH_BACK 0.1
#define AF_CLOTH_BACK_MORE 0.1
#define AF_CLOTH_DOWN 0.2
#define AF_CLOTH_DOWN_MORE 0.2
#define AF_CLOTH_ALL_DOWN 0.98
#define AF_CLOTH_CURTAINED 0.52
#define AF_CLOTH_HUNG 0.78
#define AF_CLOTH_OFFICE 0.45
#define AF_CLOTH_UNDYED 0.55

// kind: WindowCloth (0 by the bay's dice, 1 nothing, 2 curtains, 3 a blind, 4 one that is down, 5 drawn curtains); w: the bay's throw.
// How far curtains cover the opening from the left and from the right and a blind from the top.
float3 AfterfallCloth(uint kind, bool office, bool tall, float4 w)
{
    if (kind == 0u) kind = tall ? 1u : office ? (w.x < AF_CLOTH_OFFICE ? 3u : 1u) : w.x < AF_CLOTH_CURTAINED ? 2u : w.x < AF_CLOTH_HUNG ? 3u : 1u;
    if (kind == 2u) return float3(AF_CLOTH_BACK + AF_CLOTH_BACK_MORE * w.y, AF_CLOTH_BACK + AF_CLOTH_BACK_MORE * w.z, 0.0);
    if (kind == 3u) return float3(0.0, 0.0, AF_CLOTH_DOWN + AF_CLOTH_DOWN_MORE * w.y);
    if (kind == 4u) return float3(0.0, 0.0, AF_CLOTH_ALL_DOWN);
    return kind == 5u ? float3(0.5, 0.5, 0.0) : float3(0.0, 0.0, 0.0);
}

// r: the throw of the room, which has cloth of one colour.
half3 AfterfallDye(float4 r)
{
    return lerp(half3(0.42h, 0.37h, 0.29h), lerp(half3(0.33h, 0.11h, 0.08h), half3(0.1h, 0.17h, 0.2h), (half)r.z), (half)step(AF_CLOTH_UNDYED, r.w));
}

// Coverage of the pixel by a rectangle; px is the pixel's size in the same metres.
half AfterfallBox(float2 p, float2 lo, float2 hi, float2 px)
{
    float2 d = saturate(min(p - lo, hi - p) / px + 0.5) * min(1.0, (hi - lo) / px);
    return d.x * d.y;
}

// What a ray sees in a room 7.2 m wide: walls, floor, ceiling, some furniture and the curtains or blind.
// g: where the ray enters (metres in the bay), slope: metres sideways and up per metre in; cloth: what hangs at the window (AfterfallCloth).
half3 AfterfallRoom(float2 g, float2 slope, int2 cell, float2 lo, float2 hi, half3 day, half3 lamp, bool office, uint cloth)
{
    int pair = cell.x >> 1;
    float4 r = AfterfallCityRandom(pair, cell.y, 11), q = AfterfallCityRandom(pair, cell.y, 12), w = AfterfallCityRandom(cell.x, cell.y, 13);
    float left = (cell.x & 1) ? -3.5 : 0.1, right = left + 7.0, deep = office ? 7.0 : 3.6 + 1.6 * r.x;
    const float ground = 0.15, ceiling = 3.36;

    // The lined opening goes on behind the glass to where the cloth hangs.
    float2 c = g + slope * AF_CLOTH_DEPTH;
    if (any(c < lo) || any(c > hi)) return half3(0.4h, 0.38h, 0.32h) * (day * (c.y < lo.y ? 0.6h : 0.35h) + lamp * 0.12h);
    float3 hung = AfterfallCloth(cloth, office, hi.y > 3.0, w);
    float2 share = (c - lo) / (hi - lo);
    if (share.x < hung.x || share.x > 1.0 - hung.y || share.y > 1.0 - hung.z)
    {
        half3 dye = AfterfallDye(r);
        half fold = 0.87h + 0.13h * (half)sin(c.x * 40.3);
        if (hung.z > 0.0)
        {
            // Battens over a pale bar along the hem, as PlanBuilder.Hangings builds them.
            float up = c.y - lerp(hi.y, lo.y, hung.z);
            fold = up > 0.15 && frac((up - 0.15) / 0.142) < 0.17 ? 0.7h : 0.93h;
            if (up < 0.04) dye = half3(0.275h, 0.26h, 0.21h);
        }
        // It takes the daylight in front and passes a little of the lamp behind it.
        return dye * fold * (day * 0.85h + lamp * 0.28h);
    }

    float2 away = float2(slope.x > 0.0 ? (right - g.x) / max(slope.x, 1e-4) : (left - g.x) / min(slope.x, -1e-4),
                         slope.y > 0.0 ? (ceiling - g.y) / max(slope.y, 1e-4) : (ground - g.y) / min(slope.y, -1e-4));
    float t = min(min(away.x, away.y), deep);
    float3 hit = float3(g + slope * t, t);

    half3 wall = lerp(half3(0.5h, 0.43h, 0.32h), half3(0.29h, 0.36h, 0.33h), (half)step(0.4, r.y));
    wall = lerp(wall, half3(0.4h, 0.25h, 0.19h), (half)step(0.72, r.y));
    half3 colour;
    if (t >= deep - 1e-3)
    {
        colour = wall;
        // A door and a picture on the far wall.
        float door = left + 0.8 + q.x * 5.0, picture = left + 0.7 + q.y * 5.4;
        if (abs(hit.x - door) < 0.42 && hit.y < 2.2) colour = half3(0.12h, 0.075h, 0.045h);
        else if (abs(hit.x - picture) < 0.42 && abs(hit.y - 1.75) < 0.28) colour = abs(hit.x - picture) < 0.36 && abs(hit.y - 1.75) < 0.22 ? half3(0.16h, 0.21h, 0.22h) : half3(0.06h, 0.045h, 0.03h);
    }
    else if (away.y < away.x) colour = slope.y > 0.0 ? half3(0.56h, 0.54h, 0.5h) : lerp(half3(0.2h, 0.12h, 0.07h), half3(0.22h, 0.19h, 0.17h), (half)step(0.5, r.z));
    else colour = wall * 0.8h;

    // Furniture as flat shapes half way in: something low, something tall and a standing lamp.
    float zf = office ? 2.2 : 1.1 + q.z * 1.2;
    half glow = 0.0h;
    if (zf < t)
    {
        float2 f = g + slope * zf;
        f.y -= ground;
        float low = left + 1.0 + q.w * 4.6, tall = left + 0.6 + frac(q.w * 7.3) * 5.6, stand = left + 0.7 + frac(q.x * 5.7) * 5.4;
        half3 stuff = lerp(half3(0.1h, 0.065h, 0.04h), half3(0.13h, 0.15h, 0.19h), (half)step(0.5, q.y));
        if (abs(f.x - low) < 0.95 && f.y < (office ? 0.74 : 0.62 + 0.24 * step(0.62, abs(f.x - low)))) { colour = stuff; t = zf; }
        else if (q.z < 0.55 && abs(f.x - tall) < 0.45 && f.y < 1.95) { colour = stuff * (abs(frac(f.y * 2.6) - 0.5) < 0.42 ? 0.7h : 1.5h); t = zf; }
        else if (!office && q.z > 0.4)
        {
            if (abs(f.x - stand) < 0.2 - (f.y - 1.4) * 0.22 && f.y > 1.35 && f.y < 1.68) { colour = half3(0.6h, 0.52h, 0.4h); glow = 2.2h; t = zf; }
            else if (abs(f.x - stand) < 0.018 && f.y < 1.4) { colour = half3(0.03h, 0.03h, 0.03h); t = zf; }
        }
    }
    hit = float3(g + slope * t, t);
    // The daylight dies away with depth; the lamp hangs in the middle of the room.
    half light = (half)(0.55 / (1.0 + 0.09 * t * t));
    float3 toLamp = hit - float3((left + right) * 0.5, 2.75, min(deep * 0.5, 2.0));
    half fall = (half)(1.35 / (1.0 + 0.32 * dot(toLamp, toLamp)));
    return colour * (day * light + lamp * (fall + glow));
}

// The far wall of a lobby: every 7.2 metres something else stands before it, a desk under a sign, a door, a bench or a plant.
// h: metres along the front and up.
half3 AfterfallLobby(float2 h, float ground, float ceiling)
{
    float part = h.x / 7.2, x = (frac(part) - 0.5) * 7.2, y = h.y - ground;
    float4 dice = AfterfallCityRandom((int)floor(part), 9, 27);
    half3 wall = half3(0.5h, 0.46h, 0.39h), wood = half3(0.1h, 0.06h, 0.035h);
    half3 colour = y < 0.95 ? wall * 0.7h : y < 1.0 ? wall * 0.45h : wall;
    float off = x - (dice.y - 0.5) * 2.4;
    if (dice.x < 0.36)
    {
        if (abs(x) < 1.35 && y < 1.1) colour = y > 1.04 ? wood * 3.0h : wood * (abs(frac(x / 0.9 + 0.5) - 0.5) < 0.46 ? 1.0h : 0.6h);
        else if (abs(x) < 1.3 && abs(y - 1.95) < 0.32) colour = abs(x) < 1.24 && abs(y - 1.95) < 0.26 ? half3(0.07h, 0.16h, 0.15h) : wood;
    }
    else if (dice.x < 0.62)
    {
        if (abs(off) < 0.92 && y < 2.2) colour = abs(off) < 0.82 && y < 2.1 ? wood * (abs(off) < 0.012 ? 0.3h : abs(abs(off) - 0.41) < 0.24 && abs(y - 1.45) < 0.4 ? 1.8h : 1.2h) : wall * 0.6h;
    }
    else if (dice.x < 0.82)
    {
        if (abs(off) < 0.95 && y < 0.46) colour = y > 0.36 ? half3(0.2h, 0.08h, 0.06h) : abs(off) > 0.8 ? wood : wall * 0.3h;
        else if (abs(off) < 0.62 && abs(y - 1.6) < 0.42) colour = abs(off) < 0.56 && abs(y - 1.6) < 0.36 ? (y < 1.5 + 0.12 * sin(x * 7.0) ? half3(0.13h, 0.17h, 0.12h) : half3(0.3h, 0.34h, 0.34h)) : wood;
    }
    float stand = 2.9 - dice.z * 0.5, leaf = x - (dice.w < 0.5 ? stand : -stand);
    if (dice.z > 0.62) leaf = 99.0;
    if (abs(leaf) < 0.2 + y * 0.08 && y < 0.42) colour = half3(0.22h, 0.1h, 0.06h);
    else if (length(float2(leaf, (y - 0.88) * 0.72)) < 0.3 + 0.2 * AfterfallCityNoise(float2(leaf, y) * 7.0 + dice.z * 31.0)) colour = half3(0.05h, 0.1h, 0.035h) * (0.6h + 0.8h * (half)AfterfallCityNoise(float2(leaf, y) * 17.0));
    // It is darker in the corners, under the ceiling and along the floor.
    half shade = (half)(smoothstep(-0.5, 0.7, y) * smoothstep(-0.9, 0.8, ceiling - h.y) * (0.72 + 0.28 * smoothstep(0.0, 1.3, 3.6 - abs(x))));
    return colour * shade;
}

// What is t metres behind a shop's glass, in the daylight that dies away with the depth and under the lamps along the ceiling.
half3 AfterfallShopLight(half3 colour, float2 g, float2 slope, float t, half glow, half3 day, half3 lamp)
{
    float hang = g.y + slope.y * t - 2.9;
    half fall = (half)(1.2 / (1.0 + 0.3 * (hang * hang + (t - 1.6) * (t - 1.6))));
    return colour * (day * (half)(0.62 / (1.0 + 0.09 * t * t)) + lamp * (fall + glow));
}

// The inside of a shop from the pavement: goods on shelves, tables under low lamps, or a lobby.
// g: metres along and up at the glass; trade 0 shop, 1 cafe, 2 pub, 3 lobby, 4 arcade; stock: how much of all that is seen
// before the plain far wall.
half3 AfterfallShop(float2 g, float2 slope, uint trade, float2 px, half3 day, half3 lamp, half stock)
{
    const float ground = 0.15, ceiling = 3.3;
    float deep = trade == 3 ? 4.4 : 3.0;
    float up = slope.y > 0.0 ? (ceiling - g.y) / max(slope.y, 1e-4) : (ground - g.y) / min(slope.y, -1e-4);
    float t = min(up, deep);
    float2 h = g + slope * t;
    half detail = (1.0h - (half)smoothstep(0.05, 0.16, max(px.x, px.y))) * stock;
    half3 colour;
    half glow = 0.0h;
    if (t < deep) colour = slope.y > 0.0 ? half3(0.42h, 0.4h, 0.36h) : (trade == 1 || trade == 2) ? half3(0.16h, 0.09h, 0.05h) : half3(0.3h, 0.29h, 0.27h);
    else if (trade == 3) colour = lerp(half3(0.36h, 0.33h, 0.28h), AfterfallLobby(h, ground, ceiling), detail);
    else
    {
        // Shelves: boards every half metre with what is left of the stock.
        half3 back = trade == 0 || trade == 4 ? half3(0.36h, 0.33h, 0.27h) : trade == 1 ? half3(0.34h, 0.17h, 0.09h) : half3(0.1h, 0.06h, 0.035h);
        float row = (h.y - 0.3) / 0.5, col = h.x / (trade == 2 ? 0.11 : 0.19);
        float4 item = AfterfallCityRandom((int)floor(col), (int)floor(row) + 40, 21 + (int)trade);
        float2 in_ = float2(frac(col), frac(row));
        half3 goods = half3(0.5h, 0.44h, 0.34h) * (0.35h + 0.65h * (half)item.y);
        goods = item.z < 0.28 ? half3(0.42h, 0.09h, 0.05h) : item.z < 0.5 ? half3(0.07h, 0.24h, 0.2h) : item.z < 0.66 ? half3(0.5h, 0.32h, 0.07h) : goods;
        if (trade == 2) goods = item.z < 0.5 ? half3(0.03h, 0.12h, 0.05h) : half3(0.22h, 0.1h, 0.03h);
        bool stocked = item.x < (trade == 0 || trade == 4 ? 0.62 : trade == 2 ? 0.8 : 0.0) && h.y > 0.3 && h.y < 2.4;
        half3 shelf = in_.y < 0.09 && h.y > 0.3 && h.y < 2.6 && trade != 1 ? half3(0.14h, 0.085h, 0.05h) : back;
        if (stocked && in_.y > 0.09 && in_.y < 0.3 + 0.55 * item.w && in_.x > 0.06 && in_.x < 0.94) shelf = goods;
        colour = lerp(back * 0.9h, shelf, detail);
        if (trade == 1 && h.y < 1.1) colour = lerp(back, half3(0.13h, 0.075h, 0.04h), stock);
    }
    half3 behind = AfterfallShopLight(colour, g, slope, t, 0.0h, day, lamp);
    // In front of it, close to the glass: the window display, or tables and pendant lamps.
    float zf = trade == 0 || trade == 4 ? 0.55 : 1.15;
    float2 f = g + slope * zf;
    if (zf < t && trade != 3 && stock > 0.004h)
    {
        if (trade == 0 || trade == 4)
        {
            float col = f.x / 0.42;
            float4 item = AfterfallCityRandom((int)floor(col), 77, 23);
            float x = abs(frac(col) - 0.5);
            half3 thing = item.z < 0.33 ? half3(0.36h, 0.12h, 0.07h) : item.z < 0.66 ? half3(0.12h, 0.2h, 0.24h) : half3(0.45h, 0.38h, 0.24h);
            if (f.y < 0.82) { colour = f.y > 0.76 ? half3(0.3h, 0.21h, 0.13h) : half3(0.15h, 0.1h, 0.065h); t = zf; }
            else if (item.x < 0.62 && x < 0.24 + 0.2 * item.w && f.y < 0.86 + 0.55 * item.y) { colour = lerp(half3(0.2h, 0.16h, 0.11h), thing, detail); t = zf; }
        }
        else
        {
            float seat = abs(frac(f.x / 1.6) - 0.5) * 1.6;
            if (seat < 0.36 && abs(f.y - 0.9) < 0.03) { colour = half3(0.26h, 0.16h, 0.09h); t = zf; }
            else if (seat < 0.035 && f.y < 0.9) { colour = half3(0.03h, 0.03h, 0.03h); t = zf; }
            else if (abs(seat - 0.62) < 0.17 && f.y < 1.05 && f.y > 0.55) { colour = half3(0.12h, 0.07h, 0.04h); t = zf; }
            else if (seat < 0.12 - (f.y - 2.1) * 0.3 && f.y > 2.05 && f.y < 2.3) { colour = half3(0.55h, 0.4h, 0.22h); glow = 3.0h; t = zf; }
            else if (seat < 0.012 && f.y > 2.3) { colour = half3(0.02h, 0.02h, 0.02h); t = zf; }
        }
    }
    // Towards the far wall the floor and the ceiling of a lobby lie in its shade.
    if (trade == 3 && t < deep) return behind * (0.7h + 0.3h * (half)saturate((deep - t) * 0.7));
    return lerp(behind, AfterfallShopLight(colour, g, slope, t, glow, day, lamp), stock);
}

// No two panes hang quite true, so each mirrors its own piece of the sky. p: the place in the bay.
float3 AfterfallPaneNormalIn(float2 m, float2 p, int2 cell, float transom, float3 N, float3 T)
{
    int2 quarter = int2(cell.x * 2 + (p.x > 1.8 ? 1 : 0), cell.y * 2 + (p.y > transom ? 1 : 0));
    float4 tilt = AfterfallCityRandom(quarter.x, quarter.y, 41) - 0.5;
    return normalize(N + T * (tilt.x * 0.045 + sin(m.y * 3.1 + tilt.z * 20.0) * 0.004) + float3(0.0, tilt.y * 0.035, 0.0));
}

// The same for the glass of a real window, by its place on the wall.
float3 AfterfallPaneNormal(float2 m, float3 N)
{
    bool tall, blank;
    int2 cell = AfterfallCell(m, tall, blank);
    float2 p = m - floor(m / AF_BAY) * AF_BAY;
    return AfterfallPaneNormalIn(float2(m.x, cell.y * AF_BAY + p.y), p, cell, (tall ? 3.05 : 2.45) - 0.425, N, normalize(cross(float3(0.0, 1.0, 0.0), N)));
}

// The same for a shop's front, whose glass is in pieces of 0.9 m.
float3 AfterfallShopPaneNormal(float2 m, float3 N)
{
    float4 pane = AfterfallCityRandom((int)floor(m.x / 0.9), 5, 31);
    return normalize(N + cross(float3(0.0, 1.0, 0.0), N) * ((pane.z - 0.5) * 0.02) + float3(0.0, (pane.w - 0.5) * 0.014, 0.0));
}

struct AfterfallWallInput
{
    int mode;
    float3 map;        // metres along and up the wall, and the mains power there
    float3 positionWS;
    float3 normalWS;   // of the wall
    half code;         // Facades.Code
    half2 relief;      // the detail map's normal, scaled
    half stock;        // how much of a shop's goods and furniture is seen, 0-1
};

static const half3 AfterfallJoinery[8] =
{
    half3(0.15h, 0.40h, 0.37h), half3(0.68h, 0.28h, 0.14h), half3(0.19h, 0.31h, 0.48h), half3(0.75h, 0.57h, 0.28h),
    half3(0.41h, 0.22h, 0.19h), half3(0.41h, 0.46h, 0.29h), half3(0.75h, 0.69h, 0.57h), half3(0.23h, 0.26h, 0.29h)
};

// How much of the pixel a box in front of the wall covers: "from" and "to" are metres out of the wall. The line of sight
// passes the box by the slope times that much before it meets the wall at p.
half AfterfallBefore(float2 p, float2 lo, float2 hi, float from, float to, float2 slope, float2 px)
{
    float2 a = slope * from, b = slope * to;
    return AfterfallBox(p, lo + min(a, b), hi + max(a, b), px);
}

// Painted timber before the wall, as plain and as dull as the real trim: the pattern, the joints and the gloss of the masonry do not go on over it.
void AfterfallBoard(half cover, half3 paint, float3 N, inout SurfaceData s, inout float3 normalWS)
{
    s.albedo = lerp(s.albedo, paint, cover);
    s.metallic = lerp(s.metallic, 0.0h, cover);
    s.smoothness = lerp(s.smoothness, 0.3h, cover);
    s.occlusion = lerp(s.occlusion, 1.0h, cover);
    normalWS = normalize(lerp(normalWS, N, cover));
}

// The shallow guard outside an upper window of a dressed front, where OpeningTrim builds it on real floors: a deck, a rail and nine bars.
void AfterfallGuard(float2 m, float2 slope, float base, float sill, float2 px, half3 paint, half near, float3 N, inout SurfaceData s, inout float3 normalWS)
{
    // From the side it stands before the next bay.
    const float out_ = 0.31;
    float2 p = float2(m.x - floor((m.x - slope.x * out_) / AF_BAY) * AF_BAY, m.y - base);
    half iron = max(AfterfallBefore(p, float2(0.91, sill - 0.12), float2(2.69, sill - 0.02), 0.0, 0.345, slope, px),
        AfterfallBefore(p, float2(0.94, sill + 0.405), float2(2.66, sill + 0.455), 0.286, 0.334, slope, px));
    float x = p.x - slope.x * out_, along = clamp(x, 0.96, 2.64), off = abs(x - 0.96 - floor((along - 0.96) / 0.21 + 0.5) * 0.21);
    // As wide as it is deep: from the side both faces of a bar are seen. Bars thinner than a pixel dim what is behind them together.
    float wide = min(0.032 * (1.0 + abs(slope.x)), 0.21);
    half bars = (half)(saturate((wide * 0.5 - off) / px.x + 0.5) * min(1.0, wide / px.x));
    iron = max(iron, bars * AfterfallBefore(p, float2(-99.0, sill - 0.03), float2(99.0, sill + 0.43), 0.294, 0.326, slope, px)) * near;
    AfterfallBoard(iron, paint, N, s, normalWS);
    s.emission *= 1.0h - iron;
}

// Turns the plain wall in "s" into the city's: weathering, relief, windows and what is behind them.
void AfterfallCityWall(AfterfallWallInput i, inout SurfaceData s, inout float3 normalWS)
{
    float3 N = i.normalWS;
    float2 m = i.map.xy;
    float2 px = max(fwidth(m), 1e-4);
    // Roofs and trim of the skyline share its material: they lie flat or have no place on a wall.
    if (abs(N.y) > 0.7 || px.x + px.y < 3e-4) return;
    float3 T = normalize(cross(float3(0.0, 1.0, 0.0), N));
    float pixel = max(px.x, px.y);
    half afar = (half)smoothstep(0.5, 1.6, pixel);
    uint code = (uint)(i.code * 255.0h + 0.5h);

    float3 V = i.positionWS - _WorldSpaceCameraPos;
    float into = max(-dot(V, N), 1e-3 * length(V));
    float2 slope = clamp(float2(dot(V, T), V.y) / into, -14.0, 14.0);
    half3 day = SampleSH(N) + _MainLightColor.rgb * (half)saturate(dot(N, _MainLightPosition.xyz)) * 0.3h;

    if (i.mode == 3 && code == 10u)
    {
        AfterfallLaidGlass(s);
        return;
    }
    if (i.mode == 6)
    {
        uint trade = (code >> 3) & 7u, hours = code >> 6;
        half3 lampColour = trade == 1u || trade == 2u ? half3(1.0h, 0.55h, 0.24h) : trade == 3u ? half3(1.0h, 0.78h, 0.52h) : half3(1.0h, 0.86h, 0.66h);
        half3 lamp = lampColour * (_AfterfallCity.x * (half)i.map.z * AfterfallShopLit(hours) * 2.1h);
        half3 inside = AfterfallShop(m, slope, trade, px, day, lamp, i.stock);
        // Down the street the posts before the glass are thinner than a pixel, and nearly black: a calmer, darker tone behind them, or
        // the front is a row of torn pale shapes.
        inside = lerp(inside, day * 0.06h + lamp * 0.16h, (half)smoothstep(0.06, 0.24, pixel));
        if (code & 1u)
        {
            // The glass is gone (Shopfront.KnockedOut): the shop as bright as behind a pane, and no mirror before it.
            s.albedo = half3(0.012h, 0.012h, 0.013h);
            s.metallic = 0.0h;
            s.smoothness = 0.1h;
            s.occlusion = 1.0h;
            s.emission = inside * 0.9h;
            return;
        }
        half view = (half)saturate(into / max(length(V), 1e-3));
        // Old posters on some of the panes that stay as they are (Shopfront.GlassCode), and as little dust as on the real glass.
        float4 pane = AfterfallCityRandom((int)floor(m.x / 0.9), 5, 31);
        float2 paper = float2(frac(m.x / 0.9) - 0.5, m.y - 1.25 - 0.5 * pane.y);
        bool poster = (code & 2u) != 0u && pane.x < 0.12 && abs(paper.x) < 0.26 && abs(paper.y) < 0.3;
        half dust = (half)(0.005 + 0.015 * AfterfallCityNoise(m * float2(1.7, 2.9)));
        s.albedo = poster ? lerp(half3(0.42h, 0.38h, 0.29h), half3(0.3h, 0.08h, 0.05h), (half)step(0.12, paper.y)) : AF_PANE_F0;
        s.metallic = poster ? 0.0h : 1.0h;
        s.smoothness = poster ? 0.1h : AF_PANE_SMOOTH;
        s.occlusion = 1.0h;
        s.emission = poster ? lamp * 0.05h : inside * (1.0h - AfterfallMirrored(view)) + day * dust;
        normalWS = AfterfallShopPaneNormal(m, N);
        return;
    }

    bool tall, blank;
    int2 cell = AfterfallCell(m, tall, blank);
    float2 p = m - floor(m / AF_BAY) * AF_BAY;
    float height = cell.y * AF_BAY + p.y;
    m.y = height; // stains and panes go on past a bay without a window
    float4 r = AfterfallCityRandom(cell.x, cell.y, 1);
    float2 lo = float2(1.0, tall ? 0.75 : 1.05), hi = float2(2.6, tall ? 3.05 : 2.45);

    // Weather: broad stains, splashes along the pavement and runs from the ends of the sills (where there is a window).
    if (i.mode != 5)
    {
        float stain = AfterfallCityNoise(m * 0.27) * 0.6 + AfterfallCityNoise(m * 1.1 + 19.0) * 0.4;
        half3 dirt = lerp(half3(0.8h, 0.79h, 0.77h), half3(1.06h, 1.06h, 1.05h), (half)stain);
        half splash = (half)saturate(1.0 - height / 1.2 + (stain - 0.5) * 0.9);
        dirt *= lerp(half3(1.0h, 1.0h, 1.0h), half3(0.6h, 0.56h, 0.5h), splash * 0.8h);
        float below = lo.y - 0.06 - p.y, side = abs(p.x - 1.8);
        if (!blank && below > 0.0 && side < 1.0 && height > 0.0)
        {
            float run = AfterfallCityNoise(float2(m.x * 12.0, m.y * 0.5 + r.y * 60.0));
            half streak = (half)(saturate(1.0 - below / (0.3 + 0.75 * r.w)) * (0.3 + 0.7 * saturate(1.0 - abs(side - 0.82) / 0.15)) * smoothstep(0.3, 0.75, run));
            dirt *= 1.0h - 0.36h * streak * (half)saturate((1.0 - side) * 8.0);
        }
        s.albedo *= lerp(dirt, half3(0.93h, 0.92h, 0.9h), afar * 0.5h);
        s.occlusion = (half)lerp(0.62, 1.0, smoothstep(0.0, 0.7, height)) * s.occlusion;
        half relief = 1.0h - afar;
        normalWS = normalize(N - T * (i.relief.x * relief) + float3(0.0, i.relief.y * relief, 0.0));
    }
    if (i.mode == 4 || blank || height < 0.0) return;

    // The panes of a street door (Facades.DoorPane): the room behind them, without the frame of a window.
    bool door = i.mode == 3 && code == 9u;
    half3 paint = AfterfallJoinery[code & 7u] * half3(0.29h, 0.27h, 0.22h);
    const half3 frameColour = half3(0.275h, 0.26h, 0.21h);
    // Facades.Code: what hangs at the windows and, 32 for each and one more, the joinery of a dressed front.
    // Broken or open (Facades.EmptyCode, from 16 on, or from 224 on behind a guard): the room without a pane before it, over nothing
    // but the opening.
    bool dressed = i.mode == 3 && code >= 32u, empty = dressed ? code >= 224u : code >= 16u;
    uint cloth = !dressed ? code & 7u : empty ? (code >> 3) & 3u : (code >> 5) - 1u;
    bool guard = false;
    if (i.mode == 3 && afar < 0.99h)
    {
        // The sill: a board 6 cm high, a third paler than the frame (OpeningTrim), and what little shade there is under it.
        half sill = AfterfallBox(p, float2(lo.x - 0.06, lo.y - 0.06), float2(hi.x + 0.06, lo.y), px);
        s.albedo *= 1.0h - 0.18h * AfterfallBox(p, float2(lo.x - 0.06, lo.y - 0.15), float2(hi.x + 0.06, lo.y - 0.06), px);
        AfterfallBoard(sill, frameColour * 1.32h, N, s, normalWS);
        if (dressed)
        {
            // The painted head and louvred shutters of a front (OpeningTrim builds them on real floors).
            half head = AfterfallBox(p, float2(0.82, hi.y + 0.01), float2(2.78, hi.y + 0.2), px);
            half drop = AfterfallBox(p, float2(0.82, hi.y - 0.06), float2(2.78, hi.y + 0.01), px);
            uint profile = empty ? 2u : (code >> 3) & 3u;
            if (profile == 0u || profile == 3u)
            {
                float2 mirrored = float2(1.8 - abs(p.x - 1.8), p.y);
                half shutter = AfterfallBox(mirrored, float2(0.61, lo.y), float2(0.93, hi.y), px);
                half louvre = 0.72h + 0.28h * (half)saturate(sin((p.y - lo.y) / (hi.y - lo.y) * 6.0 * 6.2832) * 1.5 + 0.5);
                AfterfallBoard(shutter, paint * louvre, N, s, normalWS);
            }
            s.albedo *= 1.0h - 0.35h * drop;
            AfterfallBoard(head, paint, N, s, normalWS);
            guard = profile >= 2u && cell.y > 0;
        }
    }

    // The opening: its reveal, then the frame and the glass a hand's breadth in.
    bool office = AfterfallOffice(cell);
    half open = i.mode == 5 ? 1.0h : lerp(AfterfallBox(p, lo, hi, px), (half)((hi.x - lo.x) * (hi.y - lo.y) / (AF_BAY * AF_BAY)), afar);
    if (open < 0.004h)
    {
        if (guard) AfterfallGuard(m, slope, height - p.y, lo.y, px, paint, 1.0h - afar, N, s, normalWS);
        return;
    }
    half3 lampColour;
    half lamp = AfterfallRoomLamp(cell, (half)i.map.z, length(V), lampColour);
    lamp = lerp(lamp, _AfterfallCity.w * (half)i.map.z, (half)smoothstep(2.0, 6.0, pixel)) * _AfterfallCity.x;
    half3 light = lampColour * lamp * 2.0h, distant = half3(0.1h, 0.097h, 0.09h) * day + light * 0.29h;
    half3 room, frame = frameColour;
    half glass = 1.0h, bar = 0.0h;
    if (afar < 0.99h)
    {
        float2 g = i.mode == 5 ? p : p + slope * AF_GLASS_DEPTH;
        half pane = i.mode == 5 ? 1.0h : AfterfallBox(g, lo, hi, px);
        float2 edge = min(g - lo, hi - g);
        bar = i.mode == 5 ? 0.0h : (half)max(saturate((0.05 - min(edge.x, edge.y)) / pixel + 0.5),
            max(saturate((0.025 - abs(g.x - 1.8)) / pixel + 0.5), saturate((0.025 - abs(g.y - (hi.y - 0.425))) / pixel + 0.5)));
        if (empty || door) bar = 0.0h;
        glass = pane * (1.0h - bar);
        bar *= pane;
        // What the opening's sides show: the sill from above, the head from below, a jamb.
        half3 reveal = s.albedo * (g.y < lo.y ? 0.95h : g.y > hi.y ? 0.35h : 0.6h);
        s.albedo = lerp(s.albedo, reveal, open * (1.0h - pane));
        s.occlusion = lerp(s.occlusion, 0.75h, open * (1.0h - glass));
        room = AfterfallRoom(clamp(g, lo, hi), slope, cell, lo, hi, day, light, office, cloth);
    }
    else room = distant;
    room = lerp(room, distant, afar);

    half facing = (half)saturate(into / max(length(V), 1e-3));
    half shine = open * glass;
    if (empty)
    {
        s.albedo = lerp(s.albedo, half3(0.012h, 0.012h, 0.013h), shine);
        s.metallic = lerp(s.metallic, 0.0h, shine);
        s.smoothness = lerp(s.smoothness, 0.1h, shine);
        s.occlusion = lerp(s.occlusion, 1.0h, shine);
        s.emission += room * shine;
        if (guard) AfterfallGuard(m, slope, height - p.y, lo.y, px, paint, 1.0h - afar, N, s, normalWS);
        return;
    }
    s.albedo = lerp(s.albedo, frame, open * bar);
    s.albedo = lerp(s.albedo, AF_PANE_F0, shine);
    s.metallic = lerp(s.metallic, 1.0h, shine);
    // Near the eye a pixel on the edge of a bar is as smooth as the one or the other: half as smooth it would glint in the moon brighter
    // than either, a row of white stitches along every frame.
    s.smoothness = lerp(s.smoothness, AF_PANE_SMOOTH, lerp(step(0.5h, shine), shine, afar));
    s.occlusion = lerp(s.occlusion, 1.0h, shine);
    s.emission += room * (1.0h - AfterfallMirrored(facing)) * shine;
    float3 glassN = AfterfallPaneNormalIn(m, p, cell, hi.y - 0.425, N, T);
    normalWS = normalize(lerp(normalWS, glassN, shine));
    if (guard) AfterfallGuard(m, slope, height - p.y, lo.y, px, paint, 1.0h - afar, N, s, normalWS);
}

#endif
