using System;
using System.Diagnostics;
using System.Threading;
using BirdGame.Common;
using NAudio.Wave;

namespace BirdEngine.Audio
{
    /// <summary>Pulls the mixer and delivers samples to a device (or nowhere).</summary>
    internal interface IAudioOutput : IDisposable
    {
        string Name { get; }
        /// <summary>True once the device reported a fatal error (unplugged, driver reset...).</summary>
        bool Failed { get; }
        bool IsRealDevice { get; }
    }

    internal static class AudioPlatform
    {
        public static bool IsWindows
        {
            get
            {
                var p = Environment.OSVersion.Platform;
                return p == PlatformID.Win32NT || p == PlatformID.Win32Windows;
            }
        }
    }

    /// <summary>
    /// Silent output: a background thread pulls the mixer in real time so voices progress, finish and can be tested
    /// exactly like with a sound card (Linux dev builds, machines without audio devices, device-failure fallback).
    /// </summary>
    internal sealed class NullAudioOutput : IAudioOutput
    {
        readonly AudioMixer _mixer;
        readonly Thread _thread;
        volatile bool _quit;

        public NullAudioOutput(AudioMixer mixer)
        {
            _mixer = mixer;
            _thread = new Thread(Run) { IsBackground = true, Name = "BirdAudioNullOutput" };
            _thread.Start();
        }

        public string Name { get { return "null (silent)"; } }
        public bool Failed { get { return false; } }
        public bool IsRealDevice { get { return false; } }

        void Run()
        {
            var buf = new float[AudioMixer.MaxBlock * 2];
            var sw = Stopwatch.StartNew();
            long rendered = 0;
            while (!_quit)
            {
                long due = (long)(sw.Elapsed.TotalSeconds * AudioMixer.SampleRate) + AudioMixer.SampleRate / 20; // keep ~50 ms ahead like a device would
                if (due - rendered > AudioMixer.SampleRate / 2) rendered = due - AudioMixer.SampleRate / 2; // fell far behind (debugger/suspend): skip
                while (rendered < due && !_quit)
                {
                    int n = (int)Math.Min(AudioMixer.MaxBlock, due - rendered);
                    try { _mixer.Render(buf, 0, n); }
                    catch (Exception ex) { Log.Error("Audio mixer failed", ex); Thread.Sleep(100); }
                    rendered += n;
                }
                Thread.Sleep(10);
            }
        }

        public void Dispose()
        {
            _quit = true;
            try { _thread.Join(300); } catch (Exception) { }
        }
    }

    /// <summary>
    /// Windows output through NAudio WaveOutEvent (WinMM; Windows 7-11). 16-bit PCM stereo 44.1 kHz for maximum driver
    /// compatibility, ~100 ms latency in 3 buffers. Any device error flips Failed so the engine can fall back to null output.
    /// </summary>
    internal sealed class WaveOutAudioOutput : IAudioOutput, IWaveProvider
    {
        readonly AudioMixer _mixer;
        WaveOutEvent _device;
        float[] _floatBuf = new float[4096];
        volatile bool _failed;
        readonly WaveFormat _format = new WaveFormat(AudioMixer.SampleRate, 16, 2);

        WaveOutAudioOutput(AudioMixer mixer) { _mixer = mixer; }

        /// <summary>Tries to open the default output device. Returns null (and logs) on failure; never throws.</summary>
        public static WaveOutAudioOutput TryCreate(AudioMixer mixer, bool quiet)
        {
            if (!AudioPlatform.IsWindows) return null;
            var o = new WaveOutAudioOutput(mixer);
            try
            {
                o.Open();
                return o;
            }
            catch (Exception ex)
            {
                if (!quiet) Log.Warn("Audio: no output device available (" + ex.Message + "). Using silent output.");
                try { o.Dispose(); } catch (Exception) { }
                return null;
            }
        }

        void Open()
        {
            _device = new WaveOutEvent { DesiredLatency = 100, NumberOfBuffers = 3, DeviceNumber = -1 };
            _device.PlaybackStopped += OnStopped;
            _device.Init(this);
            _device.Play();
        }

        void OnStopped(object sender, StoppedEventArgs e)
        {
            if (e.Exception != null) Log.Warn("Audio device stopped: " + e.Exception.Message);
            _failed = true;
        }

        public string Name { get { return "WinMM WaveOut"; } }
        public bool Failed { get { return _failed; } }
        public bool IsRealDevice { get { return true; } }
        public WaveFormat WaveFormat { get { return _format; } }

        public int Read(byte[] buffer, int offset, int count)
        {
            int frames = count / 4;
            if (_floatBuf.Length < frames * 2) _floatBuf = new float[frames * 2];
            try { _mixer.Render(_floatBuf, 0, frames); }
            catch (Exception ex) { Log.Error("Audio mixer failed", ex); Array.Clear(_floatBuf, 0, frames * 2); }
            int p = offset;
            for (int i = 0; i < frames * 2; i++)
            {
                float v = _floatBuf[i] * 32767f;
                int s = v >= 0 ? (int)(v + 0.5f) : (int)(v - 0.5f);
                if (s > 32767) s = 32767; else if (s < -32768) s = -32768;
                buffer[p++] = (byte)s;
                buffer[p++] = (byte)(s >> 8);
            }
            for (; p < offset + count; p++) buffer[p] = 0;
            return count;
        }

        public void Dispose()
        {
            var d = _device; _device = null;
            if (d == null) return;
            try { d.PlaybackStopped -= OnStopped; d.Stop(); } catch (Exception) { }
            try { d.Dispose(); } catch (Exception) { }
        }
    }
}
