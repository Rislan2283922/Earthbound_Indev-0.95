#version 330 core

in vec3 texCoord;
in vec3 vertColor;
in vec2 lightLevels; // x = Sun, y = Block

out vec4 FragColor;

uniform sampler2DArray textureArray;

uniform vec3 fogColor;
uniform float fogDensity;
uniform vec4 overlayColor;
uniform vec3 globalLight; // x = Sun Intensity (0.05 night - 1.0 day)
uniform int isCrack;

void main()
{
    vec4 texColor = texture(textureArray, texCoord);

    // --- CRACK LOGIC ---
    if (isCrack == 1)
    {
        float brightness = (texColor.r + texColor.g + texColor.b) / 3.0;
        if (brightness > 0.4) discard;
        texColor = vec4(0.0, 0.0, 0.0, 1.0);
    }
    else
    {
        if (texColor.a < 0.1) discard;
    }

    // --- VOXEL LIGHTING (IMPROVED) ---
    
    // Normalize 0-15 to 0.0-1.0
    float sunVal = lightLevels.x / 15.0;
    float blockVal = lightLevels.y / 15.0;

    // Apply Day/Night cycle to Sun
    float sunFactor = globalLight.x; 
    float dynamicSun = sunVal * sunFactor;

    // Combine lights (Max rule)
    float lightAmt = max(dynamicSun, blockVal);

    // --- GAMMA / CONTRAST ---
    // Make light curve non-linear. This makes shadows darker and lights punchier.
    // pow(x, 1.4) or 2.0 is common.
    float contrastLight = pow(lightAmt, 1.5); 

    // Ambient light (Minimum brightness in pitch black caves)
    // 0.03 is very dark, 0.1 is dim.
    float minAmbient = 0.03; 
    
    // Final light multiplier
    float finalIntensity = max(contrastLight, minAmbient);

    // Crack overlay ignores lighting
    if (isCrack == 1) finalIntensity = 1.0;

    // Apply lighting to vertex color (AO + Biome)
    vec3 lighting = vertColor * vec3(finalIntensity);

    // Multiply texture
    vec3 tintedColor = texColor.rgb * lighting;

    // Damage Overlay
    tintedColor = mix(tintedColor, overlayColor.rgb, overlayColor.a);

    // Fog calculation
    float z = gl_FragCoord.z / gl_FragCoord.w;
    float fogFactor = exp(-pow(z * fogDensity, 2.0));
    fogFactor = clamp(fogFactor, 0.0, 1.0);

    // Apply Fog
    vec3 finalColor = mix(fogColor, tintedColor, fogFactor);

    FragColor = vec4(finalColor, texColor.a);
}