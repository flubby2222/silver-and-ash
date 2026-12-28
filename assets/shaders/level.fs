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

// Moss, earth, soot and water on the stone (issue #1545). Without any in the level (surfaceLayers 0) nothing of them runs.
uniform int surfaceLayers;       // 1: the level has some
uniform sampler2D layerCells;    // 4 texels per cell: (floor height, walls + 16 x columns + 512 x sides of the room + 8192 x sides of others, patches, streaks), 8 patch numbers, 4 streak numbers
uniform sampler2D layerSources;  // 2 texels per layer: (x, y, z, reach), (kind, strength, weight of height or width, side)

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

// ---- Moss, earth, soot and water on the stone (issues #1545 and #1414) ----------------------------------------------
// Decided per texel of the world (64 to the metre), so nothing swims. Core.Presentation.SurfaceLayerLook, .SurfaceTexel,
// .SurfaceNoise and .SurfaceLayerGrid have the same formulas and are tested there - if you change one, change the other.
const float layerTexels = 64.0;    // SurfaceLayerLook.TexelsPerMetre

// The rows Moos, Erde and Stein of the main palette (SurfaceLayerLook.Moss, .Earth, .Stone).
const vec3 mossRow[6] = vec3[6](vec3(30, 34, 18), vec3(41, 47, 22), vec3(55, 62, 28), vec3(71, 80, 35), vec3(90, 99, 43), vec3(112, 118, 55));
const vec3 earthRow[6] = vec3[6](vec3(34, 26, 25), vec3(47, 36, 33), vec3(60, 48, 40), vec3(73, 59, 47), vec3(87, 72, 56), vec3(118, 101, 78));
const vec3 stoneRow[15] = vec3[15](vec3(16, 11, 20), vec3(38, 34, 40), vec3(45, 40, 47), vec3(52, 46, 54), vec3(61, 52, 56),
    vec3(71, 61, 66), vec3(79, 67, 73), vec3(86, 74, 80), vec3(95, 81, 88), vec3(105, 91, 97), vec3(113, 97, 104),
    vec3(123, 105, 113), vec3(132, 113, 121), vec3(140, 120, 129), vec3(151, 127, 137));

float layerHash(ivec3 v, int seed)    // SurfaceNoise.Hash
{
    uint h = (uint(v.x) * 73856093u) ^ (uint(v.y) * 19349663u) ^ (uint(v.z) * 83492791u) ^ (uint(seed) * 2654435761u);
    h ^= h >> 16;
    h *= 2246822519u;
    h ^= h >> 13;
    return float(h >> 8) / 16777216.0;
}

float layerNoise(vec3 p, int seed)    // SurfaceNoise.Value
{
    ivec3 i = ivec3(floor(p));
    vec3 f = fract(p);
    f = f * f * (3.0 - 2.0 * f);
    float a = mix(layerHash(i, seed), layerHash(i + ivec3(1, 0, 0), seed), f.x);
    float b = mix(layerHash(i + ivec3(0, 1, 0), seed), layerHash(i + ivec3(1, 1, 0), seed), f.x);
    float c = mix(layerHash(i + ivec3(0, 0, 1), seed), layerHash(i + ivec3(1, 0, 1), seed), f.x);
    float d = mix(layerHash(i + ivec3(0, 1, 1), seed), layerHash(i + ivec3(1, 1, 1), seed), f.x);
    return mix(mix(a, b, f.y), mix(c, d, f.y), f.z);
}

// The texel being coloured (SurfaceTexel), set up once per pixel.
vec3 texelAt;            // its middle in the world
bool texelFloor;
bool texelWall;
bool texelLedge;
ivec2 texelCell;         // its column and row in the plane of the surface
int texelPlane;
float texelAbove;        // metres above the floor
vec2 texelNear;          // metres to the nearest wall or column, to the second-nearest wall

float layerDots(int up)
{
    return (float(bayer[((texelCell.y + up) & 3) * 4 + (texelCell.x & 3)]) + 0.5) / 16.0;
}

float layerRagged(int up)
{
    return (layerDots(up) - 0.5) * 0.13;
}

