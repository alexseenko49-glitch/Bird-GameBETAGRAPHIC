#version 330 core
layout(location = 0) in vec2 aPos;
layout(location = 1) in vec2 aUV;
layout(location = 2) in vec4 aColor;
layout(location = 3) in vec4 aShape; // x: corner radius (px), y: rect width, z: rect height, w: mode (0 textured, 1 rounded rect, 2 rounded outline)
uniform vec2 uScreen;
uniform float uPan;             // phones: picture moved up to keep a text field above the keyboard
out vec2 vUV;
out vec4 vColor;
out vec4 vShape;
void main()
{
    vUV = aUV; vColor = aColor; vShape = aShape;
    vec2 p = (aPos - vec2(0.0, uPan)) / uScreen * 2.0 - 1.0;
    gl_Position = vec4(p.x, -p.y, 0.0, 1.0);
}
