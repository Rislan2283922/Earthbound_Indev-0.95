#version 330 core

layout (location = 0) in vec3 aPosition;
layout (location = 1) in vec2 aTexCoord;
layout (location = 2) in float aAlpha;
layout (location = 3) in float aSeed;

out vec2 TexCoord;
out vec3 FragPos;
out float VertAlpha;
out float RandSeed;

uniform mat4 view;
uniform mat4 projection;
uniform float time;

void main() 
{
    vec3 pos = aPosition;
    
    // Calculate wind sway based on time, vertex height, and random seed
    // Higher vertices (aTexCoord.y > 0) will sway more than ground vertices
    float sway = sin(time * 1.5 + (aSeed * 10.0)) * aTexCoord.y * 0.4;
    pos.x += sway;
    pos.z += sway * 0.5;

    vec4 worldPos = vec4(pos, 1.0);
    FragPos = worldPos.xyz;
    gl_Position = worldPos * view * projection;
    
    TexCoord = aTexCoord;
    VertAlpha = aAlpha;
    RandSeed = aSeed;
}