// Steps of soot or water (SurfaceLayerLook.Darker).
float layerDarker(float value, vec4 steps, float calm)
{
    float w = value + (mix(layerDots(0), 0.5, calm) - 0.5) * 0.3;
    return dot(clamp((w - steps) / max(0.3 * calm, 0.0001) + 0.5, 0.0, 1.0), vec4(1.0));
}

// Soot rises from its flame, water runs down from its leak (SurfaceLayerLook.StreakAt); place: xyz and length,
// what: kind, strength, width, side of the room.
float layerStreak(vec4 place, vec4 what, float fine, float calm)
{
    vec3 to = texelAt - place.xyz;
    int side = int(what.w);
    vec2 front = side == 0 ? vec2(0, 1) : (side == 1 ? vec2(-1, 0) : (side == 2 ? vec2(0, -1) : vec2(1, 0)));
    float before = dot(to.xz, front);
    float u = dot(to.xz, vec2(-front.y, front.x));
    if (before < -0.7 || before > 1.6)
    {
        return 0.0;
    }

    float weaker = 1.0 - what.y;
    if (what.x < 2.5)
    {
        if (to.y <= 0.0)
        {
            return 0.0;
        }

        float sway = (layerNoise(texelAt / 0.5, 54) - 0.5) * 0.25 * to.y;
        float wide = (0.16 + 0.34 * to.y) * what.z;
        float soot = 1.0 - abs(u + sway) / wide - to.y / place.w - max(before - 0.3, 0.0) * 0.8 + fine * 0.9 - weaker;
        return layerDarker(soot, vec4(-0.05, 0.18, 0.38, 0.62), calm);
    }

    if (to.y > 0.3)
    {
        return 0.0;
    }

    float down = max(-to.y, 0.0);
    float wind = (layerNoise(texelAt / 0.45, 51) - 0.5) * 0.22;
    float wide = what.z * 0.725 * clamp(1.0 - 0.5 * down / place.w, 0.0, 1.0);
    float water = min(1.0 - abs(u + wind) / max(wide, 0.001), clamp((place.w - down) / 0.35, -1.0, 1.0)) + fine * 0.8 - weaker;
    return layerDarker(water, vec4(-0.05, 0.25, 0.55, 9.0), calm);
}

// A damp patch on a floor or ceiling (SurfaceLayerLook.DampAt): steps darker; place: xyz and reach, what: kind, strength,
// weight of height.
float layerDamp(vec4 place, vec4 what, bool inJoint, float calm)
{
    float away = length((texelAt - place.xyz) * vec3(1.0, what.z, 1.0));
    if (away >= place.w)
    {
        return 0.0;
    }

    float uneven = (layerNoise(texelAt / 0.4, 61) * 2.0 - 1.0) * 0.95 + (layerNoise(texelAt / 0.14, 62) * 2.0 - 1.0) * 0.55;
    float damp = min((0.8 * place.w - away) / 0.13, 1.35) + uneven * min(place.w / 0.5, 1.0);
    damp = min(damp - (1.0 - what.y) * 1.5 + (inJoint ? 0.12 : 0.0), (place.w - away) / 0.05 - 0.35);
    return layerDarker(damp, vec4(-0.1, 0.02, 0.16, 0.6), calm);
}

// The stone taken down by so many steps of its own row; what is no step of it only gets darker.
vec3 layerStained(vec3 stone, float darker)
{
    int own = 0;
    float best = 9.0;
    for (int k = 0; k < 15; k++)
    {
        float d = distance(stone, stoneRow[k] / 255.0);
        if (d < best)
        {
            best = d;
            own = k;
        }
    }

    int whole = int(darker);
    return best < 0.06
        ? mix(stoneRow[max(own - whole, 1)], stoneRow[max(own - whole - 1, 1)], fract(darker)) / 255.0
        : stone * (1.0 - 0.14 * darker);
}

