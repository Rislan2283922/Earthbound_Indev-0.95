#version 330 core

in vec2 TexCoord;
in float VertAlpha;
in float RandSeed;

out vec4 FragColor;

uniform sampler2D weatherTexture;
uniform vec3 fogColor;
uniform float fogDensity;
uniform vec3 globalLight;
uniform float weatherIntensity;
uniform vec3 weatherColor;
uniform int isSnow;
uniform float time;

void main()
{
    vec2 uv = TexCoord;

    if (isSnow == 1)
    {
        float angle = time * (0.4 + RandSeed * 0.5) + RandSeed * 6.2831;
        float s = sin(angle), c = cos(angle);
        uv -= 0.5;
        uv = vec2(uv.x * c - uv.y * s, uv.x * s + uv.y * c);
        uv += 0.5;
    }

    vec4 texColor = texture(weatherTexture, uv);
    if (texColor.a < 0.05) discard;

    vec3 finalColor = texColor.rgb * weatherColor * globalLight;

    float dist = gl_FragCoord.z / gl_FragCoord.w;
    float fogFactor = exp(-pow(dist * fogDensity, 2.0));
    fogFactor = clamp(fogFactor, 0.0, 1.0);

    float alpha = texColor.a * weatherIntensity * VertAlpha;
    FragColor = vec4(mix(fogColor, finalColor, fogFactor), alpha);
}