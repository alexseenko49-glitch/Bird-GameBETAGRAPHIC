using System;
using System.Collections.Generic;
using System.Numerics;
using BirdEngine.Graphics;
using BirdGame.Content.Geometry;

namespace BirdGame.Content.Models
{
    /// <summary>
    /// 0.3 soft plumage ("fluff"): many small overlapping feather tufts scattered over the body, neck, head and thighs so the
    /// birds read less smooth/plastic, with a slightly ruffled silhouette. Tufts are merged into the part meshes (body, neck,
    /// head, leg_l/leg_r), so they move with the rigid-part rig exactly like the surface they grow on — no extra draw calls.
    /// Each tuft is a 2-triangle "tent" (base on the surface, lifted tip pointing along the feather flow); the UV runs along
    /// the tuft (U base→tip, one tile per tuft) so the feather_detail texture adds barbs. Kiwi (HairyFluff) gets long thin
    /// single-triangle hair strands instead.
    /// Amount scales with quality: see <see cref="BirdModels.FluffDensity"/> (Low preset ~0.2, distant LOD 0).
    /// Cost at density 1: ~420 tufts ≈ 840 triangles per bird (Ultra tier density 2.2 ≈ 1.9k).
    /// </summary>
    public static class BirdPlumage
    {
        /// <summary>Adds fluff tufts. density 1 = "Hi" (≈420 tufts on an average bird). Returns the number of tufts added.</summary>
        public static int AddFluff(BirdModelData model, float density)
        {
            var s = model.Spec;
            if (s == null || density <= 0.01f || s.Fluff <= 0) return 0;
            float amount = density * s.Fluff;
            bool hair = s.HairyFluff;
            int seed = (s.Id ?? "bird").GetHashCode() & 0x7fff;
            int total = 0;
            float fl = s.FluffLen;

            // body: chest, belly and flanks densest; the back is mostly covered by the folded wings
            int body = model.IndexOf("body");
            if (body >= 0)
            {
                float len = Math.Max(s.BodyLen * 0.075f, s.BodyW * 0.16f) * fl;
                Vector3 flow = Vector3.Normalize(new Vector3(0, hair ? -0.7f : -0.28f, -1f));
                total += Scatter(model.Parts[body], (int)(260 * amount), len, seed + 1, hair,
                    (p, n) => flow,
                    (p, n) => hair || n.Y <= 0.55f ? 1f : 0.35f, s.FluffTip);
            }
            // neck: tufts flow down towards the body
            int neck = model.IndexOf("neck");
            if (neck >= 0)
            {
                Vector3 nd = s.NeckEnd.LengthSquared() > 1e-8f ? Vector3.Normalize(s.NeckEnd) : Vector3.UnitY;
                float len = Math.Max(s.NeckR0 * 0.32f, s.NeckR1 * 0.45f) * fl;
                total += Scatter(model.Parts[neck], (int)(70 * amount), len, seed + 2, hair, (p, n) => -nd, (p, n) => 1f, s.FluffTip);
            }
            // head: crown, nape, cheeks behind the eyes — never on the face/eyes/beak
            int head = model.IndexOf("head");
            if (head >= 0 && model.Anchors != null)
            {
                var a = model.Anchors;
                Vector3 hc = s.HeadCenter;
                float eyeClear = Math.Max(s.EyeR * 2.6f, s.HeadW * 0.3f);
                float len = s.HeadLen * 0.1f * fl * (hair ? 1.2f : 1f);
                Vector3 flow = Vector3.Normalize(new Vector3(0, 0.12f, -1f));
                total += Scatter(model.Parts[head], (int)(60 * amount), len, seed + 3, hair, (p, n) => flow, (p, n) =>
                {
                    float front = (p.Z - hc.Z) / Math.Max(1e-4f, s.HeadLen * 0.5f);
                    bool crown = p.Y > hc.Y + s.HeadTop * 0.55f;
                    if (front > (crown ? 0.35f : -0.05f)) return 0f;
                    if (Vector3.Distance(p, a.EyeL) < eyeClear || Vector3.Distance(p, a.EyeRt) < eyeClear) return 0f;
                    return 1f;
                }, s.FluffTip);
            }
            // thighs ("trousers"): fluff on the feathered upper part of the tibia
            for (int side = 0; side < 2; side++)
            {
                int li = model.IndexOf(side == 0 ? "leg_l" : "leg_r");
                var rig = side == 0 ? model.LegL : model.LegR;
                if (li < 0 || rig == null) continue;
                Vector3 d = rig.HeelRest - rig.HipRest;
                float dl = d.Length();
                if (dl < 1e-5f) continue;
                Vector3 dn = d / dl;
                float upto = s.Id == "ostrich" || s.Id == "flamingo" ? 0.25f : 0.6f;
                float len = Math.Max(s.ThighR * 0.5f, s.LegR * 1.5f) * fl;
                total += Scatter(model.Parts[li], (int)(22 * amount), len, seed + 10 + side, hair, (p, n) => dn,
                    (p, n) => { float t = Vector3.Dot(p, dn) / dl; return t > -0.05f && t < upto ? 1f : 0f; }, s.FluffTip);
            }
            model.FluffTufts += total;
            return total;
        }

