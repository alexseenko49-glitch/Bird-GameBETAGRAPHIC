#version 330 core
// BIRD ENGINE - Super preset: screen-space ambient occlusion (R) + sun light-shaft mask (G), half resolution.
// Depth comes from a D3D-style projection stored by GL as d = z * 0.5 + 0.5. ASCII only.
in vec2 vUV;
uniform sampler2D uDepth;
uniform vec4 uProj;        // near, far, tan(fovX/2), tan(fovY/2)
uniform vec2 uTexel;       // 1 / depth texture size
uniform vec3 uSunUV;       // xy = sun position in UV, z = visibility (0 = no shafts)
uniform float uAORadius;   // metres
uniform int uAOSamples;    // 12 (Super) / 24 (Extreme)
uniform int uShaftSteps;   // 28 (Super) / 64 (Extreme)
out vec4 FragColor;

float linearDepth(float d)
{
    float z = d * 2.0 - 1.0;
    float n = uProj.x, f = uProj.y;
    return n * f / (f - z * (f - n));
}

vec3 viewPos(vec2 uv)
{
    float v = linearDepth(texture(uDepth, uv).r);
    vec2 ndc = uv * 2.0 - 1.0;
    return vec3(ndc.x * uProj.z * v, ndc.y * uProj.w * v, -v);
}

float hash12(vec2 p)
{
    vec3 p3 = fract(vec3(p.xyx) * 0.1031);
    p3 += dot(p3, p3.yzx + 33.33);
    return fract((p3.x + p3.y) * p3.z);
}

void main()
{
    float d = texture(uDepth, vUV).r;
    float ao = 1.0;
    if (d < 0.99999)
    {
        vec3 P = viewPos(vUV);
        vec3 px = viewPos(vUV + vec2(uTexel.x, 0.0)) - P;
        vec3 nx = P - viewPos(vUV - vec2(uTexel.x, 0.0));
        vec3 py = viewPos(vUV + vec2(0.0, uTexel.y)) - P;
        vec3 ny = P - viewPos(vUV - vec2(0.0, uTexel.y));
        vec3 dx = abs(px.z) < abs(nx.z) ? px : nx;
        vec3 dy = abs(py.z) < abs(ny.z) ? py : ny;
        vec3 N = normalize(cross(dx, dy));
        float dist = -P.z;
        float fade = 1.0 - smoothstep(60.0, 140.0, dist);
        if (fade > 0.0)
        {
            float R = uAORadius * (1.0 + dist * 0.01);
            float rUV = R / (dist * uProj.w) * 0.5;
            rUV = min(rUV, 0.12);
            float ang = hash12(gl_FragCoord.xy) * 6.2831853;
            float occ = 0.0;
            int ns = max(uAOSamples, 4);
            for (int i = 0; i < 32; i++)
            {
                if (i >= ns) break;
                float t = (float(i) + 0.5) / float(ns);
                float a = ang + float(i) * 2.399963;
                vec2 off = vec2(cos(a), sin(a)) * rUV * t;
                off.x *= uProj.w / uProj.z;
                vec3 Q = viewPos(vUV + off) - P;
                float l2 = dot(Q, Q);
                float h = max(dot(N, Q) - 0.02 * dist * 0.05, 0.0) / (l2 + 0.05);
                occ += h * max(1.0 - l2 / (R * R * 4.0), 0.0);
            }
            occ = occ * R * 2.0 / float(ns);
            ao = mix(1.0, clamp(1.0 - occ, 0.0, 1.0), fade);
        }
    }
    float shaft = 0.0;
    if (uSunUV.z > 0.001)
    {
        vec2 delta = (uSunUV.xy - vUV);
        float len = length(delta);
        int steps = max(uShaftSteps, 8);
        delta *= min(1.0, 0.75 / max(len, 1e-4)) / float(steps);
        vec2 uv = vUV + delta * hash12(gl_FragCoord.xy + 7.0);
        float decay = 1.0, sum = 0.0;
        float decayK = pow(0.955, 28.0 / float(steps));
        for (int i = 0; i < 96; i++)
        {
            if (i >= steps) break;
            float s = texture(uDepth, clamp(uv, vec2(0.001), vec2(0.999))).r >= 0.99999 ? 1.0 : 0.0;
            sum += s * decay;
            decay *= decayK;
            uv += delta;
        }
        shaft = sum / (16.0 * float(steps) / 28.0) * uSunUV.z * (1.0 - smoothstep(0.0, 0.9, len));
    }
    FragColor = vec4(ao, clamp(shaft, 0.0, 1.0), 0.0, 1.0);
}
