// ---- PROBE #1585 (not for main): the moss and earth layers of #1528 (f7b81e91), here growing from given spots instead of
// one strength for the whole picture, calmer from afar, and with the stains of #1414 (soot, water) below them ------------
// Everything is decided per world texel (64 per metre), so nothing swims; edges break up with the Bayer pattern on the
// texel grid. Joints are read from the block's own texture, floor heights and walls from a small map of the level.
uniform int layerOn;            // 1 only while level blocks are drawn (not figures, weapons, loot, effects)
const int SPOTS = 32;
uniform int spotCount;
uniform vec4 spotAt[SPOTS];      // xyz where, w how far it reaches (metres)
uniform vec4 spotWhat[SPOTS];    // moss 0..1, earth 0..1, how much a metre up counts, -
uniform int stainCount;
uniform vec4 stainAt[SPOTS];     // xyz on the wall, w how long (soot: how tall)
uniform vec4 stainWhat[SPOTS];   // xz: the wall's normal, how wide, 1 soot / 2 water
float mossStrength;              // 0..1, at this texel
float earthStrength;             // 0..1, at this texel
uniform int mossStyle;          // 0: in joints, hanging from them, at wall feet and on ledges; 1: cushions
uniform sampler2D levelMap;     // one texel per cell: r = floor height (1/16 m, offset 8 m), g = solid,
                                // b = a column stands on the corner (2x, 2z)
const float TEXELS = 64.0;
const vec3 STONE[15] = vec3[15](vec3(16, 11, 20) / 255.0, vec3(38, 34, 40) / 255.0, vec3(45, 40, 47) / 255.0,
    vec3(52, 46, 54) / 255.0, vec3(61, 52, 56) / 255.0, vec3(71, 61, 66) / 255.0, vec3(79, 67, 73) / 255.0,
    vec3(86, 74, 80) / 255.0, vec3(95, 81, 88) / 255.0, vec3(105, 91, 97) / 255.0, vec3(113, 97, 104) / 255.0,
    vec3(123, 105, 113) / 255.0, vec3(132, 113, 121) / 255.0, vec3(140, 120, 129) / 255.0, vec3(151, 127, 137) / 255.0);

// Proposed rows: "Moos" (new, olive - far from the loot green of Common and from dead skin) and "Erde" (from #1402).
const vec3 MOSS[6] = vec3[6](vec3(30, 34, 18) / 255.0, vec3(41, 47, 22) / 255.0, vec3(55, 62, 28) / 255.0,
                             vec3(71, 80, 35) / 255.0, vec3(90, 99, 43) / 255.0, vec3(112, 118, 55) / 255.0);
const vec3 EARTH[6] = vec3[6](vec3(34, 26, 25) / 255.0, vec3(47, 36, 33) / 255.0, vec3(60, 48, 40) / 255.0,
                              vec3(73, 59, 47) / 255.0, vec3(87, 72, 56) / 255.0, vec3(118, 101, 78) / 255.0);

uint mixHash(ivec3 v, int seed)
{
    uint h = (uint(v.x) * 73856093u) ^ (uint(v.y) * 19349663u) ^ (uint(v.z) * 83492791u) ^ (uint(seed) * 2654435761u);
    h ^= h >> 16;
    h *= 2246822519u;
    h ^= h >> 13;
    return h;
}

float hash(ivec3 v, int seed)
{
    return float(mixHash(v, seed) >> 8) / 16777216.0;
}

float valueNoise(vec3 p, int seed)
{
    ivec3 i = ivec3(floor(p));
    vec3 f = fract(p);
    f = f * f * (3.0 - 2.0 * f);
    float a = mix(hash(i, seed), hash(i + ivec3(1, 0, 0), seed), f.x);
    float b = mix(hash(i + ivec3(0, 1, 0), seed), hash(i + ivec3(1, 1, 0), seed), f.x);
    float c = mix(hash(i + ivec3(0, 0, 1), seed), hash(i + ivec3(1, 0, 1), seed), f.x);
    float d = mix(hash(i + ivec3(0, 1, 1), seed), hash(i + ivec3(1, 1, 1), seed), f.x);
    return mix(mix(a, b, f.y), mix(c, d, f.y), f.z);
}

float bayerAt(ivec2 t)
{
    return (float(bayer[(t.y & 3) * 4 + (t.x & 3)]) + 0.5) / 16.0;
}

