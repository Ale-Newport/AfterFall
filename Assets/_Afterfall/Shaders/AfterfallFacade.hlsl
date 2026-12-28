#ifndef AFTERFALL_FACADE_INCLUDED
#define AFTERFALL_FACADE_INCLUDED

// The city's walls in Afterfall/Surface: windows with rooms behind them (traced against a box, so they need
// neither geometry nor textures), shop windows, weathering, and everything the mains light up after dark.
// _ObjectSpace selects what a material draws:
//   3 facade with the window grid, 4 the same wall where the openings are real, 5 the lit room behind a real
//   window (nothing by day or when its lamp is off), 6 shop glass, 7 lamps and lit signs.
// Meshes give metres along and up the wall as UVs (MeshBuilder.FacadeQuad). The constants repeat
// BuildingPlans.CityBay and its window sizes and Facades.cs.

#include "AfterfallMains.hlsl"

#define AF_GLASS_DEPTH 0.13

// Coverage of the pixel by a rectangle; px is the pixel's size in the same metres.
half AfterfallBox(float2 p, float2 lo, float2 hi, float2 px)
{
    float2 d = saturate(min(p - lo, hi - p) / px + 0.5) * min(1.0, (hi - lo) / px);
    return d.x * d.y;
}

// What a ray sees in a room 7.2 m wide: walls, floor, ceiling, some furniture and the curtains or blind.
// g: where the ray enters (metres in the bay), slope: metres sideways and up per metre in; bare: nothing hangs at the window.
half3 AfterfallRoom(float2 g, float2 slope, int2 cell, float2 lo, float2 hi, half3 day, half3 lamp, bool office, bool bare)
{
    int pair = cell.x >> 1;
    float4 r = AfterfallCityRandom(pair, cell.y, 11), q = AfterfallCityRandom(pair, cell.y, 12), w = AfterfallCityRandom(cell.x, cell.y, 13);
    float left = (cell.x & 1) ? -3.5 : 0.1, right = left + 7.0, deep = office ? 7.0 : 3.6 + 1.6 * r.x;
    const float ground = 0.15, ceiling = 3.36;

    // Dress: curtains drawn back, half or fully closed, a blind, or nothing.
    float2 c = g + slope * 0.05;
    float cloth = 0.0;
    float kind = w.x, wide = hi.x - lo.x;
    if (office) cloth = kind < 0.45 ? step(hi.y - (hi.y - lo.y) * w.y * 0.7, c.y) : 0.0;
    else if (kind < 0.42) cloth = step(c.x, lo.x + wide * (0.1 + 0.16 * w.y)) + step(hi.x - wide * (0.1 + 0.16 * w.z), c.x);
    else if (kind < 0.56) cloth = w.y < 0.5 ? step(c.x, lo.x + wide * (0.3 + 0.3 * w.z)) : step(hi.x - wide * (0.3 + 0.3 * w.z), c.x);
    else if (kind < 0.66) cloth = 1.0;
    else if (kind < 0.86) cloth = step(hi.y - (hi.y - lo.y) * (0.15 + 0.6 * w.y), c.y);
    if (cloth > 0.5 && !bare)
    {
        half3 dye = lerp(half3(0.42h, 0.37h, 0.29h), lerp(half3(0.33h, 0.11h, 0.08h), half3(0.10h, 0.17h, 0.2h), (half)r.z), (half)step(0.55, r.w));
        bool blind = office || kind >= 0.66;
        half fold = blind ? 0.86h + 0.14h * (half)sin(c.y * 120.0) : 0.74h + 0.26h * (half)sin(c.x * 41.0 + 2.2 * sin(c.y * 1.7 + w.w * 6.0));
        // Cloth passes the lamp behind it and takes the daylight in front.
        return dye * fold * (day * 0.75h + lamp * 0.8h);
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
    half light = (half)(0.62 / (1.0 + 0.55 * t * t));
    float3 toLamp = hit - float3((left + right) * 0.5, 2.75, min(deep * 0.5, 2.0));
    half fall = (half)(1.35 / (1.0 + 0.32 * dot(toLamp, toLamp)));
    return colour * (day * light + lamp * (fall + glow));
}

// The inside of a shop from the pavement: goods on shelves, tables under low lamps, or a lobby.
// g: metres along and up at the glass; trade 0 shop, 1 cafe, 2 pub, 3 lobby, 4 arcade.
half3 AfterfallShop(float2 g, float2 slope, uint trade, float2 px, half3 day, half3 lamp)
{
    const float ground = 0.15, ceiling = 3.3;
    float deep = trade == 3 ? 4.4 : 3.0;
    float up = slope.y > 0.0 ? (ceiling - g.y) / max(slope.y, 1e-4) : (ground - g.y) / min(slope.y, -1e-4);
    float t = min(up, deep);
    float2 h = g + slope * t;
    half detail = 1.0h - (half)smoothstep(0.05, 0.16, max(px.x, px.y));
    half3 colour;
    half glow = 0.0h;
    if (t < deep) colour = slope.y > 0.0 ? half3(0.42h, 0.4h, 0.36h) : (trade == 1 || trade == 2) ? half3(0.16h, 0.09h, 0.05h) : half3(0.3h, 0.29h, 0.27h);
    else if (trade == 3)
    {
        colour = half3(0.5h, 0.46h, 0.39h);
        if (h.y < 1.25 && abs(frac(h.x / 7.2) - 0.5) < 0.18) colour = half3(0.1h, 0.06h, 0.035h);
        else if (abs(h.y - 2.1) < 0.35 && abs(frac(h.x / 7.2) - 0.5) < 0.2) colour = half3(0.07h, 0.16h, 0.15h);
    }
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
        if (trade == 1 && h.y < 1.1) colour = half3(0.13h, 0.075h, 0.04h);
    }
    // In front of it, close to the glass: the window display, or tables and pendant lamps.
    float zf = trade == 0 || trade == 4 ? 0.55 : 1.15;
    float2 f = g + slope * zf;
    if (zf < t && trade != 3)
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
    half light = (half)(0.8 / (1.0 + 0.5 * t * t));
    float hang = g.y + slope.y * t - 2.9;
    half fall = (half)(1.2 / (1.0 + 0.3 * (hang * hang + (t - 1.6) * (t - 1.6))));
    return colour * (day * light + lamp * (fall + glow));
}