        /// <summary>Scatters tufts uniformly (area-weighted) over the first SurfaceTris triangles of a part.</summary>
        static int Scatter(BirdPart part, int count, float len, int seed, bool hair, Func<Vector3, Vector3, Vector3> flowFn,
                           Func<Vector3, Vector3, float> accept, Vector4 tipColor)
        {
            var m = part.Mesh;
            if (m == null || count <= 0) return 0;
            int nt = Math.Min(part.SurfaceTris > 0 ? part.SurfaceTris : m.TriangleCount, m.TriangleCount);
            if (nt <= 0) return 0;
            var cum = new float[nt];
            float acc = 0;
            for (int i = 0; i < nt; i++)
            {
                Vector3 a = m.Positions[(int)m.Indices[i * 3]], b = m.Positions[(int)m.Indices[i * 3 + 1]], c = m.Positions[(int)m.Indices[i * 3 + 2]];
                acc += Vector3.Cross(b - a, c - a).Length() * 0.5f;
                cum[i] = acc;
            }
            if (acc <= 0) return 0;
            if (hair) count = (int)(count * 1.7f);
            int made = 0;
            if (part.FluffFrom < 0) part.FluffFrom = m.VertexCount;
            int tries = count * 3;
            for (int k = 0; k < tries && made < count; k++)
            {
                float r = F.Hash(seed, k, 1) * acc;
                int ti = Array.BinarySearch(cum, r);
                if (ti < 0) ti = ~ti;
                if (ti >= nt) ti = nt - 1;
                int i0 = (int)m.Indices[ti * 3], i1 = (int)m.Indices[ti * 3 + 1], i2 = (int)m.Indices[ti * 3 + 2];
                float r1 = F.Hash(seed, k, 2), r2 = F.Hash(seed, k, 3);
                if (r1 + r2 > 1) { r1 = 1 - r1; r2 = 1 - r2; }
                float w0 = 1 - r1 - r2;
                Vector3 p = m.Positions[i0] * w0 + m.Positions[i1] * r1 + m.Positions[i2] * r2;
                Vector3 n = m.Normals[i0] * w0 + m.Normals[i1] * r1 + m.Normals[i2] * r2;
                if (n.LengthSquared() < 1e-10f) continue;
                n = Vector3.Normalize(n);
                // the stored normal may point inward on flipped grids: make it agree with the face winding
                Vector3 fn = Vector3.Cross(m.Positions[i1] - m.Positions[i0], m.Positions[i2] - m.Positions[i0]);
                if (Vector3.Dot(fn, n) < 0 && fn.LengthSquared() > 1e-14f) n = -n;
                float prob = accept(p, n);
                if (prob <= 0 || F.Hash(seed, k, 4) > prob) continue;
                Vector4 col = m.Colors[i0] * w0 + m.Colors[i1] * r1 + m.Colors[i2] * r2;
                Vector3 flow = flowFn(p, n);
                Vector3 d = flow - n * Vector3.Dot(flow, n);
                if (d.LengthSquared() < 1e-6f)
                {
                    d = Vector3.Cross(n, Vector3.UnitX);
                    if (d.LengthSquared() < 1e-6f) d = Vector3.Cross(n, Vector3.UnitY);
                }
                d = Vector3.Normalize(d);
                // a little random twist so the tufts overlap irregularly
                float twist = (F.Hash(seed, k, 5) - 0.5f) * (hair ? 0.9f : 0.7f);
                Vector3 side0 = Vector3.Normalize(Vector3.Cross(n, d));
                d = Vector3.Normalize(d * F.Cos(twist) + side0 * F.Sin(twist));
                Vector3 side = Vector3.Normalize(Vector3.Cross(n, d));
                float l = len * (0.7f + 0.6f * F.Hash(seed, k, 6));
                float jit = 0.9f + 0.18f * F.Hash(seed, k, 7);
                Vector4 cBase = Shade(col, 0.8f * jit), cTip = Shade(col, 1.06f * jit);
                if (tipColor.W > 0) cTip = F.Mix(cTip, tipColor, 0.55f + 0.45f * F.Hash(seed, k, 8));
                if (hair) Strand(m, p, n, d, side, l * 1.3f, l * 0.2f, cBase, cTip, F.Hash(seed, k, 9));
                else Tuft(m, p, n, d, side, l, l * 0.62f, cBase, cTip, F.Hash(seed, k, 9));
                made++;
            }
            part.FluffTo = m.VertexCount;
            return made;
        }

