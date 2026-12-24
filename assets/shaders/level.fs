#version 330

// Fragment shader: runs once per pixel of every triangle - the level, the figures, loot and effects all use it.
// Lantern light and fog depend on the distance between this pixel and the camera.
// The same formulas exist in C# (SilverAndAsh.Core.Presentation.Lighting and .Dithering) and are tested there -
// if you change one, change the other.

in vec3 fragPosition;
in vec2 fragTexCoord;
in vec4 fragColor;

uniform sampler2D texture0;    // the texture of a model or of the level's stones; else raylib's 1 x 1 white texture (no change)
uniform vec4 colDiffuse;       // tint from DrawModel (set by raylib)
uniform vec4 flash;            // a model hit: rgb the flash colour, a how much of it (0: none; issue #232)
uniform vec3 viewPos;          // camera position, updated every frame
uniform vec3 fogColor;         // colour everything fades into
uniform float fogStart;        // metres: fog begins
uniform float fogEnd;          // metres: only fog left; also the range of the lantern
uniform float lanternMinimum;  // brightness far away (0..1)
uniform float glow;            // a part that shines by itself (issue #480): the lantern never makes it darker than this (0: none)
uniform int seeThrough;        // 1: keep the alpha of the colour - see-through effects such as dust (issue #609); 0: solid
uniform vec4 pattern;          // a dot pattern of two colours (issue #775, the frost on the floor): where the threshold
                               // of the pattern lies below a, the surface takes rgb instead of its own colour (a 0: none)
uniform vec4 patternAlt;       // the outline of an effect (issue #890): with a > 0 the dots of the pattern alternate between pattern.rgb
                               // and rgb here - a 1: diagonal stripes three pixels wide, a 2: a checker (OutlineLook.IsAlt; 0: none)
uniform int patternPhase;      // how far the stripes have wandered (OutlineLook.PhaseAt)
uniform int patternOnly;       // 1: only the dots of the pattern are drawn, the pixels between them left out (issue #825,
                               // the glow of loot on the floor); 0: between the dots the surface's own colour
uniform vec4 muzzleLight;      // the light of a shot (issue #853): xyz where, w how strong (0: none; MuzzleBlast.LightStrength)
uniform float muzzleReach;     // metres: where the light of the shot has died away (MuzzleBlast.LightReach)
uniform vec4 strikeLight;      // the light of a bullet strike in stone (issue #858): xyz where, w how strong (0: none; BulletStrike.LightStrengthAt)
uniform float strikeReach;     // metres: where the light of the strike has died away (BulletStrike.LightReach)

// PROBE, NOT FOR MAIN (issues #1419, #1524): fixed warm lights (candles, a coal brazier). Without them (probeCount 0)
// nothing changes.
uniform vec4 probeLight[16];   // xyz where, w how strong
uniform vec4 probeShape[16];   // x reach in metres, y rim ratio of a bowl under the flames (0: none), zw unused
uniform int probeCount;
uniform float probeWrap;       // 0..1: how little the facing of a surface counts (the candle's own wax and stand)

// Picture variants (issue #234, decision record 0010). Variant 1 - the game as it is - has both switched off.
uniform int quantize;          // 1: rasterise the colour to 5 bits per channel with the dot pattern
uniform int patternFade;       // 1: no fog - pixels are left out after the dot pattern between fadeStart and fadeEnd
uniform float fadeStart;       // metres: the first pixels are left out
uniform float fadeEnd;         // metres: every pixel is left out

out vec4 finalColor;

// The 4 x 4 Bayer matrix, row by row (Dithering.BayerMatrix - a test compares the numbers).
const int bayer[16] = int[16](0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5);

// The threshold of the pattern at this pixel of the low-resolution picture (Dithering.Threshold). gl_FragCoord is the
// pixel position in the picture being drawn - it does not move with the camera, so the pattern stays still.
// gl_FragCoord.y counts from the bottom, and the picture is flipped when shown and saved: picture row y gets pattern
// row 3 - y % 4. The pattern is mirrored top to bottom against Dithering.Threshold - just as even, same thresholds.
float threshold()
{
    ivec2 cell = ivec2(gl_FragCoord.xy) % 4;
    return (float(bayer[cell.y * 4 + cell.x]) + 0.5) / 16.0;
}

// Whether this pixel takes the second colour of an outline (issue #890, OutlineLook.IsAlt): stripes where
// (x - y + 4797 + phase) / 3 is a multiple of 3, a checker on every second pixel. y counts from the bottom here.
bool outlineAlt()
{
    ivec2 pixel = ivec2(gl_FragCoord.xy);
    if (patternAlt.a > 1.5)
    {
        return ((pixel.x + pixel.y) % 2) == 1;
    }

    return (((pixel.x - pixel.y + 4797 + patternPhase) / 3) % 3) == 0;
}

// The warm light of a shot (issue #853, probe C): what lies near the muzzle gets a share of its own colour in the
// warm gold of Messing 5 (214, 170, 64 normalised to 1), the share the square of the way left to the reach, rounded to
// eighths (MuzzleBlast.LightFall). Without a shot (w = 0) nothing is added. It is added after the fog (times the fog's
// remainder), not into the lantern's sum: that sum made the driver round some pictures without a shot differently.
vec3 muzzleGlow(vec3 colour)
{
    float left = clamp(1.0 - distance(fragPosition, muzzleLight.xyz) / muzzleReach, 0.0, 1.0);
    float fall = floor(left * left * 8.0 + 0.5) / 8.0;
    return colour * muzzleLight.w * fall * vec3(1.0, 0.794, 0.299);
}

