#version 330 core
in vec2 vUV;
in vec4 vColor;
in vec4 vShape;
uniform sampler2D uTex;
uniform vec2 uScreen;
out vec4 FragColor;

float roundedBox(vec2 p, vec2 halfSize, float r)
{
    vec2 q = abs(p) - halfSize + vec2(r);
    return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - r;
}

void main()
{
    if (vShape.w < 0.5) {
        FragColor = texture(uTex, vUV) * vColor;
        return;
    }
    if (vShape.w > 4.5)
    {
        // 5: textured rounded rect (x = radius px, yz = size px); colour xy = position in the rect 0..1, z = brightness, w = alpha
        vec2 sz = vShape.yz;
        float dr = roundedBox((vColor.xy - 0.5) * sz, sz * 0.5, min(vShape.x, min(sz.x, sz.y) * 0.5));
        FragColor = texture(uTex, vUV) * vec4(vec3(vColor.z), vColor.w * (1.0 - smoothstep(-0.75, 0.75, dr)));
        return;
    }
    if (vShape.w > 3.5)
    {
        // 4: textured, masked to a circle (x = radius px, yz = center in UI pixels, top-left origin)
        vec2 fp = vec2(gl_FragCoord.x, uScreen.y - gl_FragCoord.y);
        float dc = length(fp - vShape.yz) - vShape.x;
        FragColor = texture(uTex, vUV) * vColor * vec4(1.0, 1.0, 1.0, 1.0 - smoothstep(-0.75, 0.75, dc));
        return;
    }
    vec2 size = vShape.yz;
    vec2 p = (vUV - 0.5) * size;
    float d = roundedBox(p, size * 0.5, min(vShape.x, min(size.x, size.y) * 0.5));
    float aa = 0.75;
    float a;
    if (vShape.w < 1.5) a = 1.0 - smoothstep(-aa, aa, d);              // filled
    else if (vShape.w < 2.5) a = 1.0 - smoothstep(0.0, 1.0, abs(d + 0.6) - 0.35);    // thin outline just inside the edge
    else
    {
        // 3.x: diagonal sheen band inside the rounded rect; fract(w) = band position across the rect
        float t = fract(vShape.w) * 2.0 - 0.5;
        float x = vUV.x - (1.0 - vUV.y) * 0.35 * size.y / max(size.x, 1.0);
        float band = 1.0 - smoothstep(0.0, 0.09, abs(x - t));
        a = (1.0 - smoothstep(-aa, aa, d)) * band;
    }
    FragColor = vec4(vColor.rgb, vColor.a * a);
}
