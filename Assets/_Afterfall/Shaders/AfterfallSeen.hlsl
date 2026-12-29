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

// Where the ray ends in the picture: uv and the distance along the view. found: how far along the ray, 0 if nowhere. Steps wider and
// wider apart, then halved around the hit. A step can lead from before the picture to far behind something that stands nearer to the
// eye, as beside a parked car: the ground may lie between, and is looked for there before the ray is given up to pass at its back.
float3 AfterfallSeenHit(float3 positionWS, float3 ray, out float found)
{
    found = 0.0;
    if (_AfterfallSeenSize.z < 0.5) return float3(0.0, 0.0, 0.0);
    float t = 0.25, before = 0.0;
    bool open = true;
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
        if (behind > 0.0 && open)
        {
            float front = before, back = t;
            for (int n = 0; n < 4 && found <= 0.0; n++)
            {
                float between = 0.5 * (front + back);
                float3 there = AfterfallSeenAt(positionWS + ray * between);
                float past = there.z - AfterfallSeenSlack(there.z) - AfterfallSeenDepth(there.xy);
                if (past <= 0.0) front = between;
                else if (past < 0.25 + (between - front) * 1.4) found = between;
                else back = between;
            }
            if (found > 0.0)
            {
                before = front;
                break;
            }
        }
        open = behind <= 0.0;
        before = t;
        t *= 1.25;
    }
    if (found <= 0.0) return float3(0.0, 0.0, 0.0);
    for (int k = 0; k < 4; k++)
    {
        float middle = 0.5 * (before + found);
        float3 at = AfterfallSeenAt(positionWS + ray * middle);
        if (at.z - AfterfallSeenSlack(at.z) > AfterfallSeenDepth(at.xy)) found = middle;
        else before = middle;
    }
    return AfterfallSeenAt(positionWS + ray * found);
}

// The mirror fades well before the edge of the picture, beyond which nothing is known, and with the distance.
half AfterfallSeenKnown(float3 hit, float found)
{
    float2 rim = min(hit.xy, 1.0 - hit.xy);
    return half(smoothstep(0.0, 0.16, rim.x) * smoothstep(0.0, 0.16, rim.y) * saturate((33.0 - found) * 0.1));
}

// rgb: the light from there, a: how surely the ray ends there.
half4 AfterfallSeenAlong(float3 positionWS, float3 ray)
{
    float found;
    float3 hit = AfterfallSeenHit(positionWS, ray, found);
    if (found <= 0.0) return half4(0.0h, 0.0h, 0.0h, 0.0h);
    // A gap it slipped through: the surface found is not where the ray is.
    half sure = AfterfallSeenKnown(hit, found) * half(saturate(2.0 - abs(hit.z - AfterfallSeenDepth(hit.xy)) / (0.12 + 0.03 * found + AfterfallSeenSlack(hit.z))));
    half3 colour = half3(SAMPLE_TEXTURE2D_LOD(_AfterfallSeen, sampler_LinearClamp, hit.xy, 0.0).rgb);
    return half4(min(colour, 24.0h), sure);
}

// The same for a coat of paint, which is not quite as smooth and curves away: thirteen places around the end of the ray together, on a
// spiral, so that they pass the outline of a leaf one by one: with fewer the mirror gets thinner in steps one can count. Where only
// some of them show what stands there, at the outline of a tree and among its leaves, the mirror is thin, and gone where half of them miss:
// a ray that ends nowhere shows the sky beside it without an edge. spread: 1 for paint, less for what is flatter. most: nothing there
// counts for more than this, or the few places that meet a burning letter would stand side by side as so many copies of it. blended:
// between the pixels of the picture, for what bends it so much that one could count them; only the colour, as half of two distances is none.
half4 AfterfallSeenSoftly(float3 positionWS, float3 ray, float spread, half most, bool blended)
{
    float found;
    float3 hit = AfterfallSeenHit(positionWS, ray, found);
    if (found <= 0.0) return half4(0.0h, 0.0h, 0.0h, 0.0h);
    float4 sum = 0.0;
    float2 wide = float2(_AfterfallSeenSize.y / _AfterfallSeenSize.x, 1.0) * (0.03 * spread * saturate(0.25 + found * 0.15));
    float deep = 0.4 + 0.2 * found + AfterfallSeenSlack(hit.z);
    // The road runs away from the eye: from one place to the next its distance changes by so much, the more the flatter one looks at it.
    float below = _WorldSpaceCameraPos.y - positionWS.y - ray.y * found, slope = below > 0.2 ? hit.z / (0.5 * abs(UNITY_MATRIX_P._m11) * below) : 0.0;
    for (int i = 0; i < 13; i++)
    {
        float2 way;
        sincos(i * 2.399963, way.y, way.x);
        way *= wide * sqrt(i / 12.0);
        float2 at = clamp(hit.xy + way, 0.0, 0.9999);
        float4 there = LOAD_TEXTURE2D(_AfterfallSeen, int2(at * _AfterfallSeenSize.xy));
        if (blended) there.rgb = SAMPLE_TEXTURE2D_LOD(_AfterfallSeen, sampler_LinearClamp, at, 0.0).rgb;
        float runs = min(abs(way.y) * slope, 0.5);
        float same = there.a > 0.0 ? saturate(2.0 - abs(hit.z - there.a) / (deep + hit.z * runs / (1.0 - runs))) : 0.0;
        sum += float4(min(there.rgb, most) * same, same);
    }
    return half4(half3(sum.rgb / max(sum.a, 1e-3)), AfterfallSeenKnown(hit, found) * half(smoothstep(0.5, 1.0, sum.a / 13.0)));
}

half4 AfterfallSeenSoftly(float3 positionWS, float3 ray, float spread)
{
    return AfterfallSeenSoftly(positionWS, ray, spread, 8.0h, false);
}

// What is behind an upright rod finer than a pixel: the picture four pixels to its left (side -1) or to its right (1), before the air was
// laid over it. a: 0 where nothing is known of it, or something nearer stands there. far: how many times as far away it is, 0 for the sky.
half4 AfterfallSeenBeside(float3 positionWS, float side, out float far)
{
    far = 1.0;
    if (_AfterfallSeenSize.z < 0.5) return half4(0.0h, 0.0h, 0.0h, 0.0h);
    float3 at = AfterfallSeenAt(positionWS);
    float2 uv = at.xy + float2(side * 2.0 / _AfterfallSeenSize.x, 0.0);
    float away = AfterfallSeenDepth(uv);
    if (any(uv <= 0.0) || any(uv >= 1.0) || away < at.z - 0.3) return half4(0.0h, 0.0h, 0.0h, 0.0h);
    far = away < 50000.0 ? max(away / at.z, 1.0) : 0.0;
    return half4(half3(min(SAMPLE_TEXTURE2D_LOD(_AfterfallSeen, sampler_LinearClamp, uv, 0.0).rgb, 24.0)), 1.0h);
}

#endif
