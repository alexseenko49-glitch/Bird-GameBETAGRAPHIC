#version 330 core
// Sky visibility around the camera: one slice of a camera-centred 3D grid. Each frame one direction of the upper hemisphere is tested
// against a depth map of the surroundings seen from that direction; the results are averaged over all directions.
// O0: rgb = mean(visible * direction), a = mean(visible).  O1: rgb = light arriving from what hides the sky (leaves let light through).
in vec2 vUV;
uniform sampler3D uOld0;
uniform sampler3D uOld1;
uniform sampler2D uDepthMap;
uniform sampler2D uColorMap;
uniform mat4 uDirVP;
uniform vec3 uDir;
uniform vec3 uOrigin;      // world position of the grid corner
uniform vec3 uExtent;
uniform vec3 uShift;       // old grid coordinate = new + shift
uniform float uSlice;      // 0..1
uniform float uBlend;      // weight of this direction
uniform vec3 uLeafSun;
uniform vec3 uLeafSky;
layout(location = 0) out vec4 O0;
layout(location = 1) out vec4 O1;
void main()
{
    vec3 g = vec3(vUV.x, vUV.y, uSlice);
    vec3 P = uOrigin + g * uExtent;
    vec4 c = uDirVP * vec4(P, 1.0);
    vec3 s = c.xyz * 0.5 + 0.5;
    vec2 t = 1.0 / vec2(textureSize(uDepthMap, 0));
    float vis = 0.0;
    for (int i = 0; i < 4; i++)
    {
        vec2 o = vec2(float(i & 1) - 0.5, float(i >> 1) - 0.5) * 2.2;
        vis += texture(uDepthMap, s.xy + o * t).r > s.z - 0.004 ? 0.25 : 0.0;
    }
    if (s.x < 0.0 || s.y < 0.0 || s.x > 1.0 || s.y > 1.0) vis = 1.0;
    vec3 col = pow(texture(uColorMap, s.xy).rgb, vec3(2.2));
    vec4 n0 = vec4(uDir * vis, vis), n1 = vec4(col * (uLeafSun + uLeafSky) * (1.0 - vis), 1.0);
    vec3 og = g + uShift;
    bool known = all(greaterThan(og, vec3(0.0))) && all(lessThan(og, vec3(1.0)));
    vec4 p0 = known ? texture(uOld0, og) : vec4(0.0, 0.5, 0.0, 1.0), p1 = known ? texture(uOld1, og) : vec4(0.0);
    O0 = mix(p0, n0, uBlend);
    O1 = mix(p1, n1, uBlend);
}