// Whether moss covers the texel "up" rows above this one (SurfaceLayerLook.MossCovers).
bool layerMoss(int up, float growth, int joint, float foot, float tuft)
{
    float d = growth + layerRagged(up);
    if (d <= 0.0)
    {
        return false;
    }

    if (texelWall && texelAbove + float(up) / layerTexels < foot)
    {
        return true;
    }

    if (d > (texelFloor ? 1.15 : 0.95) - tuft * 0.5 || (texelLedge && d > 0.3))
    {
        return true;
    }

    d += tuft * 1.3;
    if ((joint & 1) != 0 && d > (texelFloor ? 0.12 : 0.02))
    {
        return true;
    }

    if ((joint & 2) != 0)
    {
        return d > (texelFloor ? 0.12 : 0.55);
    }

    if (d > 0.5 && tuft > 0.08 && (joint & 8) != 0)
    {
        return true;
    }

    if (texelWall && d > 0.2)
    {
        int hang = joint / 16;
        return hang > 0 && hang <= 1 + int(clamp(d, 0.0, 1.0) * 5.0 * layerHash(ivec3((texelCell.x + 4096) / 2, (texelCell.y + up) / 16, texelPlane), 9));
    }

    return texelFloor && d > 0.55 && (joint & 4) != 0;
}

// Whether earth covers it (SurfaceLayerLook.EarthCovers); pile: how far a drift reaches (floor) or how high the bank is (wall).
bool layerEarth(int up, float growth, int joint, float pile)
{
    float ragged = layerRagged(up);
    if (texelFloor)
    {
        float d = growth + ragged * 0.6;
        float closest = texelNear.x - max(0.0, 0.5 - texelNear.y) * 0.8;
        return (closest + ragged * 0.35 < pile && growth > -0.75) || d > 0.55 || (d > 0.05 && (joint & 3) != 0);
    }

    float height = texelAbove + float(up) / layerTexels;
    return height + ragged * 0.12 < pile
        || (height < pile + 0.22 && growth > -0.4
            && layerHash(ivec3((texelCell.x + 4096) / 2, (texelCell.y + up + 4096) / 2, texelPlane), 23) < 0.16 * clamp(growth + 0.5, 0.0, 1.0));
}

// How readily a texel is overgrown, seen from afar (SurfaceLayerLook.Readiness): 1 in the band of a joint - wide enough
// not to shimmer -, a half beside the joints that run up a wall, 0 on the stones.
float layerReadiness(int joint)
{
    int hang = joint / 16;
    bool band = (joint & 1) != 0 || (hang > 0 && hang <= 2) || (texelFloor && (joint & 6) != 0);
    return band ? 1.0 : ((joint & 6) != 0 ? 0.5 : 0.0);
}

// How much of the stone moss covers there (SurfaceLayerLook.MossCovered): the joints fill long before the stones.
float layerMossCovered(float growth, int joint)
{
    float late = 0.5 * (1.0 - layerReadiness(joint));
    return smoothstep(late - 0.1, late + 0.7, growth) * 0.8;
}

// And earth (SurfaceLayerLook.EarthCovered); on a wall only its foot.
float layerEarthCovered(float growth, int joint)
{
    float late = 0.35 * (1.0 - layerReadiness(joint));
    return smoothstep(late - 0.15, late + 0.45, growth) * 0.85 * (texelWall ? 1.0 - smoothstep(0.1, 0.5, texelAbove) : 1.0);
}

// The number of the stone "up" rows above in its texture (StoneJoints), turned to the way the texture lies.
int layerJoint(vec2 uv, vec2 rowUp, int up)
{
    int joint = int(textureLod(texture0, uv + float(up) * rowUp, 0.0).a * 255.0 + 0.5);
    if (joint > 127)
    {
        return 0;
    }

    if (abs(rowUp.x) > abs(rowUp.y))
    {
        joint = (joint & 12) | ((joint & 1) << 1) | ((joint & 2) >> 1);    // the picture lies on its side
    }

    return rowUp.y < 0.0 ? joint : joint & 15;
}

