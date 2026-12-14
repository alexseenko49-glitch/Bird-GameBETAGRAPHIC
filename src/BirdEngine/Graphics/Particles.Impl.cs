using System;
using System.Numerics;
using Silk.NET.OpenGL;

namespace BirdEngine.Graphics
{
    /// <summary>
    /// Implementation of the particle CONTRACT (see Particles.cs). CPU simulation, one dynamic VBO, one draw call.
    /// Sprites are procedural shapes in particle.frag (no textures). Premultiplied alpha lets alpha-blended (dust, leaves)
    /// and additive (sparkles, fireflies, speed lines) particles share a single batch.
    /// Budget scales with EffectsQuality: 600 / 1500 / 3000 particles.
    /// </summary>
    public sealed partial class ParticleSystem
    {
        enum Orient : byte { Billboard, Stretched, Flat }

        struct P
        {
            public Vector3 Pos, Vel, Axis;
            public Vector4 Color;
            public float Age, Life, Size, Growth, Length, Rot, RotSpeed, Drag, Gravity, Flutter, Seed;
            public byte Shape;
            public bool Lit, Ambient;
            public Orient Orient;
        }

        const int FloatsPerVertex = 11;
        P[] _p = new P[3000];
        int _count;
        int _max = 1500;
        float _density = 0.7f;
        uint _vao, _vbo, _ibo;
        int _vboCapacity;
        float[] _verts = new float[0];
        uint _rng = 0x12345u;

        AmbientEffect _ambient = AmbientEffect.None;
        float _ambientIntensity;
        Vector3 _ambientCenter;
        bool _ambientCenterSet;
        int _ambientCount;
        Vector2 _wind = new Vector2(1, 0.3f);
        float _windStrength = 1f;
        float _time;

        /// <summary>Particles alive last frame.</summary>
        public int ActiveCount { get { return _count; } }
        /// <summary>Current ambient effect (set via SetAmbient).</summary>
        public AmbientEffect Ambient { get { return _ambient; } }

        /// <summary>Removes every particle (scene change).</summary>
        public void Clear() { _count = 0; _ambientCount = 0; }

        internal void Configure(int effectsQuality)
        {
            _max = effectsQuality <= 0 ? 600 : effectsQuality == 1 ? 1500 : effectsQuality == 2 ? 3000 : effectsQuality == 3 ? 5000 : 9000;
            _density = effectsQuality <= 0 ? 0.35f : effectsQuality == 1 ? 0.65f : effectsQuality == 2 ? 1f : effectsQuality == 3 ? 1.3f : 1.8f;
            if (_p.Length < _max) Array.Resize(ref _p, _max);
            if (_count > _max) _count = _max;
        }

        float Rand() { _rng ^= _rng << 13; _rng ^= _rng >> 17; _rng ^= _rng << 5; return (_rng & 0xFFFFFF) / 16777216f; }
        float Range(float a, float b) { return a + (b - a) * Rand(); }
        Vector3 RandDir() { while (true) { var v = new Vector3(Range(-1, 1), Range(-1, 1), Range(-1, 1)); float l = v.LengthSquared(); if (l > 0.01f && l <= 1f) return v / (float)Math.Sqrt(l); } }

        bool Spawn(out int index)
        {
            if (_count >= _max)
            {
                // recycle the oldest-looking burst slot: overwrite a random non-ambient particle
                index = (int)(Rand() * _count) % Math.Max(1, _count);
                if (_p[index].Ambient) { index = -1; return false; }
                return true;
            }
            index = _count++;
            return true;
        }

        void Add(Vector3 pos, Vector3 vel, Vector4 color, float life, float size, float growth, byte shape, bool lit, float drag, float gravity, float flutter = 0f, Orient orient = Orient.Billboard, Vector3 axis = default(Vector3), float length = 0f, float delay = 0f)
        {
            int i;
            if (!Spawn(out i)) return;
            _p[i] = new P
            {
                Pos = pos, Vel = vel, Color = color, Life = life, Age = -delay, Size = size, Growth = growth, Shape = shape, Lit = lit,
                Drag = drag, Gravity = gravity, Flutter = flutter, Rot = Range(0, 6.283f), RotSpeed = Range(-2.5f, 2.5f), Seed = Rand() * 100f,
                Orient = orient, Axis = axis, Length = length,
            };
        }

