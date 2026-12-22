#version 330 core
// Sunlight scattered by the air near the camera: the view ray is marched through the shadow cascades, half resolution.
in vec2 vUV;
#include "common.glsl"
#include "shadows.glsl"
uniform sampler2D uDepth;
uniform mat4 uInvViewProj;
uniform float uShafts;
uniform float uFrame;
uniform int uSteps;
out vec4 FragColor;
float ign(vec2 p) { return fract(52.9829189 * fract(dot(p, vec2(0.06711056, 0.00583715)))); }
float lit(vec3 P)
{
    float depth = dot(P - uCameraPos, uCamForward);
    int c = depth > uCascadeFar.x ? 1 : 0;
    if (depth > uCascadeFar.y) c = 2;
    if (depth > uCascadeFar.z) c = 3;
    if (c >= uShadowCount) return 1.0;
    vec4 sp = uShadowMatrix[c] * vec4(P, 1.0);
    vec3 u = sp.xyz * 0.5 + 0.5;
    if (u.x < 0.0 || u.y < 0.0 || u.x > 1.0 || u.y > 1.0 || u.z >= 1.0) return 1.0;
    return texture(uShadowMap, vec4(u.xy, float(c), u.z));
}
void main()
{
    vec4 w = uInvViewProj * vec4(vUV * 2.0 - 1.0, texture(uDepth, vUV).r * 2.0 - 1.0, 1.0);
    vec3 d = w.xyz / w.w - uCameraPos;
    float len = min(length(d), 140.0);
    vec3 rd = normalize(d);
    float cosT = dot(rd, uSunDir), g = 0.72;
    float phase = mix(0.0796, (1.0 - g * g) / (12.566 * pow(1.0 + g * g - 2.0 * g * cosT, 1.5)), 0.85);
    float dt = len / float(uSteps), t = dt * fract(ign(gl_FragCoord.xy) + uFrame * 0.618034);
    float tau = 0.0, sum = 0.0;
    float base = 0.0012 * uShafts, low = uFogParams.y * 2.0 * uShafts;
    for (int i = 0; i < 32; i++)
    {
        if (i >= uSteps) break;
        vec3 P = uCameraPos + rd * t;
        float sigma = base + low * exp(-uFogParams.z * max(P.y - uFogParams.w, -10.0));
        float dT = sigma * dt;
        sum += exp(-tau - dT * 0.5) * dT * (uShadowCount > 0 ? lit(P) : 1.0);
        tau += dT;
        t += dt;
    }
    // uSunColor is irradiance / pi
    FragColor = vec4(uSunColor * PI * phase * sum * uHazeTint, 1.0 - exp(-tau));
}
