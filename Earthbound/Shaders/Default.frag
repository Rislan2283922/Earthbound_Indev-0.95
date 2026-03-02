#version 330 core

in vec3 texCoord;
in vec3 vertColor;
in vec2 lightLevels;
in vec3 fragWorldPos;

out vec4 FragColor;

uniform sampler2DArray textureArray;

uniform vec3 fogColor;
uniform float fogDensity;
uniform vec4 overlayColor;
uniform vec3 globalLight;
uniform int isCrack;
uniform float time;
uniform float eyeAdaptation;

uniform float cloudOffsetX;
uniform float cloudOffsetZ;
uniform float cloudiness;
uniform int isCloudRender;

vec3 hsv2rgb(vec3 c)
{
    vec4 K = vec4(1.0, 2.0 / 3.0, 1.0 / 3.0, 3.0);
    vec3 p = abs(fract(c.xxx + K.xyz) * 6.0 - K.www);
    return c.z * mix(K.xxx, clamp(p - K.xxx, 0.0, 1.0), c.y);
}

void main()
{
    // 1. Force cloud rendering
    if (isCloudRender == 1) {
        float dist = gl_FragCoord.z / gl_FragCoord.w;

        // Clouds fade out with distance
        float cloudAlpha = clamp(1.0 - (dist / 800.0), 0.0, 1.0); 
        
        // Slightly tinted by sun color for sunset effect
        vec3 cloudColor = mix(vec3(1.0), globalLight, 0.3);
        
        FragColor = vec4(cloudColor, cloudAlpha);
        return;
    }

    // 2. World rendering
    vec3 myUV = texCoord;
    vec4 texColor = texture(textureArray, myUV);

    if (texColor.a < 0.1 && isCrack == 0) discard;

    // Water animation
    float fractPart = fract(myUV.z);
    if (fractPart > 0.05 && fractPart < 0.15 && isCrack == 0)
    {
        float slope = fract(gl_FragCoord.y);
        if (slope > 0.05 && slope < 0.95)
        {
            myUV.y -= time * 2.5;
            myUV.x += sin(time * 10.0 + gl_FragCoord.z) * 0.05;
        }
        else
        {
            myUV.x += time * 0.1;
            myUV.y += time * 0.1;
        }
        texColor = texture(textureArray, myUV);
    }

    // Crack overlay
    if (isCrack == 1)
    {
        float brightness = (texColor.r + texColor.g + texColor.b) / 3.0;
        if (brightness > 0.4) discard;
        texColor = vec4(0.0, 0.0, 0.0, 1.0);
    }

    // Skybox
    if (vertColor.r > 2.0 && isCrack == 0)
    {
        vec3 rainbow = hsv2rgb(vec3(time * 0.5 + myUV.x + myUV.y, 0.8, 1.0));
        vec3 rgbFinal = texColor.rgb * rainbow;

        float dist = gl_FragCoord.z / gl_FragCoord.w;
        float fogFactor = exp(-pow(dist * fogDensity, 2.0));
        fogFactor = clamp(fogFactor, 0.0, 1.0);

        vec3 result = mix(fogColor, rgbFinal, fogFactor);
        FragColor = vec4(result, texColor.a);
        return;
    }

    // 3. Lighting
    float sunLevel = lightLevels.x;
    float blockLevel = lightLevels.y;

    float sunCurve = 0.0;
    if (sunLevel > 0.0) sunCurve = pow(0.8, 15.0 - sunLevel);
    
    float blockCurve = 0.0;
    if (blockLevel > 0.0) blockCurve = pow(0.8, 15.0 - blockLevel);

    float sunFinal = sunCurve * globalLight.x;

    // Cloud shadow on ground
    if (fragWorldPos.y < 140.0) {
        float scale = 0.008;
        float wx = fragWorldPos.x + cloudOffsetX;
        float wz = fragWorldPos.z + cloudOffsetZ;
        
        float n = sin(wx * scale) + sin(wz * scale) + sin((wx + wz) * scale * 1.2) * 0.5;
        n = n / 2.5;
        
        float threshold = mix(1.0, -0.5, cloudiness); 
       
        if (n > threshold) {
            sunFinal *= 0.85;
        }
    }

    float lightAmt = max(sunFinal, blockCurve);

    float baseAmbient = 0.002;
    float adaptationBoost = (1.0 - eyeAdaptation) * 0.035;
    float finalAmbient = baseAmbient + adaptationBoost;

    float finalIntensity = max(lightAmt, finalAmbient);
    if (isCrack == 1) finalIntensity = 1.0;

    vec3 lighting = vertColor * vec3(finalIntensity);
    vec3 finalObjColor = texColor.rgb * lighting;
    
    finalObjColor = mix(finalObjColor, overlayColor.rgb, overlayColor.a);

    float dist = gl_FragCoord.z / gl_FragCoord.w;
    float fogFactor = exp(-pow(dist * fogDensity, 2.0));
    fogFactor = clamp(fogFactor, 0.0, 1.0);

    vec3 result = mix(fogColor, finalObjColor, fogFactor);

    FragColor = vec4(result, texColor.a);
}