#version 330 core
out vec4 FragColor;

in vec2 TexCoord;

uniform sampler2D uiTexture;
uniform vec3 colorTint; // Возможность покрасить полоску (например, в зеленый)

void main()
{
    vec4 texColor = texture(uiTexture, TexCoord);
    
    // Если текстура почти прозрачная (или белая для полоски), накладываем тинт
    if(texColor.a < 0.1) discard;
    
    FragColor = texColor * vec4(colorTint, 1.0);
}