#ifndef AFTERFALL_CAR_INCLUDED
#define AFTERFALL_CAR_INCLUDED

// Every vehicle and every wreck is drawn with two materials: this file's surface for what hides what lies behind it,
// and its glass. What a spot is made of comes with the mesh (CarMesh.cs, the numbers of CarStuff and CarLight);
// the colour of the paint, wear, dirt, lamps and breakage come as 32 bits of the renderer (CarBits.cs), which the
// batcher takes without a material of its own.
#define _CLEARCOAT 1
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

CBUFFER_START(UnityPerMaterial)
float4 _BaseColor;
CBUFFER_END

float4 _AfterfallCarPaints[64]; // linear colour; w: how much metal is in it

#define CAR_PAINT 0
#define CAR_ENAMEL 1
#define CAR_PLASTIC 2
#define CAR_CHROME 3
#define CAR_RUBBER 4
#define CAR_STEEL 5
#define CAR_CLOTH 6
#define CAR_TRIM 7
#define CAR_UNDER 8
#define CAR_LENS 9
#define CAR_BOWL 10
#define CAR_DARKGLASS 11
#define CAR_DIAL 12
#define CAR_MIRROR 13
#define CAR_ALLOY 14
#define CAR_GLASS 15
#define CAR_LINE 16

#define CAR_BAR_LEFT 10
#define CAR_BAR_RIGHT 11
#define CAR_SIGN 12
#define CAR_WINDOW 13
#define CAR_SHARDS 14
#define CAR_SCREEN 15

// The renderer's bits (CarBits.cs).
#define CAR_LAMPS (1u << 17)
#define CAR_BRAKES (1u << 18)
#define CAR_TURN_LEFT (1u << 19)
#define CAR_TURN_RIGHT (1u << 20)
#define CAR_REVERSING (1u << 21)
#define CAR_BAR_LEFT_ON (1u << 22)
#define CAR_BAR_RIGHT_ON (1u << 31)
#define CAR_NO_WINDOW (1u << 29)
#define CAR_BURNT (1u << 30)

half4 CarPaint() { return half4(_AfterfallCarPaints[unity_RendererUserValue & 63u]); }
half CarWear() { return 1.0h - half((unity_RendererUserValue >> 6) & 15u) / 15.0h; }
half CarDirt() { return half((unity_RendererUserValue >> 10) & 7u) / 7.0h; }
float3 CarSeed()
{
    uint s = (unity_RendererUserValue >> 13) & 15u;
    return float3(s * 7.31, s * 3.17, s * 11.73);
}
uint CarScreen() { return (unity_RendererUserValue >> 27) & 3u; }
bool CarIs(uint bit) { return (unity_RendererUserValue & bit) != 0u; }

// Whether the lamp cluster at this corner of the car is smashed.
bool CarLampBroken(int light, float3 positionOS)
{
    if (light < 1 || light > 9) return false;
    uint corner = (positionOS.z > 0.0 ? 0u : 2u) + (positionOS.x > 0.0 ? 1u : 0u);
    return ((unity_RendererUserValue >> (23u + corner)) & 1u) != 0u;
}

// How brightly a lamp burns.
half CarLamp(int light)
{
    if (light <= 0) return 0.0h;
    if (light <= 2) return CarIs(CAR_LAMPS) ? 9.0h : 0.0h;
    if (light <= 4) return (CarIs(CAR_LAMPS) ? 1.6h : 0.0h) + (CarIs(CAR_BRAKES) ? 2.0h : 0.0h);
    if (light <= 6) return CarIs(CAR_BRAKES) ? 6.0h : 0.0h;
    if (light == 7) return CarIs(CAR_TURN_LEFT) ? 5.0h : 0.0h;
    if (light == 8) return CarIs(CAR_TURN_RIGHT) ? 5.0h : 0.0h;
    if (light == 9) return CarIs(CAR_REVERSING) ? 4.0h : 0.0h;
    if (light == CAR_BAR_LEFT) return CarIs(CAR_BAR_LEFT_ON) ? 14.0h : 0.0h;
    if (light == CAR_BAR_RIGHT) return CarIs(CAR_BAR_RIGHT_ON) ? 14.0h : 0.0h;
    return light == CAR_SIGN && CarIs(CAR_LAMPS) ? 1.6h : 0.0h;
}

