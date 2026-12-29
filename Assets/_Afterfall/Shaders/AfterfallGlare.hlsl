#ifndef AFTERFALL_GLARE_INCLUDED
#define AFTERFALL_GLARE_INCLUDED

// People in the beam of a lamp. One exposure cannot show the way ahead and a face three metres before the lamp, so the light on
// a body is taken as it is up to half of _AfterfallGlare, and beyond it ever more slowly: ten times the light is not twice as
// bright, but it is brighter, so that the near side of a body still stands out from the far one. Beyond twice _AfterfallGlare, two
// metres before a torch, it rises no more. Each colour of the light is eased for itself: a fire is all red, and measured by the
// blue of an overall it would pass for a weak light and burn the cloth out to cream. What somebody carries, the post of a lamp, a
// hand's breadth from its light (_HoldsLamp of Afterfall/Surface), and all of a vehicle but its glints are spared the same way.
// DayNightCycle sets it: low by night, out of reach by day. 0: no limit.
float _AfterfallGlare;

// light: what falls on a spot; around: the light of the sky or the room, which is no glare.
half3 AfterfallEased(half3 light, half3 around)
{
    half bears = (half)_AfterfallGlare;
    if (bears <= 0.0h) return light;
    light = min(light, 1000.0h);
    half soft = bears * 0.3h;
    half3 over = max(0.0h, light - bears * 0.5h - max(max(around.r, around.g), around.b));
    half3 held = light - over + min(soft * log(1.0h + over / soft), bears * 1.5h);
    // A lamp keeps some of its colour, though: beside a fire everything is a little red.
    half most = max(max(light.r, light.g), light.b);
    return lerp(held, light * (max(max(held.r, held.g), held.b) / max(0.001h, most)), 0.35h);
}

// lit: the body's shaded colour, without its own light; albedo: what it is shaded from; facing: how far the spot is turned to the
// eye. A light held back is held back on brow and cheek alike, and the face is a white disc. A torch and headlights shine the way
// one looks, so what turns away from the eye has less of them: it gets that back in the measure in which the light was held back.
half3 AfterfallGlare(half3 lit, half3 albedo, half3 around, half facing)
{
    half3 own = max(0.04h, albedo), light = min(lit / own, 1000.0h), held = AfterfallEased(light, around);
    half kept = max(max(held.r, held.g), held.b) / max(0.001h, max(max(light.r, light.g), light.b));
    return held * own * (1.0h - 0.9h * saturate(1.0h - kept) * (1.0h - saturate(facing)));
}

#endif