ivec2 mapSize;

bool solidCell(ivec2 c)
{
    return c.x < 0 || c.y < 0 || c.x >= mapSize.x || c.y >= mapSize.y || texelFetch(levelMap, c, 0).g > 0.5;
}

float floorOf(ivec2 c)
{
    return floor(texelFetch(levelMap, clamp(c, ivec2(0), mapSize - 1), 0).r * 255.0 + 0.5) / 16.0 - 8.0;
}

// How close walls (or higher floor) stand to a point of an open cell: the nearest distance in metres and a second one.
vec2 wallsNear(vec3 p, ivec2 cell, float height)
{
    vec2 local = p.xz - vec2(cell) * 2.0;
    float first = 9.0;
    float second = 9.0;
    ivec2 side[4] = ivec2[4](ivec2(-1, 0), ivec2(1, 0), ivec2(0, -1), ivec2(0, 1));
    float away[4] = float[4](local.x, 2.0 - local.x, local.y, 2.0 - local.y);
    for (int k = 0; k < 4; k++)
    {
        ivec2 n = cell + side[k];
        if (solidCell(n) || floorOf(n) > height + 0.4)
        {
            float d = max(away[k], 0.0);
            if (d < first)
            {
                second = first;
                first = d;
            }
            else
            {
                second = min(second, d);
            }
        }
    }
    // columns stand on cell corners (radius 0.5 m): earth drifts and moss grows around their feet too
    for (int k = 0; k < 4; k++)
    {
        ivec2 corner = cell + ivec2(k & 1, k >> 1);
        if (corner.x < mapSize.x && corner.y < mapSize.y && texelFetch(levelMap, corner, 0).b > 0.5)
        {
            float d = max(length(p.xz - vec2(corner) * 2.0) - 0.5, 0.0);
            first = min(first, d);
        }
    }
    return vec2(first, second);
}

// The texel being coloured, set up once.
vec3 layerAt;           // its centre in the world
vec3 layerNormal;
vec3 layerRight;
vec3 layerUp;           // up on walls, "north" on floors
ivec2 layerTexel;       // in the plane of the surface, for the Bayer pattern and the clumps
int layerPlane;
vec2 uvCentre;
vec2 uvRight;           // texture step of one texel to the right
vec2 uvUp;
bool onWall;
bool onFloor;
bool onLedge;
float aboveFloor;
vec2 nearWalls;

float brightnessAt(vec2 o)
{
    return dot(textureLod(texture0, uvCentre + o.x * uvRight + o.y * uvUp, 0.0).rgb, vec3(0.299, 0.587, 0.114));
}

// A joint: clearly darker than the stone three texels away. A level joint runs across (darker than above or below), a
// steep one runs up (darker than left or right) - on a wall the water sits in the level ones.
bool darkAgainst(vec2 o, vec2 step3)
{
    float around = max(brightnessAt(o + step3), brightnessAt(o - step3));
    return around - brightnessAt(o) > 0.14 * around;
}

bool levelJoint(vec2 o)
{
    return darkAgainst(o, vec2(0, 3));
}

bool joint(vec2 o)
{
    return levelJoint(o) || darkAgainst(o, vec2(3, 0));
}

float ragged(ivec2 t)
{
    return (bayerAt(t) - 0.5) * 0.13;
}

