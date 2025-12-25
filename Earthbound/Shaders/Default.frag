#version 330 core

in vec3 texCoord;
in vec3 vertColor;

out vec4 FragColor;

// Array sampler
uniform sampler2DArray textureArray;

uniform vec3 fogColor;
uniform float fogDensity;
uniform vec4 overlayColor;
uniform vec3 globalLight;
uniform int isCrack;

void main()
{
    // 1. Sample color from texture
    vec4 texColor = texture(textureArray, texCoord);

    // --- CRACK LOGIC ---
    if (isCrack == 1)
    {
        // Calculate pixel brightness (0.0 - 1.0)
        float brightness = (texColor.r + texColor.g + texColor.b) / 3.0;

        // Discard bright pixels (e.g. light background)
        if (brightness > 0.4)
            discard;

        // Force remaining pixels to pure black for high contrast
        texColor = vec4(0.0, 0.0, 0.0, 1.0);
    }
    else
    {
        // Regular block: discard transparent pixels
        if (texColor.a < 0.1)
            discard;
    }

    // 2. Lighting
    vec3 lighting = vertColor * globalLight;

    // Disable lighting for cracks so they stay sharp and black
    if (isCrack == 1)
        lighting = vec3(1.0);

    vec3 tintedColor = texColor.rgb * lighting;

    // 3. Color overlay (damage flash, etc.)
    tintedColor = mix(tintedColor, overlayColor.rgb, overlayColor.a);

    // 4. Fog
    float z = gl_FragCoord.z / gl_FragCoord.w;
    float fogFactor = exp(-pow(z * fogDensity, 2.0));
    fogFactor = clamp(fogFactor, 0.0, 1.0);

    vec3 finalColor = mix(fogColor, tintedColor, fogFactor);

    FragColor = vec4(finalColor, texColor.a);
}
