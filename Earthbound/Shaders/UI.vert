#version 330 core
layout (location = 0) in vec3 aPosition;
layout (location = 1) in vec2 aTexCoord;

out vec2 TexCoord;

uniform mat4 model;
uniform vec2 tiling; // Множитель для повторения текстуры

void main()
{
    gl_Position = vec4(aPosition, 1.0) * model;
    // Если tiling > 1, текстура будет повторяться
    TexCoord = aTexCoord * tiling; 
}