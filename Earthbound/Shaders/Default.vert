#version 430 core

layout (location = 0) in vec3 aPosition;
layout (location = 1) in vec3 aTexCoord;
layout (location = 2) in vec3 aColor;
layout (location = 3) in vec2 aLight;

layout(std430, binding = 0) buffer SSBO {
    uvec2 vertices[];
};

out vec3 texCoord;
out vec3 vertColor;
out vec2 lightLevels;
out vec3 fragWorldPos;

// Use 'flat' to prevent interpolation of flags and bitwise data
flat out vec2 waterFlow;
flat out int isAnimated;

uniform mat4 model;
uniform mat4 view;
uniform mat4 projection;
uniform float time;

uniform int useSSBO; 
uniform vec3 chunkPos;

void main() 
{
    vec3 pos;
    float u, v, layer;
    vec3 col;
    vec2 light;

    if (useSSBO == 1) {
        // Unpack SSBO data
        uvec2 data = vertices[gl_VertexID];
        uint d0 = data.x;
        uint d1 = data.y;

        float lx = (float(d0 & 0xFFu) / 8.0) - 1.0;
        float ly = float((d0 >> 8) & 0xFFFu) / 8.0;
        float lz = (float((d0 >> 20) & 0xFFu) / 8.0) - 1.0;
        u = float((d0 >> 28) & 1u);
        v = float((d0 >> 29) & 1u);
        uint isWater = (d0 >> 30) & 1u;
        uint isLava = (d0 >> 31) & 1u;

        float r = float(d1 & 0xFu) / 15.0;
        float g = float((d1 >> 4) & 0xFu) / 15.0;
        float b = float((d1 >> 8) & 0xFu) / 15.0;
        float sl = float((d1 >> 12) & 0xFu);
        float bl = float((d1 >> 16) & 0xFu);
        layer = float((d1 >> 20) & 0xFFu);
        
        uint rawFlow = (d1 >> 28) & 0xFu;
        waterFlow = vec2(float(rawFlow & 3u) - 1.0, float((rawFlow >> 2) & 3u) - 1.0);

        pos = chunkPos + vec3(lx, ly, lz);
        col = vec3(r, g, b);
        light = vec2(sl, bl);

        if (isWater == 1u) {
            isAnimated = 1;
            pos.y += sin(pos.x * 2.0 + time * 1.5) * 0.04 * cos(pos.z * 2.0 + time * 1.2);
        } else if (isLava == 1u) {
            isAnimated = 2;
        } else {
            isAnimated = 0;
        }

        if (isWater == 1u) {
            isAnimated = 1;
            // Apply physical wave offset
            pos.y += sin(pos.x * 2.0 + time * 1.5) * 0.04 * cos(pos.z * 2.0 + time * 1.2);
        } else {
            isAnimated = 0;
        }
    } else {
        // Standard rendering for entities, items, etc.
        pos = aPosition;
        u = aTexCoord.x;
        v = aTexCoord.y;
        layer = floor(aTexCoord.z);
        
        float fractPart = fract(aTexCoord.z);
        if (fractPart > 0.05 && fractPart < 0.15) {
            isAnimated = 1;
            // Apply physical wave offset for items
            pos.y += sin(pos.x * 2.0 + time * 1.5) * 0.04 * cos(pos.z * 2.0 + time * 1.2);
        } else {
            isAnimated = 0;
        }
        col = aColor;
        light = aLight;

        // Prevent undefined behavior for non-SSBO objects
        waterFlow = vec2(0.0); 
    }

    vec4 worldPosition = vec4(pos, 1.0) * model;
    fragWorldPos = worldPosition.xyz;
    gl_Position = worldPosition * view * projection;

    texCoord = vec3(u, v, layer);
    vertColor = col;
    lightLevels = light;
}