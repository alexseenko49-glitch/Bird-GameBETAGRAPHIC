using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using BirdGame.Common;
using NVorbis;

namespace BirdEngine.Audio
{
    /// <summary>
    /// Disk-streamed sound (music, long ambience). A background streamer thread decodes ahead into a
    /// single-producer/single-consumer ring buffer; the mixer thread only copies out of the ring and never touches the disk.
    /// Looping streams wrap seamlessly inside the decoder, so the consumer sees one continuous signal.
    /// </summary>
    internal sealed class AudioStream
    {
        public readonly string Path;
        public readonly bool Loop;
        public int Channels;
        public int SampleRate;
        public long TotalFrames;          // frames in the file (0 = unknown)

        VorbisReader _vorbis;
        float[] _wavData;                // .wav streams are just decoded fully by the streamer thread (rare)
        long _wavPos;

        float[] _ring;                   // interleaved
        int _ringFrames;
        long _written, _read;            // absolute frame counters (Interlocked access)
        float[] _scratch;

        volatile bool _opened, _failed, _eof, _released, _disposed;
        readonly object _fillGate = new object();

        public AudioStream(string path, bool loop) { Path = path; Loop = loop; }

        public bool Ready { get { return _opened; } }
        public bool Failed { get { return _failed; } }
        /// <summary>True when the decoder reached the end (non-looping) and everything was consumed.</summary>
        public bool Ended { get { return _eof && Available == 0; } }
        public long Available { get { return Interlocked.Read(ref _written) - Interlocked.Read(ref _read); } }
        public long FramesConsumed { get { return Interlocked.Read(ref _read); } }
        public bool Released { get { return _released; } }

        /// <summary>Consumer is done; the streamer thread will close the file.</summary>
        public void Release() { _released = true; }

        void Open()
        {
            try
            {
                if (Path.EndsWith(".wav", StringComparison.OrdinalIgnoreCase))
                {
                    int ch, rate;
                    _wavData = AudioDecoder.DecodeWav(File.ReadAllBytes(Path), out ch, out rate);
                    Channels = ch; SampleRate = rate; TotalFrames = _wavData.Length / ch;
                }
                else
                {
                    _vorbis = new VorbisReader(Path);
                    int ch = _vorbis.Channels;
                    if (ch > 2) throw new InvalidDataException("Streams support mono/stereo only");
                    Channels = ch; SampleRate = _vorbis.SampleRate; TotalFrames = Math.Max(0, _vorbis.TotalSamples);
                }
                _ringFrames = Math.Max(8192, SampleRate); // ~1 s decode-ahead
                _ring = new float[_ringFrames * Channels];
                _scratch = new float[4096 * Channels];
                _opened = true;
            }
            catch (Exception ex)
            {
                Log.Warn("Audio: cannot open stream " + Path + " (" + ex.Message + ")");
                _failed = true;
            }
        }

        /// <summary>Producer side: open if needed and decode until the ring is full. Called by the streamer thread (or the mixer in offline mode).</summary>
        public void Fill()
        {
            lock (_fillGate)
            {
                if (_disposed || _failed) return;
                if (!_opened) { Open(); if (!_opened) return; }
                int guard = 0;
                while (!_eof && guard++ < 64)
                {
                    long free = _ringFrames - Available;
                    if (free < 1024) break;
                    int want = (int)Math.Min(free, _scratch.Length / Channels);
                    int got = DecodeInto(_scratch, want);
                    if (got <= 0)
                    {
                        if (Loop && TotalFrames > 0 && Rewind()) continue;
                        _eof = true;
                        break;
                    }
                    long w = Interlocked.Read(ref _written);
                    for (int i = 0; i < got; i++)
                    {
                        int dst = (int)((w + i) % _ringFrames) * Channels;
                        for (int c = 0; c < Channels; c++) _ring[dst + c] = _scratch[i * Channels + c];
                    }
                    Interlocked.Exchange(ref _written, w + got);
                }
            }
        }

        int DecodeInto(float[] buf, int frames)
        {
            try
            {
                if (_wavData != null)
                {
                    long left = TotalFrames - _wavPos;
                    int n = (int)Math.Min(left, frames);
                    if (n <= 0) return 0;
                    Array.Copy(_wavData, _wavPos * Channels, buf, 0, n * Channels);
                    _wavPos += n;
                    return n;
                }
                int got = _vorbis.ReadSamples(buf, 0, frames * Channels);
                return got / Channels;
            }
            catch (Exception ex)
            {
                Log.Warn("Audio: stream decode error in " + Path + " (" + ex.Message + ")");
                _failed = true;
                return 0;
            }
        }

        bool Rewind()
        {
            try
            {
                if (_wavData != null) { _wavPos = 0; return true; }
                _vorbis.SamplePosition = 0;
                return true;
            }
            catch (Exception ex)
            {
                Log.Warn("Audio: cannot loop stream " + Path + " (" + ex.Message + ")");
                return false;
            }
        }

        /// <summary>Consumer side (mixer thread): copies up to 'frames' frames into dst (interleaved, Channels wide). Returns frames copied.</summary>
        public int Read(float[] dst, int dstFrameOffset, int frames)
        {
            if (!_opened) return 0;
            long r = Interlocked.Read(ref _read);
            long avail = Interlocked.Read(ref _written) - r;
            int n = (int)Math.Min(avail, frames);
            for (int i = 0; i < n; i++)
            {
                int src = (int)((r + i) % _ringFrames) * Channels;
                int d = (dstFrameOffset + i) * Channels;
                for (int c = 0; c < Channels; c++) dst[d + c] = _ring[src + c];
            }
            Interlocked.Exchange(ref _read, r + n);
            return n;
        }

        public void DisposeDecoder()
        {
            lock (_fillGate)
            {
                _disposed = true;
                if (_vorbis != null) { try { _vorbis.Dispose(); } catch (Exception) { } _vorbis = null; }
                _wavData = null;
            }
        }
    }

    /// <summary>Background thread that keeps every active stream's ring buffer full.</summary>
    internal sealed class StreamPump : IDisposable
    {
        readonly List<AudioStream> _streams = new List<AudioStream>();
        readonly object _gate = new object();
        readonly Thread _thread;
        readonly AutoResetEvent _wake = new AutoResetEvent(false);
        volatile bool _quit;

        public StreamPump()
        {
            _thread = new Thread(Run) { IsBackground = true, Name = "BirdAudioStreamer", Priority = ThreadPriority.AboveNormal };
            _thread.Start();
        }

        public void Add(AudioStream s)
        {
            lock (_gate) _streams.Add(s);
            _wake.Set();
        }

        public void Wake() { _wake.Set(); }

        void Run()
        {
            var work = new List<AudioStream>();
            while (!_quit)
            {
                work.Clear();
                lock (_gate)
                {
                    for (int i = _streams.Count - 1; i >= 0; i--)
                    {
                        if (_streams[i].Released) { work.Add(_streams[i]); _streams.RemoveAt(i); }
                    }
                }
                foreach (var s in work) s.DisposeDecoder();
                work.Clear();
                lock (_gate) work.AddRange(_streams);
                foreach (var s in work)
                {
                    try { s.Fill(); } catch (Exception ex) { Log.Warn("Audio streamer: " + ex.Message); }
                }
                _wake.WaitOne(15);
            }
            lock (_gate) { foreach (var s in _streams) s.DisposeDecoder(); _streams.Clear(); }
        }

        public void Dispose()
        {
            _quit = true;
            _wake.Set();
            try { _thread.Join(500); } catch (Exception) { }
        }
    }
}
