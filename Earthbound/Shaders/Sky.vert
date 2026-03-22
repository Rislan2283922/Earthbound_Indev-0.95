#version 330 core

layout (location = 0) in vec2 aPos;

out vec3 rayDir;

uniform mat4 invViewProj;

void main()
{
    gl_Position = vec4(aPos, 0.999, 1.0);

    vec4 clip = vec4(aPos, 1.0, 1.0);
    vec4 world = invViewProj * clip;
    rayDir = world.xyz / world.w;
}
