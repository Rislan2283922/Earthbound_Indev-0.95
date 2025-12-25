#version 330 core

in vec3 texCoord;
in vec3 vertColor;
in vec2 lightLevels; // x = Sun, y = Block

out vec4 FragColor;

// Array sampler
uniform sampler2DArray textureArray;

uniform vec3 fogColor;
uniform float fogDensity;
uniform vec4 overlayColor;
uniform vec3 globalLight; // We use this as "Sun Intensity" (0.2 at night, 1.0 at day)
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

    // --- VOXEL LIGHTING LOGIC ---
    // Normalize light levels from 0-15 to 0.0-1.0
    float sunLevel = lightLevels.x / 15.0;
    float blockLevel = lightLevels.y / 15.0;

    // Apply global sun intensity (Day/Night cycle) to the sun level
    // globalLight.x is roughly the brightness 0.2 to 1.0
    float sunIntensity = globalLight.x; 
    float dynamicSun = sunLevel * sunIntensity;

    // Combine lights. We take the max of Block light and Dynamic Sun light.
    // We assume a minimum ambient light of 0.05 so it's never pitch black
    float finalLight = max(dynamicSun, blockLevel);
    finalLight = max(finalLight, 0.05);

    // Crack overlays are always full brightness
    if (isCrack == 1) finalLight = 1.0;

    // Apply tint (vertColor contains AO and Biome colors)
    vec3 lighting = vertColor * vec3(finalLight);

    vec3 tintedColor = texColor.rgb * lighting;

    // Color overlay (damage flash)
    tintedColor = mix(tintedColor, overlayColor.rgb, overlayColor.a);

    // Fog
    float z = gl_FragCoord.z / gl_FragCoord.w;
    float fogFactor = exp(-pow(z * fogDensity, 2.0));
    fogFactor = clamp(fogFactor, 0.0, 1.0);

    vec3 finalColor = mix(fogColor, tintedColor, fogFactor);

    FragColor = vec4(finalColor, texColor.a);
}