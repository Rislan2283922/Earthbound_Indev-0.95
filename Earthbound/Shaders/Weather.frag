#version 330 core

in vec2 TexCoord;
in vec3 FragPos;
in float VertAlpha; 
in float RandSeed;

out vec4 FragColor;

uniform sampler2D weatherTexture;
uniform vec3 fogColor;
uniform float fogDensity;
uniform vec3 globalLight;

uniform float time;
uniform float fallSpeed;
uniform vec3 weatherColor;
uniform float weatherIntensity;
uniform int isSnow;

void main()
{
    vec2 uv = TexCoord;
    
    // Desynchronize falling animation using the random seed
    float timeOffset = (time * fallSpeed) + (RandSeed * 100.0);
    uv.y -= timeOffset;
    
    // Snowflake rotation logic
    if (isSnow == 1) 
    {
        // Calculate rotation angle based on time and random seed
        float angle = time * 0.8 + (RandSeed * 6.28);
        float s = sin(angle);
        float c = cos(angle);
        
        // Move UV origin to the center of the texture
        uv.x -= 0.5;
        uv.y -= 0.5;
        
        // Apply 2D rotation matrix
        float nx = (uv.x * c) - (uv.y * s);
        float ny = (uv.x * s) + (uv.y * c);
        
        // Move UV origin back
        uv.x = nx + 0.5;
        uv.y = ny + 0.5;
    }

    vec4 texColor = texture(weatherTexture, uv);
    if (texColor.a < 0.1) discard;

    vec3 finalColor = texColor.rgb * weatherColor * globalLight;

    // Apply distance fog
    float dist = gl_FragCoord.z / gl_FragCoord.w;
    float fogFactor = exp(-pow(dist * fogDensity, 2.0));
    fogFactor = clamp(fogFactor, 0.0, 1.0);

    // Apply alpha fading near the ground and general intensity
    float finalAlpha = texColor.a * weatherIntensity * VertAlpha;

    FragColor = vec4(mix(fogColor, finalColor, fogFactor), finalAlpha);
}