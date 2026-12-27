#ifndef AFTERFALL_GLARE_INCLUDED
#define AFTERFALL_GLARE_INCLUDED

// People in the beam of a lamp. One exposure cannot show the way ahead and a face three metres before the lamp, so the light on
// a body is taken as it is up to _AfterfallGlare and beyond it less and less, never more than 1.6 times as much. The colours of
// skin and clothes keep their proportions. The post of a lamp, a hand's breadth from its light, is spared the same way
// (_HoldsLamp of Afterfall/Surface). DayNightCycle sets it: low by night, out of reach by day. 0: no limit.
float _AfterfallGlare;

// lit: the body's shaded colour; albedo: what it is shaded from; around: the light of the sky or the room, which is no glare.
half3 AfterfallGlare(half3 lit, half3 albedo, half3 around)
{
    half bears = (half)_AfterfallGlare;
    if (bears <= 0.0h) return lit;
    half light = max(max(lit.r, lit.g), lit.b) / max(0.04h, max(max(albedo.r, albedo.g), albedo.b));
    half from = bears + max(max(around.r, around.g), around.b);
    half over = max(0.0h, light - from);
    return lit * ((from + over / (1.0h + over / (bears * 0.6h))) / (from + over));
}

#endif