        partial void BurstImpl(ParticlePreset preset, Vector3 position, Vector3 direction, int count, Vector4? color)
        {
            Vector3 dir = direction.LengthSquared() > 1e-6f ? Vector3.Normalize(direction) : Vector3.Zero;
            int n(int def) { int c = count > 0 ? count : def; return Math.Max(1, (int)Math.Ceiling(c * (count > 0 ? 1f : Math.Max(0.5f, _density)))); }
            Vector4 col(Vector4 def) { return color ?? def; }
            switch (preset)
            {
                case ParticlePreset.Feathers:
                    for (int i = 0, c = n(6); i < c; i++)
                        Add(position + RandDir() * 0.08f, RandDir() * Range(0.6f, 1.6f) + dir * 1.2f + new Vector3(0, 0.6f, 0), col(new Vector4(0.92f, 0.9f, 0.86f, 1f)),
                            Range(2.5f, 4f), Range(0.06f, 0.1f), 0f, 1, true, 2.4f, -0.9f, 1.2f);
                    break;
                case ParticlePreset.Dust:
                    for (int i = 0, c = n(14); i < c; i++)
                    {
                        var d = RandDir(); d.Y = Math.Abs(d.Y) * 0.35f;
                        Add(position + d * 0.2f, d * Range(0.8f, 2.2f) + dir, col(new Vector4(0.58f, 0.5f, 0.4f, 0.42f)), Range(0.8f, 1.5f), Range(0.18f, 0.3f), Range(0.5f, 0.9f), 0, true, 3f, -0.15f);
                    }
                    break;
                case ParticlePreset.SnowPuff:
                    for (int i = 0, c = n(16); i < c; i++)
                    {
                        var d = RandDir(); d.Y = Math.Abs(d.Y) * 0.6f;
                        bool flake = i % 3 == 0;
                        Add(position + d * 0.15f, d * Range(0.8f, 2.4f) + dir + new Vector3(0, 0.5f, 0), col(new Vector4(0.95f, 0.97f, 1f, flake ? 0.9f : 0.55f)),
                            Range(0.7f, 1.4f), flake ? Range(0.03f, 0.05f) : Range(0.18f, 0.3f), flake ? 0f : Range(0.4f, 0.7f), (byte)(flake ? 6 : 0), true, flake ? 1.5f : 3f, flake ? -2f : -0.3f);
                    }
                    break;
                case ParticlePreset.WaterSplash:
                    for (int i = 0, c = n(22); i < c; i++)
                    {
                        var d = RandDir(); d.Y = Math.Abs(d.Y) + 1.2f;
                        Add(position, d * Range(1.2f, 2.4f) + dir * 0.5f, col(new Vector4(0.8f, 0.9f, 0.97f, 0.85f)), Range(0.5f, 0.9f), Range(0.03f, 0.06f), 0f, 6, true, 0.6f, -9.8f);
                    }
                    for (int k = 0; k < 2; k++)
                        Add(position + new Vector3(0, 0.02f, 0), Vector3.Zero, col(new Vector4(0.85f, 0.93f, 1f, 0.55f)), 0.9f, 0.15f, 1.6f + k, 3, true, 0f, 0f, 0f, Orient.Flat, default(Vector3), 0f, k * 0.18f);
                    break;
                case ParticlePreset.Sparkle:
                    for (int i = 0, c = n(18); i < c; i++)
                    {
                        var d = RandDir(); d.Y = Math.Abs(d.Y) * 0.8f + 0.2f;
                        Add(position + d * 0.1f, d * Range(0.6f, 1.8f), col(new Vector4(1f, 0.88f, 0.45f, 1f)), Range(0.6f, 1.1f), Range(0.07f, 0.16f), -0.05f, 5, false, 2.2f, 0.4f);
                    }
                    break;
                case ParticlePreset.EchoWave:
                    for (int k = 0, c = Math.Max(1, count > 0 ? count : 3); k < c; k++)
                        Add(position, dir * 0.5f, col(new Vector4(0.55f, 0.88f, 1f, 0.55f)), 1.0f, 0.3f, 6.5f, 3, false, 0f, 0f, 0f,
                            dir.LengthSquared() > 0 ? Orient.Billboard : Orient.Billboard, default(Vector3), 0f, k * 0.22f);
                    break;
                case ParticlePreset.SpeedLines:
                    {
                        Vector3 axis = dir.LengthSquared() > 0 ? dir : Vector3.UnitZ;
                        Vector3 side = Vector3.Normalize(Math.Abs(axis.Y) > 0.9f ? Vector3.Cross(axis, Vector3.UnitX) : Vector3.Cross(axis, Vector3.UnitY));
                        Vector3 up = Vector3.Cross(side, axis);
                        for (int i = 0, c = n(10); i < c; i++)
                        {
                            float a = Range(0, 6.283f), r = Range(0.25f, 0.8f);
                            Vector3 p = position + (side * (float)Math.Cos(a) + up * (float)Math.Sin(a)) * r + axis * Range(-0.4f, 0.6f);
                            Add(p, -axis * Range(1.5f, 3f), col(new Vector4(1f, 1f, 1f, 0.45f)), Range(0.22f, 0.38f), 0.025f, 0f, 4, false, 0f, 0f, 0f, Orient.Stretched, axis, Range(0.6f, 1.1f));
                        }
                    }
                    break;
                case ParticlePreset.DiveTrail:
                    {
                        Vector3 axis = dir.LengthSquared() > 0 ? dir : -Vector3.UnitY;
                        for (int i = 0, c = n(8); i < c; i++)
                            Add(position + RandDir() * 0.35f - axis * Range(0f, 0.8f), -axis * Range(0.5f, 1.5f), col(new Vector4(0.9f, 0.95f, 1f, 0.4f)), Range(0.3f, 0.5f), 0.05f, 0f, 4, false, 0f, 0f, 0f, Orient.Stretched, axis, Range(1f, 1.8f));
                    }
                    break;
                case ParticlePreset.ShadowSmoke:
                    for (int i = 0, c = n(10); i < c; i++)
                        Add(position + RandDir() * 0.25f, RandDir() * 0.35f + new Vector3(0, 0.25f, 0) - dir * 0.5f, col(new Vector4(0.1f, 0.07f, 0.16f, 0.5f)), Range(0.9f, 1.5f), Range(0.2f, 0.32f), Range(0.4f, 0.7f), 0, true, 1.5f, 0.1f);
                    break;
                case ParticlePreset.BrakeBurst:
                    {
                        Vector3 axis = dir.LengthSquared() > 0 ? dir : Vector3.UnitZ;
                        for (int i = 0, c = n(16); i < c; i++)
                        {
                            Vector3 d = RandDir();
                            d -= axis * Vector3.Dot(d, axis) * 0.8f;
                            Add(position + axis * 0.2f, d * Range(2f, 3.5f), col(new Vector4(0.95f, 0.97f, 1f, 0.42f)), Range(0.45f, 0.8f), Range(0.12f, 0.2f), Range(0.5f, 0.8f), 0, true, 4.5f, 0f);
                        }
                    }
                    break;
                case ParticlePreset.HitSpark:
                    {
                        Vector4 hc = col(new Vector4(1f, 0.93f, 0.7f, 1f));
                        Add(position, Vector3.Zero, new Vector4(hc.X, hc.Y, hc.Z, 0.9f), 0.16f, 0.35f, 4f, 7, false, 0f, 0f);
                        Add(position, Vector3.Zero, new Vector4(1f, 1f, 1f, 0.7f), 0.22f, 0.12f, 5.5f, 3, false, 0f, 0f);
                        for (int i = 0, c = n(12); i < c; i++)
                        {
                            Vector3 d = RandDir() + dir * 0.8f;
                            if (d.LengthSquared() < 1e-4f) d = Vector3.UnitY;
                            d = Vector3.Normalize(d);
                            Add(position + d * 0.05f, d * Range(4f, 8f), hc, Range(0.12f, 0.25f), 0.02f, 0f, 4, false, 5f, -4f, 0f, Orient.Stretched, d, Range(0.18f, 0.35f));
                        }
                    }
                    break;
                case ParticlePreset.FeatherBurst:
                    for (int i = 0, c = n(18); i < c; i++)
                        Add(position + RandDir() * 0.12f, RandDir() * Range(1.2f, 3.2f) + dir * 2f + new Vector3(0, 0.8f, 0), col(new Vector4(0.92f, 0.9f, 0.86f, 1f)),
                            Range(2.2f, 3.8f), Range(0.06f, 0.12f), 0f, 1, true, 2.8f, -0.9f, 1.4f);
                    for (int i = 0, c = n(6); i < c; i++)
                        Add(position + RandDir() * 0.15f, RandDir() * 0.8f, new Vector4(0.9f, 0.88f, 0.84f, 0.35f), Range(0.5f, 0.8f), Range(0.2f, 0.3f), 0.9f, 0, true, 3f, 0f);
                    break;
                case ParticlePreset.StunStars:
                    for (int i = 0, c = Math.Max(3, count > 0 ? count : 4); i < c; i++)
                    {
                        float a = i * 6.283f / c + Range(0f, 0.4f);
                        Vector3 off = new Vector3((float)Math.Cos(a), 0f, (float)Math.Sin(a)) * 0.28f;
                        Vector3 tang = new Vector3(-(float)Math.Sin(a), 0f, (float)Math.Cos(a)) * 1.6f;
                        Add(position + off, tang + new Vector3(0, 0.05f, 0), col(new Vector4(1f, 0.9f, 0.35f, 1f)), 0.65f, Range(0.07f, 0.1f), 0f, 5, false, 2.2f, 0f);
                    }
                    break;
                case ParticlePreset.ChargeGlow:
                    {
                        Vector4 gc = col(new Vector4(1f, 0.78f, 0.35f, 0.8f));
                        for (int i = 0, c = n(8); i < c; i++)
                        {
                            Vector3 d = RandDir();
                            float r = Range(0.5f, 0.9f);
                            Add(position + d * r, -d * r * 2.6f, gc, 0.38f, Range(0.04f, 0.07f), -0.08f, 7, false, 0f, 0f);
                        }
                        Add(position, Vector3.Zero, new Vector4(gc.X, gc.Y, gc.Z, 0.35f), 0.25f, 0.28f, 0.6f, 7, false, 0f, 0f);
                    }
                    break;
                case ParticlePreset.DodgeTrail:
                    {
                        Vector3 axis = dir.LengthSquared() > 0 ? dir : Vector3.UnitX;
                        for (int i = 0, c = n(9); i < c; i++)
                        {
                            Vector3 p = position + RandDir() * 0.35f;
                            Add(p, -axis * Range(2f, 4f), col(new Vector4(0.9f, 0.96f, 1f, 0.4f)), Range(0.2f, 0.35f), 0.03f, 0f, 4, false, 1.5f, 0f, 0f, Orient.Stretched, axis, Range(0.5f, 0.9f));
                        }
                        for (int i = 0; i < 3; i++)
                            Add(position - axis * (0.2f * i), -axis * 0.6f + RandDir() * 0.3f, new Vector4(0.9f, 0.92f, 0.95f, 0.25f), 0.5f, 0.22f, 0.8f, 0, true, 3f, 0f);
                    }
                    break;
                case ParticlePreset.KnockoutPuff:
                    for (int i = 0, c = n(20); i < c; i++)
                    {
                        var d = RandDir(); d.Y = Math.Abs(d.Y) * 0.7f + 0.1f;
                        Add(position + d * 0.3f, d * Range(1f, 2.6f), col(new Vector4(0.78f, 0.74f, 0.68f, 0.5f)), Range(1.0f, 1.8f), Range(0.25f, 0.42f), Range(0.6f, 1f), 0, true, 2.6f, -0.1f);
                    }
                    for (int i = 0, c = n(10); i < c; i++)
                        Add(position + RandDir() * 0.15f, RandDir() * Range(1f, 2.4f) + new Vector3(0, 1f, 0), new Vector4(0.92f, 0.9f, 0.86f, 1f), Range(2.5f, 4f), Range(0.06f, 0.1f), 0f, 1, true, 2.4f, -0.9f, 1.2f);
                    Add(position + new Vector3(0, 0.05f, 0), Vector3.Zero, new Vector4(1f, 1f, 1f, 0.45f), 0.7f, 0.3f, 4.5f, 3, true, 0f, 0f, 0f, Orient.Flat);
                    for (int i = 0; i < 4; i++)
                        Add(position + new Vector3(0, 0.6f, 0), new Vector3(0, 0.4f, 0), new Vector4(1f, 0.9f, 0.35f, 1f), 0.8f, 0.08f, 0f, 5, false, 1f, 0f, 0f, Orient.Billboard, default(Vector3), 0f, i * 0.12f);
                    break;
                case ParticlePreset.Leaves:
                    for (int i = 0, c = n(10); i < c; i++)
                    {
                        Vector4 lc = color ?? LeafColor();
                        Add(position + RandDir() * 0.6f, RandDir() * Range(0.4f, 1.2f) + new Vector3(0, 0.4f, 0) + dir, lc, Range(3.5f, 6f), Range(0.07f, 0.11f), 0f, 2, true, 1.6f, -0.9f, 1.5f);
                    }
                    break;
            }
        }

