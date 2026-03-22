#version 330 core

in vec3 rayDir;
out vec4 FragColor;

uniform vec3 skyColorZenith;
uniform vec3 skyColorHorizon;
uniform vec3 skyColorGround;

uniform vec3 sunDirection;
uniform vec3 sunColor;
uniform float sunIntensity;

uniform float rainIntensity;

void main()
{
    vec3 dir = normalize(rayDir);

    float upFactor   = max(dir.y, 0.0);
    float downFactor = max(-dir.y, 0.0);

    float horizonBlend = 1.0 - upFactor - downFactor;
    horizonBlend = clamp(horizonBlend, 0.0, 1.0);

    vec3 skyColor = mix(skyColorHorizon, skyColorZenith, pow(upFactor, 0.6));
    skyColor = mix(skyColor, skyColorGround, pow(downFactor, 0.4));
    float cosAngle = dot(dir, normalize(sunDirection));
    cosAngle = clamp(cosAngle, 0.0, 1.0);

    float glow = pow(cosAngle, 6.0) * sunIntensity;

    float halo = pow(cosAngle, 32.0) * sunIntensity * 1.5;

    float glowMask = 1.0 - upFactor * 0.7;
    skyColor += sunColor * (glow + halo) * glowMask;

    vec3 rainColor = vec3(0.42, 0.46, 0.52);
    skyColor = mix(skyColor, rainColor, rainIntensity * 0.75);

    FragColor = vec4(clamp(skyColor, 0.0, 1.0), 1.0);
}
