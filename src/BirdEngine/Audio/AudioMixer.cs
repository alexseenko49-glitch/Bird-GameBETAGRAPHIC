using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;

namespace BirdEngine.Audio
{
    /// <summary>
    /// One playing sound. Created on the game thread, handed to the mixer through a lock-free queue.
    /// Game-thread controls are plain volatile fields (no locks); all other state belongs to the mixer thread.
    /// </summary>
    internal sealed class Voice
    {
        // --- immutable after creation ---
        public int Id;
        public string SoundId;
        public AudioBus Bus;
        public int Priority;
        public SoundClip Clip;
        public AudioStream Stream;
        public bool Loop;
        public bool Positional;
        public float MinDistance = 2f, MaxDistance = 60f;
        public float FadeInSeconds;

        // --- written by the game thread ---
        public volatile float TargetVolume = 1f;
        public volatile float VolumeRampSeconds = 0.02f;
        public volatile float TargetPitch = 1f;
        public volatile float Pan;
        public volatile float PosX, PosY, PosZ;
        public volatile bool StopRequested;
        public volatile float StopFadeSeconds;

        // --- written by the mixer thread, read by the game thread ---
        public volatile bool Finished;
        public volatile float PlayedSeconds;
        /// <summary>Seconds left for non-looping streams/clips (-1 unknown).</summary>
        public volatile float RemainingSeconds = -1f;

        // --- mixer-thread private ---
        internal double Pos;              // fractional source frame (clips) / window-relative (streams)
        internal float CurVolume = -1f, VolStep, LastTargetVolume = -1f;
        internal float Fade = 1f, FadeRate;          // envelope parameter 0..1, rate per sample (negative = fading out)
        internal bool Stopping;
        internal float GainL, GainR;                 // last applied per-channel gains (for ramping)
        internal bool GainsInit;
        internal float LpL, LpR, LpCoef = 1f;
        internal float WaitSeconds;
        internal bool Started;
        internal float Audibility;                   // last overall gain, for voice stealing
        internal long Order;
        // stream window
        internal float[] Win;
        internal long WinStart;                      // absolute frame index of Win[0]
        internal int WinCount;
        internal long ConsumedFrames;
    }

    /// <summary>
    /// BIRD ENGINE software mixer: 44.1 kHz stereo float, Hermite resampling, equal-power panning, 3D distance model with
    /// air-absorption low-pass, 4 buses with smoothed gains, voice limit with priority stealing, master peak limiter.
    /// Render() is called by the output thread (or directly for offline rendering) and never blocks on the game thread.
    /// </summary>
    internal sealed class AudioMixer
    {
        public const int SampleRate = 44100;
        public const int MaxBlock = 512;
        public const int BusCount = 4;

        public int MaxVoices = 48;
        public int MaxInstancesPerSound = 8;
        /// <summary>When true, streams are filled synchronously from Render (offline/tests).</summary>
        public bool SyncStreams;
        public StreamPump Pump;

        readonly ConcurrentQueue<Voice> _incoming = new ConcurrentQueue<Voice>();
        readonly List<Voice> _voices = new List<Voice>(64);
        readonly float[][] _bus = new float[BusCount][];
        readonly float[] _tmp = new float[MaxBlock * 2];
        readonly float[] _busTarget = new float[BusCount];
        readonly float[] _busCur = new float[BusCount];
        readonly object _renderGate = new object();
        bool _busInit;
        float _masterTarget = 1f, _masterCur = 1f;
        float _limGain = 1f;
        long _order;
        float _peakHold;
        float _duckTarget = 1f, _duckCur = 1f;

        /// <summary>Music gain multiplier target (1 = no ducking). Environment is ducked half as much.</summary>
        public void SetDuck(float target) { Volatile.Write(ref _duckTarget, target < 0f ? 0f : (target > 1f ? 1f : target)); }

        // listener (written by game thread)
        volatile float _lx, _ly, _lz, _fx, _fy = 0f, _fz = 1f;

        public AudioMixer()
        {
            for (int b = 0; b < BusCount; b++) { _bus[b] = new float[MaxBlock * 2]; _busTarget[b] = 1f; _busCur[b] = 1f; }
        }

