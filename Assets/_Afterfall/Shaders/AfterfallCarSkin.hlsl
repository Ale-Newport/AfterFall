#ifndef AFTERFALL_CAR_SKIN_INCLUDED
#define AFTERFALL_CAR_SKIN_INCLUDED

// What a spot of a vehicle looks like: its stuff, then what years, weather, blows and fire did to it.
// Include after AfterfallCarLight.hlsl.

#define CAR_BOARD half3(0.62h, 0.63h, 0.6h) // a number plate (CarForge.Board)

struct CarSpot
{
    float3 at;      // in the car's frame
    half3 normal;   // in the car's frame
    half3 colour;
    half rust, figure, bare;
    half roofed;    // 1 where no rain falls
    int stuff, light;
    float grain;    // metres one pixel covers there
    float away;     // metres from the eye
};

struct CarSkin
{
    half3 albedo, normal, emission;
    half metallic, smoothness, coat, coatSmoothness;
};

half3 CarRust(float3 at, half fine, half middle)
{
    // Dark scale, brown over it, and orange only as a dust on that.
    half3 c = lerp(half3(0.03h, 0.016h, 0.011h), half3(0.105h, 0.044h, 0.021h), smoothstep(0.3h, 0.7h, fine));
    return lerp(c, half3(0.2h, 0.085h, 0.033h), smoothstep(0.56h, 0.86h, fine * 0.65h + middle * 0.35h) * 0.75h);
}

// Burnt out: rust in fine scales, soot rising from the windows, pale ash on top, blistered paint low down. One burnt redder,
// another to a grey scale.
CarSkin CarRuin(CarSpot s)
{
    float3 p = s.at, seed = CarSeed();
    half a = half(CarCloud(p * 2.6 + seed)), b = half(CarCloud(p * 9.0 + seed + 31.0)), c = half(CarCloud(p * 27.0 + 7.0)), d = half(lerp(CarCloud(p * 95.0), 0.5, saturate(s.grain * 60.0)));
    UNITY_BRANCH
    if (s.grain < 0.004) d = lerp(d, half(CarCloud(p * 260.0)), 0.45h * half(saturate(2.0 - s.grain * 500.0)));
    half streak = half(CarNoise(float3(p.x * 19.0, p.y * 1.1, p.z * 19.0) + seed)), top = max(0.0h, s.normal.y), speck = c * 0.5h + d * 0.5h;
    CarSkin k = (CarSkin)0;
    k.albedo = lerp(half3(0.04h, 0.02h, 0.0135h), half3(0.13h, 0.054h, 0.025h), smoothstep(0.34h, 0.66h, a * 0.16h + b * 0.22h + c * 0.3h + d * 0.24h + streak * 0.08h));
    k.albedo = lerp(k.albedo, half3(0.19h, 0.09h, 0.042h), smoothstep(0.56h, 0.78h, speck) * 0.5h);
    half scale = half(CarHash(int3((int)seed.x, 3, 5))) * (0.55h + 0.45h * smoothstep(0.4h, 0.6h, a));
    k.albedo = lerp(k.albedo, dot(k.albedo, half3(0.3h, 0.59h, 0.11h)) * half3(1.12h, 1.0h, 0.9h) + 0.012h, scale);
    half ash = top * smoothstep(0.3h, 0.62h, a * 0.45h + b * 0.25h + c * 0.3h);
    k.albedo = lerp(k.albedo, half3(0.2h, 0.193h, 0.183h) * (0.62h + 0.76h * speck), ash * 0.72h);
    half soot = smoothstep(0.72h, 1.12h, half(p.y) + (a - 0.5h) * 0.55h + (c - 0.5h) * 0.16h) * (1.0h - top * 0.75h) * (0.8h + 0.2h * smoothstep(0.3h, 0.6h, streak));
    k.albedo = lerp(k.albedo, half3(0.014h, 0.013h, 0.0125h), min(0.9h, soot * 0.86h + (s.stuff == CAR_UNDER ? 0.7h : 0.0h)));
    if (s.stuff == CAR_PAINT)
    {
        half stays = a * 0.42h + b * 0.26h + c * 0.18h + d * 0.14h + (0.55h - half(p.y)) * 0.3h, left = smoothstep(0.62h, 0.655h, stays);
        k.albedo = lerp(k.albedo, half3(0.03h, 0.024h, 0.02h), smoothstep(0.585h, 0.62h, stays) * (1.0h - left) * 0.6h);
        k.albedo = lerp(k.albedo, CarPaint().rgb * 0.3h + 0.025h, left * (0.55h + 0.4h * d));
    }
    k.smoothness = 0.12h + 0.16h * smoothstep(0.5h, 0.8h, c);
    k.normal = normalize(s.normal + (half3(b, c, d) - 0.5h) * 0.5h * half(saturate(1.5 - s.away / 14.0)));
    return k;
}

