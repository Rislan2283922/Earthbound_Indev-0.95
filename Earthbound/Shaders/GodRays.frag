#version 330 core

in vec2 texCoord;
out vec4 FragColor;

uniform sampler2D sceneColor;
uniform sampler2D sceneDepth;

uniform vec2 sunScreenPos;
uniform float sunIntensity;
uniform vec3 sunRayColor;

const int NUM_SAMPLES = 64;
const float DECAY      = 0.97;
const float WEIGHT     = 0.015;
const float EXPOSURE   = 0.35;
const float DENSITY    = 0.85;

void main()
{
    vec4 scene = texture(sceneColor, texCoord);

    if (sunIntensity < 0.01)
    {
        FragColor = scene;
        return;
    }

    vec2 deltaTexCoord = texCoord - sunScreenPos;
    deltaTexCoord *= (1.0 / float(NUM_SAMPLES)) * DENSITY;

    vec2 uv = texCoord;
    float illuminationDecay = 1.0;
    vec3 color = vec3(0.0);

    for (int i = 0; i < NUM_SAMPLES; i++)
    {
        uv -= deltaTexCoord;
        vec3 sample = texture(sceneColor, uv).rgb;
        float brightness = dot(sample, vec3(0.299, 0.587, 0.114));
        float depth = texture(sceneDepth, uv).r;
        float occlude = depth > 0.9999 ? 1.0 : 0.0;

        color += sample * brightness * occlude * illuminationDecay * WEIGHT;
        illuminationDecay *= DECAY;
    }

    float edgeFade = 1.0 - smoothstep(0.3, 0.7, length(texCoord - 0.5) * 2.0);

    vec3 rays = color * EXPOSURE * sunIntensity * sunRayColor * edgeFade;

    FragColor = vec4(scene.rgb + rays, scene.a);
}