vec3 earthed(vec3 stone, float strength, vec2 uv, vec2 rowUp, float calm)
{
    float growth = (layerNoise(texelAt / 1.1, 31) * 0.65 + layerNoise(texelAt / 0.29, 32) * 0.35 - 0.5) * 2.4 + (strength - 0.62) * 1.7;
    if (texelFloor)
    {
        growth += 0.45 * clamp(1.0 - texelNear.x / 0.8, 0.0, 1.0);
    }

    // The even patch from afar.
    int joint = layerJoint(uv, rowUp, 0);
    vec3 patched = mix(stone, earthRow[3] / 255.0, layerEarthCovered(growth, joint));
    if (calm >= 1.0)
    {
        return patched;
    }

    float corner = clamp(1.0 - texelNear.y / 0.8, 0.0, 1.0);
    float pile = texelFloor
        ? (0.08 + 0.3 * clamp(growth + 0.6, 0.0, 1.4)) * (0.35 + 1.3 * layerNoise(texelAt / 0.23, 21))
        : (max(0.0, growth + 0.55) * 0.17 + max(0.0, growth + 0.1) * 0.2 + corner * corner * 0.3 * clamp(growth + 0.8, 0.0, 1.0))
            * (0.35 + 1.3 * layerNoise(vec3(texelAt.x, 0.0, texelAt.z) / 0.35, 22));
    vec3 colour = stone;
    if (layerEarth(0, growth, joint, pile))
    {
        float clump = layerHash(ivec3((texelCell + 4096) / 3, texelPlane), 33);
        int shade = clump < 0.22 ? 2 : (clump > 0.83 ? 4 : 3);
        if (layerHash(ivec3((texelCell + 4096) / 2, texelPlane), 34) < 0.022)
        {
            shade = 5;    // a pebble
        }
        else if (layerHash(ivec3((texelCell + ivec2(4096, 4098)) / 2, texelPlane), 34) < 0.022)
        {
            shade = 0;    // its shadow
        }

        if (texelWall && !layerEarth(1, growth, 0, pile))
        {
            shade = 5;    // the lit crest of the bank
        }
        else if (texelFloor && !layerEarth(-1, growth, layerJoint(uv, rowUp, -1), pile))
        {
            shade = max(shade - 2, 1);    // a thin shade along the near edge: the earth lies on the stone
        }

        colour = earthRow[shade] / 255.0;
    }
    else if (texelWall && layerEarth(2, growth, 0, pile))
    {
        colour *= 0.72;
    }

    return mix(colour, patched, calm);
}

vec3 mossed(vec3 stone, float strength, vec2 uv, vec2 rowUp, float calm)
{
    float growth = (layerNoise(texelAt / 0.9, 1) * 0.65 + layerNoise(texelAt / 0.3, 2) * 0.35 - 0.5) * 2.6 + (strength - 0.62) * 1.7;
    growth += texelWall
        ? 0.55 * (1.0 - smoothstep(0.0, 1.0, texelAbove)) + 0.3 * clamp(1.0 - texelNear.y / 0.5, 0.0, 1.0)
        : 0.4 * clamp(1.0 - texelNear.x / 0.6, 0.0, 1.0) + (texelLedge ? 0.35 : 0.0);
    int joint = layerJoint(uv, rowUp, 0);
    vec3 patched = mix(stone, mossRow[2] / 255.0, layerMossCovered(growth, joint));
    if (calm >= 1.0)
    {
        return patched;
    }

    float foot = texelWall && texelAbove < 1.0 ? (0.02 + 0.2 * growth) * (0.3 + 1.4 * layerNoise(texelAt / 0.11, 5)) : -1.0;
    float tuft = layerNoise(texelAt / 0.13, 6) - 0.5;
    bool above = layerMoss(1, growth, layerJoint(uv, rowUp, 1), foot, tuft);
    vec3 colour = stone;
    if (layerMoss(0, growth, joint, foot, tuft))
    {
        float clump = layerHash(ivec3((texelCell + 4096) / 2, texelPlane), 41);
        int shade = clump < 0.28 ? 1 : (clump > 0.74 ? 3 : 2);
        if (!above)
        {
            shade = texelFloor ? (clump > 0.6 ? 4 : 3) : (clump > 0.62 ? 5 : 4);    // the lit upper edge
        }
        else if (!layerMoss(-1, growth, layerJoint(uv, rowUp, -1), foot, tuft))
        {
            shade = 0;    // its own shade underneath
        }

        colour = mossRow[shade] / 255.0;
    }
    else if (above)
    {
        colour *= 0.66;    // the shadow the moss throws on the stone below it
    }

    return mix(colour, patched, calm);
}

