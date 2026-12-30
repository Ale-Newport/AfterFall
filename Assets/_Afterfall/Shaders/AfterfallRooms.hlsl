#ifndef AFTERFALL_ROOMS_INCLUDED
#define AFTERFALL_ROOMS_INCLUDED

// The light in the rooms of the buildings around the survivor (RoomLighting.cs): for each of up to four buildings
// and three of its storeys one map of the daylight and one of the lamps, seen from above. Needs the lighting library.

#define AF_HOUSES 4
#define AF_STOREYS 3
// The outer part of an outside wall, up to its panes: the reveals of its windows see the sky and not the room.
#define AF_REVEAL 0.12

TEXTURE2D_ARRAY(_RoomLight);
int _RoomCount;
float4 _RoomPlace[AF_HOUSES];   // the building's middle (x, z), cosine and sine of its turn
float4 _RoomShape[AF_HOUSES];   // half its width and depth, the height of its ground floor, a storey's height
float4 _RoomStoreys[AF_HOUSES]; // the storey each of its maps shows, and 1 / the maps' width in metres
float4 _RoomLamps[AF_HOUSES];   // how the eye finds, from where it is, x: its burning lamps, y: the daylight in it (1 indoors); z: how far its light has come up

// Strengths are stored by their square root, which keeps dark rooms free of bands.
half AfterfallRoomStrength(half stored)
{
    return stored * stored * 1.25h;
}

// The maps at a place: daylight and lamplight (strength, where it comes from in the world's x and z, warmth).
bool AfterfallRoomMaps(float3 at, out half4 day, out half4 lamps)
{
    day = lamps = half4(0.0h, 0.0h, 0.0h, 0.0h);
    for (int i = 0; i < _RoomCount; i++)
    {
        float2 d = at.xz - _RoomPlace[i].xy, turn = _RoomPlace[i].zw;
        float2 p = float2(d.x * turn.x - d.y * turn.y, d.x * turn.y + d.y * turn.x);
        if (abs(p.x) > _RoomShape[i].x - AF_REVEAL || abs(p.y) > _RoomShape[i].y - AF_REVEAL) continue;
        float height = (at.y - _RoomShape[i].z) / _RoomShape[i].w;
        float storey = floor(height);
        int map = (int)(storey - AF_STOREYS * floor(storey / AF_STOREYS));
        if (abs(_RoomStoreys[i][map] - storey) > 0.5) return false;
        float2 uv = (p + _RoomShape[i].xy) * _RoomStoreys[i].w;
        int layer = (i * AF_STOREYS + map) * 2;
        half4 a = SAMPLE_TEXTURE2D_ARRAY_LOD(_RoomLight, sampler_LinearClamp, uv, layer, 0);
        half2 from = a.yz * 2.0h - 1.0h;
        day = half4(AfterfallRoomStrength(a.x) * (half)_RoomLamps[i].y, from.x * turn.x + from.y * turn.y, from.y * turn.x - from.x * turn.y, (half)frac(height));
        if (_RoomLamps[i].x > 0.004)
        {
            half4 b = SAMPLE_TEXTURE2D_ARRAY_LOD(_RoomLight, sampler_LinearClamp, uv, layer + 1, 0);
            from = b.yz * 2.0h - 1.0h;
            lamps = half4(AfterfallRoomStrength(b.x) * (half)_RoomLamps[i].x, from.x * turn.x + from.y * turn.y, from.y * turn.x - from.x * turn.y, b.a);
        }
        return true;
    }
    return false;
}

// Whether the light at a place in a room is worked out, 0 to 1 while it comes up.
half AfterfallRoomKnown(float3 at)
{
    for (int i = 0; i < _RoomCount; i++)
    {
        float2 d = at.xz - _RoomPlace[i].xy, turn = _RoomPlace[i].zw;
        float2 p = float2(d.x * turn.x - d.y * turn.y, d.x * turn.y + d.y * turn.x);
        if (abs(p.x) > _RoomShape[i].x || abs(p.y) > _RoomShape[i].y) continue;
        float storey = floor((at.y - _RoomShape[i].z) / _RoomShape[i].w);
        return abs(_RoomStoreys[i][(int)(storey - AF_STOREYS * floor(storey / AF_STOREYS))] - storey) > 0.5 ? 0.0h : (half)_RoomLamps[i].z;
    }
    return 0.0h;
}

