#version 330 core

layout (location = 0) in vec3 aPosition;
layout (location = 1) in vec3 aTexCoord;
layout (location = 2) in vec3 aColor;
layout (location = 3) in vec2 aLight;

out vec3 texCoord;
out vec3 vertColor;
out vec2 lightLevels;
out vec3 fragWorldPos;

uniform mat4 model;
uniform mat4 view;
uniform mat4 projection;
uniform float time;

void main() 
{
    vec3 pos = aPosition;

    float fractPart = fract(aTexCoord.z);
    if (fractPart > 0.05 && fractPart < 0.15)
    {
        pos.y += sin(pos.x * 2.0 + time * 3.0) * 0.05 *
                 cos(pos.z * 2.0 + time * 2.0);
    }

    vec4 worldPosition = vec4(pos, 1.0) * model;
    fragWorldPos = worldPosition.xyz;
    
    gl_Position = worldPosition * view * projection;

    texCoord = aTexCoord;
    vertColor = aColor;
    lightLevels = aLight;
}