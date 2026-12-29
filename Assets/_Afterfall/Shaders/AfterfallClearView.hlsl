#ifndef AFTERFALL_CLEAR_VIEW_INCLUDED
#define AFTERFALL_CLEAR_VIEW_INCLUDED

// Leaves and boughs give way to the camera that hangs behind the survivor (CameraRig.ClearView.cs): those right before it,
// and those in a cone from it to the survivor. Trunks stop the camera, crowns have no colliders. A spray goes or stays as one:
// asked for each pixel by itself it would be cut off along the edge of the cone, as if with scissors. So the corners are moved,
// in the vertex programs of the picture and of its depth alike, and no pixel is cut out. The shadows are left whole: a crown the
// camera looks through still shades the ground, and its light does not change with every step of the eye.
float4 _AfterfallClearView; // xyz: the middle of the survivor, w: how wide they stand in the picture, in metres (0: nothing gives way)

// All corners of what is not drawn meet in one point outside the picture.
#define AFTERFALL_OUTSIDE_CLIP float4(2.0, 2.0, 2.0, 1.0)

// Which of the leaves in the way go first: a number from 0 to 1 of a card's own, from something all its corners share. Cards
// of one bough are numbered on from its phase, so with the golden ratio they spread evenly.
float AfterfallClearViewTurn(float phase)
{
    return frac(phase * 0.618034);
}

// How much is left of a spray (1: all of it, 0: nothing), the same for all its corners. middleWS: its middle, reach: how far it
// reaches from there; a ring of a bough reaches half the way to the next one, or what lies between two would hide the survivor
// although neither ring does. turn: see above.
float AfterfallClearViewLeft(float3 middleWS, float reach, float turn)
{
    if (_AfterfallClearView.w <= 0.0) return 1.0;
    float3 to = middleWS - _WorldSpaceCameraPos, way = _AfterfallClearView.xyz - _WorldSpaceCameraPos;
    float away = max(0.01, length(way)), along = dot(to, way) / away;
    // Aside of the line of sight, measured where the survivor stands.
    float aside = max(0.0, length(to - way * (along / away)) - reach) * away / max(0.05, along) / _AfterfallClearView.w;
    float before = saturate((away - along + reach) * 2.0 - 0.4) * step(0.0, along);
    // Nearer than 1.3 m a single spray fills half the height of the picture: there none is left.
    float gone = max(saturate((2.2 + reach - length(to)) / 0.9), before * saturate(2.0 - aside));
    // While its turn comes a spray draws back into its foot, so that none is there in one frame and away in the next.
    const float soft = 0.15;
    return saturate(1.0 + (turn - gone * (1.0 + soft)) / soft);
}

// The same from what a mesh knows of a spray (TreeMesh.Feet, TreeMesh.Ways): its foot with half its length in w, and the way it
// grows. positionWS: a corner before the wind, which is drawn back towards the foot.
float AfterfallGiveWay(float4 foot, float3 way, float turn, inout float3 positionWS)
{
    float3 footWS = TransformObjectToWorld(foot.xyz), grows = mul((float3x3)GetObjectToWorldMatrix(), way * foot.w);
    float left = AfterfallClearViewLeft(footWS + grows, length(grows), turn);
    if (left < 1.0) positionWS = lerp(footWS, positionWS, left);
    return left;
}

#endif
