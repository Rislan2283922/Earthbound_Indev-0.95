#version 330 core

in vec2 TexCoord;
in vec3 FragPos;

out vec4 FragColor;

uniform sampler2D weatherTexture;
uniform vec3 fogColor;
uniform float fogDensity;
uniform vec3 globalLight;

uniform float time;
uniform float fallSpeed;
uniform vec3 weatherColor;
uniform float weatherIntensity;

void main()
{
    // Scroll texture downwards to simulate falling
    vec2 scrollUV = TexCoord;
    scrollUV.y -= time * fallSpeed;
    
    // Add slight horizontal sway for snow
    if (fallSpeed < 1.0) {
        scrollUV.x += sin(time + FragPos.y * 0.1) * 0.05;
    }

    vec4 texColor = texture(weatherTexture, scrollUV);
    if (texColor.a < 0.1) discard;

    vec3 finalColor = texColor.rgb * weatherColor * globalLight;

    // Apply fog
    float dist = gl_FragCoord.z / gl_FragCoord.w;
    float fogFactor = exp(-pow(dist * fogDensity, 2.0));
    fogFactor = clamp(fogFactor, 0.0, 1.0);

    FragColor = vec4(mix(fogColor, finalColor, fogFactor), texColor.a * weatherIntensity);
}