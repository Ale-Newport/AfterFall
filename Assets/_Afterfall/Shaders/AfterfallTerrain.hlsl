#ifndef AFTERFALL_TERRAIN_INCLUDED
#define AFTERFALL_TERRAIN_INCLUDED

// The ground in one pass, whatever lies on it. The weights of all layers come from up to three maps a tile, the
// layers themselves from two texture arrays (GroundSurfaces.cs); the three strongest at a pixel are read, and where
// they meet the one that stands higher shows: stones out of the grass, earth in the cracks of the asphalt.
// Nothing repeats to the eye: a second, much larger copy of each layer and slow noise change its tone, and far away
// only those are left. A slope takes its layers from the plane nearest to its own lie and a cliff its rock from the side,
// so that nothing is drawn out downhill.

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "AfterfallWet.hlsl"
#include "AfterfallSurf.hlsl"

#define GROUND_LAYERS 13
#define GROUND_ROCK 3
#define GROUND_DIRT 2
#define GROUND_ASPHALT 5
#define GROUND_SIDE 512.0 // metres across a tile

TEXTURE2D_ARRAY(_AfterfallGroundColor);  // colour and smoothness
SAMPLER(sampler_AfterfallGroundColor);
TEXTURE2D_ARRAY(_AfterfallGroundRelief); // slope and height
float4 _AfterfallGroundShape[GROUND_LAYERS]; // repeats across a tile, strength of the slope, how sealed, how much its height counts
float4 _AfterfallGroundTone[GROUND_LAYERS];  // mean colour

TEXTURE2D(_Weights0);
TEXTURE2D(_Weights1);
TEXTURE2D(_Weights2);
SAMPLER(sampler_Weights0);

CBUFFER_START(UnityPerMaterial)
    float4 _WeightsGrid; // from the tile's 0..1 to the middle of the first and last texel: scale, offset
    float _Earth;        // the slice of the tile's bare earth
CBUFFER_END

struct GroundPoint
{
    float2 plan;       // metres from the corner of the tile
    float2 dplanX, dplanY;
    float2 at, dx, dy; // the same on the plane the grain lies on, and across a pixel
    float3 u, v;       // that plane's directions
    float slant;       // whether it is one of the slanted planes
    float away;
};

// The plane for the grain: level, slanted at 45 degrees to one of four sides, or upright. Every pixel takes one, so a slope
// costs no more than level ground; noise frays the line where two of them meet, and in grass, litter or scree it is lost.
void AfterfallLie(float3 local, float3 dx, float3 dy, float3 facing, inout GroundPoint g)
{
    g.at = g.plan;
    g.dx = g.dplanX;
    g.dy = g.dplanY;
    g.u = float3(1.0, 0.0, 0.0);
    g.v = float3(0.0, 0.0, 1.0);
    g.slant = 0.0;
    UNITY_BRANCH
    if (facing.y < 0.985)
    {
        float2 fray = float2(AfterfallNoise(local.xz * 1.7 + local.y), AfterfallNoise(local.zx * 1.9 + 5.1 - local.y)) - 0.5;
        // Break up the change of projection at grain scale without a second set of layer samples.
        float grain = AfterfallNoise(local.xz * 20.0 + local.y * float2(13.0, -17.0)) - 0.5;
        float rise = facing.y + fray.x * 0.07 + grain * 0.05;
        if (rise < 0.924)
        {
            bool side = abs(facing.x) + fray.y * 0.3 + grain * 0.05 > abs(facing.z);
            float sgn = (side ? facing.x : facing.z) < 0.0 ? -1.0 : 1.0;
            bool upright = rise < 0.383;
            float3 run = side ? float3(1.0, 0.0, 0.0) : float3(0.0, 0.0, 1.0);
            g.u = side ? float3(0.0, 0.0, 1.0) : float3(1.0, 0.0, 0.0);
            g.v = upright ? float3(0.0, 1.0, 0.0) : run - float3(0.0, sgn, 0.0);
            g.at = float2(dot(local, g.u), dot(local, g.v));
            g.dx = float2(dot(dx, g.u), dot(dx, g.v));
            g.dy = float2(dot(dy, g.u), dot(dy, g.v));
            g.slant = upright ? 0.0 : 1.0;
            g.v *= upright ? 1.0 : 0.7071;
        }
    }
}

struct GroundLook
{
    float3 color;
    float smoothness, height, sealed;
    float2 slope;
};

