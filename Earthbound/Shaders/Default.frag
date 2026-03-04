#version 330 core

in vec3 texCoord;
in vec3 vertColor;
in vec2 lightLevels;
in vec3 fragWorldPos;

// Must match the vertex shader exactly
flat in vec2 waterFlow;
flat in int isAnimated;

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
    if (isCloudRender == 1) {
        float dist = gl_FragCoord.z / gl_FragCoord.w;
        float cloudAlpha = clamp(1.0 - (dist / 800.0), 0.0, 1.0); 
        vec3 cloudColor = mix(vec3(1.0), globalLight, 0.3);
        FragColor = vec4(cloudColor, cloudAlpha);
        return;
    }

    vec3 myUV = texCoord;
    myUV.z = round(myUV.z);
    vec4 texColor;

    // OPTIMIZATION: Compute derivatives OUTSIDE the 'if' statement!
    // Doing this inside 'if (isAnimated == 1)' causes massive FPS drops on many GPUs.
    vec3 dx = dFdx(fragWorldPos);
    vec3 dy = dFdy(fragWorldPos);

    if (isAnimated == 1 && isCrack == 0)
    {
        vec3 normal = normalize(cross(dx, dy));
        vec3 absN = abs(normal);

        vec2 waterUV;
        vec2 scrollOffset = vec2(0.0);
        float flowSpeed = length(waterFlow);
        
        // Speed of the texture scrolling
        float scrollSpeed = flowSpeed > 0.1 ? 1.5 : 0.05; 

        if (absN.y > absN.x && absN.y > absN.z) {
            // Top and Bottom faces
            waterUV = fragWorldPos.xz;
            vec2 flowDir = flowSpeed > 0.1 ? normalize(waterFlow) : vec2(0.5, 0.5);
            scrollOffset = flowDir * time * scrollSpeed;
        } else if (absN.x > absN.z) {
            // Side faces (Waterfall)
            waterUV = fragWorldPos.zy;
            scrollOffset = vec2(0.0, time * 2.0);
        } else {
            // Side faces (Waterfall)
            waterUV = fragWorldPos.xy;
            scrollOffset = vec2(0.0, time * 2.0);
        }

        // Apply physical wave
        float wave = sin(fragWorldPos.x * 2.0 + time * 1.5) * 0.015 + 
                     cos(fragWorldPos.z * 2.0 + time * 1.2) * 0.015;
        waterUV.x += wave;
        waterUV -= scrollOffset; 

        // Crossfade animation speed
        float animSpeed = flowSpeed > 0.1 ? 6.0 : 2.0; 
        float frameTime = time * animSpeed;
        int currentFrame = int(floor(frameTime)) % 6; 
        int nextFrame = (currentFrame + 1) % 6;
        float blendFactor = fract(frameTime);

        // Sample layers
        vec3 uv1 = vec3(fract(waterUV), myUV.z + float(currentFrame));
        vec3 uv2 = vec3(fract(waterUV), myUV.z + float(nextFrame));

        vec4 texColor1 = texture(textureArray, uv1);
        vec4 texColor2 = texture(textureArray, uv2);

        texColor = mix(texColor1, texColor2, blendFactor);

        // Color tint
        vec3 scWaterColor = vec3(0.1, 0.45, 0.85);
        texColor.rgb *= scWaterColor;
        texColor.a *= 0.85; 
    }
    else
    {
        texColor = texture(textureArray, myUV);
    }

    // FIX: Lowered alpha threshold so transparent ice doesn't disappear
    if (texColor.a < 0.01 && isCrack == 0) discard;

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

    // Lighting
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