#version 330

// Fragment shader for the small turning picture of a weapon in the HUD and the inventory (issue #838).
// The model is drawn fineSteps times finer than the picture; here every pixel of the picture takes the mean colour of
// the fine pixels the model covers in its block - or nothing, if fewer than coveredToSet are covered. So thin parts
// (a blade seen edge-on) neither vanish nor flicker, and the picture keeps hard pixels at every window size.
// The numbers come from SilverAndAsh.Core.Presentation.WeaponPicture.

in vec2 fragTexCoord;
in vec4 fragColor;

uniform sampler2D texture0;    // the fine picture: alpha 1 where the model is, 0 elsewhere
uniform vec4 colDiffuse;       // tint (set by raylib)
uniform int fineSteps;         // fine pixels per pixel of the picture, per side
uniform int coveredToSet;      // a pixel is set from this many covered fine pixels on

uniform float bright;          // how much brighter than lit the picture is shown (1 for the weapons)

out vec4 finalColor;

void main()
{
    ivec2 size = textureSize(texture0, 0);
    ivec2 fine = clamp(ivec2(floor(fragTexCoord * vec2(size))), ivec2(0), size - ivec2(1));
    ivec2 block = (fine / fineSteps) * fineSteps;

    vec3 sum = vec3(0.0);
    int covered = 0;
    for (int y = 0; y < fineSteps; y++)
    {
        for (int x = 0; x < fineSteps; x++)
        {
            vec4 texel = texelFetch(texture0, block + ivec2(x, y), 0);
            if (texel.a > 0.5)
            {
                sum += texel.rgb;
                covered++;
            }
        }
    }

    if (covered < coveredToSet)
    {
        discard;
    }

    finalColor = vec4(min(sum / float(covered) * bright, vec3(1.0)), 1.0) * colDiffuse * fragColor;
}
