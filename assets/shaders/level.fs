#version 330

// Fragment shader: runs once per pixel of every triangle - the level, the figures, loot and effects all use it.
// Lantern light and fog depend on the distance between this pixel and the camera; the fixed lights of a room
// (issue #1409) add their light on top.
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
uniform float dissolve;        // falling apart (issue #1546, a dead body): the share of the pixels left out after the dot
                               // pattern, 0 (none, the picture as without it) .. 1 (all)
uniform int patternOnly;       // 1: only the dots of the pattern are drawn, the pixels between them left out (issue #825,
                               // the glow of loot on the floor); 0: between the dots the surface's own colour
uniform vec4 muzzleLight;      // the light of a shot (issue #853): xyz where, w how strong (0: none; MuzzleBlast.LightStrength)
uniform float muzzleReach;     // metres: where the light of the shot has died away (MuzzleBlast.LightReach)
uniform vec4 strikeLight;      // the light of a bullet strike in stone (issue #858): xyz where, w how strong (0: none; BulletStrike.LightStrengthAt)
uniform float strikeReach;     // metres: where the light of the strike has died away (BulletStrike.LightReach)

// The fixed lights of the room (issue #1409): torches, candles and the like. Without any (roomLights 0) nothing of them
// runs. Core.Presentation.RoomLighting and .RoomLightGrid have the same formulas and are tested there.
uniform int roomLights;          // 1: the level has fixed lights
uniform sampler2D lightCells;    // 3 texels per cell: (wall 1/0, -, -, -), 4 light numbers, 4 light numbers (number + 1, 0: none)
uniform sampler2D lightSources;  // 2 texels per light: (x, y, z, reach in metres), (red, green, blue at its brightness now, wrap)
uniform float roomShare;         // how much of the room's light the thing drawn now takes (1: all)
uniform float roomWrap;          // 0..1: how little the facing of the thing drawn now counts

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

const float cellSize = 2.0;     // Level.CellSize

bool wallAt(ivec2 cell)
{
    ivec2 size = textureSize(lightCells, 0);
    if (cell.x < 0 || cell.y < 0 || cell.x * 3 >= size.x || cell.y >= size.y)
    {
        return true;
    }

    return texelFetch(lightCells, ivec2(cell.x * 3, cell.y), 0).r > 0.5;
}

// Whether walls keep the light at "light" from the point "from" (x and z in metres, RoomLighting.IsHidden): a wall cell
// lies on the straight way. A point inside a wall cell (a door's leaf, its frame) is hidden on the half turned away from
// the light; in a cell with its way through along one axis only, only that axis counts and the other half is lit like the
// cell's face there (neither the jamb nor the other leaf of a double door shades it).
bool behindWall(vec2 from, vec2 light)
{
    ivec2 cell = ivec2(floor(from / cellSize));
    if (wallAt(cell))
    {
        vec2 middle = (vec2(cell) + 0.5) * cellSize;
        vec2 toward = light - middle;
        bool alongX = !wallAt(cell - ivec2(1, 0)) || !wallAt(cell + ivec2(1, 0));
        bool alongZ = !wallAt(cell - ivec2(0, 1)) || !wallAt(cell + ivec2(0, 1));
        vec2 through = vec2(alongX, alongZ);
        if (dot((from - middle) * through, toward) <= 0.0)
        {
            return true;
        }

        if (alongX != alongZ)
        {
            vec2 face = middle + sign(toward) * (0.5 * cellSize - 0.001);    // RoomLighting.FaceInset
            from = alongX ? vec2(face.x, from.y) : vec2(from.x, face.y);
        }
    }

    // Cell by cell to the light's cell, always over the nearer of the next two cell borders.
    ivec2 end = ivec2(floor(light / cellSize));
    vec2 way = (light - from) / cellSize;
    ivec2 stride = ivec2(sign(vec2(end - cell)));
    vec2 delta = vec2(way.x == 0.0 ? 1e30 : abs(1.0 / way.x), way.y == 0.0 ? 1e30 : abs(1.0 / way.y));
    vec2 inCell = from / cellSize - vec2(cell);
    vec2 next = vec2(way.x > 0.0 ? 1.0 - inCell.x : inCell.x, way.y > 0.0 ? 1.0 - inCell.y : inCell.y) * delta;
    int steps = abs(end.x - cell.x) + abs(end.y - cell.y);
    for (int i = 0; i < steps; i++)
    {
        if (cell.y == end.y || (cell.x != end.x && next.x < next.y))
        {
            cell.x += stride.x;
            next.x += delta.x;
        }
        else
        {
            cell.y += stride.y;
            next.y += delta.y;
        }

        if (wallAt(cell))
        {
            return true;
        }
    }

    return false;
}

// The light of the room's fixed lights (RoomLighting.At): a share of the surface's own colour in each light's colour,
// falling off smoothly, only where no wall is in the way. A part that shines by itself (glow) takes that much less.
vec3 roomGlow(vec3 colour)
{
    // The normal of the triangle from the screen: it always points towards the camera.
    vec3 normal = normalize(cross(dFdx(fragPosition), dFdy(fragPosition)));
    vec2 from = fragPosition.xz + normal.xz * 0.02;    // RoomLighting.Lift
    ivec2 cell = ivec2(floor(from / cellSize));
    ivec2 size = textureSize(lightCells, 0);
    if (cell.x < 0 || cell.y < 0 || cell.x * 3 >= size.x || cell.y >= size.y)
    {
        return vec3(0.0);
    }

    vec3 sum = vec3(0.0);
    for (int i = 0; i < 8; i++)    // RoomLightGrid.MostPerCell
    {
        int number = int(texelFetch(lightCells, ivec2(cell.x * 3 + 1 + i / 4, cell.y), 0)[i % 4] * 255.0 + 0.5);
        if (number == 0)
        {
            break;
        }

        vec4 place = texelFetch(lightSources, ivec2(0, number - 1), 0);
        vec4 light = texelFetch(lightSources, ivec2(1, number - 1), 0);
        vec3 toLight = place.xyz - fragPosition;
        float d = max(length(toLight), 0.001);
        float left = clamp(1.0 - d / place.w, 0.0, 1.0);
        float facing = mix(smoothstep(-0.02, 0.45, dot(normal, toLight / d)), 1.0, max(light.w, roomWrap));
        if (left <= 0.0 || facing <= 0.0 || behindWall(from, place.xz))
        {
            continue;
        }

        sum += light.rgb * (left * left * (3.0 - 2.0 * left) * facing);
    }

    float most = max(sum.r, max(sum.g, sum.b));
    if (most > 1.2)    // RoomLighting.MostLight
    {
        sum *= 1.2 / most;
    }

    return colour * sum * roomShare * (1.0 - glow);
}

void main()
{
    // What falls apart (issue #1546): these pixels show what lies behind.
    if (dissolve > 0.0 && threshold() < dissolve)
    {
        discard;
    }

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
        if (roomLights == 1)
        {
            finalColor.rgb += roomGlow(surface * colDiffuse.rgb) * (1.0 - fog);
        }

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
    if (roomLights == 1)
    {
        color += roomGlow(surface * colDiffuse.rgb) * (1.0 - fog);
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