GroundLook AfterfallGroundLayer(GroundPoint g, int layer)
{
    float4 shape = _AfterfallGroundShape[layer];
    float3 tone = _AfterfallGroundTone[layer].rgb;
    GroundLook look;
    look.sealed = shape.z;

    // The large copy lies turned by a quarter, 3.7 times as big and so blurred that it changes the tone, not the grain.
    float wide = max(round(shape.x * 0.27), 1.0) / GROUND_SIDE;
    float blur = log2(max(max(length(g.dplanX), length(g.dplanY)) * wide * 512.0, 1.0) + 10.0);
    float4 broad = SAMPLE_TEXTURE2D_ARRAY_LOD(_AfterfallGroundColor, sampler_AfterfallGroundColor, float2(g.plan.y, -g.plan.x) * wide, layer, blur);
    float3 vary = clamp(broad.rgb / max(tone, 0.004), 0.45, 1.9);
    vary = lerp(dot(vary, 0.3333), vary, 0.35);
    vary = lerp(1.0, vary, (0.8 - 0.45 * shape.z) * (1.0 - 0.6 * smoothstep(220.0, 700.0, g.away)));

    float grain = 1.0 - smoothstep(35.0, 130.0, g.away);
    look.color = tone;
    look.smoothness = broad.a;
    look.height = 0.5;
    look.slope = 0.0;
    UNITY_BRANCH
    if (grain > 0.0)
    {
        // Whole numbers of repeats across a tile on a slanted plane too: the pattern goes on over its edge.
        float2 fine = float2(shape.x, g.slant > 0.5 ? round(shape.x * 0.7071) : shape.x) / GROUND_SIDE;
        float4 grainy = SAMPLE_TEXTURE2D_ARRAY_GRAD(_AfterfallGroundColor, sampler_AfterfallGroundColor, g.at * fine, layer, g.dx * fine, g.dy * fine);
        float3 relief = SAMPLE_TEXTURE2D_ARRAY_GRAD(_AfterfallGroundRelief, sampler_AfterfallGroundColor, g.at * fine, layer, g.dx * fine, g.dy * fine).rgb;
        look.color = lerp(tone, grainy.rgb, grain);
        look.smoothness = lerp(look.smoothness, grainy.a, grain);
        look.height = lerp(0.5, relief.b, grain);
        look.slope = (relief.rg * 2.0 - 1.0) * (shape.y * grain);
    }
    look.color *= vary;
    return look;
}

// A layer seen from the side, for rock too steep to lie on the ground's plan.
#define SIDE(map, plane, scale) SAMPLE_TEXTURE2D_ARRAY_GRAD(map, sampler_AfterfallGroundColor, local.plane * (scale), GROUND_ROCK, dx.plane * (scale), dy.plane * (scale))
void AfterfallCliff(float3 local, float3 dx, float3 dy, float3 normalWS, float away, out float3 color, out float smoothness, out float3 slope)
{
    float fine = _AfterfallGroundShape[GROUND_ROCK].x / GROUND_SIDE;
    float2 blend = pow(abs(normalWS.xz), 4.0);
    blend /= blend.x + blend.y;
    float4 ca = SIDE(_AfterfallGroundColor, zy, fine), cb = SIDE(_AfterfallGroundColor, xy, fine);
    float3 wide = SIDE(_AfterfallGroundColor, zy, fine * 0.23).rgb * blend.x + SIDE(_AfterfallGroundColor, xy, fine * 0.23).rgb * blend.y;
    float2 na = SIDE(_AfterfallGroundRelief, zy, fine).rg * 2.0 - 1.0, nb = SIDE(_AfterfallGroundRelief, xy, fine).rg * 2.0 - 1.0;
    float4 rock = ca * blend.x + cb * blend.y;
    // Beds of stone, a little uneven, that run through the whole face.
    float bed = AfterfallNoise(float2(local.y * 0.55 + AfterfallNoise(local.xz * 0.05) * 3.0, 3.7));
    color = rock.rgb * clamp(wide / max(_AfterfallGroundTone[GROUND_ROCK].rgb, 0.004), 0.5, 1.7) * (0.8 + 0.4 * bed);
    smoothness = rock.a;
    slope = (float3(0.0, na.y, na.x) * blend.x + float3(nb.x, nb.y, 0.0) * blend.y) * _AfterfallGroundShape[GROUND_ROCK].y * (1.0 - smoothstep(60.0, 160.0, away));
}

