using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;
using BirdEngine.Core;
using BirdEngine.Graphics;
using BirdGame.Content.Geometry;
using BirdGame.Content.Models;
using BirdGame.Gameplay;
using Silk.NET.OpenGL;

namespace BirdGame.Content.Cases
{
    /// <summary>
    /// Inventory pictures rendered from the real models, with transparent background. Names ("what"):
    /// a bird id, a skin id (skin_...), "bird+skin_id", an accessory id (acc_...), a feather colour id (color_...), "diamonds", "diamonds:&lt;amount&gt;", a case id
    /// (case_...), and "random_bird", "random_skin" (mystery silhouettes).
    /// Every frame: var tex = icons.Get(what, 256); draw it if it is not null. Once per frame, before UI.Begin: icons.Pump();
    /// Models are built on a worker thread; Pump renders at most one picture per call, so opening a menu never stalls.
    /// </summary>
    public sealed class IconRenderer : IDisposable
    {
        static IconRenderer _shared;
        /// <summary>One shared instance for all menus (lives as long as the engine).</summary>
        public static IconRenderer Shared { get { var e = Engine.Instance; if (_shared == null || _shared._e != e) { if (_shared != null) _shared.Forget(); _shared = new IconRenderer(e); } return _shared; } }

        sealed class Job { public string Key, What; public int Size; public Task<BirdModelData> Bird; }
        readonly Engine _e; readonly StudioRenderer _r;
        readonly Dictionary<string, Texture2D> _done = new Dictionary<string, Texture2D>();
        readonly List<Job> _queue = new List<Job>(); readonly HashSet<string> _known = new HashSet<string>();
        Mesh[] _gem; Mesh _question;

        public IconRenderer(Engine e) { _e = e; _r = new StudioRenderer(e); }
        void Forget() { _done.Clear(); _queue.Clear(); }

        public int Pending { get { return _queue.Count; } }

        static int Quant(int size) { return size <= 96 ? 96 : size <= 160 ? 160 : size <= 256 ? 256 : 512; }

        /// <summary>The picture, or null while it is being made (it is queued by this call). Sizes are rounded up to 96, 160, 256 or 512.</summary>
        public Texture2D Get(string what, int size)
        {
            if (string.IsNullOrEmpty(what)) return null;
            size = Quant(size); string k = what + "@" + size; Texture2D t; if (_done.TryGetValue(k, out t)) return t;
            if (_known.Add(k))
            {
                var j = new Job { Key = k, What = what, Size = size }; string bird; BirdAppearance app;
                if (BirdOf(what, out bird, out app)) j.Bird = Task.Run(() => BirdModels.Build(bird, app, -1));
                _queue.Add(j);
            }
            return null;
        }

        /// <summary>Makes waiting pictures; call outside UI and scene rendering. Returns how many were made.</summary>
        public int Pump(int max = 1)
        {
            int n = 0;
            for (int i = 0; i < _queue.Count && n < max; i++)
            {
                var j = _queue[i]; if (j.Bird != null && !j.Bird.IsCompleted) continue;
                _queue.RemoveAt(i--); n++;
                try { _done[j.Key] = Draw(j.What, j.Size, j.Bird != null ? j.Bird.Result : null); }
                catch (Exception ex) { BirdGame.Common.Log.Warn("Icon " + j.What + ": " + ex.Message); _done[j.Key] = null; }
            }
            return n;
        }

        /// <summary>Immediately, on the calling thread (tools, loading screens).</summary>
        public Texture2D Render(string what, int size)
        {
            size = Quant(size); string k = what + "@" + size; Texture2D t; if (_done.TryGetValue(k, out t)) return t;
            string bird; BirdAppearance app; var m = BirdOf(what, out bird, out app) ? BirdModels.Build(bird, app, -1) : null;
            _known.Add(k); return _done[k] = Draw(what, size, m);
        }

