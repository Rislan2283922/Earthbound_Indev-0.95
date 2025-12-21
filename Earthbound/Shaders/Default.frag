#version 330 core

in vec2 texCoord;
in vec3 vertColor;

out vec4 FragColor;

uniform sampler2D texture0;
uniform vec3 fogColor;
uniform float fogDensity;
uniform vec4 overlayColor;

void main() 
{
    vec4 texColor = texture(texture0, texCoord);
    
    if(texColor.a < 0.1) discard;

    vec3 tintedColor = texColor.rgb * vertColor;

    tintedColor = mix(tintedColor, overlayColor.rgb, overlayColor.a);

    float z = gl_FragCoord.z / gl_FragCoord.w; 
    float fogFactor = exp(-pow(z * fogDensity, 2.0));
    fogFactor = clamp(fogFactor, 0.0, 1.0);

    vec3 finalColor = mix(fogColor, tintedColor, fogFactor);

    FragColor = vec4(finalColor, texColor.a);
}