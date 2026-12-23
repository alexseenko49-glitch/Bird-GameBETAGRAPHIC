#version 330 core
// Temporal anti-aliasing: every frame looks through a different sub-pixel offset; the history is re-projected with motion vectors and
// limited to what the current neighbourhood allows. No sharpening.
in vec2 vUV;
uniform sampler2D uScene;
uniform sampler2D uHistory;
uniform sampler2D uDepth;
uniform sampler2D uVelocity;
uniform vec2 uTexel;
uniform mat4 uReproject;    // current clip -> previous clip (camera only)
uniform float uHasHistory;
uniform float uExposure;
uniform vec2 uNearFar;
uniform float uSharp;       // 1 = Extreme: narrower resampling, wider history limits where the picture itself is finely textured
uniform vec2 uJitter;       // sample position in pixels relative to the pixel centre
out vec4 FragColor;

vec3 toY(vec3 c) { return vec3(dot(c, vec3(0.25, 0.5, 0.25)), dot(c, vec3(0.5, 0.0, -0.5)), dot(c, vec3(-0.25, 0.5, -0.25))); }
vec3 fromY(vec3 c) { return vec3(c.x + c.y - c.z, c.x + c.z, c.x - c.y - c.z); }
vec3 comp(vec3 c) { return c / (1.0 + max(c.r, max(c.g, c.b)) * uExposure); }
vec3 uncomp(vec3 c) { return c / max(1.0 - max(c.r, max(c.g, c.b)) * uExposure, 1e-3); }

vec3 historyAt(vec2 uv)
{
    // Catmull-Rom in 5 taps: the history does not blur while it is moved
    vec2 size = 1.0 / uTexel, p = uv * size, c = floor(p - 0.5) + 0.5, f = p - c, f2 = f * f, f3 = f2 * f;
    vec2 w0 = -0.5 * f3 + f2 - 0.5 * f, w1 = 1.5 * f3 - 2.5 * f2 + 1.0, w2 = -1.5 * f3 + 2.0 * f2 + 0.5 * f, w3 = 0.5 * f3 - 0.5 * f2;
    vec2 w12 = w1 + w2, t0 = (c - 1.0) * uTexel, t3 = (c + 2.0) * uTexel, t12 = (c + w2 / w12) * uTexel;
    vec4 s = vec4(texture(uHistory, vec2(t12.x, t12.y)).rgb, 1.0) * w12.x * w12.y;
    s += vec4(texture(uHistory, vec2(t12.x, t0.y)).rgb, 1.0) * w12.x * w0.y + vec4(texture(uHistory, vec2(t0.x, t12.y)).rgb, 1.0) * w0.x * w12.y;
    s += vec4(texture(uHistory, vec2(t3.x, t12.y)).rgb, 1.0) * w3.x * w12.y + vec4(texture(uHistory, vec2(t12.x, t3.y)).rgb, 1.0) * w12.x * w3.y;
    return max(s.rgb / s.w, vec3(0.0));
}

float lin(float d) { float z = d * 2.0 - 1.0; return uNearFar.x * uNearFar.y / (uNearFar.y - z * (uNearFar.y - uNearFar.x)); }

void main()
{
    vec3 cur = texture(uScene, vUV).rgb;
    float here = lin(texture(uDepth, vUV).r);
    if (uHasHistory < 0.5) { FragColor = vec4(cur, here); return; }
    vec3 m1 = vec3(0.0), m2 = vec3(0.0), c0 = toY(comp(cur));
    vec3 rec = vec3(0.0); float recW = 0.0;      // this frame, resampled at the pixel centre (its samples sit at uJitter)
    float best = 1.0; vec2 bestUV = vUV;
    for (int y = -1; y <= 1; y++) for (int x = -1; x <= 1; x++)
    {
        vec2 uv = vUV + vec2(float(x), float(y)) * uTexel;
        vec3 s = toY(comp(texture(uScene, uv).rgb));
        m1 += s; m2 += s * s;
        vec2 o = vec2(float(x), float(y)) + uJitter;
        float rw = exp(-mix(2.6, 4.2, uSharp) * dot(o, o));
        rec += s * rw; recW += rw;
        float d = texture(uDepth, uv).r;
        if (d < best) { best = d; bestUV = uv; }
    }
    vec2 vel;
    if (best >= 0.99999)
    {
        vec4 p = uReproject * vec4(vUV * 2.0 - 1.0, 1.0, 1.0);
        vel = vUV - (p.xy / p.w * 0.5 + 0.5);
    }
    else vel = texture(uVelocity, bestUV).rg;
    vec2 huv = vUV - vel;
    if (huv.x < 0.0 || huv.y < 0.0 || huv.x > 1.0 || huv.y > 1.0) { FragColor = vec4(cur, here); return; }
    m1 /= 9.0;
    c0 = rec / recW;
    vec3 sd = sqrt(max(m2 / 9.0 - m1 * m1, vec3(0.0)));
    vec3 h = toY(comp(historyAt(huv)));
    vec3 lo = min(m1 - sd, c0), hi = max(m1 + sd, c0);
    vec3 dir = h - m1, ext = max(hi - m1, m1 - lo) + 1e-4;
    vec3 k = abs(dir) / ext;
    float over = max(k.x, max(k.y, k.z));
    if (over > 1.0) h = m1 + dir / over;
    float speed = length(vel / uTexel);
    float blend = mix(0.07, 0.16, clamp(speed / 24.0, 0.0, 1.0));
    // history alpha = distance: if everything that was here is clearly nearer than everything that is here now, something has moved away and
    // the old picture is of no use. Leaf edges have both near and far neighbours, so they keep their history.
    float now = lin(best), was = 0.0;
    for (int i = 0; i < 4; i++) was = max(was, texture(uHistory, huv + vec2(i < 2 ? -1.6 : 1.6, (i & 1) == 0 ? -1.6 : 1.6) * uTexel).a);
    if (was < now * 0.93 - 0.05) blend = 1.0;
    FragColor = vec4(uncomp(max(fromY(mix(h, c0, blend)), vec3(0.0))), here);
}
