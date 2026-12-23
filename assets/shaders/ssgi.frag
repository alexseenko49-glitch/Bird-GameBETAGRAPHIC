#version 330 core
// Super / Extreme: ambient occlusion (a) and one bounce of light between visible surfaces (rgb), half resolution. ASCII only.
// Noise is spread over frames and removed by the temporal pass.
in vec2 vUV;
uniform sampler2D uDepth;
uniform sampler2D uScene;
uniform vec4 uProj;        // near, far, tan(fovX/2), tan(fovY/2)
uniform vec2 uTexel;       // 1 / depth texture size
uniform int uSamples;
uniform float uFrame;
uniform float uReach;      // 1 = Extreme: trees and rocks out to 420 m keep their contact with the ground
out vec4 FragColor;

float linearDepth(float d) { float z = d * 2.0 - 1.0; return uProj.x * uProj.y / (uProj.y - z * (uProj.y - uProj.x)); }
vec3 viewPos(vec2 uv) { float v = linearDepth(texture(uDepth, uv).r); vec2 n = uv * 2.0 - 1.0; return vec3(n.x * uProj.z * v, n.y * uProj.w * v, -v); }
float ign(vec2 p) { return fract(52.9829189 * fract(dot(p, vec2(0.06711056, 0.00583715)))); }

void main()
{
    if (texture(uDepth, vUV).r > 0.99999) { FragColor = vec4(0.0, 0.0, 0.0, 1.0); return; }
    vec3 P = viewPos(vUV);
    vec3 px = viewPos(vUV + vec2(uTexel.x, 0.0)) - P, nx = P - viewPos(vUV - vec2(uTexel.x, 0.0));
    vec3 py = viewPos(vUV + vec2(0.0, uTexel.y)) - P, ny = P - viewPos(vUV - vec2(0.0, uTexel.y));
    vec3 N = normalize(cross(abs(px.z) < abs(nx.z) ? px : nx, abs(py.z) < abs(ny.z) ? py : ny));
    float dist = -P.z;
    float fade = 1.0 - smoothstep(mix(70.0, 260.0, uReach), mix(160.0, 420.0, uReach), dist);
    if (fade <= 0.0) { FragColor = vec4(0.0, 0.0, 0.0, 1.0); return; }
    // two scales in one pattern: contact (cm) to room size (m)
    float R = 2.2 * (1.0 + dist * 0.015);
    float rUV = min(R / (dist * uProj.w) * 0.5, 0.25);
    float ang = (ign(gl_FragCoord.xy) + uFrame * 0.618034) * 6.2831853;
    float jit = ign(gl_FragCoord.yx + 17.0 + uFrame * 3.1);
    float occ = 0.0;
    vec3 gi = vec3(0.0);
    for (int i = 0; i < 24; i++)
    {
        if (i >= uSamples) break;
        float t = (float(i) + jit) / float(uSamples);
        t *= t;
        float a = ang + float(i) * 2.399963;
        vec2 uv = vUV + vec2(cos(a) * uProj.w / uProj.z, sin(a)) * (rUV * t + uTexel.y);
        if (uv.x <= 0.0 || uv.y <= 0.0 || uv.x >= 1.0 || uv.y >= 1.0) continue;
        vec3 Q = viewPos(uv) - P;
        float l2 = dot(Q, Q);
        float c = max(dot(N, Q) / sqrt(l2 + 1e-4) - 0.12, 0.0);
        float w = c / (1.0 + l2 / (R * R * 0.12)) * max(1.0 - l2 / (R * R * 2.0), 0.0);
        occ += w;
        gi += min(textureLod(uScene, uv, 0.0).rgb, vec3(4.0)) * w;
    }
    float k = 2.0 / float(uSamples);
    FragColor = vec4(gi * k * fade, mix(1.0, clamp(1.0 - occ * k, 0.0, 1.0), fade));
}