        Vector4 LeafColor()
        {
            float r = Rand();
            if (r < 0.4f) return new Vector4(0.35f, 0.52f, 0.18f, 1f);
            if (r < 0.7f) return new Vector4(0.62f, 0.6f, 0.2f, 1f);
            if (r < 0.88f) return new Vector4(0.8f, 0.45f, 0.15f, 1f);
            return new Vector4(0.6f, 0.25f, 0.1f, 1f);
        }

        partial void SetAmbientImpl(AmbientEffect effect, float intensity, Vector3 center)
        {
            _ambient = effect;
            _ambientIntensity = Math.Max(0f, Math.Min(1f, intensity));
            _ambientCenter = center;
            _ambientCenterSet = true;
        }

        void AmbientParams(out int target, out float radius, out float height)
        {
            float k = _ambientIntensity * _density;
            switch (_ambient)
            {
                case AmbientEffect.FallingLeaves: target = (int)(140 * k); radius = 24f; height = 16f; break;
                case AmbientEffect.Snowfall: target = (int)(900 * k); radius = 26f; height = 16f; break;
                case AmbientEffect.Pollen: target = (int)(220 * k); radius = 18f; height = 9f; break;
                case AmbientEffect.Fireflies: target = (int)(90 * k); radius = 20f; height = 4f; break;
                default: target = 0; radius = 20f; height = 10f; break;
            }
            target = Math.Min(target, _max / 2);
        }

