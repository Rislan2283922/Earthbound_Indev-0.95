#version 330 core

in vec2 texCoord;
in vec3 fragPos; // Need World Position for Fog
in float visibility; // Optional if computing fog in vertex

out vec4 FragColor;

uniform sampler2D texture0;

// Fog Uniforms
uniform vec3 fogColor;
uniform float fogDensity;

// Camera Position (you need to pass this uniform in Game.cs if you want precise distance)
// But for simple fog, we can use gl_FragCoord.z or simple distance approximation

void main() 
{
    vec4 texColor = texture(texture0, texCoord);
    
    // Alpha Test (Transparency)
    // Water is usually semi-transparent in texture (alpha < 1.0)
    // If your water texture is solid, you can force alpha here:
    // if (texColor.b > 0.8 && texColor.r < 0.5) texColor.a = 0.6; 
    
    if(texColor.a < 0.1) discard;

    // --- FOG CALCULATION (Exponential) ---
    // Calculate depth based on fragment coord Z (non-linear) 
    // better: pass 'view' space depth from vertex shader. 
    // simpler approximation:
    float z = gl_FragCoord.z / gl_FragCoord.w; 
    
    float fogFactor = exp(-pow(z * fogDensity, 2.0));
    fogFactor = clamp(fogFactor, 0.0, 1.0);

    // Mix Texture color with Fog Color
    vec3 finalColor = mix(fogColor, texColor.rgb, fogFactor);

    FragColor = vec4(finalColor, texColor.a);
}