// Yellower than the lamps look: the night's cold, pale grade takes much of it away again.
half3 AfterfallRoomLampColour(half warmth)
{
    return lerp(half3(1.0h, 0.77h, 0.45h), half3(1.0h, 0.43h, 0.11h), warmth);
}

// Replaces the open sky's ambient light on whatever stands in a room, and dims what it mirrors as much.
// at: the place whose light it has, normalWS: the surface's normal with its relief. SampleSH is the open sky here, so what is
// drawn with this must not have a light probe of its own.
void AfterfallRoomAmbientAt(float3 at, float3 positionWS, half3 normalWS, inout half3 ambient, inout half occlusion)
{
    if (_RoomCount == 0) return;
    half4 day, lamps;
    if (!AfterfallRoomMaps(at, day, lamps)) return;
    half3 sky = SampleSH(normalize(half3(day.y, 0.45h, day.z)));
    half3 open = sky * 1.2h + _MainLightColor.rgb * 0.07h;
    // The daylight map is horizontal. Let the window band light faces most at
    // eye level, with a cooler bounce below the sill. Keep zero light at zero supply.
    half height = day.w;
    half atWindow = saturate(1.0h - abs(height - 0.47h) * 1.94h);
    half toward = dot(day.yz, normalWS.xz);
    half3 bounce = lerp(half3(0.84h, 0.90h, 1.02h), half3(1.13h, 1.08h, 0.99h), atWindow);
    half3 light = open * day.x * bounce * max(0.16h, 0.84h + 0.14h * normalWS.y + 0.89h * toward);
    // A brighter core below each fitting falls off toward the edges of its pool.
    // Avoid a uniform amber wash on the closed side of a doorway.
    half pool = 0.75h + 0.42h * saturate(lamps.x) + 0.18h * height;
    half lit = max(0.16h, 0.72h + 0.33h * normalWS.y + 0.75h * dot(lamps.yz, normalWS.xz));
    light += AfterfallRoomLampColour(lamps.a) * (lamps.x * 0.80h * pool * lit);
    half dim = clamp(dot(light, half3(0.3h, 0.5h, 0.2h)) / max(dot(sky, half3(0.3h, 0.5h, 0.2h)), 1.0e-4h), 0.03h, 1.0h);
    // The shadows of the sun and the moon let some of it through everywhere, a fill for the open. Indoors that would shine through the walls.
#if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
    half through = 1.0h - _MainLightShadowParams.x;
#else
    half through = 1.0h;
#endif
    half3 sun = _MainLightColor.rgb;
    // No more than a cloud lets by: in a boarded up room the rest would leave the walls towards the sun black.
#if defined(_LIGHT_COOKIES)
    sun *= SampleMainLightCookie(positionWS);
#endif
    light -= sun * (through * saturate(dot(normalWS, _MainLightPosition.xyz)));
    ambient = light / dim;
    occlusion *= dim;
}

// face: the surface's own normal. A wall's two faces belong to the places in front of them.
void AfterfallRoomAmbient(float3 positionWS, half3 face, half3 normalWS, inout half3 ambient, inout half occlusion)
{
    AfterfallRoomAmbientAt(positionWS + face * 0.27, positionWS, normalWS, ambient, occlusion);
}

// Cloth at a window passes some of what falls on its other side: the lamps of the room, or the daylight. face: the side that is seen.
half3 AfterfallThroughCloth(float3 positionWS, half3 face)
{
    if (_RoomCount == 0) return half3(0.0h, 0.0h, 0.0h);
    half4 day, lamps;
    if (AfterfallRoomMaps(positionWS - face * 0.45, day, lamps)) return AfterfallRoomLampColour(lamps.a) * (lamps.x * 0.45h);
    return AfterfallRoomMaps(positionWS + face * 0.27, day, lamps) ? SampleSH(-face) * 0.3h : half3(0.0h, 0.0h, 0.0h);
}

// The glow of a ceiling lamp's glass (CityLook.RoomLamp).
half3 AfterfallRoomLampGlow(float3 positionWS, out half lit)
{
    half4 day, lamps;
    lit = 0.0h; // 1 while it burns
    if (_RoomCount == 0 || !AfterfallRoomMaps(positionWS - float3(0.0, 0.3, 0.0), day, lamps)) return half3(0.0h, 0.0h, 0.0h);
    lit = smoothstep(0.3h, 0.5h, lamps.x);
    return AfterfallRoomLampColour(lamps.a) * lit * 1.7h;
}

#endif