        /// <summary>Number of voices currently owned by the mixer (approximate when read from another thread).</summary>
        public volatile int ActiveVoices;
        /// <summary>Peak absolute output sample since last read of PeakAndReset (diagnostics/tests).</summary>
        public float PeakAndReset() { float p = _peakHold; _peakHold = 0; return p; }
        public long FramesRendered;

        public void Enqueue(Voice v) { _incoming.Enqueue(v); }

        public void SetListener(float x, float y, float z, float fx, float fy, float fz)
        {
            float len = (float)Math.Sqrt(fx * fx + fy * fy + fz * fz);
            if (len < 1e-5f) { fx = 0; fy = 0; fz = 1; len = 1; }
            _lx = x; _ly = y; _lz = z; _fx = fx / len; _fy = fy / len; _fz = fz / len;
        }

        public void SetBusGains(float master, float music, float effects, float environment, float ui)
        {
            Volatile.Write(ref _masterTarget, Sanitize(master));
            Volatile.Write(ref _busTarget[(int)AudioBus.Music], Sanitize(music));
            Volatile.Write(ref _busTarget[(int)AudioBus.Effects], Sanitize(effects));
            Volatile.Write(ref _busTarget[(int)AudioBus.Environment], Sanitize(environment));
            Volatile.Write(ref _busTarget[(int)AudioBus.UI], Sanitize(ui));
        }

        static float Sanitize(float v) { return float.IsNaN(v) || v < 0 ? 0f : (v > 2f ? 2f : v); }

        /// <summary>Renders 'frames' stereo frames into dst (interleaved, offset in floats). Output is limited to [-1, 1].</summary>
        public void Render(float[] dst, int offset, int frames)
        {
            lock (_renderGate)
            {
                int done = 0;
                while (done < frames)
                {
                    int n = Math.Min(MaxBlock, frames - done);
                    RenderBlock(dst, offset + done * 2, n);
                    done += n;
                }
            }
        }

        void RenderBlock(float[] dst, int off, int n)
        {
            AcceptNewVoices();
            for (int b = 0; b < BusCount; b++) Array.Clear(_bus[b], 0, n * 2);

            float lx = _lx, ly = _ly, lz = _lz, fx = _fx, fy = _fy, fz = _fz;
            // right = forward x up (right-handed, Y up)
            float rx = -fz, rz = fx; // cross((fx,fy,fz),(0,1,0)) = (fy*0 - fz*1, fz*0 - fx*0, fx*1 - fy*0)
            float rlen = (float)Math.Sqrt(rx * rx + rz * rz);
            if (rlen < 1e-4f) { rx = 1; rz = 0; } else { rx /= rlen; rz /= rlen; }

            for (int i = _voices.Count - 1; i >= 0; i--)
            {
                var v = _voices[i];
                bool alive = RenderVoice(v, n, lx, ly, lz, fx, fy, fz, rx, rz);
                if (!alive)
                {
                    v.Finished = true;
                    if (v.Stream != null) { v.Stream.Release(); if (Pump != null) Pump.Wake(); else v.Stream.DisposeDecoder(); }
                    _voices.RemoveAt(i);
                }
            }
            ActiveVoices = _voices.Count;
            if (Pump != null && HasStreams()) Pump.Wake();

            // bus mix with smoothed gains (~30 ms one-pole per sample => click-free volume changes)
            if (!_busInit)
            {
                for (int b = 0; b < BusCount; b++) _busCur[b] = Volatile.Read(ref _busTarget[b]);
                _masterCur = Volatile.Read(ref _masterTarget);
                _busInit = true;
            }
            const float k = 1f - 0.99924f; // exp(-1/(0.03*44100))
            float mt = Volatile.Read(ref _masterTarget);
            float t0 = Volatile.Read(ref _busTarget[0]), t1 = Volatile.Read(ref _busTarget[1]), t2 = Volatile.Read(ref _busTarget[2]), t3 = Volatile.Read(ref _busTarget[3]);
            float g0 = _busCur[0], g1 = _busCur[1], g2 = _busCur[2], g3 = _busCur[3], gm = _masterCur;
            float[] b0 = _bus[0], b1 = _bus[1], b2 = _bus[2], b3 = _bus[3];
            float lim = _limGain;
            const float ceiling = 0.97f;
            const float release = 1f - 0.99985f; // ~150 ms
            float peak = _peakHold;
            float dt = Volatile.Read(ref _duckTarget), dk = _duckCur;
            const float duckAttack = 1f - 0.99849f;  // ~15 ms
            const float duckRelease = 1f - 0.99994f; // ~400 ms
            for (int s = 0; s < n; s++)
            {
                g0 += (t0 - g0) * k; g1 += (t1 - g1) * k; g2 += (t2 - g2) * k; g3 += (t3 - g3) * k; gm += (mt - gm) * k;
                dk += (dt - dk) * (dt < dk ? duckAttack : duckRelease);
                float m0 = g0 * dk, m2 = g2 * (0.5f + 0.5f * dk);
                int j = s * 2;
                float l = (b0[j] * m0 + b1[j] * g1 + b2[j] * m2 + b3[j] * g3) * gm;
                float r = (b0[j + 1] * m0 + b1[j + 1] * g1 + b2[j + 1] * m2 + b3[j + 1] * g3) * gm;
                float a = Math.Max(Math.Abs(l), Math.Abs(r)) * lim;
                if (a > ceiling) lim = ceiling / Math.Max(1e-9f, Math.Max(Math.Abs(l), Math.Abs(r)));
                else lim += (1f - lim) * release;
                l *= lim; r *= lim;
                if (l > 1f) l = 1f; else if (l < -1f) l = -1f;
                if (r > 1f) r = 1f; else if (r < -1f) r = -1f;
                if (float.IsNaN(l)) l = 0f;
                if (float.IsNaN(r)) r = 0f;
                dst[off + j] = l; dst[off + j + 1] = r;
                float pa = Math.Max(Math.Abs(l), Math.Abs(r));
                if (pa > peak) peak = pa;
            }
            _peakHold = peak;
            _duckCur = dk;
            _limGain = lim;
            _busCur[0] = g0; _busCur[1] = g1; _busCur[2] = g2; _busCur[3] = g3; _masterCur = gm;
            FramesRendered += n;
        }

