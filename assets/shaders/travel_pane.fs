#version 330

// The mirror pane that passes through a traveller (issue #1808, src/SilverAndAsh.Game/Rendering/TravelPaneView.cs).
// Drawn over the finished world of the place reached, in the pixels of the small picture; texture0 is the last
// picture of the place left, without the hands. Behind the first edge that place is its own reflection - turned round
// and silver; behind the second one nothing is drawn, so the destination shows. Where the edges are, and when, comes
// from Core/Presentation/TravelPane.cs.

uniform sampler2D texture0;
uniform vec2 size;          // the small picture, in pixels
uniform float first;        // where the edges cross the middle line, in pixels from the left
uniform float second;
uniform int secondRuns;     // 0: the second edge has not started
uniform float glint;        // where the stripes of light stand on the glass
uniform float slant;        // pixels to the right for every pixel down

out vec4 finalColor;

// The ramp "Eisen" of assets/palette/hauptpalette.json.
const vec3 iron[8] = vec3[8](
    vec3(20.0, 18.0, 28.0), vec3(38.0, 36.0, 56.0), vec3(55.0, 57.0, 84.0), vec3(73.0, 83.0, 112.0),
    vec3(92.0, 112.0, 140.0), vec3(126.0, 144.0, 165.0), vec3(163.0, 175.0, 187.0), vec3(198.0, 205.0, 210.0));

// The brightness of each step of the ramp, as the reflection picks them.
const float steps[8] = float[8](19.0, 39.0, 59.0, 83.0, 108.0, 141.0, 172.0, 204.0);

// 4 x 4 ordered pattern, as in level.fs.
const float dots[16] = float[16](0.0, 8.0, 2.0, 10.0, 12.0, 4.0, 14.0, 6.0, 3.0, 11.0, 1.0, 9.0, 15.0, 7.0, 13.0, 5.0);

float dot4(int x, int y)
{
    return (dots[((y & 3) * 4) + (x & 3)] + 0.5) / 16.0;
}

// 5 bits per channel with the pattern, as level.fs rasterises the world.
vec4 dithered(vec3 colour, int x, int y)
{
    return vec4(min(vec3(31.0), floor((colour / 255.0 * 31.0) + dot4(x, y))) / 31.0, 1.0);
}

// The old pixel as one step of the iron ramp, turned left to right, no brighter than about 1.15 of what it was; the
// pattern in cells of 2 x 2 pixels.
vec4 silver(int x, int y, int row)
{
    vec3 old = texelFetch(texture0, ivec2(int(size.x) - 1 - x, row), 0).rgb * 255.0;
    float light = 1.15 * dot(old, vec3(0.299, 0.587, 0.114));
    int low = 0;
    while (low < 6 && steps[low + 1] <= light)
    {
        low++;
    }

    float part = clamp((light - steps[low]) / (steps[low + 1] - steps[low]), 0.0, 1.0);
    return dithered(iron[part > dot4(x / 2, y / 2) ? low + 1 : low], x, y);
}

// The bevel of the pane: a bright ridge and a shadow ahead of it.
vec4 bevel(float distance, int x, int y)
{
    return dithered(distance < -2.0 ? iron[5] : distance < 2.0 ? iron[7] : distance < 6.0 ? iron[6] : iron[0], x, y);
}

void main()
{
    int x = int(gl_FragCoord.x);
    int row = int(gl_FragCoord.y);          // the picture is stored bottom up
    int y = int(size.y) - 1 - row;          // counted from the top, as the pattern of the edges
    float lean = slant * (float(y) - (size.y / 2.0));

    if (secondRuns != 0)
    {
        float toSecond = float(x) - (second + lean);
        if (toSecond < -6.0)
        {
            discard;
        }

        if (toSecond < 12.0)
        {
            finalColor = bevel(toSecond, x, y);
            return;
        }
    }

    float toFirst = float(x) - (first + lean);
    if (toFirst >= 12.0)
    {
        finalColor = vec4(texelFetch(texture0, ivec2(x, row), 0).rgb, 1.0);
        return;
    }

    if (toFirst >= -6.0)
    {
        finalColor = bevel(toFirst, x, y);
        return;
    }

    // The two slanting stripes that mean "glass" in pixel pictures; they travel with the pane.
    float along = glint - (float(x) + (0.9 * (float(y) - (size.y / 2.0))));
    bool stripe = (((x / 3) + (y / 3)) % 2 == 0) && ((along > 170.0 && along < 215.0) || (along > 235.0 && along < 248.0));
    finalColor = stripe ? dithered(iron[((x + y) & 3) < 2 ? 6 : 5], x, y) : silver(x, y, row);
}