// ---- moss: score > 0 where it grows; more of the stone the higher the score
bool mossJoints(ivec2 o, float s)
{
    ivec2 t = layerTexel + o;
    float d = s + ragged(t);
    if (d <= 0.0)
    {
        return false;
    }
    if (onWall)
    {
        // the wall foot: a ragged seam growing from the floor
        float h = aboveFloor + float(o.y) / TEXELS;
        float foot = (0.02 + 0.2 * s) * (0.3 + 1.4 * valueNoise(layerAt / 0.11 + vec3(float(o.x)) * 0.02, 5));
        if (h < foot)
        {
            return true;
        }
    }
    // tufts: a finer noise decides where the growth is thick, thin or gone, so the joints do not light up as a grid
    float tuft = valueNoise((layerAt + (layerRight * float(o.x) + layerUp * float(o.y)) / TEXELS) / 0.13, 6) - 0.5;
    if (d > (onFloor ? 1.15 : 0.95) - tuft * 0.5)
    {
        return true;                            // the stone itself is overgrown
    }
    if (onLedge && d > 0.3)
    {
        return true;                            // tops of steps, plinths and sills
    }
    vec2 at = vec2(o);
    d += tuft * 1.3;
    if (levelJoint(at) && d > (onFloor ? 0.12 : 0.02))
    {
        return true;
    }
    if (darkAgainst(at, vec2(3, 0)))
    {
        return d > (onFloor ? 0.12 : 0.55);     // up a wall only where much grows: no painted grid
    }
    if (d > 0.5 && tuft > 0.08 && (joint(at + vec2(0, 2)) || joint(at + vec2(0, -1)) || joint(at + vec2(2, 0)) || joint(at - vec2(2, 0))))
    {
        return true;                            // a thick clump around the joint
    }
    if (onWall && d > 0.2)
    {
        // hanging from the joint above, in uneven strands
        int column = (t.x + 4096) / 2;
        int reach = 1 + int(clamp(d, 0.0, 1.0) * 5.0 * hash(ivec3(column, t.y / 16, layerPlane), 9));
        for (int k = 1; k <= reach; k++)
        {
            if (levelJoint(at + vec2(0, k)))
            {
                return true;
            }
        }
    }
    if (onFloor && d > 0.55)
    {
        return joint(at + vec2(1, 0)) || joint(at - vec2(1, 0)) || joint(at + vec2(0, 1)) || joint(at - vec2(0, 1));
    }
    return false;
}

// Cushions: round pads in a grid of 0.19 m; rel returns where in the pad the texel lies (-1..1).
bool mossCushion(ivec2 o, float s, out vec2 rel)
{
    rel = vec2(0.0);
    ivec2 t = layerTexel + o;
    const float CELL = 15.0;                    // texels
    vec2 pp = vec2(t) + 0.5;
    ivec2 base = ivec2(floor(pp / CELL - 0.5));
    float best = 1.0;
    // pads gather low: up the wall they get rare, so from afar they do not read as freckles
    float grow = s + (onLedge ? 0.3 : 0.0) - (onWall ? 0.45 * smoothstep(0.5, 1.8, aboveFloor) : 0.0);
    for (int j = 0; j < 2; j++)
    {
        for (int i = 0; i < 2; i++)
        {
            ivec2 c = base + ivec2(i, j);
            ivec3 key = ivec3(c, layerPlane);
            vec2 centre = (vec2(c) + 0.2 + 0.6 * vec2(hash(key, 12), hash(key, 13))) * CELL;
            float chance = grow * 0.75 + (joint(vec2(o) + centre - pp) ? 0.4 * step(0.0, grow) : -0.1);
            if (hash(key, 11) >= clamp(chance, 0.0, 0.95))
            {
                continue;
            }
            float radius = CELL * (0.28 + 0.36 * hash(key, 14)) * clamp(0.65 + 0.5 * grow, 0.6, 1.15);
            vec2 away = (pp - centre) / radius;
            away.y *= onWall ? 1.2 : 1.0;       // pads on a wall are wider than tall
            float d = length(away) + (hash(ivec3((t + 4096) / 2, layerPlane), 15) - 0.5) * 0.45;
            if (d < best)
            {
                best = d;
                rel = (pp - centre) / radius;
            }
        }
    }
    if (best < 1.0)
    {
        return true;
    }
    // between the pads: thin moss in the joints, and the seam at the wall foot
    if (onWall && aboveFloor + float(o.y) / TEXELS < 0.16 * s * (0.3 + 1.4 * valueNoise(layerAt / 0.11, 5)))
    {
        return true;
    }
    return s + ragged(t) > 0.55 && joint(vec2(o));
}

bool mossy(ivec2 o, float s, out vec2 rel)
{
    rel = vec2(0.0);
    return mossStyle == 1 ? mossCushion(o, s, rel) : mossJoints(o, s);
}

