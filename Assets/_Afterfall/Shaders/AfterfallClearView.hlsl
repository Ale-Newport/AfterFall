#ifndef AFTERFALL_CLEAR_VIEW_INCLUDED
#define AFTERFALL_CLEAR_VIEW_INCLUDED

// Leaves and boughs give way to the camera that hangs behind the survivor (CameraRig.ClearView.cs): those right before it,
// and those in a cone from it to the survivor. Trunks stop the camera, crowns have no colliders. They keep their shadow.
float4 _AfterfallClearView; // xyz: the middle of the survivor, w: how wide they stand in the picture, in metres (0: nothing gives way)

// Which of the leaves in the way go first: a number from 0 to 1 of a card's own, from something all its corners share. Cards
// of one bough are numbered on from its phase, so with the golden ratio they spread evenly.
half AfterfallClearViewTurn(float phase)
{
    return half(frac(phase * 0.618034));
}

// Leaves out what stands in the way: the same in the picture and in its depth. Each spray goes along one clean line where its
// turn comes; pixels dropped here and there would lie before the picture like a net. By hidden (0 to 1) a part takes part in it.
void AfterfallClearView(float3 positionWS, half turn, half hidden)
{
    if (_AfterfallClearView.w <= 0.0) return;
    float3 to = positionWS - _WorldSpaceCameraPos, way = _AfterfallClearView.xyz - _WorldSpaceCameraPos;
    float reach = max(0.01, length(way)), along = dot(to, way) / reach;
    // Aside of the line of sight, measured where the survivor stands.
    float aside = length(to - way * (along / reach)) * reach / max(0.05, along) / _AfterfallClearView.w;
    half before = half(saturate((reach - along) * 2.0 - 0.4) * step(0.0, along));
    // Nearer than 1.3 m a single spray fills half the height of the picture: there none is left.
    half gone = max(half(saturate((2.2 - length(to)) / 0.9)), before * half(saturate(2.0 - aside)));
    clip(turn * 0.998h + 0.001h - gone * hidden);
}

#endif
