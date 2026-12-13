// BIRD ENGINE - sky with clouds / stars / moon (used by sky.frag and water reflections). Needs common.glsl.
uniform sampler2D uClouds;
uniform vec4 uCloudParams;   // xy = scroll offset, z = coverage 0..1, w = opacity
uniform float uStars;        // 0..1 star visibility

float cloudDensity(vec3 rd)
{
    if (rd.y <= 0.0) return 0.0;
    vec2 uv = rd.xz / (rd.y + 0.12) * 0.16 + uCloudParams.xy;
    float a = texture(uClouds, uv).r;
    float b = texture(uClouds, uv * 2.6 + vec2(0.31, 0.77) - uCloudParams.xy * 0.6).r;
    float d = a * 0.68 + b * 0.32;
    float cov = clamp(uCloudParams.z, 0.0, 1.0);
    float c = smoothstep(1.0 - cov - 0.05, 1.0 - cov + 0.32, d);
    return c * smoothstep(0.0, 0.18, rd.y) * uCloudParams.w;
}

vec3 cloudShade(vec3 rd, float dens)
{
    float sd = max(dot(rd, uSunDir), 0.0);
    float sunUp = clamp(uSunDir.y * 3.0 + 0.4, 0.0, 1.0);
    vec3 lit = uAmbientSky * 1.05 + uSunColor * (0.28 + pow(sd, 6.0) * 0.55) * sunUp;
    // thicker parts are darker underneath, edges catch the light
    lit *= mix(1.15, 0.62, smoothstep(0.25, 1.0, dens));
    return mix(lit, uFogColor, 0.15);
}

vec3 starField(vec3 rd)
{
    if (uStars <= 0.001 || rd.y <= 0.0) return vec3(0.0);
    vec3 cell = floor(rd * 220.0);
    float h = hash13(cell);
    float star = step(0.9965, h);
    float tw = 0.6 + 0.4 * sin(uTime * (2.0 + h * 5.0) + h * 40.0);
    vec3 local = fract(rd * 220.0) - 0.5;
    float core = smoothstep(0.32, 0.0, length(local));
    return vec3(0.8, 0.85, 1.0) * star * core * tw * uStars * 2.5 * smoothstep(0.0, 0.2, rd.y);
}

// Full sky for direction rd. sunDisk: draw the sun (and moon) disk.
vec3 skyFull(vec3 rd, bool sunDisk)
{
    vec3 col = skyGradient(rd);
    col += starField(rd);
    if (sunDisk)
    {
        float sd = dot(rd, uSunDir);
        col += uSunColor * smoothstep(0.99955, 0.99985, sd) * 6.0 * (1.0 - uNight);
        vec3 moonDir = normalize(vec3(-uSunDir.x, abs(uSunDir.y) * 0.8 + 0.25, -uSunDir.z));
        float md = dot(rd, moonDir);
        col += vec3(0.75, 0.8, 0.9) * smoothstep(0.99935, 0.9997, md) * 1.6 * uNight;
        col += vec3(0.2, 0.25, 0.35) * pow(max(md, 0.0), 300.0) * 0.4 * uNight;
    }
    float dens = cloudDensity(rd);
    if (dens > 0.0) col = mix(col, cloudShade(rd, dens), dens);
    return mix(col, fogColorFor(rd), skyHaze(rd));
}