        void SpawnAmbient(Vector3 c, float radius, float height, bool anywhere)
        {
            int i;
            if (_count >= _max) return;
            i = _count++;
            float a = Range(0, 6.283f), r = radius * (float)Math.Sqrt(Rand());
            var pos = c + new Vector3((float)Math.Cos(a) * r, 0, (float)Math.Sin(a) * r);
            var p = new P { Ambient = true, Rot = Range(0, 6.283f), RotSpeed = Range(-1.5f, 1.5f), Seed = Rand() * 100f, Orient = Orient.Billboard, Age = 0f };
            switch (_ambient)
            {
                case AmbientEffect.FallingLeaves:
                    pos.Y = c.Y + (anywhere ? Range(-3f, height) : height * Range(0.7f, 1f));
                    p.Vel = new Vector3(0, -Range(0.5f, 0.9f), 0); p.Color = LeafColor(); p.Size = Range(0.07f, 0.12f); p.Shape = 2; p.Lit = true;
                    p.Life = Range(12f, 20f); p.Drag = 0.8f; p.Gravity = 0f; p.Flutter = 1.6f;
                    break;
                case AmbientEffect.Snowfall:
                    pos.Y = c.Y + (anywhere ? Range(-4f, height) : height * Range(0.8f, 1f));
                    p.Vel = new Vector3(0, -Range(0.9f, 1.6f), 0); p.Color = new Vector4(1f, 1f, 1f, Range(0.6f, 0.95f)); p.Size = Range(0.025f, 0.055f); p.Shape = 6; p.Lit = true;
                    p.Life = Range(10f, 16f); p.Drag = 0.5f; p.Flutter = 0.5f;
                    break;
                case AmbientEffect.Pollen:
                    pos.Y = c.Y + Range(-1.5f, height);
                    p.Vel = RandDir() * 0.15f; p.Color = new Vector4(1f, 0.95f, 0.75f, Range(0.4f, 0.8f)); p.Size = Range(0.02f, 0.04f); p.Shape = 7; p.Lit = true;
                    p.Life = Range(6f, 12f); p.Drag = 0.3f; p.Flutter = 0.35f;
                    break;
                case AmbientEffect.Fireflies:
                    pos.Y = c.Y + Range(-1f, height);
                    p.Vel = RandDir() * 0.3f; p.Color = new Vector4(0.85f, 1f, 0.35f, 1f); p.Size = Range(0.05f, 0.08f); p.Shape = 7; p.Lit = false;
                    p.Life = Range(5f, 10f); p.Drag = 0.4f; p.Flutter = 0.6f;
                    break;
            }
            p.Pos = pos;
            _p[i] = p;
            _ambientCount++;
        }