// ---- earth: trodden patches and drifts on the floor, a bank at the wall foot
bool earthy(ivec2 o, float s)
{
    ivec2 t = layerTexel + o;
    float d = s + ragged(t) * 0.6;
    if (onFloor)
    {
        float drift = (0.08 + 0.3 * clamp(s + 0.6, 0.0, 1.4)) * (0.35 + 1.3 * valueNoise(layerAt / 0.23, 21));
        float closest = nearWalls.x - max(0.0, 0.5 - nearWalls.y) * 0.8;   // corners collect more
        if (closest + ragged(t) * 0.35 < drift && s > -0.75)
        {
            return true;
        }
        if (d > 0.55)
        {
            return true;
        }
        return d > 0.05 && joint(vec2(o));
    }
    if (onWall)
    {
        float h = aboveFloor + float(o.y) / TEXELS;
        float corner = clamp(1.0 - nearWalls.y / 0.8, 0.0, 1.0);    // heaped up in the corners
        float bank = (max(0.0, s + 0.55) * 0.17 + max(0.0, s + 0.1) * 0.2 + corner * corner * 0.3 * clamp(s + 0.8, 0.0, 1.0))
                     * (0.35 + 1.3 * valueNoise(vec3(layerAt.x, 0.0, layerAt.z) / 0.35, 22));
        if (h + ragged(t) * 0.12 < bank)
        {
            return true;
        }
        // splashes just above the bank
        return h < bank + 0.22 && s > -0.4 && hash(ivec3((t + 4096) / 2, layerPlane), 23) < 0.16 * clamp(s + 0.5, 0.0, 1.0);
    }
    if (onLedge)
    {
        return d > 0.1 || (d > -0.2 && joint(vec2(o)));
    }
    return false;                               // nothing on ceilings
}

// How strong the layers are here: the strongest spot that reaches this place.
void gatherSpots(vec3 p)
{
    mossStrength = 0.0;
    earthStrength = 0.0;
    for (int i = 0; i < spotCount; i++)
    {
        vec3 away = (p - spotAt[i].xyz) * vec3(1.0, spotWhat[i].z, 1.0);
        float share = 1.0 - smoothstep(0.35, 1.0, length(away) / spotAt[i].w);
        mossStrength = max(mossStrength, spotWhat[i].x * share);
        earthStrength = max(earthStrength, spotWhat[i].y * share);
    }
}

int steps(float value, float dots, vec4 borders)
{
    float w = value + (dots - 0.5) * 0.3;
    return int(w > borders.x) + int(w > borders.y) + int(w > borders.z) + int(w > borders.w);
}

// Soot above flames and runs of water from the vault (tools/textures/fleckenschicht.py, layer B, strength 2): the stone
// takes a darker step of its own row, nothing else.
vec3 stained(vec3 albedo, vec3 p, vec3 n, float dots, float calm)
{
    int darker = 0;
    float fine = (valueNoise(p / 0.11, 53) - 0.5) * (1.0 - 0.7 * calm);
    dots = mix(dots, 0.5, calm);
    for (int i = 0; i < stainCount; i++)
    {
        vec3 to = p - stainAt[i].xyz;
        if (abs(to.x) + abs(to.z) > 4.0)
        {
            continue;
        }
        vec3 out_ = vec3(stainWhat[i].x, 0.0, stainWhat[i].y);
        float front = dot(to, out_);
        float u = dot(to, vec3(-out_.z, 0.0, out_.x));
        float size = stainWhat[i].z;
        if (front < -0.7 || front > 1.6)
        {
            continue;
        }
        if (stainWhat[i].w < 1.5)
        {
            float up = to.y;
            if (up <= 0.0)
            {
                continue;
            }
            float sway = (valueNoise(p / 0.5, 54) - 0.5) * 0.25 * up;
            float half_ = (0.16 + 0.34 * up) * size;
            float v = 1.0 - abs(u + sway) / half_ - up / stainAt[i].w - max(front - 0.3, 0.0) * 0.8 + fine * 0.9;
            darker = max(darker, steps(v, dots, vec4(-0.05, 0.18, 0.38, 0.62)));
        }
        else
        {
            float down = -to.y;
            float length_ = stainAt[i].w;
            if (down < -0.3)
            {
                continue;
            }
            down = max(down, 0.0);
            float wind = (valueNoise(p / 0.45, 51) - 0.5) * 0.22;
            float half_ = size * 0.725 * clamp(1.0 - 0.5 * down / length_, 0.0, 1.0);
            float v = min(1.0 - abs(u + wind) / max(half_, 0.001), clamp((length_ - down) / 0.35, -1.0, 1.0)) + fine * 0.8;
            darker = max(darker, steps(v, dots, vec4(-0.05, 0.25, 0.55, 9.0)));
        }
    }
    if (darker == 0)
    {
        return albedo;
    }
    int own = 0;
    float best = 9.0;
    for (int k = 0; k < 15; k++)
    {
        float d = distance(albedo, STONE[k]);
        if (d < best)
        {
            best = d;
            own = k;
        }
    }
    return best < 0.06 ? STONE[max(own - darker, 1)] : albedo * (1.0 - 0.14 * float(darker));
}