        bool HasStreams()
        {
            for (int i = 0; i < _voices.Count; i++) if (_voices[i].Stream != null) return true;
            return false;
        }

        void AcceptNewVoices()
        {
            Voice v;
            while (_incoming.TryDequeue(out v))
            {
                v.Order = ++_order;
                v.Fade = v.FadeInSeconds > 0 ? 0f : 1f;
                v.FadeRate = v.FadeInSeconds > 0 ? 1f / (v.FadeInSeconds * SampleRate) : 0f;
                // per-sound instance limit: retire the oldest instance of the same id
                int same = 0; Voice oldest = null;
                foreach (var o in _voices)
                {
                    if (o.Stopping || o.SoundId != v.SoundId) continue;
                    same++;
                    if (oldest == null || o.Order < oldest.Order) oldest = o;
                }
                if (same >= MaxInstancesPerSound && oldest != null) BeginStop(oldest, 0.03f);
                // global voice limit with priority stealing
                int active = 0;
                foreach (var o in _voices) if (!o.Stopping) active++;
                if (active >= MaxVoices)
                {
                    Voice victim = null; float best = float.MaxValue;
                    foreach (var o in _voices)
                    {
                        if (o.Stopping) continue;
                        float score = o.Priority * 4f + o.Audibility + (o.Loop ? 1f : 0f) + (o.Started ? 0f : 0.5f);
                        if (score < best) { best = score; victim = o; }
                    }
                    float newScore = v.Priority * 4f + 1f;
                    if (victim != null && best <= newScore) BeginStop(victim, 0.01f);
                    else { v.Finished = true; if (v.Stream != null) v.Stream.Release(); continue; }
                }
                if (_voices.Count >= MaxVoices + 16)
                {
                    // hard cap (too many voices still fading): drop the new voice
                    v.Finished = true; if (v.Stream != null) v.Stream.Release();
                    continue;
                }
                _voices.Add(v);
            }
        }