        internal void UpdateInternal(float dt, Camera cam, Lighting L)
        {
            _time += dt;
            if (L != null) { _wind = L.WindDirection; _windStrength = L.WindStrength; }
            Vector3 center = _ambientCenterSet ? _ambientCenter : (cam != null ? cam.Position : Vector3.Zero);
            int target; float radius, height;
            AmbientParams(out target, out radius, out height);
            Vector3 windVel = new Vector3(_wind.X, 0, _wind.Y) * _windStrength;

            int ambientAlive = 0;
            for (int i = 0; i < _count; i++)
            {
                ref P p = ref _p[i];
                p.Age += dt;
                if (p.Age < 0f) continue; // delayed spawn
                bool dead = p.Age >= p.Life;
                if (p.Ambient)
                {
                    // effect changed -> fade quickly; too many -> retire
                    if (_ambient == AmbientEffect.None || target == 0) p.Life = Math.Min(p.Life, p.Age + 0.6f);
                    Vector3 d = p.Pos - center;
                    float hd2 = d.X * d.X + d.Z * d.Z;
                    if (hd2 > radius * radius * 1.2f)
                    {
                        // wrap around the moving center (keeps density when the camera flies)
                        p.Pos.X = center.X - d.X * 0.95f; p.Pos.Z = center.Z - d.Z * 0.95f;
                    }
                    if (p.Pos.Y < center.Y - 5f && (_ambient == AmbientEffect.Snowfall || _ambient == AmbientEffect.FallingLeaves)) dead = true;
                    if (p.Pos.Y > center.Y + height + 4f) p.Pos.Y = center.Y - 3f;
                }
                if (dead)
                {
                    _p[i] = _p[_count - 1];
                    _count--; i--;
                    continue;
                }
                if (p.Ambient) ambientAlive++;
                float drag = (float)Math.Exp(-p.Drag * dt);
                p.Vel *= drag;
                p.Vel.Y += p.Gravity * dt;
                Vector3 v = p.Vel;
                if (p.Flutter > 0f)
                {
                    float t = _time * 2.1f + p.Seed;
                    v += new Vector3((float)Math.Sin(t), 0, (float)Math.Cos(t * 0.8f)) * p.Flutter * 0.6f;
                    v += windVel * (p.Ambient ? 0.9f : 0.35f) * p.Flutter * 0.6f;
                }
                p.Pos += v * dt;
                p.Size += p.Growth * dt;
                if (p.Size < 0.005f) p.Size = 0.005f;
                p.Rot += p.RotSpeed * dt;
            }
            _ambientCount = ambientAlive;
            if (_ambient != AmbientEffect.None && _ambientCount < target)
            {
                bool first = _ambientCount < target / 3;
                int spawn = Math.Min(target - _ambientCount, first ? target : Math.Max(2, (int)(target * dt * 0.4f) + 1));
                for (int i = 0; i < spawn; i++) SpawnAmbient(center, radius, height, first);
            }
        }