CarSkin CarStuffs(CarSpot s)
{
    CarSkin k = (CarSkin)0;
    k.albedo = s.colour;
    k.normal = s.normal;
    k.smoothness = 0.3h;
    k.coatSmoothness = 0.95h;
    half near = half(saturate(1.4 - s.grain * 900.0)); // patterns of a millimetre or two
    switch (s.stuff)
    {
        case CAR_PAINT:
        {
            half4 paint = CarPaint();
            k.albedo *= paint.rgb;
            k.metallic = paint.w * 0.55h;
            k.smoothness = 0.42h + 0.16h * paint.w;
            // The flakes in it glint one by one, close by.
            if (paint.w > 0.05h && near > 0.0h)
            {
                int3 flake = int3(floor(s.at * 900.0));
                half3 turn = half3(CarHash(flake), CarHash(flake + 71), CarHash(flake + 139)) - 0.5h;
                k.normal = normalize(k.normal + turn * (0.22h * near * paint.w));
            }
            k.coat = 1.0h;
            break;
        }
        case CAR_ENAMEL:
            // The chequered band of a taxi.
            if (s.figure > 0.5h)
            {
                float2 cell = float2(s.at.z, s.at.y - 0.02) / 0.05;
                float2 wave = abs(frac(cell * 0.5) - 0.5) * 4.0 - 1.0;
                float2 side = clamp(wave / max(0.02, s.grain * 40.0), -1.0, 1.0);
                k.albedo = lerp(half3(0.014h, 0.014h, 0.015h), k.albedo, half(0.5 + 0.5 * side.x * side.y));
            }
            // The print on a number plate, whose strokes are so wide (CarForge.Broadest): finer than a pixel they would break up, and pale into the board.
            else if (s.figure > 0.01h) k.albedo = lerp(k.albedo, CAR_BOARD, 0.85h * half(smoothstep(0.7, 1.8, s.grain / (s.figure * 0.04))));
            k.smoothness = 0.5h;
            k.coat = 1.0h;
            break;
        case CAR_PLASTIC:
        {
            half grain = half(CarNoise(s.at * 480.0));
            k.normal = normalize(k.normal + (half3(grain, half(CarNoise(s.at.zxy * 480.0 + 9.0)), grain) - 0.5h) * (0.16h * near));
            k.smoothness = 0.42h;
            break;
        }
        case CAR_CHROME:
            k.metallic = 1.0h;
            k.smoothness = 0.93h;
            break;
        case CAR_MIRROR:
            k.metallic = 1.0h;
            k.smoothness = 0.985h;
            break;
        case CAR_RUBBER:
            k.smoothness = 0.24h;
            break;
        case CAR_STEEL:
            k.metallic = 0.45h;
            k.smoothness = 0.42h;
            break;
        case CAR_ALLOY:
            k.metallic = s.figure > 0.5h ? 0.25h : 0.8h;
            k.smoothness = 0.62h;
            k.coat = 0.45h;
            k.coatSmoothness = 0.8h;
            break;
        case CAR_CLOTH:
        {
            // Woven seats, or the loops of a carpet.
            float3 w = s.at * (s.figure > 0.5h ? 330.0 : 700.0);
            half thread = s.figure > 0.5h ? half(CarNoise(w)) : half(0.5 + 0.25 * (sin(w.x + w.z) + sin(w.y * 1.1 - w.x * 0.4)));
            k.albedo *= lerp(1.0h, 0.7h + 0.6h * thread, near);
            k.smoothness = 0.08h;
            break;
        }
        case CAR_TRIM:
        {
            half pores = half(CarNoise(s.at * 620.0));
            k.normal = normalize(k.normal + (half3(pores, half(CarNoise(s.at.yzx * 620.0 + 5.0)), pores) - 0.5h) * (0.2h * near));
            k.smoothness = 0.34h;
            break;
        }
        case CAR_UNDER:
            k.smoothness = 0.16h;
            break;
        case CAR_LENS:
        {
            // Ribs moulded into the inside of the cover.
            half ribs = half(sin(s.at.x * 720.0) * saturate(1.3 - s.grain * 420.0));
            k.normal = normalize(k.normal + half3(ribs * 0.3h, 0.0h, 0.0h));
            if (s.figure > 0.05h)
            {
                // A box with a bowl in it, seen through rows of small prisms: dark at head and foot, bright before the bowl.
                half up = (s.figure - 0.1h) / 0.9h, off = up * 2.0h - 1.0h;
                half fine = half(saturate(1.5 - s.grain * 170.0));
                float2 prism = abs(frac(float2(s.at.x + s.at.z, s.at.y) * 95.0) - 0.5) * 2.0;
                half facet = half(prism.x * 0.5 + prism.y * 0.5);
                half joint = half(smoothstep(0.03 + s.grain * 9.0, 0.0, abs(abs(off) - 0.36)));
                k.albedo *= lerp(1.35h, 0.3h, off * off) * lerp(1.0h, 0.55h + 0.9h * facet, fine) * (1.0h - 0.45h * joint);
                k.normal = normalize(k.normal + half3(0.0h, off * 0.25h, 0.0h));
            }
            k.smoothness = 0.6h;
            k.coat = 1.0h;
            k.coatSmoothness = 0.93h;
            break;
        }
        case CAR_BOWL:
            k.metallic = 0.95h;
            k.smoothness = 0.82h;
            break;
        case CAR_DARKGLASS:
        case CAR_GLASS:
            k.smoothness = 0.9h;
            k.coat = 1.0h;
            k.coatSmoothness = 0.97h;
            break;
        case CAR_DIAL:
            k.smoothness = 0.3h;
            k.emission = k.albedo * (CarIs(CAR_LAMPS) ? 0.9h : 0.03h);
            break;
    }
    half lamp = CarLamp(s.light);
    if (CarLampBroken(s.light, s.at))
    {
        // Jagged pieces of the cover round a dark hole.
        half left = half(CarNoise(s.at * 46.0) * 0.7 + CarNoise(s.at * 120.0) * 0.3);
        half gone = smoothstep(0.62h, 0.58h, left);
        k.albedo = lerp(k.albedo * 0.6h, half3(0.012h, 0.012h, 0.012h), gone);
        k.coat *= 1.0h - gone;
        k.metallic *= 1.0h - gone;
        k.smoothness = lerp(k.smoothness, 0.1h, gone);
        k.normal = normalize(k.normal + (half3(left, half(CarNoise(s.at * 60.0 + 9.0)), 0.5h) - 0.5h) * 0.9h);
    }
    else if (lamp > 0.0h)
    {
        half3 burn = s.stuff == CAR_BOWL ? half3(1.0h, 0.9h, 0.7h) : k.albedo * half3(2.0h, 1.8h, 1.6h);
        k.emission += burn * lamp;
    }
    return k;
}

