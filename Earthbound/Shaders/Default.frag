#version 330 core

in vec3 texCoord;
in vec3 vertColor;
in vec2 lightLevels; // x = Sun (0-15), y = Block (0-15)

out vec4 FragColor;

uniform sampler2DArray textureArray;

uniform vec3 fogColor;
uniform float fogDensity;
uniform vec4 overlayColor;
uniform vec3 globalLight; // x = Sun intensity (0.05 night -> 1.0 day)
uniform int isCrack;

void main()
{
    vec4 texColor = texture(textureArray, texCoord);

    // --- CRACK OVERLAY ---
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

    // --- REALISTIC LIGHTING ---
    
    float sunRaw = lightLevels.x / 15.0;
    float blockRaw = lightLevels.y / 15.0;

    // Sun depends on time of day
    float sunFinal = sunRaw * globalLight.x;

    // Mix lighting (take the brightest source)
    float lightAmt = max(sunFinal, blockRaw);

    // --- GAMMA / SOFTNESS ---
    // 1.0 = Linear (flat)
    // 2.2 = High contrast (black shadows)
    // 1.4 = Golden middle ground (soft shadows, but dark caves)
    float contrast = pow(lightAmt, 1.4);

    // --- AMBIENT (Minimum light) ---
    // During the day shadows are brighter (atmospheric scattering).
    // At night shadows are black.
    // If globalLight.x (day) = 1.0 -> ambient = 0.15 (soft shadows)
    // If globalLight.x (night) = 0.05 -> ambient = 0.02 (darkness)
    float dayAmbient = 0.15 * globalLight.x; 
    float minAmbient = max(0.02, dayAmbient);

    // Final brightness
    float finalIntensity = max(contrast, minAmbient);

    // Cracks are always visible
    if (isCrack == 1) finalIntensity = 1.0;

    // Apply lighting + biome color (AO)
    vec3 lighting = vertColor * vec3(finalIntensity);
    vec3 finalObjColor = texColor.rgb * lighting;

    // Damage (red screen overlay)
    finalObjColor = mix(finalObjColor, overlayColor.rgb, overlayColor.a);

    // Fog
    float dist = gl_FragCoord.z / gl_FragCoord.w;
    float fogFactor = exp(-pow(dist * fogDensity, 2.0));
    fogFactor = clamp(fogFactor, 0.0, 1.0);

    vec3 result = mix(fogColor, finalObjColor, fogFactor);

    FragColor = vec4(result, texColor.a);
}
