#version 330 core
in vec3 vRay;
uniform vec3 uSunDir;
uniform vec3 uSunColor;
uniform vec3 uSkyZenith;
uniform vec3 uSkyHorizon;
uniform vec3 uFogColor;
uniform float uExposure;
out vec4 FragColor;

vec3 toLinear(vec3 c) { return pow(c, vec3(2.2)); }
vec3 tonemap(vec3 x) { x *= uExposure; return clamp((x * (2.51 * x + 0.03)) / (x * (2.43 * x + 0.59) + 0.14), 0.0, 1.0); }

void main()
{
    vec3 d = normalize(vRay);
    float h = clamp(d.y, -1.0, 1.0);
    vec3 col = mix(toLinear(uSkyHorizon), toLinear(uSkyZenith), pow(clamp(h, 0.0, 1.0), 0.55));
    col = mix(col, toLinear(uFogColor), clamp(-h * 4.0 + 0.15, 0.0, 1.0));
    float s = max(dot(d, normalize(uSunDir)), 0.0);
    col += uSunColor * (pow(s, 900.0) * 6.0 + pow(s, 12.0) * 0.12);
    FragColor = vec4(pow(tonemap(col), vec3(1.0 / 2.2)), 1.0);
}
