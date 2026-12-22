using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text;
using BirdEngine.Graphics;

namespace BirdGame.Content.Environment
{
    /// <summary>CPU side of a .bgm nature model (written by tools/models/gltf_to_bgm.py and tools/models/nature/trees.py):
    /// quantised LOD meshes, material table, collision, perches and nest spots. Little endian.</summary>
    public sealed class BgmModel
    {
        public sealed class Mat
        {
            public string Name, Albedo, Normal, Orm;
            public bool Foliage, DoubleSided, CastShadows;
            public float Cutoff, Wind, Roughness, Translucency, Parallax;
            public Vector3 Tint;
        }
        public sealed class Part { public int Material; public MeshData Data; }

        public string Name;
        public string[] Tags;
        public float Radius, Height, CollisionRadius, CollisionHeight;
        public bool Sphere;
        public Vector3[] Perches, Nests;
        public Mat[] Materials;
        public float[] LodDistances;
        public List<Part>[] Lods;

        /// <summary>Reads a model; headerOnly stops after the tags and sizes (used to build the catalogue).</summary>
        public static BgmModel Load(string path, bool headerOnly = false)
        {
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 65536))
            using (var r = new BinaryReader(fs, Encoding.ASCII))
            {
                if (r.ReadByte() != 'B' || r.ReadByte() != 'G' || r.ReadByte() != 'M' || r.ReadByte() != '1') throw new InvalidDataException("Not a BGM1 file: " + path);
                var m = new BgmModel { Name = Path.GetFileNameWithoutExtension(path) };
                m.Tags = Str(r).Split(',');
                m.Radius = r.ReadSingle(); m.Height = r.ReadSingle(); m.CollisionRadius = r.ReadSingle(); m.CollisionHeight = r.ReadSingle();
                m.Sphere = r.ReadByte() != 0;
                if (headerOnly) return m;
                m.Perches = Points(r); m.Nests = Points(r);
                m.Materials = new Mat[r.ReadByte()];
                for (int i = 0; i < m.Materials.Length; i++)
                {
                    var t = new Mat { Name = Str(r) };
                    t.Foliage = r.ReadByte() == 1;
                    t.Albedo = Str(r); t.Normal = Str(r); t.Orm = Str(r);
                    t.Cutoff = r.ReadSingle(); t.Wind = r.ReadSingle(); t.Roughness = r.ReadSingle(); t.Translucency = r.ReadSingle(); t.Parallax = r.ReadSingle();
                    t.Tint = V3(r);
                    int fl = r.ReadByte(); t.DoubleSided = (fl & 1) != 0; t.CastShadows = (fl & 2) != 0;
                    m.Materials[i] = t;
                }
                m.Lods = new List<Part>[r.ReadByte()];
                m.LodDistances = new float[m.Lods.Length];
                for (int i = 0; i < m.Lods.Length; i++) m.LodDistances[i] = r.ReadSingle();
                for (int l = 0; l < m.Lods.Length; l++)
                {
                    int np = r.ReadByte();
                    m.Lods[l] = new List<Part>(np);
                    for (int p = 0; p < np; p++) m.Lods[l].Add(ReadPart(r));
                }
                return m;
            }
        }

        static string Str(BinaryReader r) { int n = r.ReadUInt16(); return n == 0 ? "" : Encoding.ASCII.GetString(r.ReadBytes(n)); }
        static Vector3 V3(BinaryReader r) { float x = r.ReadSingle(), y = r.ReadSingle(), z = r.ReadSingle(); return new Vector3(x, y, z); }
        static Vector3[] Points(BinaryReader r) { var a = new Vector3[r.ReadUInt16()]; for (int i = 0; i < a.Length; i++) a[i] = V3(r); return a; }

        static Part ReadPart(BinaryReader r)
        {
            var part = new Part { Material = r.ReadByte() };
            int nv = r.ReadInt32(), ni = r.ReadInt32();
            if (nv < 0 || ni < 0 || nv > 4000000 || ni > 12000000) throw new InvalidDataException("Corrupt BGM part");
            Vector3 lo = V3(r), ex = V3(r) / 65535f;
            Vector2 ul = new Vector2(r.ReadSingle(), r.ReadSingle()), ue = new Vector2(r.ReadSingle(), r.ReadSingle()) / 65535f;
            byte[] p = r.ReadBytes(nv * 6), n = r.ReadBytes(nv * 3), u = r.ReadBytes(nv * 4), c = r.ReadBytes(nv * 3);
            bool wide = nv >= 65536;
            byte[] ix = r.ReadBytes(ni * (wide ? 4 : 2));
            var d = new MeshData();
            d.Positions.Capacity = nv; d.Normals.Capacity = nv; d.UVs.Capacity = nv; d.Colors.Capacity = nv; d.Indices.Capacity = ni;
            for (int i = 0; i < nv; i++)
            {
                int a = i * 6, b = i * 3, e = i * 4;
                d.Positions.Add(lo + new Vector3((p[a] | p[a + 1] << 8) * ex.X, (p[a + 2] | p[a + 3] << 8) * ex.Y, (p[a + 4] | p[a + 5] << 8) * ex.Z));
                d.Normals.Add(Vector3.Normalize(new Vector3((sbyte)n[b], (sbyte)n[b + 1], (sbyte)n[b + 2]) + new Vector3(0, 1e-4f, 0)));
                d.UVs.Add(ul + new Vector2((u[e] | u[e + 1] << 8) * ue.X, (u[e + 2] | u[e + 3] << 8) * ue.Y));
                d.Colors.Add(new Vector4(c[b] / 255f, c[b + 1] / 255f, c[b + 2] / 255f, 1f));
            }
            for (int i = 0; i < ni; i++) d.Indices.Add(wide ? BitConverter.ToUInt32(ix, i * 4) : (uint)(ix[i * 2] | ix[i * 2 + 1] << 8));
            part.Data = d;
            return part;
        }
    }
}
