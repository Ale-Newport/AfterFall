#ifndef AFTERFALL_DRAWN_INCLUDED
#define AFTERFALL_DRAWN_INCLUDED

// What the depth texture shows at a pixel, for whatever is laid over the solid world afterwards (blood, burnt ground).

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

// Where it is, and which way it faces: towards the eye. Of the two neighbours along each axis the one is taken that lies on
// the same surface: raw depth changes evenly over a plane, and leaps at the edge of a thing. A derivative takes the neighbour
// it is given, and drew a bright line round everything that stood before a stain.
float3 AfterfallDrawnFacing(float2 screen, out float3 seen)
{
    float2 pixel = rcp(GetScaledScreenParams().xy);
    float here = SampleSceneDepth(screen);
    seen = ComputeWorldSpacePosition(screen, here, UNITY_MATRIX_I_VP);
    float2 x = float2(pixel.x, 0.0), y = float2(0.0, pixel.y);
    float x0 = SampleSceneDepth(screen - x), x1 = SampleSceneDepth(screen + x), y0 = SampleSceneDepth(screen - y), y1 = SampleSceneDepth(screen + y);
    // Beyond the edge of the picture there is no neighbour.
    bool right = screen.x + pixel.x < 1.0 && (screen.x < pixel.x || abs(x1 - here) < abs(x0 - here));
    bool above = screen.y + pixel.y < 1.0 && (screen.y < pixel.y || abs(y1 - here) < abs(y0 - here));
    float3 across = (ComputeWorldSpacePosition(right ? screen + x : screen - x, right ? x1 : x0, UNITY_MATRIX_I_VP) - seen) * (right ? 1.0 : -1.0);
    float3 up = (ComputeWorldSpacePosition(above ? screen + y : screen - y, above ? y1 : y0, UNITY_MATRIX_I_VP) - seen) * (above ? 1.0 : -1.0);
    float3 facing = normalize(cross(across, up) + 1e-9);
    return dot(facing, GetWorldSpaceViewDir(seen)) < 0.0 ? -facing : facing;
}

#endif