// Metres to what stands round the cell: walls and higher floors (bits: -x, +x, -z, +z), columns on its corners and in its
// middle (SurfaceLayerGrid.Surroundings.Near).
vec2 layerNear(vec2 local, int walls, int columns)
{
    vec4 away = max(vec4(local.x, cellSize - local.x, local.y, cellSize - local.y), 0.0);
    vec2 near = vec2(9.0);
    for (int k = 0; k < 4; k++)
    {
        if ((walls & (1 << k)) != 0)
        {
            near = away[k] < near.x ? vec2(away[k], near.x) : vec2(near.x, min(near.y, away[k]));
        }
    }

    for (int k = 0; k < 5 && columns != 0; k++)
    {
        if ((columns & (1 << k)) != 0)
        {
            vec2 place = k == 4 ? vec2(0.5) : vec2(k & 1, k >> 1);
            near.x = min(near.x, max(distance(local, place * cellSize) - 0.5, 0.0));    // Column.Radius
        }
    }

    return near;
}

// Metres to the nearest of the sides of a cell (bits: -x, +x, -z, +z).
float layerSide(vec2 local, int sides)
{
    vec4 away = vec4(local.x, cellSize - local.x, local.y, cellSize - local.y);
    float near = 9.0;
    for (int k = 0; k < 4; k++)
    {
        near = (sides & (1 << k)) != 0 ? min(near, away[k]) : near;
    }

    return near;
}

