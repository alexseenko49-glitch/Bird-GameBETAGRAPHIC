using System.Numerics;

namespace BirdEngine.UI
{
    public struct RectF
    {
        public float X, Y, W, H;
        public RectF(float x, float y, float w, float h) { X = x; Y = y; W = w; H = h; }
        public float Right { get { return X + W; } }
        public float Bottom { get { return Y + H; } }
        public Vector2 Center { get { return new Vector2(X + W * 0.5f, Y + H * 0.5f); } }
        public bool Contains(Vector2 p) { return p.X >= X && p.X < X + W && p.Y >= Y && p.Y < Y + H; }
        public RectF Inflate(float d) { return new RectF(X - d, Y - d, W + 2 * d, H + 2 * d); }
        public RectF Offset(float dx, float dy) { return new RectF(X + dx, Y + dy, W, H); }
        public static RectF Centered(Vector2 c, float w, float h) { return new RectF(c.X - w * 0.5f, c.Y - h * 0.5f, w, h); }
        public override string ToString() { return "(" + X + "," + Y + "," + W + "," + H + ")"; }
    }

    public enum TextAlign { Left, Center, Right }
}
