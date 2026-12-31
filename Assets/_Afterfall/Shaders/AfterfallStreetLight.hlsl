#ifndef AFTERFALL_STREET_LIGHT_INCLUDED
#define AFTERFALL_STREET_LIGHT_INCLUDED

// The soft light of the city's lamps in its streets (StreetField.cs): what reaches walls, pavement, trees, cars and people around a
// lamp and is thrown back between the fronts. A map seen from above, worked out by the simulation's rules (StreetLight.cs), which
// knows the buildings; the mains switch it off place by place. Needs the core library.

#include "AfterfallMains.hlsl"

TEXTURE2D(_AfterfallStreetMap);  // square roots of the light of street lamps, evening shops, day shops and those open all night
TEXTURE2D(_AfterfallStreetFrom); // the side it comes from (x, z), the height of the street, and how much of the sky an alley shows (w)
TEXTURE2D(_AfterfallStreetHue);  // the colour of what shops and signs throw there
float4 _AfterfallStreetArea;     // xy: the world point of the map's corner, z: 1 / its metres, w: how much of it shows, 0 while there is none
float4 _AfterfallStreetBurning;  // how brightly each kind burns now, all zero by day
float4 _AfterfallStreetPost;     // the colour of street lamps

// How far from the edge of the map a place is, 0 to 1.
half AfterfallStreetEdge(float2 uv)
{
    float2 rim = min(uv, 1.0 - uv);
    return (half)saturate(min(rim.x, rim.y) * 9.0);
}

// The light in the street at a place, before the mains: colour, and its strength in a. world: x and z.
half4 AfterfallStreetAt(float2 world)
{
    float2 uv = (world - _AfterfallStreetArea.xy) * _AfterfallStreetArea.z;
    half4 lamps = SAMPLE_TEXTURE2D_LOD(_AfterfallStreetMap, sampler_LinearClamp, uv, 0);
    lamps *= lamps * (half4)_AfterfallStreetBurning * (AfterfallStreetEdge(uv) * (half)_AfterfallStreetArea.w);
    half shops = lamps.y + lamps.z + lamps.w;
    half3 light = (half3)_AfterfallStreetPost.rgb * lamps.x;
    UNITY_BRANCH
    if (shops > 0.001h) light += (half3)SAMPLE_TEXTURE2D_LOD(_AfterfallStreetHue, sampler_LinearClamp, uv, 0).rgb * shops;
    return half4(light, lamps.x + shops);
}

// ------------------------------------------------------------ burning houses

#define AF_BLAZES 4

TEXTURE2D_ARRAY(_AfterfallBlazeMap);  // for each fire the square root of its light around it, stopped by the buildings (BlazeField.cs)
float _AfterfallBlazeCount;
float4 _AfterfallBlazeAt[AF_BLAZES];    // the world point of the flames; w: how strongly they burn now
float4 _AfterfallBlazePlace[AF_BLAZES]; // xy: the world point of the map's corner, z: 1 / its metres
float4 _AfterfallBlazeColour;

half3 AfterfallBlazeLight(float3 positionWS, half3 faceWS, half3 normalWS)
{
    float3 world = positionWS + _AfterfallOrigin.xyz;
    half sum = 0.0h;
    for (int i = 0; i < (int)_AfterfallBlazeCount; i++)
    {
        float2 uv = (world.xz + faceWS.xz * 1.1 - _AfterfallBlazePlace[i].xy) * _AfterfallBlazePlace[i].z;
        if (_AfterfallBlazeAt[i].w <= 0.0 || any(uv <= 0.0) || any(uv >= 1.0)) continue;
        half light = SAMPLE_TEXTURE2D_ARRAY_LOD(_AfterfallBlazeMap, sampler_LinearClamp, uv, i, 0).r;
        half3 way = (half3)normalize(_AfterfallBlazeAt[i].xyz - world);
        float over = max(world.y - _AfterfallBlazeAt[i].y, 0.0); // less of it high above the flames
        light *= light * (half)exp(-over * over * 0.004);
        sum += light * (half)_AfterfallBlazeAt[i].w * max(0.28h + 0.8h * dot(way, normalWS), 0.07h);
    }
    return (half3)_AfterfallBlazeColour.rgb * sum;
}

