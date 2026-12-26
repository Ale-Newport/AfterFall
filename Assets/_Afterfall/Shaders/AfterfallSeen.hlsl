// What a mirror on the ground, a pane or water shows of the world around it: the picture of the frame before, with its
// depth, followed along the reflected ray (AirLight.cs keeps it). Only what was in the picture can be found; the caller
// shows the sky or a wall for the rest. Off (and one comparison) where no picture is kept.
#ifndef AFTERFALL_SEEN_INCLUDED
#define AFTERFALL_SEEN_INCLUDED

TEXTURE2D(_AfterfallSeen); // colour; a: distance along the view, 0 for the sky
float4x4 _AfterfallSeenFrom;
float4 _AfterfallSeenSize; // xy: its size, z: 1 while it belongs to the frame before

// The place in the picture of a point of the world: uv and the distance along the view.
float3 AfterfallSeenAt(float3 positionWS)
{
    float4 clip = mul(_AfterfallSeenFrom, float4(positionWS, 1.0));
    return clip.w < 0.05 ? float3(-1.0, -1.0, 0.0) : float3(clip.xy / clip.w * 0.5 + 0.5, clip.w);
}

float AfterfallSeenDepth(float2 uv)
{
    float d = LOAD_TEXTURE2D(_AfterfallSeen, int2(uv * _AfterfallSeenSize.xy)).a;
    return d > 0.0 ? d : 60000.0;
}

// How far along the view a pixel of flat ground reaches: by so much the picture may be wrong, and a puddle would find itself in it.
float AfterfallSeenSlack(float away)
{
    return min(0.0015 * away * away, 2.0);
}

// rgb: the light from there, a: how surely the ray ends there. Steps wider and wider apart, then halved around the hit.
half4 AfterfallSeenAlong(float3 positionWS, float3 ray)
{
    if (_AfterfallSeenSize.z < 0.5) return half4(0.0h, 0.0h, 0.0h, 0.0h);
    float t = 0.25, before = 0.0, found = 0.0;
    for (int i = 0; i < 23; i++)
    {
        float3 at = AfterfallSeenAt(positionWS + ray * t);
        if (any(at.xy <= 0.0) || any(at.xy >= 1.0)) break;
        float behind = at.z - AfterfallSeenSlack(at.z) - AfterfallSeenDepth(at.xy);
        // Behind something by more than it can be thick: the ray passes at its back.
        if (behind > 0.0 && behind < 0.25 + (t - before) * 1.4)
        {
            found = t;
            break;
        }
        before = t;
        t *= 1.25;
    }
    if (found <= 0.0) return half4(0.0h, 0.0h, 0.0h, 0.0h);
    for (int k = 0; k < 4; k++)
    {
        float middle = 0.5 * (before + found);
        float3 at = AfterfallSeenAt(positionWS + ray * middle);
        if (at.z - AfterfallSeenSlack(at.z) > AfterfallSeenDepth(at.xy)) found = middle;
        else before = middle;
    }
    float3 hit = AfterfallSeenAt(positionWS + ray * found);
    float2 rim = min(hit.xy, 1.0 - hit.xy);
    // It is gone well before the edge of the picture, beyond which nothing is known.
    half sure = half(smoothstep(0.0, 0.16, rim.x) * smoothstep(0.0, 0.16, rim.y) * saturate((33.0 - found) * 0.1));
    // A gap it slipped through: the surface found is not where the ray is.
    sure *= half(saturate(2.0 - abs(hit.z - AfterfallSeenDepth(hit.xy)) / (0.12 + 0.03 * found + AfterfallSeenSlack(hit.z))));
    half3 colour = half3(SAMPLE_TEXTURE2D_LOD(_AfterfallSeen, sampler_LinearClamp, hit.xy, 0.0).rgb);
    return half4(min(colour, 24.0h), sure);
}

#endif
