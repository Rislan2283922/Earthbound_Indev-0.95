#version 330 core
layout (location = 0) in vec3 aPosition;
layout (location = 1) in vec2 aTexCoord;
layout (location = 2) in vec3 aColor; // <--- NEW: Vertex Color

out vec2 texCoord;
out vec3 vertColor; // <--- Pass to Fragment

uniform mat4 model;
uniform mat4 view;
uniform mat4 projection;

void main() 
{
    gl_Position = vec4(aPosition, 1.0) * model * view * projection;
    texCoord = aTexCoord;
    vertColor = aColor; // <--- Pass it
}