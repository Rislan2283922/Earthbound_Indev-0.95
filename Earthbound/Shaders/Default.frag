#version 330 core

in vec2 texCoord;
in vec3 vertColor; // <--- NEW

out vec4 FragColor;

uniform sampler2D texture0;
uniform vec3 fogColor;
uniform float fogDensity;

void main() 
{
    vec4 texColor = texture(texture0, texCoord);
    
    // Transparent check
    if(texColor.a < 0.1) discard;

    // --- APPLY TINT (COLOR) ---
    // Multiply texture color by our vertex color (e.g., Green for grass)
    vec3 tintedColor = texColor.rgb * vertColor;

    // --- FOG CALCULATION ---
    // Simple fog logic
    float z = gl_FragCoord.z / gl_FragCoord.w; 
    float fogFactor = exp(-pow(z * fogDensity, 2.0));
    fogFactor = clamp(fogFactor, 0.0, 1.0);

    // Mix tinted color with fog
    vec3 finalColor = mix(fogColor, tintedColor, fogFactor);

    FragColor = vec4(finalColor, texColor.a);
}