        unsafe void EnsureGpu(GL gl)
        {
            if (_vao != 0 && _vboCapacity >= _max) return;
            if (_vao == 0)
            {
                _vao = gl.GenVertexArray();
                _vbo = gl.GenBuffer();
                _ibo = gl.GenBuffer();
            }
            gl.BindVertexArray(_vao);
            gl.BindBuffer(BufferTargetARB.ArrayBuffer, _vbo);
            _vboCapacity = _max;
            gl.BufferData(BufferTargetARB.ArrayBuffer, (nuint)(_vboCapacity * 4 * FloatsPerVertex * 4), null, BufferUsageARB.StreamDraw);
            var idx = new uint[_vboCapacity * 6];
            for (uint i = 0; i < _vboCapacity; i++)
            {
                idx[i * 6] = i * 4; idx[i * 6 + 1] = i * 4 + 1; idx[i * 6 + 2] = i * 4 + 2;
                idx[i * 6 + 3] = i * 4; idx[i * 6 + 4] = i * 4 + 2; idx[i * 6 + 5] = i * 4 + 3;
            }
            gl.BindBuffer(BufferTargetARB.ElementArrayBuffer, _ibo);
            fixed (uint* p = idx) gl.BufferData(BufferTargetARB.ElementArrayBuffer, (nuint)(idx.Length * 4), p, BufferUsageARB.StaticDraw);
            uint stride = FloatsPerVertex * 4;
            gl.EnableVertexAttribArray(0); gl.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, stride, (void*)0);
            gl.EnableVertexAttribArray(1); gl.VertexAttribPointer(1, 2, VertexAttribPointerType.Float, false, stride, (void*)(3 * 4));
            gl.EnableVertexAttribArray(2); gl.VertexAttribPointer(2, 4, VertexAttribPointerType.Float, false, stride, (void*)(5 * 4));
            gl.EnableVertexAttribArray(3); gl.VertexAttribPointer(3, 2, VertexAttribPointerType.Float, false, stride, (void*)(9 * 4));
            gl.BindVertexArray(0);
            if (_verts.Length < _vboCapacity * 4 * FloatsPerVertex) _verts = new float[_vboCapacity * 4 * FloatsPerVertex];
        }