        /// <summary>Bird and appearance behind a name; false for things that are not birds.</summary>
        static bool BirdOf(string what, out string bird, out BirdAppearance app)
        {
            bird = null; app = new BirdAppearance(); int p = what.IndexOf('+');
            if (p > 0) { bird = what.Substring(0, p); app.Skin = what.Substring(p + 1); return true; }
            if (what.StartsWith("skin_")) { var s = BirdSkins.Find(what); if (s == null) return false; bird = s.Species; app.Skin = what; return true; }
            if (what.StartsWith("color_")) { var it = ShopCatalog.Get(what); if (it == null) return false; bird = "pigeon"; app.PrimaryColor = it.Primary; app.SecondaryColor = it.Secondary; return true; }
            if (BirdCatalog.Exists(what)) { bird = what; return true; }
            return false;
        }

        Texture2D Draw(string what, int size, BirdModelData bird)
        {
            var t = _r.CreateTarget(size, size, true); _r.Clear(); _r.Exposure = 1.12f; _r.Glow = 0.8f;
            StudioView v; var temp = new List<Mesh>();
            if (bird != null) { v = Bird(bird, temp); _r.Glow = 0f; }
            else if (what.StartsWith("acc_")) v = Accessory(what, temp);
            else if (what.StartsWith("case_") && CaseModels.Exists(what)) { var c = CaseModels.Get(what); var pose = new CasePose { Light = Math.Max(0.12f, c.IdleLight * 1.5f) }; c.Draw(_r, _e.GL, pose, Matrix4x4.CreateRotationY(0.48f)); v = StudioView.Of(new Vector3(0, c.Height * 0.5f + 1.45f, 4.6f * c.Radius / 0.88f), new Vector3(0, c.Height * 0.47f, 0), 22.5f); }
            else if (what.StartsWith("diamonds")) { int n = 1; int q = what.IndexOf(':'); if (q > 0) int.TryParse(what.Substring(q + 1), out n); v = Diamonds(q < 0 ? 1 : n < 100 ? 3 : n < 500 ? 8 : 20); }
            else v = Mystery(what);
            _r.Render(t, v, size <= 256 ? 2f : 1f);
            _e.GL.BindTexture(TextureTarget.Texture2D, t.Handle); _e.GL.GenerateMipmap(TextureTarget.Texture2D);
            foreach (var m in temp) m.Dispose();
            return t;
        }

        StudioView Bird(BirdModelData model, List<Mesh> temp)
        {
            var a = new BirdAnimator(model) { NoLookAround = true }; for (int i = 0; i < 12; i++) a.Update(0.1f, new BirdAnimParams { Mode = BirdLocomotion.Idle, FlapRate = 1 });
            var baseMat = BirdMaterials.Create(_e); var skin = BirdMaterials.ForSkin(baseMat, model); var plain = BirdMaterials.ForSkin(baseMat, model, false);
            // three-quarter view from the front left; the frame fits everything but the tail
            var turn = Matrix4x4.CreateRotationY(-0.72f); Vector3 dir = Vector3.Normalize(new Vector3(0, 0.16f, 1f)), right = Vector3.UnitX, up = Vector3.Cross(dir, right); Vector2 lo = new Vector2(1e9f), hi = new Vector2(-1e9f); float near = -1e9f;
            for (int i = 0; i < model.Parts.Count; i++)
            {
                var p = model.Parts[i]; var md = p.Mesh; int va = a.PartVariant[i]; if (va >= 0 && p.MeshVariants != null && va < p.MeshVariants.Length) md = p.MeshVariants[va];
                if (md == null || md.VertexCount == 0) continue;
                var mesh = new Mesh(_e.GL, md); temp.Add(mesh); var w = a.PartTransforms[i] * turn; var mat = BirdMaterials.SkinTextured(p.Name) ? skin : plain;
                if (p.Glow != Vector3.Zero) { mat = mat.Clone(); mat.Emissive += p.Glow; }
                _r.AddBird(mesh, mat, w);
                float weight = p.Name == "tail" || p.Name.StartsWith("fx_streamer") ? 0.35f : p.Name.StartsWith("wing") ? 0.85f : 1f;
                for (int k = 0; k < md.VertexCount; k += 7)
                {
                    Vector3 q = Vector3.Transform(md.Positions[k] * weight, w); float x = Vector3.Dot(q, right), y = Vector3.Dot(q, up); lo = Vector2.Min(lo, new Vector2(x, y)); hi = Vector2.Max(hi, new Vector2(x, y)); near = Math.Max(near, Vector3.Dot(q, dir));
                }
            }
            Vector2 c = (lo + hi) * 0.5f, e = (hi - lo) * 0.5f; float half = Math.Max(e.X, e.Y) * 1.05f, fov = 16f; Vector3 at = right * c.X + up * c.Y;
            return StudioView.Of(at + dir * (near + half / F.Tan(fov * 0.5f * F.Deg)), at, fov);
        }

