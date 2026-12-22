// Jack-o'-lantern face, front projection in object space (metres). 1 = skin, higher = deeper layers of the rind (cut a little narrower).
float seg2(vec2 p, vec2 a, vec2 b) { vec2 d = b - a; float t = clamp(dot(p - a, d) / dot(d, d), 0.0, 1.0); return length(p - a - d * t); }
float tri2(vec2 p, vec2 a, vec2 b, vec2 c)
{
    vec2 e0 = b - a, e1 = c - b, e2 = a - c; float s = sign(e0.x * e2.y - e0.y * e2.x);
    vec2 v0 = p - a, v1 = p - b, v2 = p - c;
    float i = min(min(s * (v0.x * e0.y - v0.y * e0.x), s * (v1.x * e1.y - v1.y * e1.x)), s * (v2.x * e2.y - v2.y * e2.x));
    float d = min(min(seg2(p, a, b), seg2(p, b, c)), seg2(p, c, a));
    return i > 0.0 ? -d : d;
}
bool carved(vec3 l, int layer)
{
    if (l.z < 0.05) return false;
    vec2 p = vec2(abs(l.x), l.y);
    float d = tri2(p, vec2(0.105, 0.075), vec2(0.335, 0.165), vec2(0.262, 0.040)) - 0.012;          // slanted eyes
    d = min(d, tri2(p, vec2(-0.045, -0.035), vec2(0.045, -0.035), vec2(0.0, 0.040)) - 0.010);        // nose
    // grin: a crescent with teeth
    float up = -0.135 + 0.42 * p.x * p.x * 2.2, lo = -0.255 + 0.42 * p.x * p.x * 3.4;
    float m = max(max(p.y - up, lo - p.y), p.x - 0.33);
    float t1 = max(abs(p.x - 0.095) - 0.036, (up - 0.050) - p.y), t2 = max(abs(p.x - 0.205) - 0.032, p.y - (lo + 0.045));
    m = max(m, -t1); m = max(m, -t2);
    d = min(d, m);
    return d < -0.0022 * float(layer - 1);
}
