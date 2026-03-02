#version 330 core

in vec3 vertColor;
out vec4 FragColor;

uniform vec3 fogColor;
uniform float fogDensity;

void main()
{
    float dist = gl_FragCoord.z / gl_FragCoord.w;
    float fogFactor = exp(-pow(dist * (fogDensity * 0.5), 2.0));
    fogFactor = clamp(fogFactor, 0.0, 1.0);

    vec3 result = mix(fogColor, vertColor, fogFactor);
    FragColor = vec4(result, 0.85); 
}