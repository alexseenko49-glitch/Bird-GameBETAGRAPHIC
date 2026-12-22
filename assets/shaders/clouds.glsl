// BIRD ENGINE - sky with clouds / stars / moon (used by sky.frag and water reflections). Needs common.glsl.
uniform sampler2D uClouds;
uniform vec4 uCloudParams;   // xy = scroll offset, z = coverage 0..1, w = opacity
uniform int uCloudDome;     // 1 = uClouds is the ray-marched sky picture (cloud_dome.frag)
uniform vec2 uCloudShift;   // metres the wind has moved it since it was made
uniform float uStars;        // 0..1 star visibility
uniform int uCloudDetail;    // 0 = two octaves, 1 = Super (extra octave, light march, cirrus layer)

float cloudField(vec2 uv)
{
    float a = texture(uClouds, uv).r;
    float b = texture(uClouds, uv * 2.6 + vec2(0.31, 0.77) - uCloudParams.xy * 0.6).r;
    float d = a * 0.68 + b * 0.32;
    if (uCloudDetail >= 1) d = d * 0.88 + (texture(uClouds, uv * 7.3 + vec2(0.57, 0.13) + uCloudParams.xy * 0.4).r - 0.5) * 0.16 + 0.06;
    if (uCloudDetail >= 2)
    {
        // Extreme: two more erosion octaves (wispy edges, billowy tops)
        d += (texture(uClouds, uv * 15.1 + vec2(0.21, 0.66) - uCloudParams.xy * 0.9).r - 0.5) * 0.09;
        d += (texture(uClouds, uv * 31.7 + vec2(0.83, 0.42)).r - 0.5) * 0.045;
    }
    float cov = clamp(uCloudParams.z, 0.0, 1.0);
    return smoothstep(1.0 - cov - 0.07, 1.0 - cov + 0.42, d);
}

vec2 cloudUV(vec3 rd) { return rd.xz / (rd.y + 0.12) * 0.16 + uCloudParams.xy; }

float cloudDensity(vec3 rd)
{
    if (rd.y <= 0.0) return 0.0;
    return cloudField(cloudUV(rd)) * smoothstep(0.0, 0.18, rd.y) * uCloudParams.w;
}

vec3 cloudShade(vec3 rd, float dens)
{
    float sd = max(dot(rd, uSunDir), 0.0);
    float sunUp = clamp(uSunDir.y * 3.0 + 0.4, 0.0, 1.0);
    vec3 lit = uAmbientSky * 1.05 + uSunColor * (0.28 + pow(sd, 6.0) * 0.55) * sunUp;
    if (uPhysSky > 0.0)
    {
        // thick water clouds send back most of the sunlight; thin rims glow around the sun
        lit = mix(lit, uAmbientSky * 1.3 + uSunColor * (0.34 + 0.9 * pow(sd, 10.0)), uPhysSky);
        lit *= mix(1.12, 0.70, smoothstep(0.35, 1.0, dens));
        return mix(lit, skyLut(vec3(rd.x, max(rd.y, 0.02), rd.z)), 0.18 * uPhysSky);
    }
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

vec4 cloudPicture(vec3 rd)
{
    vec2 h = rd.xz * (1700.0 / max(rd.y, 0.02)) + uCloudShift;
    vec3 d = normalize(vec3(h.x, 1700.0, h.y));
    // the picture is noisy at the scale of its texels (jittered march): average a small neighbourhood
    vec2 uv = d.xz / (1.0 + d.y) * 0.5 + 0.5, t = 0.85 / vec2(textureSize(uClouds, 0));
    return (texture(uClouds, uv + t * vec2(1.0, 0.4)) + texture(uClouds, uv + t * vec2(-0.4, 1.0)) + texture(uClouds, uv + t * vec2(-1.0, -0.4)) + texture(uClouds, uv + t * vec2(0.4, -1.0))) * 0.25;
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
        if (uCloudDetail >= 2)
        {
            // Extreme: limb-darkened disc + corona and a wide aureole
            float disc = smoothstep(0.99955, 0.99992, sd);
            col += uSunColor * disc * 4.0 * (1.0 - uNight);
            col += uSunColor * (pow(max(sd, 0.0), 1800.0) * 1.2 + pow(max(sd, 0.0), 220.0) * 0.35 + pow(max(sd, 0.0), 24.0) * 0.08) * (1.0 - uNight);
            // warmer, deeper sunset band near the horizon
            float low = clamp(1.0 - uSunDir.y * 3.0, 0.0, 1.0) * (1.0 - uNight);
            col += vec3(0.35, 0.12, 0.03) * low * exp(-max(rd.y, 0.0) * 9.0) * pow(max(dot(normalize(vec3(rd.x, 0.0, rd.z) + 1e-4), normalize(vec3(uSunDir.x, 0.0, uSunDir.z) + 1e-4)), 0.0), 3.0) * 0.6;
        }
        vec3 moonDir = normalize(vec3(-uSunDir.x, abs(uSunDir.y) * 0.8 + 0.25, -uSunDir.z));
        float md = dot(rd, moonDir);
        col += vec3(0.75, 0.8, 0.9) * smoothstep(0.99935, 0.9997, md) * 1.6 * uNight;
        col += vec3(0.2, 0.25, 0.35) * pow(max(md, 0.0), 300.0) * 0.4 * uNight;
    }
    if (uCloudDome == 1)
    {
        if (rd.y > 0.012) { vec4 c = cloudPicture(rd); col = col * c.a + c.rgb; }
        return uPhysSky >= 1.0 ? col : mix(col, fogColorFor(rd), skyHaze(rd));
    }
    if (uCloudDetail >= 1 && rd.y > 0.0)
    {
        // high thin cirrus streaks
        vec2 cuv = rd.xz / (rd.y + 0.05) * 0.05 + uCloudParams.xy * 0.35;
        float ci = texture(uClouds, cuv * vec2(1.0, 4.0)).r;
        ci = smoothstep(0.55, 0.9, ci) * smoothstep(0.02, 0.3, rd.y) * 0.35 * uCloudParams.w;
        col = mix(col, uAmbientSky * 1.1 + uSunColor * 0.35 * (1.0 - uNight), ci);
    }
    float dens = cloudDensity(rd);
    if (dens > 0.0)
    {
        vec3 cs = cloudShade(rd, dens);
        if (uCloudDetail >= 1)
        {
            // two-step light march toward the sun: self-shadowed bodies, bright silver edges
            vec2 uv = cloudUV(rd);
            vec2 toSun = normalize(uSunDir.xz + vec2(1e-4)) * 0.035;
            float occ = cloudField(uv + toSun) * 0.6 + cloudField(uv + toSun * 2.2) * 0.4;
            if (uCloudDetail >= 2) occ = occ * 0.7 + cloudField(uv + toSun * 3.6) * 0.3;
            float sunUp = clamp(uSunDir.y * 3.0 + 0.4, 0.0, 1.0);
            cs *= mix(1.12, uCloudDetail >= 2 ? 0.6 : 0.72, occ);
            if (uCloudDetail >= 2) cs *= 1.0 + (1.0 - exp(-dens * 4.0)) * 0.12; // powder: dense cores a touch brighter on the lit side
            float edge = (1.0 - dens) * pow(max(dot(rd, uSunDir), 0.0), 8.0);
            cs += uSunColor * edge * 1.4 * sunUp;
        }
        col = mix(col, cs, dens);
    }
    return mix(col, fogColorFor(rd), skyHaze(rd));
}
