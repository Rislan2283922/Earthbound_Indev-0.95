#version 330 core

in vec3 vertColor;
out vec4 FragColor;

uniform vec3 fogColor;
uniform float fogDensity;
uniform vec3 globalLight;

void main()
{
    float dist = gl_FragCoord.z / gl_FragCoord.w;
    float fogFactor = exp(-pow(dist * (fogDensity * 0.5), 2.0));
    fogFactor = clamp(fogFactor, 0.0, 1.0);

    vec3 litCloudColor = vertColor * globalLight;
    
    litCloudColor = mix(litCloudColor, fogColor, 0.4);

    vec3 result = mix(fogColor, litCloudColor, fogFactor);
    FragColor = vec4(result, 0.85); 
}