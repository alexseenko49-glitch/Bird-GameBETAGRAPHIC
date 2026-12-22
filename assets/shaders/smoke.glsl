// BIRD ENGINE - MaterialKind.Smoke (variant SMOKE of lit.frag): soft puffs of ash or steam, lit by sun and sky, glowing from below.
in vec2 vPuff;            // -1..1
in vec4 vSmoke;           // life 0..1, seed, radius, height above the source
in vec4 vSmokeColor;
uniform mat4 uView;

float puffNoise(vec2 p)
{
    return valueNoise(p) * 0.5 + valueNoise(p * 2.1 + 7.0) * 0.27 + valueNoise(p * 4.3 + 19.0) * 0.15 + valueNoise(p * 8.7 + 3.0) * 0.08;
}

void main()
{
    float r = length(vPuff);
    if (r >= 1.0) discard;
    vec2 q = vPuff * 1.7 + vSmoke.y * 37.0 + vec2(0.0, -vSmoke.x * 2.2);
    float n = puffNoise(q);
    // billows: the noise moves the outline in and out
    float edge = 1.0 - r + (n - 0.5) * 0.85;
    float dens = smoothstep(0.02, 0.55, edge) * smoothstep(1.0, 0.75, r);
    vec2 g = vec2(puffNoise(q + vec2(0.12, 0.0)) - n, puffNoise(q + vec2(0.0, 0.12)) - n) / 0.12;
    vec3 Nv = normalize(vec3(vPuff * 0.95 - g * 0.55, sqrt(max(1.0 - r * r, 0.02))));
    vec3 N = normalize(vec3(uView[0][0], uView[1][0], uView[2][0]) * Nv.x + vec3(uView[0][1], uView[1][1], uView[2][1]) * Nv.y + vec3(uView[0][2], uView[1][2], uView[2][2]) * Nv.z);
    vec3 P = vWorldPos, toCam = uCameraPos - P;
    float dist = length(toCam);
    vec3 V = toCam / max(dist, 1e-3);

    float alpha = dens * vSmokeColor.a * uOpacity * smoothstep(0.5, 3.0, dist);
    if (uHasSceneCopy == 1)
    {
        // no hard line where a puff meets the ground
        float nz = uNearFar.x, fz = uNearFar.y;
        float zs = texture(uSceneDepth, gl_FragCoord.xy / uScreenSize).r * 2.0 - 1.0, zo = gl_FragCoord.z * 2.0 - 1.0;
        float ds = nz * fz / (fz - zs * (fz - nz)), dz = nz * fz / (fz - zo * (fz - nz));
        alpha *= clamp((ds - dz) / (vSmoke.z * 0.6), 0.0, 1.0);
    }
    if (alpha < 0.004) discard;
    float NoL = dot(N, uSunDir), forward = pow(max(dot(-V, uSunDir), 0.0), 6.0);
    float lightIn = max((NoL + 0.45) / 1.45, 0.0);
    lightIn = lightIn * (0.55 + 0.45 * n * 1.6) + forward * 0.7 * (1.0 - dens * 0.7);
    vec3 col = toLinear(vSmokeColor.rgb) * (uSunColor * lightIn * 0.85 + mix(uAmbientGround + uBounce * 0.6, uAmbientSky, 0.5 + 0.5 * N.y));
    // glow of the lava below: strongest on the undersides just above the vent
    col += uEmissive * exp(-vSmoke.w * uSmokeGlow) * (0.35 + 0.65 * max(-N.y, 0.0)) * (0.5 + n * 0.8);
    col = applyFog(col, P);
    FragColor = outputColor(col, alpha);
}
