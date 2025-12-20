#version 330 core
out vec4 FragColor;

in vec2 TexCoord;

uniform sampler2D uiTexture;
uniform vec3 colorTint;
uniform float alpha;

void main()
{
    vec4 texColor = texture(uiTexture, TexCoord);
    if(texColor.a < 0.05) discard;
    FragColor = texColor * vec4(colorTint, alpha);
}