#version 330 core
layout (location = 0) in vec3 aPosition;
layout (location = 1) in vec2 aTexCoord;

out vec2 TexCoord;

uniform mat4 model;
uniform vec2 tiling; 

void main()
{
    gl_Position = model * vec4(aPosition, 1.0);
    
    // Если тайлинг (0,0) или (1,1), оставляем как есть
    vec2 tile = (tiling.x <= 0.001 || tiling.y <= 0.001) ? vec2(1.0, 1.0) : tiling;
    TexCoord = aTexCoord * tile; 
}