// Years outdoors: dull lacquer, stone chips, scratches, rust from the seams, and what the road throws up.
void CarAge(CarSpot s, inout CarSkin k)
{
    half wear = CarWear(), dirt = CarDirt();
    bool painted = s.stuff == CAR_PAINT || s.stuff == CAR_ENAMEL;
    // A number plate is of aluminium: under its paint nothing rusts. (What stands under a roof comes with 0.02 at the least.)
    bool plate = s.stuff == CAR_ENAMEL && s.rust < 0.03h;
    bool metal = (painted && !plate) || s.stuff == CAR_CHROME || s.stuff == CAR_STEEL;
    bool cabin = s.stuff == CAR_CLOTH || s.stuff == CAR_TRIM || s.stuff == CAR_DIAL || s.stuff == CAR_MIRROR;
    float3 seed = CarSeed();
    half broad = half(CarCloud(s.at * 3.1 + seed)), middle = half(CarCloud(s.at * 11.0 + seed)), fine = 0.5h;
    UNITY_BRANCH
    if (s.grain < 0.02) fine = half(lerp(CarCloud(s.at * 43.0 + seed), 0.5, saturate(s.grain * 60.0 - 0.2)));
    UNITY_BRANCH
    if (s.grain < 0.004 && metal && wear + s.bare > 0.05h)
    {
        // Rust eats ragged edges.
        half ragged = half(CarCloud(s.at * 103.0 + seed) * 0.29 + CarCloud(s.at * 251.0 + seed) * 0.15);
        fine = lerp(fine, saturate(0.5h + 1.45h * (fine * 0.56h + ragged - 0.5h)), half(saturate(2.0 - s.grain * 500.0)));
    }

    UNITY_BRANCH
    if (painted && wear > 0.02h)
    {
        // The sun eats the lacquer from above: chalky patches with no shine left.
        half chalk = saturate((wear - 0.3h) * 1.7h) * saturate(s.normal.y * 1.5h - 0.15h) * smoothstep(0.36h, 0.6h, broad * 0.75h + fine * 0.25h);
        half grey = dot(k.albedo, half3(0.3h, 0.59h, 0.11h));
        k.albedo = lerp(k.albedo, lerp(k.albedo, half3(grey, grey, grey), 0.45h) * 0.82h + 0.05h, chalk);
        k.coat *= 1.0h - 0.85h * chalk;
        k.metallic *= 1.0h - chalk;
        k.coatSmoothness -= 0.16h * wear;
        UNITY_BRANCH
        if (s.grain < 0.004)
        {
            half close = half(saturate(2.0 - s.grain * 650.0));
            float2 at;
            half3 right, up;
            CarPlane(s.at, s.normal, at, right, up);
            // Stones hit the nose and the front edge of the bonnet, and the sills behind the wheels.
            half struck = saturate(s.normal.z * 1.4h) + 0.35h * saturate(s.normal.y) * half(saturate(s.at.z - 1.0)) + 0.4h * half(saturate((0.42 - s.at.y) * 6.0));
            float2 g = at * 58.0;
            int2 cell = int2(floor(g));
            float2 d = frac(g) - 0.5 - 0.5 * (float2(CarHash(int3(cell, 3)), CarHash(int3(cell, 4))) - 0.5);
            half size = 0.05h + 0.13h * half(CarHash(int3(cell, 6)));
            half chip = step(half(CarHash(int3(cell, 5))), plate ? 0.0h : struck * wear * 0.6h) * half(smoothstep(size, size * 0.6, length(d))) * close;
            half3 under = lerp(half3(0.42h, 0.42h, 0.4h), CarRust(s.at, fine, middle), smoothstep(0.35h, 0.6h, wear));
            k.albedo = lerp(k.albedo, under, chip);
            k.coat *= 1.0h - chip;
            // Long thin scratches along the sides.
            half scratch = smoothstep(0.93h, 0.97h, half(CarNoise(float3(at.x * 1.7 + seed.x, at.y * 190.0, 3.0)))) * smoothstep(0.35h, 0.7h, middle) * wear * close * saturate(1.0h - abs(s.normal.y));
            k.albedo = lerp(k.albedo, k.albedo * 0.7h + 0.13h, scratch * 0.8h);
            k.coat *= 1.0h - 0.6h * scratch;
        }
    }

    // A blow scrapes: fine scratches all round, dull lacquer, and in the middle bare steel, which rusts on a neglected body.
    UNITY_BRANCH
    if (s.bare > 0.02h && metal)
    {
        float along = dot(s.at, float3(0.1, 1.0, 0.13));
        half drawn = half(CarNoise(float3(s.at.x * 3.0, along * 150.0, s.at.z * 3.2) + seed) * 0.6 + CarNoise(float3(s.at.x * 7.0, along * 420.0, s.at.z * 8.0) + seed) * 0.4);
        drawn = lerp(drawn, 0.5h, half(saturate(s.grain * 400.0 - 0.5)));
        half rubbed = smoothstep(0.1h, 0.5h, s.bare + (middle - 0.5h) * 0.3h);
        half torn = s.bare + (middle - 0.5h) * 0.6h + (fine - 0.5h) * 0.2h + (drawn - 0.5h) * 0.18h;
        half off = smoothstep(0.68h, 0.72h, torn);
        half primer = max(smoothstep(0.58h, 0.72h, drawn + (s.bare - 0.45h) * 0.35h) * rubbed * 0.75h, smoothstep(0.58h, 0.68h, torn) * smoothstep(0.45h, 0.6h, half(CarCloud(s.at * 6.3 + seed + 5.0)))) * (1.0h - off);
        k.albedo = lerp(k.albedo, k.albedo * 0.8h + 0.03h, rubbed * 0.6h);
        k.albedo = lerp(k.albedo, half3(0.1h, 0.1h, 0.095h), primer * 0.8h);
        half rusted = smoothstep(0.42h, 0.72h, wear * 0.75h + fine * 0.35h);
        k.albedo = lerp(k.albedo, lerp(half3(0.2h, 0.196h, 0.19h) * (0.72h + 0.56h * drawn), CarRust(s.at, fine, middle), rusted), off);
        k.metallic = lerp(k.metallic, 0.6h * (1.0h - rusted), off);
        k.smoothness = lerp(k.smoothness, 0.42h - 0.28h * rusted, max(off, primer));
        k.coat *= (1.0h - 0.35h * rubbed) * (1.0h - max(off, primer));
        k.coatSmoothness -= 0.12h * rubbed;
    }

    UNITY_BRANCH
    if (metal && wear > 0.05h)
    {
        half field = broad * 0.42h + middle * 0.26h + fine * 0.32h;
        half from = 1.0h - 0.4h * wear - 0.34h * saturate(s.rust) * wear;
        half rust = smoothstep(from, from + 0.022h, field);
        half blister = smoothstep(from - 0.045h, from, field) * (1.0h - rust);
        k.albedo = lerp(k.albedo, k.albedo * half3(0.8h, 0.66h, 0.55h) + half3(0.012h, 0.005h, 0.002h), blister * 0.8h);
        k.normal = normalize(k.normal + (half3(middle, fine, broad) - 0.5h) * (blister + rust * 0.7h) * half(saturate(1.5 - s.away / 12.0)));
        k.albedo = lerp(k.albedo, CarRust(s.at, fine, middle), rust);
        // Brown runs below it.
        half runs = smoothstep(0.55h, 0.8h, half(CarNoise(float3(s.at.x * 27.0, s.at.y * 1.5, s.at.z * 27.0) + seed))) * saturate(1.0h - abs(s.normal.y) * 1.6h) * smoothstep(0.35h, 0.9h, wear) * smoothstep(from - 0.2h, from, field);
        k.albedo = lerp(k.albedo, k.albedo * half3(0.62h, 0.42h, 0.3h), runs * 0.7h);
        k.coat *= (1.0h - rust) * (1.0h - 0.6h * blister);
        k.smoothness = lerp(k.smoothness, 0.14h, rust);
        k.metallic *= 1.0h - rust;
    }
    if (s.stuff == CAR_PLASTIC)
    {
        // Black plastic goes grey in the sun.
        half pale = saturate(wear * 1.2h) * saturate(0.55h + 0.45h * s.normal.y) * (0.6h + 0.4h * middle);
        k.albedo = lerp(k.albedo, half3(0.1h, 0.1h, 0.1h), pale * 0.75h);
        k.smoothness -= 0.16h * pale;
    }

    UNITY_BRANCH
    if (dirt > 0.02h && !cabin)
    {
        half low = smoothstep(0.95h, 0.18h, half(s.at.y) + (broad - 0.5h) * 0.6h);
        half top = saturate(s.normal.y) * (0.16h + 0.42h * broad) * (1.0h - 0.8h * half(_AfterfallWet));
        half cover = dirt * saturate(low * low * (0.5h + 0.9h * middle) + top + 0.05h) * (0.75h + 0.5h * fine);
        half3 mud = lerp(half3(0.17h, 0.142h, 0.108h), half3(0.105h, 0.082h, 0.058h), low * 0.7h);
        if (s.stuff == CAR_LENS || s.stuff == CAR_BOWL) cover *= 0.35h;
        k.albedo = lerp(k.albedo, mud, min(0.88h, cover));
        k.emission *= 1.0h - 0.5h * cover;
        k.coat *= 1.0h - min(0.95h, cover * 1.25h);
        k.metallic *= 1.0h - cover;
        k.smoothness = lerp(k.smoothness, 0.1h, cover);
        k.normal = normalize(lerp(k.normal, s.normal, cover * 0.6h));
    }
}