// How much of a patch the layer covers on average, for the calm picture from afar.
float covered(float s)
{
    return smoothstep(-0.05, 1.2, s) * 0.85;
}

vec3 layered(vec3 albedo)
{
    mapSize = textureSize(levelMap, 0);
    vec3 dpx = dFdx(fragPosition);
    vec3 dpy = dFdy(fragPosition);
    vec3 n = normalize(cross(dpx, dpy));
    if (dot(n, viewPos - fragPosition) < 0.0)
    {
        n = -n;
    }
    layerNormal = n;
    onFloor = n.y > 0.7;
    onWall = abs(n.y) <= 0.7;
    if (onFloor)
    {
        layerRight = vec3(1, 0, 0);
        layerUp = vec3(0, 0, -1);
    }
    else if (onWall)
    {
        layerUp = normalize(vec3(0, 1, 0) - n * n.y);
        layerRight = normalize(cross(layerUp, n));
    }
    else
    {
        layerRight = vec3(1, 0, 0);             // ceilings: only soot and water
        layerUp = vec3(0, 0, 1);
    }
    // From afar single texels would shimmer (the layer has no smaller pictures of itself): from 6 m on the growth blends
    // into an even patch of its mean colour.
    float calm = smoothstep(6.0, 12.0, distance(fragPosition, viewPos));

    // the world texel: snapped half a texel inside the surface, so a plane on a texel border cannot flicker
    vec3 q = floor((fragPosition - n * (0.5 / TEXELS)) * TEXELS);
    vec3 centre = (q + 0.5) / TEXELS;
    centre -= n * dot(centre - fragPosition, n);
    layerAt = centre;
    vec3 an = abs(n);
    ivec3 iq = ivec3(q) + 8192;
    if (an.y > 0.7)
    {
        layerTexel = ivec2(iq.x, iq.z);
        layerPlane = 100000 + iq.y;
    }
    else if (an.x > an.z)
    {
        layerTexel = ivec2(n.x > 0.0 ? 16384 - iq.z : iq.z, iq.y);
        layerPlane = 200000 + iq.x / 4;
    }
    else
    {
        layerTexel = ivec2(n.z > 0.0 ? iq.x : 16384 - iq.x, iq.y);
        layerPlane = 300000 + iq.z / 4;
    }

    // how the texture coordinates move when stepping one texel along the surface
    float g11 = dot(dpx, dpx);
    float g12 = dot(dpx, dpy);
    float g22 = dot(dpy, dpy);
    float det = max(g11 * g22 - g12 * g12, 1e-20);
    vec2 tx = dFdx(fragTexCoord);
    vec2 ty = dFdy(fragTexCoord);
    vec3 off = centre - fragPosition;
    uvCentre = fragTexCoord + ((dot(off, dpx) * g22 - dot(off, dpy) * g12) * tx + (dot(off, dpy) * g11 - dot(off, dpx) * g12) * ty) / det;
    vec3 r = layerRight / TEXELS;
    vec3 u = layerUp / TEXELS;
    uvRight = ((dot(r, dpx) * g22 - dot(r, dpy) * g12) * tx + (dot(r, dpy) * g11 - dot(r, dpx) * g12) * ty) / det;
    uvUp = ((dot(u, dpx) * g22 - dot(u, dpy) * g12) * tx + (dot(u, dpy) * g11 - dot(u, dpx) * g12) * ty) / det;

    ivec2 cell = ivec2(floor((centre.xz + n.xz * 0.1) / 2.0));
    if (solidCell(cell))
    {
        cell = ivec2(floor((centre.xz - n.xz * 0.1) / 2.0));
    }
    float floorHeight = floorOf(cell);
    aboveFloor = centre.y - floorHeight;
    onLedge = onFloor && aboveFloor > 0.08;
    nearWalls = wallsNear(centre + n * 0.1, cell, floorHeight);

    vec3 colour = stainCount > 0 ? stained(albedo, centre, n, bayerAt(layerTexel), calm) : albedo;
    gatherSpots(centre);
    if (!onFloor && !onWall)
    {
        return colour;
    }

    if (earthStrength > 0.0)
    {
        float grow = valueNoise(centre / 1.1, 31) * 0.65 + valueNoise(centre / 0.29, 32) * 0.35;
        float s = (grow - 0.5) * 2.4 + (earthStrength - 0.62) * 1.7;
        if (onFloor)
        {
            s += 0.45 * clamp(1.0 - nearWalls.x / 0.8, 0.0, 1.0);
        }
        vec3 before = colour;
        if (earthy(ivec2(0), s))
        {
            ivec2 t = layerTexel;
            float clump = hash(ivec3((t + 4096) / 3, layerPlane), 33);
            int shade = clump < 0.22 ? 2 : (clump > 0.83 ? 4 : 3);
            float pebble = hash(ivec3((t + 4096) / 2, layerPlane), 34);
            if (pebble < 0.022)
            {
                shade = 5;
            }
            else if (hash(ivec3((t + ivec2(4096, 4098)) / 2, layerPlane), 34) < 0.022)
            {
                shade = 0;                       // the shadow under a pebble
            }
            if (onWall && !earthy(ivec2(0, 1), s))
            {
                shade = 5;                       // the lit crest of the bank
            }
            else if (onFloor && !earthy(ivec2(0, -1), s))
            {
                shade = max(shade - 2, 1);       // a thin shade along the near edge: the earth lies on the stone
            }
            colour = EARTH[shade];
        }
        else if (onWall && earthy(ivec2(0, 2), s))
        {
            colour *= 0.72;
        }
        if (calm > 0.0)
        {
            float far = onWall ? covered(s) * (1.0 - smoothstep(0.1, 0.5, aboveFloor)) : covered(s);
            colour = mix(colour, mix(before, EARTH[3], far), calm);
        }
    }

    if (mossStrength > 0.0)
    {
        float grow = valueNoise(centre / 0.9, 1) * 0.65 + valueNoise(centre / 0.3, 2) * 0.35;
        float s = (grow - 0.5) * 2.6 + (mossStrength - 0.62) * 1.7;
        if (onWall)
        {
            s += 0.55 * (1.0 - smoothstep(0.0, 1.0, aboveFloor));
            s += 0.3 * clamp(1.0 - nearWalls.y / 0.5, 0.0, 1.0);        // inner corners
        }
        else
        {
            s += 0.4 * clamp(1.0 - nearWalls.x / 0.6, 0.0, 1.0);
            s += onLedge ? 0.35 : 0.0;
        }

        vec2 rel;
        vec2 other;
        vec3 before = colour;
        if (mossy(ivec2(0), s, rel))
        {
            ivec2 t = layerTexel;
            float clump = hash(ivec3((t + 4096) / 2, layerPlane), 41);
            int shade = clump < 0.28 ? 1 : (clump > 0.74 ? 3 : 2);
            bool openAbove = !mossy(ivec2(0, 1), s, other);
            bool openBelow = !mossy(ivec2(0, -1), s, other);
            if (mossStyle == 1 && rel != vec2(0.0))
            {
                // a pad reads as a body: lit on top, dark underneath
                shade = rel.y > 0.3 ? (clump > 0.5 ? 4 : 3) : (rel.y < -0.35 ? 1 : shade);
            }
            if (openAbove)
            {
                shade = onFloor ? (clump > 0.6 ? 4 : 3) : (clump > 0.62 ? 5 : 4);    // the lit upper edge
            }
            else if (openBelow)
            {
                shade = 0;                       // its own shade underneath
            }
            colour = MOSS[shade];
        }
        else if (mossy(ivec2(0, 1), s, other) || (mossStyle == 1 && mossy(ivec2(0, 2), s, other)))
        {
            colour *= 0.66;                     // the shadow the moss throws on the stone below it
        }
        if (calm > 0.0)
        {
            colour = mix(colour, mix(before, MOSS[2], covered(s) * 0.8), calm);
        }
    }

    return colour;
}
// ---- end of PROBE #1585 ------------------------------------------------------------------------------------------------