        StudioView Accessory(string id, List<Mesh> temp)
        {
            var all = new MeshData(); if (id == "acc_sunglasses") all = BirdAccessories.DisplayGlasses(); else { var app = new BirdAppearance(); app.Accessories.Add(id); var model = BirdModels.Build("pigeon", app, 0);
            foreach (var p in model.Parts) if (p.Name.StartsWith("acc")) all.Append(p.Mesh); }
            if (all.VertexCount == 0) throw new Exception("no geometry");
            Vector3 mn, mx; all.ComputeBounds(out mn, out mx); Vector3 c = (mn + mx) * 0.5f; float r = (mx - mn).Length() * 0.5f;
            var mesh = new Mesh(_e.GL, all); temp.Add(mesh); bool glossy = id == "acc_sunglasses" || id == "acc_headphones"; bool cloth = id == "acc_scarf" || id == "acc_bow_tie" || id == "acc_top_hat" || id == "acc_party_hat";
            var mat = new StudioMaterial { VertexColor = true, Rough = cloth ? 0.85f : 0.4f, Sheen = cloth ? 0.5f : 0f, Coat = glossy ? 0.8f : 0f };
            if (id == "acc_crown") { mat.Rough = 0.28f; mat.Metal = 0.75f; mat.Tint = new Vector3(1.35f); }
            if (cloth) { mat.Tex = "fabric_velvet"; mat.Bump = 0.5f; mat.Scale = 14f; }
            _r.Add(mesh, mat, Matrix4x4.CreateTranslation(-c) * Matrix4x4.CreateScale(1f / r) * Matrix4x4.CreateRotationY(id == "acc_flower" ? -1.45f : id == "acc_bow_tie" ? -0.25f : -0.55f));
            Vector3 d = Vector3.Normalize(new Vector3(0, 0.30f, 1f)); return StudioView.Of(d * 6.6f, Vector3.Zero, 17f);
        }

        // ------------------------------------------------------------------ gems

        /// <summary>Round brilliant cut, girdle radius 1: table, star, kite and girdle facets above, pavilion mains and lower facets below. Flat shaded.</summary>
        public static MeshData Brilliant()
        {
            var m = new MeshData(); Action<Vector3, Vector3, Vector3> tri = (a, b, c) => { Vector3 n = Vector3.Normalize(Vector3.Cross(b - a, c - a)); if (Vector3.Dot(n, a + b + c - new Vector3(0, -0.3f, 0)) < 0) n = -n; var col = Vector4.One; int i = m.AddVertex(a, n, Vector2.Zero, col); m.AddVertex(b, n, Vector2.Zero, col); m.AddVertex(c, n, Vector2.Zero, col); m.AddTriangle(i, i + 1, i + 2); };
            Func<float, float, float, Vector3> P = (r, y, k) => new Vector3(r * F.Sin(k / 16f * F.TwoPi), y, r * F.Cos(k / 16f * F.TwoPi)); const float t = 0.56f, th = 0.34f, k0 = 0.78f, kh = 0.215f, gu = 0.022f, gl = -0.022f, cu = -0.86f;
            for (int i = 0; i < 16; i += 2)
            {
                Vector3 a = P(t, th, i), b = P(t, th, i + 2), s = P(k0, kh, i + 1), g0 = P(1, gu, i), g1 = P(1, gu, i + 1), g2 = P(1, gu, i + 2), sp = P(k0, kh, i - 1);
                tri(new Vector3(0, th, 0), a, b); tri(a, b, s); tri(a, s, g0); tri(b, s, g2); tri(s, g0, g1); tri(s, g1, g2);
                Vector3 l0 = P(1, gl, i), l1 = P(1, gl, i + 1), l2 = P(1, gl, i + 2), q = P(0.30f, -0.60f, i + 1), c = new Vector3(0, cu, 0), q0 = P(0.30f, -0.60f, i - 1);
                tri(g0, g1, l1); tri(g0, l1, l0); tri(g1, g2, l2); tri(g1, l2, l1); tri(l0, l1, q); tri(l1, l2, q); tri(l0, q, q0); tri(q, q0, c);
            }
            return m;
        }