// What a surface gets of the street's light. faceWS: the surface's own normal, normalWS: with its relief. sky: how much of the
// night sky's light reaches it, less between the walls of an alley.
half3 AfterfallStreetLight(float3 positionWS, half3 faceWS, half3 normalWS, out half sky)
{
    sky = 1.0h;
    half3 result = half3(0.0h, 0.0h, 0.0h);
    UNITY_BRANCH
    if (_AfterfallBlazeCount > 0.0) result = AfterfallBlazeLight(positionWS, faceWS, normalWS);
    UNITY_BRANCH
    if (_AfterfallStreetBurning.x > 0.0 && _AfterfallStreetArea.w > 0.0)
    {
        // A little off the wall: its own cell belongs to the building.
        float2 world = positionWS.xz + _AfterfallOrigin.xz + faceWS.xz * 1.3;
        float2 uv = (world - _AfterfallStreetArea.xy) * _AfterfallStreetArea.z;
        UNITY_BRANCH
        if (all(uv > 0.0) && all(uv < 1.0))
        {
            float4 from = SAMPLE_TEXTURE2D_LOD(_AfterfallStreetFrom, sampler_LinearClamp, uv, 0);
            float height = positionWS.y - from.z;
            sky = lerp(1.0h, (half)lerp(from.w, 1.0, saturate((height - 2.0) * 0.07)), AfterfallStreetEdge(uv) * (half)(_AfterfallStreetArea.w * saturate(_AfterfallStreetBurning.x)));
            half4 light = AfterfallStreetAt(world);
            UNITY_BRANCH
            if (light.a >= 0.0005h)
            {
                // Lamps hang at six metres and look down: above them it dies away along the wall.
                half up = (half)(height < 4.0 ? 1.0 : exp(-(height - 4.0) * (height - 4.0) * 0.012));
                half side = 0.52h + 0.34h * normalWS.y + 0.52h * dot((half2)from.xy, normalWS.xz);
                result += light.rgb * (max(side, 0.1h) * up * AfterfallMains(positionWS));
            }
        }
    }
    return result;
}

half3 AfterfallStreetLight(float3 positionWS, half3 faceWS, half3 normalWS)
{
    half sky;
    return AfterfallStreetLight(positionWS, faceWS, normalWS, sky);
}

// The soft light on a surface out of doors: that of the sky, and that of the street.
half3 AfterfallStreetAmbient(half3 around, float3 positionWS, half3 faceWS, half3 normalWS)
{
    half sky;
    half3 light = AfterfallStreetLight(positionWS, faceWS, normalWS, sky);
    return around * sky + light;
}

// The same light on the foot of a front too far off for the map. up: metres up the wall.
half3 AfterfallFarStreetLight(float3 positionWS, float up, half power)
{
    float2 uv = (positionWS.xz + _AfterfallOrigin.xz - _AfterfallStreetArea.xy) * _AfterfallStreetArea.z;
    half beyond = 1.0h - AfterfallStreetEdge(uv) * (half)_AfterfallStreetArea.w;
    return (half3)_AfterfallStreetPost.rgb * (beyond * power * (half)_AfterfallStreetBurning.x * 0.16h * (half)exp(-max(up, 0.0) * 0.16));
}

// ------------------------------------------------------------ wet ground

#define AF_MIRRORS 32

float _AfterfallMirrorCount;
float4 _AfterfallMirrorAt[AF_MIRRORS];    // where a lamp, a shop's front, a signal or a fire is
float4 _AfterfallMirrorAlong[AF_MIRRORS]; // of a front half its length along the street (xz) and half its height (y), w: how much of it shows, above 0; zero for a point
float4 _AfterfallMirrorLight[AF_MIRRORS]; // a point's strength; what the windows or the letters of a front shine with
float4 _AfterfallMirrorSides[32];         // for two of 64 sides of the camera each: the lights that can show there, sixteen bits a number (MirrorSides.cs)

// How much of what a rough mirror shows from one end to the other falls on a strip: its middle so far off, half its width, and how far
// the mirror scatters there (WetStreak.Filled).
float AfterfallFilled(float off, float wide, float scatter)
{
    float2 ends = float2(wide - off, wide + off) / scatter;
    ends *= rsqrt(1.0 + ends * ends);
    return 0.5 * (ends.x + ends.y);
}

