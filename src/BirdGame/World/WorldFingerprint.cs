using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace BirdGame.World
{
    /// <summary>
    /// The gameplay data of a generated map as plain numbers, to check that different builds (.NET Framework x64 / x86, .NET 8) generate the
    /// same world. Command line: BirdGame.exe --world-hash FILE (all maps: hashes as text in FILE, data in FILE.bin) and
    /// BirdGame.exe --world-compare A B REPORT (exit code 0 = identical or equal within the tolerance, 1 = different worlds).
    /// The 32-bit runtime calculates with x87 precision, so the last bits may differ: hashes tell "identical", the tolerance decides.
    /// </summary>
    public sealed class WorldFingerprint
    {
        public struct Item { public int Kind; public float X, Y, Z, A, B; }

        public const float Step = 8f;
        /// <summary>Largest harmless difference of a position or height (m).</summary>
        public const float Tolerance = 0.05f;

        public string MapId;
        public Item Spawn;
        public readonly List<float> Heights = new List<float>();
        /// <summary>Region, water, ice, salt, lava per grid point.</summary>
        public readonly List<byte> Biome = new List<byte>();
        public readonly List<Item> Instances = new List<Item>(), Colliders = new List<Item>(), Perches = new List<Item>(), Nests = new List<Item>(), Resources = new List<Item>();

        public static WorldFingerprint Of(GameWorld w)
        {
            var f = new WorldFingerprint { MapId = w.MapId, Spawn = new Item { X = w.PlayerSpawn.X, Y = w.PlayerSpawn.Y, Z = w.PlayerSpawn.Z } };
            for (float z = -w.HalfSizeZ; z <= w.HalfSizeZ; z += Step)
                for (float x = -w.HalfSizeX; x <= w.HalfSizeX; x += Step)
                {
                    float wh, y; bool ice;
                    f.Heights.Add(w.GetHeight(x, z));
                    bool wet = w.GetWater(x, z, out wh, out ice);
                    f.Biome.Add((byte)((int)w.GetRegion(x, z) | (wet ? 16 : 0) | (wet && ice ? 32 : 0) | (w.IsSaltWater(x, z) ? 64 : 0) | (w.GetHazard(x, z, out y) ? 128 : 0)));
                }
            foreach (var p in w.Perches) f.Perches.Add(new Item { Kind = p.High ? 1 : 0, X = p.Position.X, Y = p.Position.Y, Z = p.Position.Z });
            foreach (var n in w.Nests) f.Nests.Add(new Item { Kind = (int)n.Region, X = n.Position.X, Y = n.Position.Y, Z = n.Position.Z });
            foreach (var r in w.ResourceSpawns) f.Resources.Add(new Item { Kind = (int)r.Kind, X = r.Position.X, Y = r.Position.Y, Z = r.Position.Z });
            var pw = w as ProceduralWorld;
            if (pw != null) pw.DumpTo(f);
            return f;
        }

        // ---------------------------------------------------------------- hashes
        static unsafe void Mix(ref ulong h, float v) { h = (h ^ *(uint*)&v) * 1099511628211UL; }
        const ulong Seed = 14695981039346656037UL;

        static ulong Hash(List<Item> l)
        {
            ulong h = Seed;
            foreach (var i in l) { h = (h ^ (uint)i.Kind) * 1099511628211UL; Mix(ref h, i.X); Mix(ref h, i.Y); Mix(ref h, i.Z); Mix(ref h, i.A); Mix(ref h, i.B); }
            return h;
        }

        /// <summary>One line: "map all=HASH heights=... biome=... instances=COUNT:HASH ...".</summary>
        public string HashLine()
        {
            ulong hh = Seed, hb = Seed;
            foreach (float v in Heights) Mix(ref hh, v);
            foreach (byte b in Biome) hb = (hb ^ b) * 1099511628211UL;
            var parts = new[] { Hash(new List<Item> { Spawn }), hh, hb, Hash(Instances), Hash(Colliders), Hash(Perches), Hash(Nests), Hash(Resources) };
            ulong all = Seed;
            foreach (ulong p in parts) all = (all ^ p) * 1099511628211UL;
            return string.Format(CultureInfo.InvariantCulture, "{0} all={1:x16} spawn={2:x8} heights={3:x8} biome={4:x8} instances={5}:{6:x8} colliders={7}:{8:x8} perches={9}:{10:x8} nests={11}:{12:x8} resources={13}:{14:x8}",
                MapId, all, (uint)parts[0], (uint)parts[1], (uint)parts[2], Instances.Count, (uint)parts[3], Colliders.Count, (uint)parts[4], Perches.Count, (uint)parts[5], Nests.Count, (uint)parts[6], Resources.Count, (uint)parts[7]);
        }

        // ---------------------------------------------------------------- comparison
        /// <summary>Do two builds agree well enough to play together? report explains the result in one line.</summary>
        public static bool Compatible(WorldFingerprint a, WorldFingerprint b, out string report)
        {
            var sb = new StringBuilder();
            bool ok = a.MapId == b.MapId && a.Heights.Count == b.Heights.Count;
            if (!ok) { report = "different map or size"; return false; }
            int off = 0, biome = 0; float worst = 0;
            for (int i = 0; i < a.Heights.Count; i++)
            {
                float d = Math.Abs(a.Heights[i] - b.Heights[i]);
                worst = Math.Max(worst, d);
                if (!(d <= Tolerance)) off++;
                if (a.Biome[i] != b.Biome[i]) biome++;
            }
            sb.AppendFormat(CultureInfo.InvariantCulture, "height difference max {0:0.#####} m, {1} of {2} points above {3} m, {4} points with another biome", worst, off, a.Heights.Count, Tolerance, biome);
            if (off > a.Heights.Count / 5000 || biome > a.Heights.Count / 1000) ok = false;
            ok &= Match("spawn", new List<Item> { a.Spawn }, new List<Item> { b.Spawn }, 0f, sb);
            ok &= Match("instances", a.Instances, b.Instances, 0.001f, sb);
            ok &= Match("colliders", a.Colliders, b.Colliders, 0.001f, sb);
            ok &= Match("perches", a.Perches, b.Perches, 0.002f, sb);
            // nests are respawn points and items are addressed by index: these must agree completely
            ok &= Match("nests", a.Nests, b.Nests, 0f, sb);
            ok &= Match("resources", a.Resources, b.Resources, 0f, sb);
            report = sb.ToString();
            return ok;
        }

        static bool Close(Item p, Item q) { return p.Kind == q.Kind && Math.Abs(p.X - q.X) <= Tolerance && Math.Abs(p.Y - q.Y) <= Tolerance && Math.Abs(p.Z - q.Z) <= Tolerance; }

        /// <summary>Entries without a partner in the other list (order must match apart from the missing ones).</summary>
        static bool Match(string name, List<Item> a, List<Item> b, float allowed, StringBuilder sb)
        {
            int i = 0, j = 0, lost = 0;
            while (i < a.Count && j < b.Count)
            {
                if (Close(a[i], b[j])) { i++; j++; continue; }
                // resynchronise: the smallest skip that fits again
                int found = -1, si = 0;
                for (int k = 1; k <= 64 && found < 0; k++)
                    for (int x = 0; x <= k; x++)
                        if (i + x < a.Count && j + k - x < b.Count && Close(a[i + x], b[j + k - x])) { found = k; si = x; break; }
                if (found < 0) { i++; j++; lost += 2; continue; }
                i += si; j += found - si; lost += found;
            }
            lost += (a.Count - i) + (b.Count - j);
            bool ok = lost <= allowed * (a.Count + b.Count);
            if (lost > 0 || a.Count != b.Count) sb.Append("; ").Append(name).Append(": ").Append(a.Count).Append(" / ").Append(b.Count).Append(", ").Append(lost).Append(" without a partner").Append(ok ? "" : " (TOO MANY)");
            return ok;
        }

        // ---------------------------------------------------------------- files
        void Write(BinaryWriter w)
        {
            w.Write(MapId); WriteList(w, new List<Item> { Spawn });
            w.Write(Heights.Count);
            foreach (float v in Heights) w.Write(v);
            foreach (byte b in Biome) w.Write(b);
            foreach (var l in new[] { Instances, Colliders, Perches, Nests, Resources }) WriteList(w, l);
        }

        static void WriteList(BinaryWriter w, List<Item> l)
        {
            w.Write(l.Count);
            foreach (var i in l) { w.Write(i.Kind); w.Write(i.X); w.Write(i.Y); w.Write(i.Z); w.Write(i.A); w.Write(i.B); }
        }

        static WorldFingerprint Read(BinaryReader r)
        {
            var f = new WorldFingerprint { MapId = r.ReadString() };
            var s = new List<Item>(); ReadList(r, s); f.Spawn = s[0];
            int n = r.ReadInt32();
            for (int i = 0; i < n; i++) f.Heights.Add(r.ReadSingle());
            for (int i = 0; i < n; i++) f.Biome.Add(r.ReadByte());
            foreach (var l in new[] { f.Instances, f.Colliders, f.Perches, f.Nests, f.Resources }) ReadList(r, l);
            return f;
        }

        static void ReadList(BinaryReader r, List<Item> l)
        {
            int n = r.ReadInt32();
            for (int i = 0; i < n; i++) l.Add(new Item { Kind = r.ReadInt32(), X = r.ReadSingle(), Y = r.ReadSingle(), Z = r.ReadSingle(), A = r.ReadSingle(), B = r.ReadSingle() });
        }

        // ---------------------------------------------------------------- command line
        /// <summary>--world-hash FILE. Returns the exit code.</summary>
        public static int WriteAll(string file)
        {
            try
            {
                var text = new StringBuilder();
                using (var bin = new BinaryWriter(File.Create(file + ".bin")))
                {
                    bin.Write(MapCatalog.All.Length);
                    foreach (var info in MapCatalog.All)
                        using (var w = MapCatalog.Create(info.Id))
                        {
                            var f = Of(w);
                            f.Write(bin);
                            text.AppendLine(f.HashLine());
                        }
                }
                File.WriteAllText(file, text.ToString());
                return 0;
            }
            catch (Exception ex) { File.WriteAllText(file, "ERROR " + ex); return 1; }
        }

        /// <summary>--world-compare A B REPORT: A and B as written by --world-hash.</summary>
        public static int CompareFiles(string a, string b, string reportFile)
        {
            bool all = true;
            var text = new StringBuilder();
            try
            {
                using (var ra = new BinaryReader(File.OpenRead(a + ".bin")))
                using (var rb = new BinaryReader(File.OpenRead(b + ".bin")))
                {
                    int n = ra.ReadInt32();
                    if (n != rb.ReadInt32()) { text.AppendLine("DIFFERENT number of maps"); all = false; n = 0; }
                    for (int i = 0; i < n; i++)
                    {
                        var fa = Read(ra); var fb = Read(rb);
                        string report;
                        bool ok = Compatible(fa, fb, out report);
                        text.AppendLine((fa.HashLine() == fb.HashLine() ? "IDENTICAL " : ok ? "COMPATIBLE " : "DIFFERENT ") + fa.MapId + ": " + report);
                        all &= ok;
                    }
                }
            }
            catch (Exception ex) { text.AppendLine("ERROR " + ex); all = false; }
            File.WriteAllText(reportFile, text.ToString());
            return all ? 0 : 1;
        }
    }
}
