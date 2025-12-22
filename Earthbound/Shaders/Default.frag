#version 330 core

in vec2 texCoord;
in vec3 vertColor;

out vec4 FragColor;

uniform sampler2D texture0;
uniform vec3 fogColor;
uniform float fogDensity;
uniform vec4 overlayColor;
uniform vec3 globalLight;

// --- NEW: Flag that indicates whether we are rendering a crack texture ---
uniform int isCrack;

void main()
{
    vec4 texColor = texture(texture0, texCoord);
    
    // 1. Discard fragments with very low alpha (transparent pixels)
    if (texColor.a < 0.1)
        discard;

    // 2. SPECIAL LOGIC FOR CRACK TEXTURES
    if (isCrack == 1)
    {
        // In the crack atlas, cracks are dark and the background is light/gray.
        // If the pixel is brighter than a certain threshold, treat it as background and discard it.
        // This keeps only dark crack lines.
        if (texColor.r > 0.5 && texColor.g > 0.5 && texColor.b > 0.5)
            discard;
    }

    vec3 lighting = vertColor * globalLight;
    
    // Apply lighting to the texture color
    vec3 tintedColor = texColor.rgb * lighting;

    // Apply overlay color (used for damage flash, effects, etc.)
    tintedColor = mix(tintedColor, overlayColor.rgb, overlayColor.a);

    // Fog calculation based on depth
    float z = gl_FragCoord.z / gl_FragCoord.w;
    float fogFactor = exp(-pow(z * fogDensity, 2.0));
    fogFactor = clamp(fogFactor, 0.0, 1.0);

    vec3 finalColor = mix(fogColor, tintedColor, fogFactor);

    FragColor = vec4(finalColor, texColor.a);
}