// The lamps of the street on a film of water: each the bright middle of its mirror image, drawn out towards the eye as a rough mirror
// does at a flat angle. The windows of a shop are no point but a wall of light: the film shows as much of them as they fill of what it
// mirrors, so it is never brighter than they are (WetStreak.cs). rough: the square of the perceptual roughness. shop: how much of what
// this place mirrors is a shop within a few metres, 0 to 1. Its windows stand for the lamps behind them.
half3 AfterfallWetStreaks(float3 positionWS, float3 normalWS, float3 viewWS, float rough, out half shop)
{
    shop = 0.0h;
    float3 sum = 0.0, mirrored = reflect(-viewWS, normalWS);
    float2 towards = -viewWS.xz / max(length(viewWS.xz), 1e-4);
    float level = max(length(mirrored.xz), 1e-4), climb = mirrored.y / level;
    float2 way = mirrored.xz / level;
    float r2 = rough * rough, facing = dot(normalWS, viewWS), nv = max(facing, 0.02);
    float slant = 1.0 - saturate(facing), slant2 = slant * slant, glossy = 0.03 + 0.97 * slant2 * slant2 * slant;
    // A streak runs straight towards the eye: only the lamps behind this place, seen from there, can show in it.
    uint side = (uint)(frac(atan2(towards.y, towards.x) * 0.159154943 + 1.0) * 64.0) & 63u;
    float4 pair = _AfterfallMirrorSides[side >> 1];
    float2 set = (side & 1u) != 0u ? pair.zw : pair.xy;
    uint left = (uint)set.x | ((uint)set.y << 16);
    UNITY_LOOP
    while (left != 0u)
    {
        int i = (int)FIRST_BIT_LOW(left);
        left &= left - 1u;
        float3 to = _AfterfallMirrorAt[i].xyz - positionWS;
        float4 along = _AfterfallMirrorAlong[i];
        bool front = along.w > 0.0;
        float filled = 0.0;
        if (front)
        {
            // How far its middle lies beside the mirrored ray and half its length, both as seen from here, and the place nearest to the ray.
            float off = to.x * way.y - to.z * way.x, wide = along.x * way.y - along.z * way.x;
            to.xz -= along.xz * clamp(off * wide / (wide * wide + 1e-3), -1.0, 1.0);
            float scatter = 1.7 * rough * length(to);
            filled = AfterfallFilled(climb * dot(to.xz, way) - to.y, along.y, scatter) * AfterfallFilled(off, abs(wide), 0.5 * scatter + 0.3);
        }
        float aside = to.x * towards.y - to.z * towards.x, over = dot(normalWS, to);
        aside = aside * aside / (dot(to.xz, to.xz) * 0.045 + 0.007); // MirrorSides.Aside
        if (aside >= 1.0 || over <= 0.0 || dot(to.xz, towards) < 0.0) continue;
        aside = 1.0 - aside;
        float shown;
        if (front)
        {
            shown = filled * glossy;
            shop = max(shop, (half)(aside * aside * along.w * saturate(2.0 - dot(to, to) / 36.0)));
        }
        else
        {
            float d2 = dot(to, to), nl = over * rsqrt(d2);
            // Halfway between the light and the eye; between unit vectors half its length is its cosine to either.
            float3 halfway = to * rsqrt(d2) + viewWS;
            float h2 = dot(halfway, halfway), nh = nl + facing, spread = h2 - nh * nh * (1.0 - r2); // h2 times that of a unit vector
            float shade = 0.45 / (nl * (nv * (1.0 - rough) + rough) + nv * (nl * (1.0 - rough) + rough));
            float flat_ = saturate(1.0 - 0.5 * sqrt(h2)), flat2 = flat_ * flat_, fresnel = 0.03 + 0.97 * flat2 * flat2 * flat_;
            shown = r2 * h2 * h2 / (spread * spread) * shade * fresnel * nl / (d2 + 4.0);
        }
        sum += _AfterfallMirrorLight[i].rgb * (aside * aside * shown);
    }
    return (half3)min(sum, 6.0);
}

// The light of the street a little farther along the mirrored ray, as a sheen: all that is too broad for the streaks.
half3 AfterfallStreetSheen(float3 positionWS, float3 normalWS, float3 viewWS)
{
    float3 mirrored = reflect(-viewWS, normalWS);
    float2 at = positionWS.xz + _AfterfallOrigin.xz, way = mirrored.xz / max(length(mirrored.xz), 1e-3);
    half slant = 1.0h - (half)saturate(dot(normalWS, viewWS)), slant2 = slant * slant;
    return AfterfallStreetAt(at + way * 9.0).rgb * ((0.03h + 0.5h * slant2 * slant2 * slant) * 0.28h * AfterfallMains(positionWS));
}

// ------------------------------------------------------------ thick air

float4 _AfterfallNightAir; // x: how far lamps bleed into the air, 0 to 1; y: light scattered per metre of lit street; z: metres of clear air before the eye