// The light of a bullet strike (issue #858, probe C): the same warm gold and the same steps as the shot's, with the strike's
// own place and reach (BulletStrike.LightFall). Added after the fog like the shot's.
vec3 strikeGlow(vec3 colour)
{
    float left = clamp(1.0 - distance(fragPosition, strikeLight.xyz) / strikeReach, 0.0, 1.0);
    float fall = floor(left * left * 8.0 + 0.5) / 8.0;
    return colour * strikeLight.w * fall * vec3(1.0, 0.794, 0.299);
}

// The warm light of candles and fire: a share of the surface's own colour in the gold of Messing 5, falling off smoothly
// (the 15-bit pattern breaks it up - no stepped rings). Only surfaces that face the light get it. Below a bowl the
// floor lies partly in its shadow: what the rim hides from the flames gets only half of the light, with a soft edge.
vec3 probeGlow(vec3 colour)
{
    vec3 normal = normalize(cross(dFdx(fragPosition), dFdy(fragPosition)));
    float sum = 0.0;
    for (int i = 0; i < probeCount; i++)
    {
        vec3 toLight = probeLight[i].xyz - fragPosition;
        float d = max(length(toLight), 0.001);
        float left = clamp(1.0 - d / probeShape[i].x, 0.0, 1.0);
        float facing = mix(smoothstep(-0.02, 0.45, dot(normal, toLight / d)), 1.0, probeWrap);
        float shade = 1.0;
        if (probeShape[i].y > 0.0 && toLight.y > 0.05)
        {
            float ratio = length(toLight.xz) / toLight.y;
            shade = mix(0.5, 1.0, smoothstep(probeShape[i].y * 0.65, probeShape[i].y * 1.45, ratio));
        }

        sum += probeLight[i].w * left * left * (3.0 - 2.0 * left) * facing * shade;
    }

    return colour * min(sum, 1.2) * vec3(1.0, 0.794, 0.299);
}

void main()
{
    float distanceToCamera = distance(fragPosition, viewPos);

    // The surface: texture (white without one) blended toward the flash colour, times the shading brightness from the
    // vertex colour. Without texture and flash this is exactly the vertex colour, so variant 1 stays bit for bit the same.
    vec3 surface = mix(texture(texture0, fragTexCoord).rgb, flash.rgb, flash.a) * fragColor.rgb;

    // The second colour of a dot pattern, unshaded (issue #775). Without one (a = 0) the surface stays as it is, so
    // variant 1 stays bit for bit the same.
    if (pattern.a > 0.0)
    {
        if (threshold() < pattern.a)
        {
            surface = (patternAlt.a > 0.0 && outlineAlt()) ? patternAlt.rgb : pattern.rgb;
        }
        else if (patternOnly == 1)
        {
            // Only the dots (issue #825): this pixel shows what lies behind.
            discard;
        }
    }

    // Solid unless asked otherwise: a colour with alpha below 1 would let the picture's black show through.
    float alpha = seeThrough == 1 ? fragColor.a * colDiffuse.a : 1.0;

    // Variant 1 (the game as it is): exactly the old way, line by line. The graphics driver rounds a rearranged
    // calculation differently by 1/255 here and there - this way the pictures stay bit for bit the same.
    if (quantize == 0 && patternFade == 0)
    {
        float lantern = max(1.0 - (1.0 - lanternMinimum) * clamp(distanceToCamera / fogEnd, 0.0, 1.0), glow);
        float fog = smoothstep(fogStart, fogEnd, distanceToCamera);
        vec3 lit = surface * colDiffuse.rgb * lantern;
        finalColor = vec4(mix(lit, fogColor, fog), alpha);
        if (muzzleLight.w > 0.0)
        {
            finalColor.rgb += muzzleGlow(surface * colDiffuse.rgb) * (1.0 - fog);
        }

        if (strikeLight.w > 0.0)
        {
            finalColor.rgb += strikeGlow(surface * colDiffuse.rgb) * (1.0 - fog);
        }

        return;
    }

    float t = threshold();

    // Fading out after the pattern (Dithering.FadeAmount / IsLeftOut): the pixel is not drawn and shows what lies behind.
    if (patternFade == 1 && smoothstep(fadeStart, fadeEnd, distanceToCamera) > t)
    {
        discard;
    }

    // Lantern: full light close by, falling evenly to the minimum at fogEnd; never below the glow.
    float lantern = max(1.0 - (1.0 - lanternMinimum) * clamp(distanceToCamera / fogEnd, 0.0, 1.0), glow);

    // Fog: 0 before fogStart, 1 after fogEnd, soft S-curve in between. Not with the pattern fade.
    float fog = patternFade == 1 ? 0.0 : smoothstep(fogStart, fogEnd, distanceToCamera);

    vec3 lit = surface * colDiffuse.rgb * lantern;
    vec3 color = mix(lit, fogColor, fog);
    if (probeCount > 0)
    {
        color += probeGlow(surface * colDiffuse.rgb) * (1.0 - fog);
    }

    if (muzzleLight.w > 0.0)
    {
        color += muzzleGlow(surface * colDiffuse.rgb) * (1.0 - fog);
    }

    if (strikeLight.w > 0.0)
    {
        color += strikeGlow(surface * colDiffuse.rgb) * (1.0 - fog);
    }

    // 15-bit colour (Dithering.Quantize): one of 32 steps per channel; the threshold decides between two steps.
    if (quantize == 1)
    {
        color = clamp(floor(clamp(color, 0.0, 1.0) * 31.0 + t), 0.0, 31.0) / 31.0;
    }

    finalColor = vec4(color, alpha);
}