// The ground at a point: colour, smoothness, how much the grain shades itself, how sealed it is, how much of it is a road and which way it faces.
void AfterfallGround(float2 uv, float3 positionWS, float3 facing, out half3 albedo, out half smoothness, out half occlusion, out half sealedness, out half road, out half3 normalWS)
{
    float2 at = uv * _WeightsGrid.x + _WeightsGrid.y;
    float4 a = SAMPLE_TEXTURE2D(_Weights0, sampler_Weights0, at), b = SAMPLE_TEXTURE2D(_Weights1, sampler_Weights0, at), c = SAMPLE_TEXTURE2D(_Weights2, sampler_Weights0, at);
    // The maps know squares of a metre, whose edges would be soft stains: noise tears them as roots and stones do, but never
    // the edge of anything sealed (asphalt, paving, paint).
    float hard = b.y + c.z + c.w;
    float torn = saturate(1.0 - hard * 12.0) * (1.0 - smoothstep(90.0, 160.0, distance(positionWS, _WorldSpaceCameraPos)));
    UNITY_BRANCH
    if (torn > 0.0)
    {
        float2 q = positionWS.xz + _AfterfallOrigin.xz;
        float2 fray = (float2(AfterfallNoise(q * 0.83), AfterfallNoise(q.yx * 0.83 + 17.3)) - 0.5) * 1.7 + (float2(AfterfallNoise(q * 3.1 + 4.7), AfterfallNoise(q.yx * 3.1 + 31.1)) - 0.5) * 0.7;
        float2 there = at + fray * (torn * _WeightsGrid.x / GROUND_SIDE);
        float4 ta = SAMPLE_TEXTURE2D_LOD(_Weights0, sampler_Weights0, there, 0.0);
        float4 tb = SAMPLE_TEXTURE2D_LOD(_Weights1, sampler_Weights0, there, 0.0);
        float4 tc = SAMPLE_TEXTURE2D_LOD(_Weights2, sampler_Weights0, there, 0.0);
        // Nor may the noise reach over such an edge and bring back a splinter of paving into the grass.
        float over = saturate((tb.y + tc.z + tc.w - hard) * 12.0);
        a = lerp(ta, a, over);
        b = lerp(tb, b, over);
        c = lerp(tc, c, over);
    }
    float w[12] = { a.x, a.y, a.z, a.w, b.x, b.y, b.z, b.w, c.x, c.y, c.z, c.w };

    // The strongest three, less the fourth: a layer comes in from nothing when it takes another's place.
    float3 top = 0.0;
    int3 id = 0;
    float rest = 0.0;
    [unroll]
    for (int i = 0; i < 12; i++)
    {
        float v = w[i];
        if (v > top.x)
        {
            rest = top.z;
            top = float3(v, top.xy);
            id = int3(i, id.xy);
        }
        else if (v > top.y)
        {
            rest = top.z;
            top = float3(top.x, v, top.y);
            id = int3(id.x, i, id.y);
        }
        else if (v > top.z)
        {
            rest = top.z;
            top.z = v;
            id.z = i;
        }
        else rest = max(rest, v);
    }
    top = max(top - rest, 0.0);
    top.x += 1e-3;
    top /= top.x + top.y + top.z;

    GroundPoint g;
    g.plan = uv * GROUND_SIDE;
    g.dplanX = ddx(g.plan);
    g.dplanY = ddy(g.plan);
    g.away = distance(positionWS, _WorldSpaceCameraPos);
    float3 local = float3(g.plan.x, positionWS.y, g.plan.y), dx = float3(g.dplanX.x, ddx(positionWS.y), g.dplanX.y), dy = float3(g.dplanY.x, ddy(positionWS.y), g.dplanY.y);
    // Before a rim the normals of the land already lean over it, on ground that is still level: that takes its layers from above
    // like the rest, or the rock of the wall would be drawn out over it. A rounded slope is left as it is.
    float3 across = cross(dy, dx);
    across *= (across.y < 0.0 ? -1.0 : 1.0) / max(length(across), 1e-12);
    float3 lie = normalize(lerp(facing, across, smoothstep(0.12, 0.26, across.y - facing.y)));
    AfterfallLie(local, dx, dy, lie, g);

    GroundLook looks[3];
    float3 share = 0.0;
    [unroll]
    for (int k = 0; k < 3; k++)
    {
        looks[k] = (GroundLook)0;
        UNITY_BRANCH
        if (top[k] > 0.004)
        {
            int layer = id[k] == GROUND_DIRT ? (int)_Earth : id[k];
            looks[k] = AfterfallGroundLayer(g, layer);
            // How high it stands here. What there is little of only shows where it is highest.
            share[k] = top[k] + (looks[k].height - 0.5) * 0.7 * _AfterfallGroundShape[layer].w * saturate(top[k] * 5.0);
        }
    }
    // Far off, where the grain is gone, the edges are soft again.
    float level = max(share.x, max(share.y, share.z)) - 0.22 - 0.4 * smoothstep(15.0, 110.0, g.away);
    share = max(share - level, 0.0) * saturate(top * 40.0);
    share /= max(share.x + share.y + share.z, 1e-4);

    float3 color = looks[0].color * share.x + looks[1].color * share.y + looks[2].color * share.z;
    float gloss = looks[0].smoothness * share.x + looks[1].smoothness * share.y + looks[2].smoothness * share.z;
    float height = looks[0].height * share.x + looks[1].height * share.y + looks[2].height * share.z;
    float sealed = looks[0].sealed * share.x + looks[1].sealed * share.y + looks[2].sealed * share.z;
    float2 slope = looks[0].slope * share.x + looks[1].slope * share.y + looks[2].slope * share.z;
    float3 lean = slope.x * g.u + slope.y * g.v;
    road = (half)dot(share, float3(id.x == GROUND_ASPHALT ? 1.0 : 0.0, id.y == GROUND_ASPHALT ? 1.0 : 0.0, id.z == GROUND_ASPHALT ? 1.0 : 0.0));

    float steep = smoothstep(0.8, 0.62, lie.y);
    UNITY_BRANCH
    if (steep > 0.0)
    {
        float3 cliff, turned;
        float cliffGloss;
        AfterfallCliff(local, dx, dy, lie, g.away, cliff, cliffGloss, turned);
        // The edge between them runs along the stones.
        float edge = saturate((steep * 1.6 - 0.3 + (0.5 - height) * 0.6));
        color = lerp(color, cliff, edge);
        gloss = lerp(gloss, cliffGloss, edge);
        lean = lerp(lean, turned, edge);
        sealed *= 1.0 - edge;
        road *= (half)(1.0 - edge);
    }

    // Broad tones: worn paving in patches of a few metres, open land drier and greener by the hundred metres.
    float2 p = positionWS.xz + _AfterfallOrigin.xz;
    float patches = AfterfallNoise(p * 0.045) - 0.5, spots = AfterfallNoise(p * 0.21 + 7.3) - 0.5, land = AfterfallNoise(p * 0.0061 + 3.1) - 0.5;
    color *= 1.0 + sealed * (patches * 0.18 + spots * 0.1) + (1.0 - sealed) * (patches * 0.26 + spots * 0.18 + land * float3(0.42, 0.26, 0.05));

    albedo = (half3)color;
    smoothness = (half)gloss;
    // The hollows between blades and stones see less of the sky.
    occlusion = (half)lerp(1.0, saturate(0.55 + height * 0.65), (1.0 - 0.6 * sealed) * (1.0 - smoothstep(20.0, 60.0, g.away)));
    sealedness = (half)sealed;
    normalWS = (half3)normalize(facing + lean);

    // Where the sea comes up the shore the sand is dark and shines, under the wash and after it.
    float above = positionWS.y - _AfterfallSurf.x;
    UNITY_BRANCH
    if (_AfterfallSurf.y > 0.0 && above > -0.3 && above < 0.9 && g.away < 500.0)
    {
        half3 wash = (half3)AfterfallWash(p, above);
        half gone = 1.0h - (half)smoothstep(250.0, 500.0, g.away);
        wash *= half3(1.0h, gone, gone);
        albedo *= lerp(1.0h, 0.52h, wash.x);
        smoothness = lerp(smoothness, 0.62h, wash.x);
        smoothness = lerp(smoothness, 0.93h, wash.y);
        normalWS = normalize(lerp(normalWS, (half3)facing, wash.y * 0.9h));
        albedo = lerp(albedo, half3(0.68h, 0.7h, 0.69h), wash.z * 0.75h);
        smoothness = lerp(smoothness, 0.3h, wash.z * 0.8h);
    }
}

// A dry road after dark. A headlight stands only a metre over it: in its beam the least slope would be bright or black, and the road
// would look like crumpled leather, its cracks as bright ridges and a spot of oil as a lit patch. What throws the light back there is
// grain far finer than a texel, and evenly (RoadAtNightTests). A wet road stays as AfterfallWetGround left it.
#define GROUND_NIGHT_LEVEL 0.8
#define GROUND_NIGHT_GLOSS 0.16 // and no spot of it is smoother than this
void AfterfallNightRoad(half3 facing, half road, inout half3 normalWS, inout half smoothness)
{
    half dark = road * (half)(saturate(_AfterfallCity.x * 2.0) * saturate(1.0 - _AfterfallWet * 4.0));
    normalWS = normalize(lerp(normalWS, facing, GROUND_NIGHT_LEVEL * dark));
    smoothness = lerp(smoothness, min(smoothness, GROUND_NIGHT_GLOSS), dark);
}

#endif