// The light a ray through the lit street picks up on its way to the eye.
half3 AfterfallLitAir(float3 eye, float3 dir, float away)
{
    if (_AfterfallNightAir.y <= 0.0 || _AfterfallStreetBurning.x <= 0.0 || _AfterfallStreetArea.w <= 0.0) return half3(0.0h, 0.0h, 0.0h);
    // In a room the haze begins beyond its window.
    float clear = _AfterfallNightAir.z, reach = min(away, 90.0) - clear;
    if (reach <= 0.0) return half3(0.0h, 0.0h, 0.0h);
    float ground = SAMPLE_TEXTURE2D_LOD(_AfterfallStreetFrom, sampler_LinearClamp, (eye.xz + _AfterfallOrigin.xz - _AfterfallStreetArea.xy) * _AfterfallStreetArea.z, 0).z;
    half3 sum = half3(0.0h, 0.0h, 0.0h);
    for (int i = 0; i < 4; i++)
    {
        float u = (i + 0.5) / 4.0, t = clear + reach * u * u;
        float3 p = eye + dir * t;
        float height = max(p.y - ground, 0.0);
        sum += AfterfallStreetAt(p.xz + _AfterfallOrigin.xz).rgb * (half)(u * exp(-height * height * 0.012));
    }
    return sum * (half)(reach * 2.0 / 4.0 * _AfterfallNightAir.y) * AfterfallMains(eye + dir * (reach * 0.3));
}

// ------------------------------------------------------------ the sky over the city

TEXTURE2D(_AfterfallSkyGlow);  // by the side one looks to: low over the land, and overhead
float4 _AfterfallSkyGlowLight; // the colour of the light the air sends back; w: 1 while there is any
float4 _AfterfallSkyGlowMore;  // the mean glow overhead, how much more of it clouds send back; z: 1 while no air is laid over the picture (the lowest quality)

// The glow in a direction, whether or not there is any.
float3 AfterfallSkyGlowToward(float3 dir)
{
    float up = saturate(dir.y);
    float2 glow = SAMPLE_TEXTURE2D_LOD(_AfterfallSkyGlow, sampler_LinearRepeat, float2(atan2(dir.z, dir.x + 1e-5) * 0.159154943, 0.5), 0).rg;
    glow.y = lerp(glow.y, _AfterfallSkyGlowMore.x, smoothstep(0.35, 0.95, up));
    // Strongest along the skyline; high up only clouds send much of it back.
    return _AfterfallSkyGlowLight.rgb * (glow.x * 1.9 * exp(-up * 6.5) + glow.y * (0.13 + 0.5 * exp(-up * 3.2)));
}

float3 AfterfallSkyGlowAt(float3 dir)
{
    float3 glow = float3(0.0, 0.0, 0.0);
    UNITY_BRANCH
    if (_AfterfallSkyGlowLight.w > 0.0) glow = AfterfallSkyGlowToward(dir);
    return glow;
}

// What the pipeline's fog lacks of the sky behind it, where nothing else lies before the far land: it has one colour for all sides, and
// the glow of a city is on its own.
float3 AfterfallFogGlow(float3 dir)
{
    float3 glow = float3(0.0, 0.0, 0.0);
    UNITY_BRANCH
    if (_AfterfallSkyGlowMore.z > 0.0 && _AfterfallSkyGlowLight.w > 0.0) glow = AfterfallSkyGlowToward(float3(dir.x, max(dir.y, 0.0), dir.z));
    return glow;
}

// The pipeline's fog on whatever is solid, in place of MixFog. It has all of the glow where it has closed, and little of it half way:
// the glow hangs over the city (AfterfallGlowUpTo is the same for the air). One branch and no more: this runs in every solid shader.
float3 AfterfallMixFog(float3 color, float3 positionWS, float fogFactor)
{
    float hidden = MixFogColor(float3(0.0, 0.0, 0.0), float3(1.0, 1.0, 1.0), fogFactor).x;
    color = MixFog(color, fogFactor);
    // Nothing to add within a street.
    UNITY_BRANCH
    if (_AfterfallSkyGlowMore.z > 0.0 && _AfterfallSkyGlowLight.w > 0.0 && hidden > 0.03)
    {
        float3 dir = normalize(positionWS - _WorldSpaceCameraPos);
        color += AfterfallSkyGlowToward(float3(dir.x, max(dir.y, 0.0), dir.z)) * (hidden * hidden);
    }
    return color;
}

#endif
