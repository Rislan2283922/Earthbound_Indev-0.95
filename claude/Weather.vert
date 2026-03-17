#version 330 core

layout (location = 0) in vec3 aPosition;
layout (location = 1) in vec2 aTexCoord;
layout (location = 2) in float aAlpha;
layout (location = 3) in float aSeed;

out vec2 TexCoord;
out float VertAlpha;
out float RandSeed;

uniform mat4 view;
uniform mat4 projection;

void main() 
{
    gl_Position = vec4(aPosition, 1.0) * view * projection;
    TexCoord  = aTexCoord;
    VertAlpha = aAlpha;
    RandSeed  = aSeed;
}