        StudioView Diamonds(int count)
        {
            if (_gem == null) _gem = new[] { new Mesh(_e.GL, Brilliant()) };
            var mats = new[] { new Vector3(0.32f, 0.78f, 1f), new Vector3(0.42f, 0.86f, 1f), new Vector3(0.25f, 0.68f, 0.98f) };
            if (count == 1) { _r.Add(_gem[0], new StudioMaterial { Glass = 0.94f, Tint = mats[0], Rough = 0.05f }, Matrix4x4.CreateRotationY(0.2f) * Matrix4x4.CreateRotationX(0.42f) * Matrix4x4.CreateRotationZ(-0.16f)); return StudioView.Of(new Vector3(0, 0.4f, 8f), new Vector3(0, -0.22f, 0), 16.5f); }
            // a heap: rings of stones resting on their pavilion facets, the best one on top
            int k = 0; float ext = 0; int[] ring = count <= 3 ? new[] { 3 } : count <= 8 ? new[] { 6, 1 } : new[] { 11, 6, 2 };
            for (int l = 0; l < ring.Length; l++)
                for (int i = 0; i < ring[l]; i++, k++)
                {
                    float h0 = F.Hash(k, 1), h1 = F.Hash(k, 2), h2 = F.Hash(k, 3), rr = ring[l] <= 1 ? 0 : ring[l] <= 3 ? 1.05f : ring[l] <= 6 ? 1.75f : 2.75f, a = (i + 0.35f * h0) / ring[l] * F.TwoPi + l * 0.5f, s = 0.92f + 0.22f * h1; ext = Math.Max(ext, rr + 1.05f);
                    _r.Add(_gem[0], new StudioMaterial { Glass = 0.94f, Tint = mats[k % 3], Rough = 0.05f }, Matrix4x4.CreateScale(s) * Matrix4x4.CreateRotationY(h2 * 6f) * Matrix4x4.CreateRotationX(0.70f + 0.35f * (h0 - 0.5f)) * Matrix4x4.CreateRotationY(a + 0.6f * (h1 - 0.5f)) * Matrix4x4.CreateTranslation(rr * F.Sin(a), l * 1.05f + 0.1f * h0, rr * F.Cos(a)));
                }
            float hgt = (ring.Length - 1) * 0.5f; Vector3 dir = Vector3.Normalize(new Vector3(0, 0.62f, 1f)); return StudioView.Of(new Vector3(0, hgt, 0) + dir * ext * 7.4f, new Vector3(0, hgt * 0.8f, 0), 17f);
        }

        /// <summary>Unknown reward: an egg of dark glass with a soft light in it.</summary>
        StudioView Mystery(string what)
        {
            if (_question == null) { var h = new HardSurface(); var pr = new List<Vector2>(); for (int i = 0; i <= 28; i++) { float a = i / 28f * F.Pi, y = -F.Cos(a); pr.Add(new Vector2(Math.Max(1e-4f, F.Sin(a) * (0.76f - 0.11f * y)), y)); } h.Lathe(pr, 64); _question = new Mesh(_e.GL, h.M); }
            bool skin = what.Contains("skin"); var m = new StudioMaterial { Tex = "gold_aged", Tint = skin ? new Vector3(0.62f, 0.45f, 0.90f) : new Vector3(1f, 0.80f, 0.48f), Metal = 1f, Rough = 0.75f, Scale = 0.6f, Bump = 0.4f, Coat = 0.4f, Glitter = 0.5f };
            _r.Add(_question, m, Matrix4x4.CreateRotationZ(-0.16f)); return StudioView.Of(new Vector3(0, 0.7f, 8f), Vector3.Zero, 16.5f);
        }

        public void Dispose()
        {
            foreach (var t in _done.Values) if (t != null) t.Dispose(); _done.Clear(); _known.Clear(); _queue.Clear();
            if (_gem != null) foreach (var g in _gem) g.Dispose(); _gem = null; if (_question != null) _question.Dispose(); _question = null; _r.Dispose();
        }
    }
}