// Rain: a film that levels everything it lies on, and beads on what is polished.
void CarRain(CarSpot s, float3 positionWS, half3 face, inout CarSkin k)
{
    UNITY_BRANCH
    if (_AfterfallWet > 0.002 && face.y > -0.35h && s.roofed < 0.99h)
    {
        half wet = half(_AfterfallWet) * (1.0h - s.roofed) * AfterfallExposure(positionWS) * saturate(face.y * 1.6h + 0.75h);
        half sealed = max(k.coat, saturate(k.smoothness * 1.4h - 0.1h));
        k.albedo *= lerp(1.0h, lerp(0.58h, 0.96h, sealed), wet);
        k.smoothness = lerp(k.smoothness, max(k.smoothness, lerp(0.5h, 0.8h, sealed)), wet);
        k.coat = lerp(k.coat, max(k.coat, 0.5h), wet);
        k.coatSmoothness = lerp(k.coatSmoothness, 0.95h, wet * 0.7h);
        UNITY_BRANCH
        if (s.grain < 0.005 && sealed > 0.2h && wet > 0.05h)
        {
            float2 at;
            half3 right, up;
            CarPlane(s.at, s.normal, at, right, up);
            half2 bend;
            half covered = CarBeads(at, saturate(1.0h - abs(s.normal.y)), wet * sealed, bend) * half(saturate(2.0 - s.grain * 450.0));
            k.normal = normalize(k.normal + (right * bend.x + up * bend.y) * covered);
            k.coat = max(k.coat, covered);
            k.coatSmoothness = lerp(k.coatSmoothness, 0.97h, covered);
        }
    }
}

#endif
