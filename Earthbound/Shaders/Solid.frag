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
uniform float eyeAdaptation;

void main()
{
    vec3 myUV = texCoord;
    myUV.z = round(myUV.z);
    vec4 texColor = texture(textureArray, myUV);

    if (texColor.a < 0.1) discard;

    float sunLevel = lightLevels.x;
    float blockLevel = lightLevels.y;

    float sunCurve = sunLevel > 0.0 ? pow(0.8, 15.0 - sunLevel) : 0.0;
    float blockCurve = blockLevel > 0.0 ? pow(0.8, 15.0 - blockLevel) : 0.0;

    float sunFinal = sunCurve * globalLight.x;
    float lightAmt = max(sunFinal, blockCurve);
    
    float finalAmbient = 0.002 + ((1.0 - eyeAdaptation) * 0.035);
    float finalIntensity = max(lightAmt, finalAmbient);

    vec3 finalObjColor = texColor.rgb * vertColor * finalIntensity;
    finalObjColor = mix(finalObjColor, overlayColor.rgb, overlayColor.a);

    float dist = gl_FragCoord.z / gl_FragCoord.w;
    float fogFactor = clamp(exp(-pow(dist * fogDensity, 2.0)), 0.0, 1.0);

    FragColor = vec4(mix(fogColor, finalObjColor, fogFactor), texColor.a);
}