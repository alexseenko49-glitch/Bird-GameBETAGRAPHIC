#version 330 core
// FXAA (console-style, 5 taps + 4 directional taps). Input: LDR color with luma in alpha.
in vec2 vUV;
uniform sampler2D uSource;
uniform vec2 uTexel;
out vec4 FragColor;
void main()
{
    const float REDUCE_MIN = 1.0 / 128.0;
    const float REDUCE_MUL = 1.0 / 8.0;
    const float SPAN_MAX = 8.0;
    vec4 cM = texture(uSource, vUV);
    float lNW = texture(uSource, vUV + vec2(-1.0, -1.0) * uTexel).a;
    float lNE = texture(uSource, vUV + vec2(1.0, -1.0) * uTexel).a;
    float lSW = texture(uSource, vUV + vec2(-1.0, 1.0) * uTexel).a;
    float lSE = texture(uSource, vUV + vec2(1.0, 1.0) * uTexel).a;
    float lM = cM.a;
    float lMin = min(lM, min(min(lNW, lNE), min(lSW, lSE)));
    float lMax = max(lM, max(max(lNW, lNE), max(lSW, lSE)));
    if (lMax - lMin < max(0.0312, lMax * 0.125)) { FragColor = vec4(cM.rgb, 1.0); return; }
    vec2 dir = vec2(-((lNW + lNE) - (lSW + lSE)), (lNW + lSW) - (lNE + lSE));
    float reduce = max((lNW + lNE + lSW + lSE) * 0.25 * REDUCE_MUL, REDUCE_MIN);
    float rcpMin = 1.0 / (min(abs(dir.x), abs(dir.y)) + reduce);
    dir = clamp(dir * rcpMin, vec2(-SPAN_MAX), vec2(SPAN_MAX)) * uTexel;
    vec3 rgbA = 0.5 * (texture(uSource, vUV + dir * (1.0 / 3.0 - 0.5)).rgb + texture(uSource, vUV + dir * (2.0 / 3.0 - 0.5)).rgb);
    vec3 rgbB = rgbA * 0.5 + 0.25 * (texture(uSource, vUV - dir * 0.5).rgb + texture(uSource, vUV + dir * 0.5).rgb);
    float lB = dot(rgbB, vec3(0.299, 0.587, 0.114));
    FragColor = vec4((lB < lMin || lB > lMax) ? rgbA : rgbB, 1.0);
}
