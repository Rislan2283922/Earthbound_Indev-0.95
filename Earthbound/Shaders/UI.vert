#version 330 core
layout (location = 0) in vec3 aPosition;
layout (location = 1) in vec2 aTexCoord;

out vec2 TexCoord;

uniform mat4 model;
uniform vec2 tiling; // Если передаем тайлинг

void main()
{
    gl_Position = model * vec4(aPosition, 1.0);
    // Простая проверка: если tiling = (0,0), используем (1,1)
    vec2 tile = (tiling.x == 0 && tiling.y == 0) ? vec2(1,1) : tiling;
    TexCoord = aTexCoord * tile; 
}