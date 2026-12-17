#version 330

// Fragment shader for the rings of Gorm's roar (issue #1240): a pass over the finished small picture of the world.
// The rings run out from his mouth; inside a ring's band the picture is pushed outwards by a few whole pixels, the
// outer edge is bright stone, behind it lies a thin veil (every second pixel), the inner edge is dark. Hard pixels,
// no blur: every pixel is either copied from another pixel or set to one of three colours. The numbers (when, how big,
// how far) come from the C# side (Rendering/Roar/RoarEffect.cs, from the trial piece design/proben/effekte/gorm-bruellen-1230/).
// Works in the texture's own pixel rows (bottom row first); the centre comes in the same way.

in vec2 fragTexCoord;
in vec4 fragColor;

uniform sampler2D texture0;     // the picture as it was before the pass
uniform vec4 colDiffuse;        // set by raylib, unused
uniform vec2 centre;            // the mouth, in pixels of this texture
uniform int ringCount;          // how many of the rings below are alive
uniform vec4 ringShape[8];      // per ring: outer radius, thickness, displacement, edge width (all in pixels)
uniform vec4 ringTrim[8];       // per ring: veil width (pixels), dark edge width (pixels)
uniform vec3 edgeColour;        // the bright outer edge
uniform vec3 hazeColour;        // the veil
uniform vec3 echoColour;        // the dark inner edge

out vec4 finalColor;

void main()
{
    ivec2 size = textureSize(texture0, 0);
    vec2 pixel = floor(gl_FragCoord.xy);
    vec2 away = pixel + vec2(0.5) - centre;
    float distanceToMouth = length(away);
    vec2 direction = distanceToMouth < 0.001 ? vec2(0.0, 1.0) : away / distanceToMouth;

    ivec2 source = ivec2(pixel);
    bool painted = false;
    vec3 colour = vec3(0.0);

    // Later rings override earlier ones, like in the trial piece.
    for (int i = 0; i < ringCount; i++)
    {
        float outer = ringShape[i].x;
        float thickness = ringShape[i].y;
        float inner = outer - thickness;
        if (distanceToMouth > outer || distanceToMouth < inner)
        {
            continue;
        }

        float displacement = ringShape[i].z;
        float edge = ringShape[i].w;
        source = ivec2(floor(pixel - direction * displacement));
        painted = false;
        if (distanceToMouth > outer - edge)
        {
            painted = true;
            colour = edgeColour;
        }
        else if (distanceToMouth > outer - edge - ringTrim[i].x && mod(pixel.x + pixel.y, 2.0) < 0.5)
        {
            painted = true;
            colour = hazeColour;
        }
        else if (distanceToMouth < inner + ringTrim[i].y)
        {
            painted = true;
            colour = echoColour;
        }
    }

    source = clamp(source, ivec2(0), size - ivec2(1));
    vec4 texel = texelFetch(texture0, source, 0);
    finalColor = painted ? vec4(colour, texel.a) : texel;
}
