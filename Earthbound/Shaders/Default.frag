#version 330 core

in vec2 texCoord;
in vec3 vertColor;

out vec4 FragColor;

uniform sampler2D texture0;
uniform vec3 fogColor;
uniform float fogDensity;
uniform vec4 overlayColor;
uniform vec3 globalLight; 

// Flag: 1 = render crack texture, 0 = render normal block
uniform int isCrack; 

void main() 
{
    vec4 texColor = texture(texture0, texCoord);
    
    // Discard fully transparent pixels
    if(texColor.a < 0.1) discard;

    // --- CRACK LOGIC ---
    if (isCrack == 1) 
    {
        // Compute pixel brightness.
        // In Minecraft-style textures, the gray background is usually around 0.5.
        // Cracks are dark (close to 0.0).
        
        // If the average pixel brightness is above 0.35 (gray background or noise),
        // discard it. Keep only dark crack lines.
        float brightness = (texColor.r + texColor.g + texColor.b) / 3.0;
        
        if (brightness > 0.35) discard;
    }
    // ------------------

    vec3 lighting = vertColor * globalLight;
    vec3 tintedColor = texColor.rgb * lighting;

    // Apply overlay color (damage / effects)
    tintedColor = mix(tintedColor, overlayColor.rgb, overlayColor.a);

    // Fog calculation based on depth
    float z = gl_FragCoord.z / gl_FragCoord.w; 
    float fogFactor = exp(-pow(z * fogDensity, 2.0));
    fogFactor = clamp(fogFactor, 0.0, 1.0);

    vec3 finalColor = mix(fogColor, tintedColor, fogFactor);

    FragColor = vec4(finalColor, texColor.a);
}
