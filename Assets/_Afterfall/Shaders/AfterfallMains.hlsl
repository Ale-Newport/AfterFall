#ifndef AFTERFALL_MAINS_INCLUDED
#define AFTERFALL_MAINS_INCLUDED

// The city after dark, shared by the walls, their depth passes and the lamps' glow: where the mains are on,
// which rooms have a lamp lit and how a lamp burns. The constants repeat BuildingPlans.CityBay, WindowLamps (WindowLampTests
// compares them), Facades.cs and CityLights.cs.

#ifndef AFTERFALL_SURFACE_INPUT_INCLUDED
float4 _AfterfallOrigin; // the world point at Unity's origin
#endif

#define AF_BAY 3.6

// x: night 0-1, y: hour 0-24, z: mains power 0-1, w: share of the homes with a lamp lit.
float4 _AfterfallCity;

// Where the mains are off: R 0-1 over a square of the world. xy: its corner, z: 1 / size, w: 1 when it is used.
TEXTURE2D(_AfterfallMains);
float4 _AfterfallMainsArea;

half AfterfallMains(float3 positionWS)
{
    float2 at = (positionWS.xz + _AfterfallOrigin.xz - _AfterfallMainsArea.xy) * _AfterfallMainsArea.z;
    half map = SAMPLE_TEXTURE2D_LOD(_AfterfallMains, sampler_LinearClamp, at, 0).r;
    return _AfterfallCity.z * lerp(1.0h, map, _AfterfallMainsArea.w);
}

uint AfterfallCityHash(int x, int y, int z)
{
    uint h = ((uint)x * 73856093u) ^ ((uint)y * 19349663u) ^ ((uint)z * 83492791u);
    h = (h ^ (h >> 15)) * 2246822519u;
    h = (h ^ (h >> 13)) * 3266489917u;
    return h ^ (h >> 16);
}

float4 AfterfallCityRandom(int x, int y, int z)
{
    uint h = AfterfallCityHash(x, y, z);
    return float4(h & 255u, (h >> 8) & 255u, (h >> 16) & 255u, h >> 24) / 255.0;
}

float AfterfallCityNoise(float2 p)
{
    float2 i = floor(p), f = p - i;
    f = f * f * (3.0 - 2.0 * f);
    int2 c = (int2)i;
    float a = AfterfallCityRandom(c.x, c.y, 3).x, b = AfterfallCityRandom(c.x + 1, c.y, 3).x;
    float d = AfterfallCityRandom(c.x, c.y + 1, 3).x, e = AfterfallCityRandom(c.x + 1, c.y + 1, 3).x;
    return lerp(lerp(a, b, f.x), lerp(d, e, f.x), f.y);
}

// The bay and storey of a point on a facade. What has a shop's tall windows is drawn a hundred storeys down and what
// has none two hundred, which leaves the texture where it was (no building has more than 72).
int2 AfterfallCell(float2 m, out bool tall, out bool blank)
{
    int2 cell = (int2)floor(m / AF_BAY);
    blank = cell.y < -114;
    tall = !blank && cell.y < -14;
    cell.y += blank ? 200 : tall ? 100 : 0;
    return cell;
}

// Where the offices and public buildings start along the grid of bays (WindowLamps.Start), and after them the bays whose lamps
// no dice decide (WindowLamps.Of): sixteen for each kind, which is the hours of a shop and four times the colour of its lamps.
#define AF_OFFICE_BAYS 288
#define AF_SET_BAYS 576

// What a room looks like: an office or a shop, not a home.
bool AfterfallOffice(int2 cell)
{
    return cell.x > AF_OFFICE_BAYS - 8 && cell.x < AF_SET_BAYS + 192;
}

// How much light a shop has on at this hour. hours: 0 long shut, 1 late in the evening, 2 never dark, 3 closing time (WindowLamps.ShopHours).
// A shut one leaves a lamp on over the counter (RoomLamps): what reaches a window of that is little.
half AfterfallShopLit(uint hours)
{
    return hours == 0u ? 0.0h : hours == 2u ? 1.0h : _AfterfallCity.y > 12.0 && _AfterfallCity.y < (hours == 1u ? 22.6 : 20.2) ? 1.0h : 0.08h;
}

// The lamp of a room (two bays of a storey share one, and those of its other windows): how bright it is now, and its colour.
// away: metres to the eye. The rooms that are really there have theirs on at the same time (WindowLamps.Seen).
half AfterfallRoomLamp(int2 cell, half power, float away, out half3 colour)
{
    if (cell.x >= AF_SET_BAYS)
    {
        uint kind = (uint)(cell.x - AF_SET_BAYS) >> 4, tone = kind >> 2;
        colour = tone == 0u ? half3(1.0h, 0.86h, 0.66h) : tone == 1u ? half3(1.0h, 0.55h, 0.24h) : tone == 2u ? half3(1.0h, 0.78h, 0.52h) : half3(0.7h, 0.46h, 0.26h);
        return AfterfallShopLit(kind & 3u) * power;
    }
    bool office = AfterfallOffice(cell);
    int pair = cell.x >> 1;
    float4 r = AfterfallCityRandom(pair, cell.y, 5);
    // The rooms go dark one by one as the share of lit homes falls through the night. Offices: whole storeys.
    float on = office ? AfterfallCityRandom(cell.x >> 4, cell.y, 9).x * 1.4 : r.x;
    half lamp = _AfterfallCity.w > on ? power : 0.0h;
    colour = lerp(half3(1.0h, 0.52h, 0.21h), half3(1.0h, 0.74h, 0.46h), (half)r.y);
    if (office) colour = half3(0.86h, 0.95h, 1.0h);
    else if (r.z < 0.09 && away > 30.0)
    {
        // Somebody watches an old tape, as it looks down the street: there is only the lamp in the room for whoever comes near.
        float t = _Time.y * 5.0 + r.w * 40.0;
        colour = lerp(colour, half3(0.34h, 0.5h, 1.0h) * (half)(0.55 + 0.45 * AfterfallCityNoise(float2(t, r.w * 9.0))), (half)smoothstep(30.0, 60.0, away));
    }
    return lamp;
}

// How bright a lamp or a lit sign shines now, from its vertex alpha (CityLights: 0 is dead, about a third
// fails and stutters, a half goes off late in the evening, six tenths when the shops shut, more is its strength;
// a shop's own, a little under a half or over six tenths, burn low from then on).
half AfterfallLampLight(half code, half power)
{
    half steady = code;
    if (code > 0.28h && code < 0.38h)
    {
        float t = _Time.y * 7.0 + code * 977.0;
        steady = AfterfallCityNoise(float2(t, code * 391.0)) * AfterfallCityNoise(float2(t * 0.09, 7.0)) > 0.2 ? 0.8h : 0.06h;
    }
    else if (code > 0.45h && code < 0.65h) steady = _AfterfallCity.y > 12.0 && _AfterfallCity.y < (code < 0.55h ? 22.6 : 20.2) ? 0.9h : code < 0.48h || code > 0.62h ? 0.3h : 0.0h;
    return steady * _AfterfallCity.x * power;
}

// Outside every clip volume: the triangle is dropped.
#define AFTERFALL_NOWHERE float3(0.0, -1.0e6, 0.0)

#endif