// The stone of this pixel with what lies on it. The derivatives come from outside: they must be taken for every pixel.
vec3 layered(vec3 stone, int ownJoint, vec3 dpx, vec3 dpy, vec2 tx, vec2 ty)
{
    vec3 n = normalize(cross(dpx, dpy));
    n = dot(n, viewPos - fragPosition) < 0.0 ? -n : n;

    // The texel, snapped half a texel inside the surface: a plane on a border between texels cannot flicker (SurfaceTexel.At).
    vec3 q = floor((fragPosition - n * (0.5 / layerTexels)) * layerTexels);
    vec3 middle = (q + 0.5) / layerTexels;
    middle -= n * dot(middle - fragPosition, n);
    vec3 before = middle + n * 0.1;
    ivec2 cell = ivec2(floor(before.xz / cellSize));
    ivec2 size = textureSize(layerCells, 0);
    if (cell.x < 0 || cell.y < 0 || cell.x * 4 >= size.x || cell.y >= size.y)
    {
        return stone;
    }

    // Most cells have nothing on their stone and end here.
    vec4 head = texelFetch(layerCells, ivec2(cell.x * 4, cell.y), 0);
    int patches = int(head.z);
    int streaks = int(head.w);
    if (patches + streaks == 0)
    {
        return stone;
    }

    // In a wall between two rooms the niche of the other one stays clean (SurfaceLayerGrid.Surroundings.IsOfAnother).
    int others = int(head.y) >> 13;
    vec2 local = before.xz - vec2(cell) * cellSize;
    if (others != 0 && layerSide(local, others) < layerSide(local, (int(head.y) >> 9) & 15))
    {
        return stone;
    }

    texelAt = middle;
    texelFloor = n.y > 0.7;
    texelWall = abs(n.y) <= 0.7;
    ivec3 iq = ivec3(q) + 8192;
    vec3 an = abs(n);
    if (!texelWall)
    {
        texelCell = iq.xz;
        texelPlane = 100000 + iq.y;
    }
    else if (an.x > an.z)
    {
        texelCell = ivec2(n.x > 0.0 ? 16384 - iq.z : iq.z, iq.y);
        texelPlane = 200000 + iq.x / 4;
    }
    else
    {
        texelCell = ivec2(n.z > 0.0 ? iq.x : 16384 - iq.x, iq.y);
        texelPlane = 300000 + iq.z / 4;
    }

    // How many texels fall into one pixel: above one they would shimmer, so there the even patch takes over - in two
    // steps, so that the pattern does not blur into a fog a few metres off.
    float texels = sqrt(length(cross(dpx, dpy))) * layerTexels;
    float calm = 0.6 * smoothstep(0.8, 1.5, texels) + (1.0 - 0.6) * smoothstep(1.8, 3.6, texels);
    float darker = 0.0;
    if (streaks > 0)
    {
        float fine = (layerNoise(texelAt / 0.11, 53) - 0.5) * (1.0 - 0.7 * calm);
        vec4 numbers = texelFetch(layerCells, ivec2(cell.x * 4 + 3, cell.y), 0);
        for (int i = 0; i < streaks; i++)
        {
            int number = int(numbers[i]);
            darker = max(darker, layerStreak(texelFetch(layerSources, ivec2(0, number), 0), texelFetch(layerSources, ivec2(1, number), 0), fine, calm));
        }
    }

    // Damp darkens too. Moss and earth: the strongest patch of each kind that reaches this place; none under ceilings.
    vec2 strength = vec2(0.0);
    for (int i = 0; i < patches; i++)
    {
        int number = int(texelFetch(layerCells, ivec2(cell.x * 4 + 1 + i / 4, cell.y), 0)[i % 4]);
        vec4 place = texelFetch(layerSources, ivec2(0, number), 0);
        vec4 what = texelFetch(layerSources, ivec2(1, number), 0);
        if (what.x > 2.5)
        {
            darker = max(darker, layerDamp(place, what, (ownJoint & 7) != 0, calm));
            continue;
        }

        float share = what.y * (1.0 - smoothstep(0.35, 1.0, length((texelAt - place.xyz) * vec3(1.0, what.z, 1.0)) / place.w));
        strength = max(strength, what.x < 0.5 ? vec2(share, 0.0) : vec2(0.0, share));
    }

    vec3 colour = darker > 0.0 ? layerStained(stone, darker) : stone;
    if (max(strength.x, strength.y) <= 0.0 || !(texelFloor || texelWall))
    {
        return colour;
    }

    // Where the texel's middle lies in the texture, and how far one row up on the surface is there.
    vec3 off = middle - fragPosition;
    vec3 rise = (texelFloor ? vec3(0, 0, -1) : normalize(vec3(0, 1, 0) - n * n.y)) / layerTexels;
    float g11 = dot(dpx, dpx);
    float g12 = dot(dpx, dpy);
    float g22 = dot(dpy, dpy);
    float det = max(g11 * g22 - g12 * g12, 1e-20);
    vec2 uv = fragTexCoord + ((dot(off, dpx) * g22 - dot(off, dpy) * g12) * tx + (dot(off, dpy) * g11 - dot(off, dpx) * g12) * ty) / det;
    vec2 rowUp = ((dot(rise, dpx) * g22 - dot(rise, dpy) * g12) * tx + (dot(rise, dpy) * g11 - dot(rise, dpx) * g12) * ty) / det;

    texelAbove = middle.y - head.x;
    texelLedge = texelFloor && texelAbove > 0.08;
    texelNear = layerNear(local, int(head.y) & 15, (int(head.y) >> 4) & 31);
    if (strength.y > 0.0)
    {
        colour = earthed(colour, strength.y, uv, rowUp, calm);
    }

    return strength.x > 0.0 ? mossed(colour, strength.x, uv, rowUp, calm) : colour;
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
    vec4 texel = texture(texture0, fragTexCoord);
    if (surfaceLayers == 1)
    {
        vec3 dpx = dFdx(fragPosition);
        vec3 dpy = dFdy(fragPosition);
        vec2 tx = dFdx(fragTexCoord);
        vec2 ty = dFdy(fragTexCoord);
        if (texel.a < 0.5)    // only stone carries the map of its joints there (StoneJoints)
        {
            texel.rgb = layered(texel.rgb, int(texel.a * 255.0 + 0.5), dpx, dpy, tx, ty);
        }
    }

    vec3 surface = mix(texel.rgb, flash.rgb, flash.a) * fragColor.rgb;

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
