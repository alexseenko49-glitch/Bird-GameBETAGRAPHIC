using System;
using System.Collections.Generic;
using System.IO;
using BirdGame.Common;

namespace BirdEngine.Audio
{
    /// <summary>
    /// Sound id resolution + decoded clip cache. id "sfx/wing_flap" -> assets/audio/sfx/wing_flap.ogg|.wav, otherwise
    /// random variation sfx/wing_flap_01.._NN (never the same variation twice in a row). Game thread only.
    /// </summary>
    internal sealed class SoundLibrary
    {
        /// <summary>Files larger than this are streamed from disk instead of decoded into memory (~15 s of OGG).</summary>
        public long StreamThresholdBytes = 320 * 1024;
        public bool SyncLoad;

        readonly string _root;
        readonly Dictionary<string, Entry> _entries = new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, SoundClip> _clips = new Dictionary<string, SoundClip>(StringComparer.OrdinalIgnoreCase);
        readonly HashSet<string> _warned = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        readonly Random _rng = new Random();

        sealed class Entry
        {
            public string[] Files;   // empty = missing
            public int Last = -1;
        }

        public SoundLibrary(string audioRoot) { _root = audioRoot; }

        public string Root { get { return _root; } }

        static readonly string[] Exts = { ".ogg", ".wav" };

        string FindFile(string id)
        {
            string basePath = Path.Combine(_root, id.Replace('/', Path.DirectorySeparatorChar));
            foreach (var e in Exts)
            {
                string p = basePath + e;
                if (File.Exists(p)) return p;
            }
            return null;
        }

        Entry Lookup(string id)
        {
            Entry e;
            if (_entries.TryGetValue(id, out e)) return e;
            var files = new List<string>();
            try
            {
                string exact = FindFile(id);
                if (exact != null) files.Add(exact);
                else
                {
                    for (int i = 1; i <= 99; i++)
                    {
                        string f = FindFile(id + "_" + i.ToString("00"));
                        if (f == null) break;
                        files.Add(f);
                    }
                }
            }
            catch (Exception ex) { Log.Warn("Audio: bad sound id '" + id + "' (" + ex.Message + ")"); }
            e = new Entry { Files = files.ToArray() };
            _entries[id] = e;
            return e;
        }

        public bool Exists(string id) { return !string.IsNullOrEmpty(id) && Lookup(id).Files.Length > 0; }

        public int VariationCount(string id) { return string.IsNullOrEmpty(id) ? 0 : Lookup(id).Files.Length; }

        /// <summary>Picks the file for an id (random variation, avoiding an immediate repeat). Logs one warning for missing ids.</summary>
        public string PickFile(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            var e = Lookup(id);
            if (e.Files.Length == 0)
            {
                if (_warned.Add(id)) Log.Warn("Audio: missing sound '" + id + "' (looked for assets/audio/" + id + ".ogg|.wav or _01.._NN variations)");
                return null;
            }
            int idx = 0;
            if (e.Files.Length > 1)
            {
                idx = _rng.Next(e.Files.Length - 1);
                if (idx >= e.Last && e.Last >= 0) idx++;
            }
            e.Last = idx;
            return e.Files[idx];
        }

        /// <summary>All files for a music id: exact file, else numbered tracks id_1..id_N / id_01..id_NN (playlist).</summary>
        public List<string> ResolveTrackIds(string id)
        {
            var list = new List<string>();
            if (string.IsNullOrEmpty(id)) return list;
            if (FindFile(id) != null) { list.Add(id); return list; }
            for (int i = 1; i <= 99; i++)
            {
                string a = id + "_" + i, b = id + "_" + i.ToString("00");
                if (FindFile(a) != null) list.Add(a);
                else if (FindFile(b) != null) list.Add(b);
                else break;
            }
            return list;
        }

        public bool ShouldStream(string file)
        {
            try { return new FileInfo(file).Length > StreamThresholdBytes; }
            catch (Exception) { return false; }
        }

        public SoundClip GetClip(string file)
        {
            SoundClip c;
            if (!_clips.TryGetValue(file, out c))
            {
                c = new SoundClip(file);
                _clips[file] = c;
            }
            c.Request(SyncLoad);
            return c;
        }

        public void Preload(string id)
        {
            var e = Lookup(id);
            foreach (var f in e.Files) if (!ShouldStream(f)) GetClip(f);
        }

        public void ClearCache() { _clips.Clear(); _entries.Clear(); }
    }
}