        void V(ref int o, Vector3 p, float u, float v, Vector4 c, float shape, float lit)
        {
            var a = _verts;
            a[o] = p.X; a[o + 1] = p.Y; a[o + 2] = p.Z; a[o + 3] = u; a[o + 4] = v;
            a[o + 5] = c.X; a[o + 6] = c.Y; a[o + 7] = c.Z; a[o + 8] = c.W; a[o + 9] = shape; a[o + 10] = lit;
            o += FloatsPerVertex;
        }

        /// <summary>Builds the quads and draws them. Returns the number of draw calls issued.</summary>
        internal unsafe int RenderInternal(GL gl, ShaderProgram s, SceneRenderer r)
        {
            if (_count == 0 || s == null || r.Camera == null) return 0;
            EnsureGpu(gl);
            var cam = r.Camera;
            Vector3 camPos = cam.Position;
            Vector3 right = cam.Right;
            Vector3 up = Vector3.Normalize(Vector3.Cross(right, cam.Forward));
            float far2 = cam.Far * cam.Far;
            int o = 0, quads = 0;
            for (int i = 0; i < _count && quads < _vboCapacity; i++)
            {
                ref P p = ref _p[i];
                if (p.Age < 0f) continue;
                if (Vector3.DistanceSquared(p.Pos, camPos) > far2) continue;
                if (!cam.SphereVisible(p.Pos, p.Size + p.Length + 0.1f)) continue;
                float t = p.Age / Math.Max(p.Life, 1e-3f);
                float fade = Math.Min(1f, p.Age / Math.Min(0.15f * p.Life, 0.4f + 1e-3f)) * Math.Min(1f, (1f - t) / 0.35f);
                if (p.Shape == 7 && !p.Lit) fade *= 0.45f + 0.55f * (float)Math.Max(0.0, Math.Sin(_time * 3.0 + p.Seed)); // firefly blink
                var c = new Vector4(p.Color.X, p.Color.Y, p.Color.Z, p.Color.W * Math.Max(0f, fade));
                if (c.W < 0.004f) continue;
                Vector3 ax, ay;
                if (p.Orient == Orient.Stretched)
                {
                    Vector3 axis = p.Axis;
                    Vector3 toCam = camPos - p.Pos;
                    Vector3 side = Vector3.Cross(axis, toCam);
                    float sl = side.Length();
                    side = sl > 1e-5f ? side / sl : right;
                    ax = side * p.Size;
                    ay = axis * (p.Length * 0.5f);
                }
                else if (p.Orient == Orient.Flat)
                {
                    ax = new Vector3(p.Size, 0, 0); ay = new Vector3(0, 0, p.Size);
                }
                else
                {
                    float cs = (float)Math.Cos(p.Rot), sn = (float)Math.Sin(p.Rot);
                    if (p.Shape == 3 || p.Shape == 7 || p.Shape == 0) { cs = 1; sn = 0; }
                    ax = (right * cs + up * sn) * p.Size;
                    ay = (up * cs - right * sn) * p.Size;
                }
                float shape = p.Shape, lit = p.Lit ? 1f : 0f;
                V(ref o, p.Pos - ax - ay, 0, 0, c, shape, lit);
                V(ref o, p.Pos + ax - ay, 1, 0, c, shape, lit);
                V(ref o, p.Pos + ax + ay, 1, 1, c, shape, lit);
                V(ref o, p.Pos - ax + ay, 0, 1, c, shape, lit);
                quads++;
            }
            if (quads == 0) return 0;
            gl.BindVertexArray(_vao);
            gl.BindBuffer(BufferTargetARB.ArrayBuffer, _vbo);
            gl.BufferData(BufferTargetARB.ArrayBuffer, (nuint)(_vboCapacity * 4 * FloatsPerVertex * 4), null, BufferUsageARB.StreamDraw);
            fixed (float* ptr = _verts) gl.BufferSubData(BufferTargetARB.ArrayBuffer, 0, (nuint)(o * 4), ptr);
            s.Use();
            r.SetParticleUniforms(s);
            gl.Enable(EnableCap.Blend);
            gl.BlendFunc(BlendingFactor.One, BlendingFactor.OneMinusSrcAlpha);
            gl.DepthMask(false);
            gl.Enable(EnableCap.DepthTest);
            gl.Disable(EnableCap.CullFace);
            gl.DrawElements(PrimitiveType.Triangles, (uint)(quads * 6), DrawElementsType.UnsignedInt, (void*)0);
            gl.DepthMask(true);
            gl.Disable(EnableCap.Blend);
            gl.Enable(EnableCap.CullFace);
            gl.BindVertexArray(0);
            return 1;
        }

        internal void DisposeInternal()
        {
            var gl = GLDevice.Gl;
            if (gl == null || _vao == 0) return;
            gl.DeleteVertexArray(_vao); gl.DeleteBuffer(_vbo); gl.DeleteBuffer(_ibo);
            _vao = 0;
        }
    }
}