float CarHash(int3 cell)
{
    uint3 q = uint3(cell) * uint3(1597334677u, 3812015801u, 2798796415u);
    uint n = (q.x ^ q.y ^ q.z) * 1597334677u;
    n ^= n >> 15;
    n *= 2246822519u;
    n ^= n >> 13;
    return float(n & 0xffffffu) * (1.0 / 16777215.0);
}

// Smooth noise in the vehicle's own space, 0..1.
float CarNoise(float3 p)
{
    float3 cell = floor(p), f = p - cell;
    f = f * f * (3.0 - 2.0 * f);
    int3 c = int3(cell);
    float4 low = float4(CarHash(c), CarHash(c + int3(1, 0, 0)), CarHash(c + int3(0, 1, 0)), CarHash(c + int3(1, 1, 0)));
    float4 high = float4(CarHash(c + int3(0, 0, 1)), CarHash(c + int3(1, 0, 1)), CarHash(c + int3(0, 1, 1)), CarHash(c + int3(1, 1, 1)));
    float4 both = lerp(low, high, f.z);
    float2 row = lerp(both.xz, both.yw, f.x);
    return lerp(row.x, row.y, f.y);
}

// The same with its lattice turned and bent: square to the panels its cells would show as blocks.
float CarCloud(float3 p)
{
    float3 q = float3(dot(p, float3(0.36, 0.48, -0.8)), dot(p, float3(-0.8, 0.6, 0.0)), dot(p, float3(0.48, 0.64, 0.6)));
    return CarNoise(q + 0.35 * sin(q.yzx * 2.3 + 1.7 * sin(q.zxy * 1.1)));
}

struct CarAttributes
{
    float3 positionOS : POSITION;
    float4 normalOS : NORMAL; // w: how soon the spot rusts, negative where it has a roof
    half4 color : COLOR;      // the square root of the linear colour; a: how open the spot lies
    half4 kind : TEXCOORD0;   // stuff, light, figure, how bare a blow left it
};

int CarStuff(half4 kind) { return (int)(kind.x * 255.0h + 0.5h); }
int CarLight(half4 kind) { return (int)(kind.y * 255.0h + 0.5h); }

// A shut line is a ribbon without width in the mesh: its colour is the way across it, its figure half the width of the gap
// (in fiftieths of a metre). Where the gap is finer than a pixel the ribbon gets the width of one, and what is returned is
// how much of it the gap would cover; nearer by, where the gap shows by itself, it stays folded.
float CarLine(CarAttributes input, inout float3 positionOS, inout float3 positionWS)
{
    float3 across = input.color.rgb * 2.0 - 1.0, way = TransformObjectToWorldDir(across, false), see = GetWorldSpaceNormalizeViewDir(positionWS);
    float gap = input.kind.z * 0.02, depth = max(0.01, -TransformWorldToView(positionWS).z);
    float pixel = 2.0 * (unity_OrthoParams.w > 0.5 ? 1.0 : depth) / (abs(UNITY_MATRIX_P._m11) * _ScaledScreenParams.y);
    float wide = 0.6 * pixel / max(0.3, length(way - see * dot(way, see)));
    if (wide <= gap) return 0.0;
    positionOS += across * wide;
    // Before the panels, which are a little rounder than a ribbon.
    positionWS += way * wide + see * (0.003 + 0.3 * pixel);
    return gap / wide;
}

#define CAR_NOWHERE float4(2.0, 2.0, 2.0, 1.0)

#endif