        /// <summary>Area-weighted random points (position, outward normal) on the base surface of a part (skins: stars, rivets...).</summary>
        public static void SamplePoints(BirdPart part, int count, int seed, List<Vector3> pts, List<Vector3> nrms, Func<Vector3, Vector3, bool> accept = null)
        {
            var m = part != null ? part.Mesh : null;
            if (m == null || count <= 0) return;
            int nt = Math.Min(part.SurfaceTris > 0 ? part.SurfaceTris : m.TriangleCount, m.TriangleCount);
            if (nt <= 0) return;
            var cum = new float[nt];
            float acc = 0;
            for (int i = 0; i < nt; i++)
            {
                Vector3 a = m.Positions[(int)m.Indices[i * 3]], b = m.Positions[(int)m.Indices[i * 3 + 1]], c = m.Positions[(int)m.Indices[i * 3 + 2]];
                acc += Vector3.Cross(b - a, c - a).Length() * 0.5f;
                cum[i] = acc;
            }
            if (acc <= 0) return;
            int made = 0;
            for (int k = 0; k < count * 4 && made < count; k++)
            {
                int ti = Array.BinarySearch(cum, F.Hash(seed, k, 11) * acc);
                if (ti < 0) ti = ~ti;
                if (ti >= nt) ti = nt - 1;
                int i0 = (int)m.Indices[ti * 3], i1 = (int)m.Indices[ti * 3 + 1], i2 = (int)m.Indices[ti * 3 + 2];
                float r1 = F.Hash(seed, k, 12), r2 = F.Hash(seed, k, 13);
                if (r1 + r2 > 1) { r1 = 1 - r1; r2 = 1 - r2; }
                float w0 = 1 - r1 - r2;
                Vector3 p = m.Positions[i0] * w0 + m.Positions[i1] * r1 + m.Positions[i2] * r2;
                Vector3 fn = Vector3.Cross(m.Positions[i1] - m.Positions[i0], m.Positions[i2] - m.Positions[i0]);
                Vector3 n = m.Normals[i0] * w0 + m.Normals[i1] * r1 + m.Normals[i2] * r2;
                if (n.LengthSquared() < 1e-10f) continue;
                n = Vector3.Normalize(n);
                if (Vector3.Dot(fn, n) < 0 && fn.LengthSquared() > 1e-14f) n = -n;
                if (accept != null && !accept(p, n)) continue;
                pts.Add(p); nrms.Add(n); made++;
            }
        }

        static Vector4 Shade(Vector4 c, float k) { return new Vector4(F.Clamp01(c.X * k), F.Clamp01(c.Y * k), F.Clamp01(c.Z * k), 1); }

        /// <summary>Two-triangle feather tent: base edge sunk slightly into the surface, ridge raised, tip lifted (ruffle).</summary>
        static void Tuft(MeshData m, Vector3 p, Vector3 n, Vector3 d, Vector3 side, float len, float width, Vector4 cBase, Vector4 cTip, float rnd)
        {
            float lift = len * (0.14f + 0.22f * rnd);
            Vector3 b = p - n * len * 0.12f - d * len * 0.15f;
            Vector3 lb = b + side * width * 0.5f, rb = b - side * width * 0.5f;
            Vector3 ridge = p + d * len * 0.38f + n * lift * 0.75f;
            Vector3 tip = p + d * len + n * lift;
            Vector3 nr = Vector3.Normalize(n * 0.8f + d * 0.2f);
            int i0 = m.AddVertex(lb, Vector3.Normalize(n + side * 0.35f), new Vector2(0, 0.1f), cBase);
            int i1 = m.AddVertex(rb, Vector3.Normalize(n - side * 0.35f), new Vector2(0, 0.9f), cBase);
            int i2 = m.AddVertex(ridge, nr, new Vector2(0.45f, 0.5f), F.Mix(cBase, cTip, 0.6f));
            int i3 = m.AddVertex(tip, nr, new Vector2(1f, 0.5f), cTip);
            AddTri(m, i0, i2, i3, n);
            AddTri(m, i2, i1, i3, n);
        }

        /// <summary>One thin hair strand (kiwi): a long narrow triangle lying close to the surface, drooping slightly.</summary>
        static void Strand(MeshData m, Vector3 p, Vector3 n, Vector3 d, Vector3 side, float len, float width, Vector4 cBase, Vector4 cTip, float rnd)
        {
            float lift = len * (0.025f + 0.06f * rnd);
            Vector3 b = p - n * len * 0.04f;
            int i0 = m.AddVertex(b + side * width * 0.5f, n, new Vector2(0, 0.3f), cBase);
            int i1 = m.AddVertex(b - side * width * 0.5f, n, new Vector2(0, 0.7f), cBase);
            int i2 = m.AddVertex(p + d * len + n * lift, n, new Vector2(1, 0.5f), cTip);
            AddTri(m, i0, i1, i2, n);
        }

        static void AddTri(MeshData m, int a, int b, int c, Vector3 outward)
        {
            Vector3 fn = Vector3.Cross(m.Positions[b] - m.Positions[a], m.Positions[c] - m.Positions[a]);
            if (Vector3.Dot(fn, outward) >= 0) m.AddTriangle(a, b, c); else m.AddTriangle(a, c, b);
        }
    }
}