struct AfterfallWallInput
{
    int mode;
    float3 map;        // metres along and up the wall, and the mains power there
    float3 positionWS;
    float3 normalWS;   // of the wall
    half code;         // Facades.Code
    half2 relief;      // the detail map's normal, scaled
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

// The shallow guard outside an upper window of a dressed front, where OpeningTrim builds it on real floors: a deck, a rail and nine bars.
void AfterfallGuard(float2 m, float2 slope, float base, float sill, float2 px, half3 paint, half near, float3 N, inout SurfaceData s, inout float3 normalWS)
{
    // From the side it stands before the next bay.
    const float out_ = 0.31;
    float2 p = float2(m.x - floor((m.x - slope.x * out_) / AF_BAY) * AF_BAY, m.y - base);
    half iron = max(AfterfallBefore(p, float2(0.86, sill - 0.12), float2(2.74, sill - 0.02), 0.0, 0.345, slope, px),
        AfterfallBefore(p, float2(0.89, sill + 0.405), float2(2.71, sill + 0.455), 0.286, 0.334, slope, px));
    float x = p.x - slope.x * out_, along = clamp(x, 0.92, 2.68), off = abs(x - 0.92 - floor((along - 0.92) / 0.22 + 0.5) * 0.22);
    // As wide as it is deep: from the side both faces of a bar are seen. Bars thinner than a pixel dim what is behind them together.
    float wide = min(0.032 * (1.0 + abs(slope.x)), 0.22);
    half bars = (half)(saturate((wide * 0.5 - off) / px.x + 0.5) * min(1.0, wide / px.x));
    iron = max(iron, bars * AfterfallBefore(p, float2(-99.0, sill - 0.03), float2(99.0, sill + 0.43), 0.294, 0.326, slope, px)) * near;
    s.albedo = lerp(s.albedo, paint, iron);
    s.metallic = lerp(s.metallic, 0.0h, iron);
    s.smoothness = lerp(s.smoothness, 0.3h, iron);
    s.emission *= 1.0h - iron;
    normalWS = normalize(lerp(normalWS, N, iron));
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

    if (i.mode == 6)
    {
        uint trade = (code >> 3) & 7u, hours = code >> 6;
        // A shut shop leaves one lamp on over the counter (RoomLamps): what reaches the window of that room is little.
        half on = hours == 0u ? 0.0h : hours == 2u ? 1.0h : _AfterfallCity.y > 12.0 && _AfterfallCity.y < (hours == 1u ? 22.6 : 20.2) ? 1.0h : 0.08h;
        half3 lampColour = trade == 1u || trade == 2u ? half3(1.0h, 0.55h, 0.24h) : trade == 3u ? half3(1.0h, 0.78h, 0.52h) : half3(1.0h, 0.86h, 0.66h);
        half3 lamp = lampColour * (_AfterfallCity.x * (half)i.map.z * on * 1.9h);
        half3 inside = AfterfallShop(m, slope, trade, px, day, lamp);
        if (code & 1u)
        {
            // The glass is gone (Shopfront.KnockedOut): a dim hole that mirrors nothing.
            s.albedo = half3(0.012h, 0.012h, 0.013h);
            s.metallic = 0.0h;
            s.smoothness = 0.1h;
            s.occlusion = 1.0h;
            s.emission = inside * 0.38h;
            return;
        }
        half view = (half)saturate(into / max(length(V), 1e-3));
        half fresnel = 0.07h + 0.93h * pow(1.0h - view, 5.0h);
        // Old posters and dust on some panes.
        float4 pane = AfterfallCityRandom((int)floor(m.x / 0.9), 5, 31);
        float2 paper = float2(frac(m.x / 0.9) - 0.5, m.y - 1.25 - 0.5 * pane.y);
        bool poster = pane.x < 0.12 && abs(paper.x) < 0.26 && abs(paper.y) < 0.3;
        half dust = (half)(0.03 + 0.05 * AfterfallCityNoise(m * float2(1.7, 2.9)));
        s.albedo = poster ? lerp(half3(0.42h, 0.38h, 0.29h), half3(0.3h, 0.08h, 0.05h), (half)step(0.12, paper.y)) : half3(0.075h, 0.08h, 0.08h);
        s.metallic = poster ? 0.0h : 1.0h;
        s.smoothness = poster ? 0.1h : 0.93h;
        s.occlusion = 1.0h;
        s.emission = poster ? lamp * 0.05h : inside * (1.0h - fresnel) + day * dust;
        normalWS = normalize(N + T * ((pane.z - 0.5) * 0.02) + float3(0.0, (pane.w - 0.5) * 0.014, 0.0));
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

    half3 paint = AfterfallJoinery[code & 7u] * half3(0.29h, 0.27h, 0.22h);
    const half3 frameColour = half3(0.275h, 0.26h, 0.21h);
    // Broken or open (Facades.Empty): the room without a pane before it, over nothing but the opening.
    bool empty = i.mode == 3 && (code & 64u) != 0u;
    bool guard = false;
    if (i.mode == 3 && afar < 0.99h)
    {
        half sill = AfterfallBox(p, float2(lo.x - 0.06, lo.y - 0.07), float2(hi.x + 0.06, lo.y), px);
        half under = AfterfallBox(p, float2(lo.x - 0.06, lo.y - 0.16), float2(hi.x + 0.06, lo.y - 0.07), px);
        s.albedo = lerp(s.albedo * (1.0h - 0.4h * under), frameColour * 1.1h, sill);
        if (code & 32u)
        {
            // The painted head and louvred shutters of a front (OpeningTrim builds them on real floors).
            half head = AfterfallBox(p, float2(0.82, hi.y + 0.01), float2(2.78, hi.y + 0.2), px);
            half drop = AfterfallBox(p, float2(0.82, hi.y - 0.06), float2(2.78, hi.y + 0.01), px);
            uint profile = (code >> 3) & 3u;
            if (profile == 0u || profile == 3u)
            {
                float2 mirrored = float2(1.8 - abs(p.x - 1.8), p.y);
                half shutter = AfterfallBox(mirrored, float2(0.61, lo.y), float2(0.93, hi.y), px);
                half louvre = 0.72h + 0.28h * (half)saturate(sin((p.y - lo.y) / (hi.y - lo.y) * 6.0 * 6.2832) * 1.5 + 0.5);
                s.albedo = lerp(s.albedo, paint * louvre, shutter);
            }
            s.albedo = lerp(s.albedo * (1.0h - 0.35h * drop), paint, head);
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
    half lamp = AfterfallRoomLamp(cell, (half)i.map.z, lampColour);
    lamp = lerp(lamp, _AfterfallCity.w * (half)i.map.z, (half)smoothstep(2.0, 6.0, pixel)) * _AfterfallCity.x;
    half3 light = lampColour * lamp * 2.4h;
    half3 room, frame = frameColour;
    half glass = 1.0h, bar = 0.0h;
    half3 F0 = half3(0.085h, 0.092h, 0.095h);
    if (afar < 0.99h)
    {
        float2 g = i.mode == 5 ? p : p + slope * AF_GLASS_DEPTH;
        half pane = i.mode == 5 ? 1.0h : AfterfallBox(g, lo, hi, px);
        float2 edge = min(g - lo, hi - g);
        bar = i.mode == 5 ? 0.0h : (half)max(saturate((0.05 - min(edge.x, edge.y)) / pixel + 0.5),
            max(saturate((0.025 - abs(g.x - 1.8)) / pixel + 0.5), saturate((0.025 - abs(g.y - (hi.y - 0.425))) / pixel + 0.5)));
        if (empty) bar = 0.0h;
        glass = pane * (1.0h - bar);
        bar *= pane;
        // What the opening's sides show: the sill from above, the head from below, a jamb.
        half3 reveal = s.albedo * (g.y < lo.y ? 0.95h : g.y > hi.y ? 0.35h : 0.6h);
        s.albedo = lerp(s.albedo, reveal, open * (1.0h - pane));
        s.occlusion = lerp(s.occlusion, 0.75h, open * (1.0h - glass));
        // One looks deeper into it than through a pane that mirrors the street, so its far wall is not left black.
        room = AfterfallRoom(clamp(g, lo, hi), slope, cell, lo, hi, empty ? day * 3.0h : day, light, office, empty);
    }
    else room = half3(0.05h, 0.05h, 0.048h) * day + light * 0.24h;
    room = lerp(room, half3(0.05h, 0.05h, 0.048h) * day + light * 0.24h, afar);

    half facing = (half)saturate(into / max(length(V), 1e-3));
    half reflect_ = 0.09h + 0.91h * pow(1.0h - facing, 5.0h);
    half shine = open * glass;
    if (empty)
    {
        s.albedo = lerp(s.albedo, half3(0.012h, 0.012h, 0.013h), shine);
        s.smoothness = lerp(s.smoothness, 0.1h, shine);
        s.occlusion = lerp(s.occlusion, 1.0h, shine);
        s.emission += room * shine;
        if (guard) AfterfallGuard(m, slope, height - p.y, lo.y, px, paint, 1.0h - afar, N, s, normalWS);
        return;
    }
    s.albedo = lerp(s.albedo, frame, open * bar);
    s.albedo = lerp(s.albedo, F0, shine);
    // Near the eye a pixel on the edge of a bar is the one or the other: half a mirror, half as smooth, would glint in the moon brighter
    // than either, a row of white stitches along every frame.
    half mirror = lerp(step(0.5h, shine), shine, afar);
    s.metallic = lerp(s.metallic, 1.0h, mirror);
    s.smoothness = lerp(s.smoothness, 0.92h, mirror);
    s.occlusion = lerp(s.occlusion, 1.0h, shine);
    s.emission += room * (1.0h - reflect_) * shine;
    // No two panes hang quite true, so each mirrors its own piece of the sky.
    int2 quarter = int2(cell.x * 2 + (p.x > 1.8 ? 1 : 0), cell.y * 2 + (p.y > hi.y - 0.425 ? 1 : 0));
    float4 tilt = AfterfallCityRandom(quarter.x, quarter.y, 41) - 0.5;
    float3 glassN = normalize(N + T * (tilt.x * 0.045 + sin(m.y * 3.1 + tilt.z * 20.0) * 0.004) + float3(0.0, tilt.y * 0.035, 0.0));
    normalWS = normalize(lerp(normalWS, glassN, shine));
    if (guard) AfterfallGuard(m, slope, height - p.y, lo.y, px, paint, 1.0h - afar, N, s, normalWS);
}

#endif