        static void BeginStop(Voice v, float seconds)
        {
            v.Stopping = true;
            if (seconds <= 0f) { v.Fade = 0f; v.FadeRate = -1f; return; }
            v.FadeRate = -Math.Max(v.Fade, 0.001f) / (seconds * SampleRate);
        }

        /// <summary>Returns false when the voice is finished and should be removed.</summary>
        bool RenderVoice(Voice v, int n, float lx, float ly, float lz, float fx, float fy, float fz, float rx, float rz)
        {
            // ---- source readiness ----
            int channels, srcRate;
            if (v.Clip != null)
            {
                int st = v.Clip.State;
                if (st == SoundClip.StateFailed) return false;
                if (st == SoundClip.StateLoading)
                {
                    v.WaitSeconds += n / (float)SampleRate;
                    return !(v.WaitSeconds > 2f || v.StopRequested);
                }
                channels = v.Clip.Channels; srcRate = v.Clip.SampleRate;
            }
            else if (v.Stream != null)
            {
                if (SyncStreams) v.Stream.Fill();
                if (v.Stream.Failed) return false;
                if (!v.Stream.Ready)
                {
                    v.WaitSeconds += n / (float)SampleRate;
                    return !(v.WaitSeconds > 3f || v.StopRequested);
                }
                channels = v.Stream.Channels; srcRate = v.Stream.SampleRate;
            }
            else return false;
            v.Started = true;

            // ---- control updates ----
            if (v.StopRequested && !v.Stopping) BeginStop(v, v.StopFadeSeconds);
            float tv = v.TargetVolume;
            if (v.CurVolume < 0f) { v.CurVolume = tv; v.LastTargetVolume = tv; v.VolStep = 0f; }
            if (tv != v.LastTargetVolume)
            {
                float ramp = Math.Max(0.005f, v.VolumeRampSeconds);
                v.VolStep = (tv - v.CurVolume) / (ramp * SampleRate);
                v.LastTargetVolume = tv;
            }

            // ---- spatialisation (per block targets) ----
            float spatial = 1f, pan = v.Pan;
            float cutoff = 22000f;
            if (v.Positional)
            {
                float dx = v.PosX - lx, dy = v.PosY - ly, dz = v.PosZ - lz;
                float d = (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
                spatial = DistanceGain(d, v.MinDistance, v.MaxDistance);
                if (d > 1e-4f)
                {
                    float inv = 1f / d;
                    float side = (dx * rx + dz * rz) * inv;           // -1 left .. +1 right
                    float front = (dx * fx + dy * fy + dz * fz) * inv; // +1 ahead
                    float near = Math.Min(1f, d / Math.Max(0.1f, v.MinDistance)); // collapse panning when very close
                    pan = Clamp(side * 0.9f * near, -1f, 1f);
                    float rear = Math.Max(0f, -front);
                    spatial *= 1f - 0.2f * rear;
                    float t = v.MaxDistance > v.MinDistance ? Clamp((d - v.MinDistance) / (v.MaxDistance - v.MinDistance), 0f, 1f) : 0f;
                    cutoff = 20000f - 16500f * (float)Math.Sqrt(t);
                    cutoff *= 1f - 0.45f * rear;
                }
                else pan = 0f;
            }
            float lpTarget = cutoff >= 19000f ? 1f : 1f - (float)Math.Exp(-2.0 * Math.PI * cutoff / SampleRate);
            float a = Clamp((pan + 1f) * 0.25f * (float)Math.PI, 0f, (float)(Math.PI * 0.5));
            float panL = (float)Math.Cos(a) * 1.41421356f, panR = (float)Math.Sin(a) * 1.41421356f;
            if (panL > 1f) panL = 1f; // centre = unity; hard pan keeps the near side at unity, far side falls to 0
            if (panR > 1f) panR = 1f;

            // ---- render source into _tmp (stereo, resampled) ----
            float pitch = Clamp(v.TargetPitch, 0.05f, 4f);
            double step = pitch * srcRate / (double)SampleRate;
            bool ended;
            int rendered = v.Clip != null ? RenderClip(v, n, step, out ended) : RenderStream(v, n, step, channels, out ended);
            if (rendered < n) Array.Clear(_tmp, rendered * 2, (n - rendered) * 2);

            // ---- gains, envelope, filter, accumulate ----
            float targetGL = panL * spatial, targetGR = panR * spatial;
            if (!v.GainsInit) { v.GainL = targetGL; v.GainR = targetGR; v.LpCoef = lpTarget; v.GainsInit = true; }
            float gL = v.GainL, gR = v.GainR;
            float dgL = (targetGL - gL) / n, dgR = (targetGR - gR) / n;
            float lp = v.LpCoef, dlp = (lpTarget - lp) / n;
            float vol = v.CurVolume, vstep = v.VolStep, vtarget = v.LastTargetVolume;
            float fade = v.Fade, frate = v.FadeRate;
            float yl = v.LpL, yr = v.LpR;
            float[] bus = _bus[(int)v.Bus];
            float maxGain = 0f;
            for (int s = 0; s < n; s++)
            {
                gL += dgL; gR += dgR; lp += dlp;
                if (vstep != 0f)
                {
                    vol += vstep;
                    if ((vstep > 0f && vol >= vtarget) || (vstep < 0f && vol <= vtarget)) { vol = vtarget; vstep = 0f; }
                }
                if (frate != 0f)
                {
                    fade += frate;
                    if (fade >= 1f) { fade = 1f; frate = 0f; }
                    else if (fade <= 0f) { fade = 0f; frate = 0f; }
                }
                float env = (float)Math.Sin(fade * 1.5707963f); // equal-power fade curve
                float g = vol * env;
                int j = s * 2;
                float xl = _tmp[j], xr = _tmp[j + 1];
                yl += (xl - yl) * lp; yr += (xr - yr) * lp;
                bus[j] += yl * g * gL;
                bus[j + 1] += yr * g * gR;
                if (g > maxGain) maxGain = g;
            }
            v.GainL = gL; v.GainR = gR; v.LpCoef = lp; v.CurVolume = vol; v.VolStep = vstep;
            v.Fade = fade; v.FadeRate = frate; v.LpL = Denormal(yl); v.LpR = Denormal(yr);
            v.Audibility = maxGain * spatial;
            v.PlayedSeconds += n / (float)SampleRate;

            if (v.Stopping && fade <= 0f) return false;
            if (ended) return false;
            return true;
        }

        static float Denormal(float x) { return Math.Abs(x) < 1e-20f ? 0f : x; }

        static float Hermite(float xm1, float x0, float x1, float x2, float t)
        {
            float c1 = 0.5f * (x1 - xm1);
            float c2 = xm1 - 2.5f * x0 + 2f * x1 - 0.5f * x2;
            float c3 = 0.5f * (x2 - xm1) + 1.5f * (x0 - x1);
            return ((c3 * t + c2) * t + c1) * t + x0;
        }

        int RenderClip(Voice v, int n, double step, out bool ended)
        {
            var c = v.Clip;
            float[] d = c.Data;
            int ch = c.Channels, frames = c.Frames;
            ended = false;
            if (frames <= 0) { ended = true; return 0; }
            double pos = v.Pos;
            bool loop = v.Loop;
            bool virt = v.Positional && v.Audibility <= 0f && v.GainsInit && v.GainL <= 0f && v.GainR <= 0f && loop;
            if (virt)
            {
                // inaudible looping voice: advance time only (virtual voice)
                pos += step * n;
                pos %= frames;
                v.Pos = pos;
                v.RemainingSeconds = -1f;
                return 0;
            }
            int s;
            for (s = 0; s < n; s++)
            {
                long ip = (long)pos;
                if (!loop && ip >= frames) { ended = true; break; }
                float t = (float)(pos - ip);
                if (ch == 1)
                {
                    float xm1 = Sample(d, ip - 1, frames, 1, 0, loop), x0 = Sample(d, ip, frames, 1, 0, loop);
                    float x1 = Sample(d, ip + 1, frames, 1, 0, loop), x2 = Sample(d, ip + 2, frames, 1, 0, loop);
                    float y = Hermite(xm1, x0, x1, x2, t);
                    _tmp[s * 2] = y; _tmp[s * 2 + 1] = y;
                }
                else
                {
                    for (int k = 0; k < 2; k++)
                    {
                        float xm1 = Sample(d, ip - 1, frames, 2, k, loop), x0 = Sample(d, ip, frames, 2, k, loop);
                        float x1 = Sample(d, ip + 1, frames, 2, k, loop), x2 = Sample(d, ip + 2, frames, 2, k, loop);
                        _tmp[s * 2 + k] = Hermite(xm1, x0, x1, x2, t);
                    }
                }
                pos += step;
                if (loop && pos >= frames) pos -= frames;
            }
            v.Pos = pos;
            v.RemainingSeconds = loop ? -1f : (float)Math.Max(0.0, (frames - pos) / step / SampleRate);
            return s;
        }

        static float Sample(float[] d, long i, int frames, int ch, int c, bool loop)
        {
            if (i < 0 || i >= frames)
            {
                if (!loop) return 0f;
                i %= frames; if (i < 0) i += frames;
            }
            return d[i * ch + c];
        }

        int RenderStream(Voice v, int n, double step, int ch, out bool ended)
        {
            var st = v.Stream;
            ended = false;
            int need = (int)Math.Ceiling(v.Pos + step * n) + 3; // window frames needed (relative to WinStart)
            if (v.Win == null || v.Win.Length < (need + 8) * ch)
            {
                var nw = new float[Math.Max(need + 8, 4096) * ch];
                if (v.Win != null) Array.Copy(v.Win, nw, v.WinCount * ch);
                v.Win = nw;
            }
            // top up window from the ring
            if (v.WinCount < need)
            {
                int got = st.Read(v.Win, v.WinCount, need - v.WinCount);
                v.WinCount += got;
                v.ConsumedFrames += got;
            }
            bool eof = st.Ended;
            int s;
            float[] w = v.Win;
            double pos = v.Pos;
            int lastUsable = eof ? v.WinCount : v.WinCount - 2; // keep 2 frames lookahead for interpolation unless at the end
            for (s = 0; s < n; s++)
            {
                long ip = (long)pos;
                if (ip >= lastUsable) break;
                float t = (float)(pos - ip);
                for (int k = 0; k < 2; k++)
                {
                    int c = ch == 1 ? 0 : k;
                    float xm1 = WinSample(w, ip - 1, v.WinCount, ch, c), x0 = WinSample(w, ip, v.WinCount, ch, c);
                    float x1 = WinSample(w, ip + 1, v.WinCount, ch, c), x2 = WinSample(w, ip + 2, v.WinCount, ch, c);
                    _tmp[s * 2 + k] = Hermite(xm1, x0, x1, x2, t);
                }
                pos += step;
            }
            // shift window: keep one frame of history before floor(pos)
            long keepFrom = Math.Max(0, (long)pos - 1);
            if (keepFrom > 0)
            {
                int kf = (int)Math.Min(keepFrom, v.WinCount);
                int remain = v.WinCount - kf;
                if (remain > 0) Array.Copy(w, kf * ch, w, 0, remain * ch);
                v.WinCount = remain;
                v.WinStart += kf;
                pos -= kf;
            }
            v.Pos = pos;
            if (eof && (long)pos >= v.WinCount) ended = true;
            if (!st.Loop && st.TotalFrames > 0)
            {
                double played = v.WinStart + pos;
                v.RemainingSeconds = (float)Math.Max(0.0, (st.TotalFrames - played) / step / SampleRate);
            }
            return s;
        }

        static float WinSample(float[] w, long i, int count, int ch, int c)
        {
            if (i < 0) i = 0;
            if (i >= count) return 0f;
            return w[i * ch + c];
        }

        static float Clamp(float x, float lo, float hi) { return x < lo ? lo : (x > hi ? hi : x); }

        /// <summary>Inverse-distance attenuation (unity inside minDistance) tapered smoothly to silence at maxDistance.</summary>
        public static float DistanceGain(float d, float minD, float maxD)
        {
            if (minD <= 0f) minD = 0.01f;
            if (d <= minD) return 1f;
            if (maxD <= minD || d >= maxD) return 0f;
            float g = minD / d;
            float t = (d - minD) / (maxD - minD);
            float taper = 1f - t * t;
            return g * taper;
        }
    }
}
