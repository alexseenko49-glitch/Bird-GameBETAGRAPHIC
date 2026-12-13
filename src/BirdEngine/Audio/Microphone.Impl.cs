using System;
using System.Collections.Generic;
using BirdGame.Common;
using NAudio.Wave;

namespace BirdEngine.Audio
{
    // NAudio WaveInEvent (WinMM) implementation: 16 kHz mono 16-bit, 50 ms buffers. Samples are reduced to an RMS
    // level in memory and immediately discarded: nothing is ever written to disk or sent anywhere.
    public sealed partial class Microphone
    {
        WaveInEvent _wave;
        readonly object _micGate = new object();
        float _smoothed;
        float _peakHoldTime;
        double _silentSeconds;
        bool _sawSignal;

        /// <summary>Raw loudness of the last buffer in dBFS (-100 = silence). Diagnostics only.</summary>
        public float LevelDb { get; private set; } = -100f;

        List<KeyValuePair<int, string>> ListDevicesInternal()
        {
            var list = new List<KeyValuePair<int, string>>();
            if (!AudioPlatform.IsWindows) return list;
            try
            {
                int n = WaveInEvent.DeviceCount;
                if (n > 0) list.Add(new KeyValuePair<int, string>(-1, "Default"));
                for (int i = 0; i < n; i++)
                {
                    string name;
                    try { name = WaveInEvent.GetCapabilities(i).ProductName; }
                    catch (Exception) { name = "Microphone " + (i + 1); }
                    list.Add(new KeyValuePair<int, string>(i, name));
                }
            }
            catch (Exception ex) { Log.Warn("Microphone: cannot list devices (" + ex.Message + ")"); }
            return list;
        }

        bool StartInternal()
        {
            lock (_micGate)
            {
                if (IsActive) return true;
                Error = null;
                if (!AudioPlatform.IsWindows)
                {
                    Error = "Microphone input is only supported on Windows in this version.";
                    return false;
                }
                try
                {
                    int count = WaveInEvent.DeviceCount;
                    if (count <= 0)
                    {
                        Error = "No microphone found. Connect a microphone and make sure it is enabled in the Windows sound settings.";
                        return false;
                    }
                    int dev = _settings.MicrophoneDevice;
                    if (dev < -1 || dev >= count) dev = -1;
                    _wave = new WaveInEvent
                    {
                        DeviceNumber = dev,
                        WaveFormat = new WaveFormat(16000, 16, 1),
                        BufferMilliseconds = 50,
                        NumberOfBuffers = 3,
                    };
                    _wave.DataAvailable += OnData;
                    _wave.RecordingStopped += OnStopped;
                    _silentSeconds = 0; _sawSignal = false; _smoothed = 0; Level = 0; Peak = 0;
                    _wave.StartRecording();
                    IsActive = true;
                    Log.Info("Microphone started (device " + (dev < 0 ? "default" : dev.ToString()) + ", 16 kHz mono, level metering only)");
                    return true;
                }
                catch (Exception ex)
                {
                    Error = DescribeError(ex);
                    Log.Warn("Microphone: " + Error + " [" + ex.Message + "]");
                    CleanupLocked();
                    return false;
                }
            }
        }

        static string DescribeError(Exception ex)
        {
            var mm = ex as NAudio.MmException;
            if (mm != null)
            {
                switch (mm.Result)
                {
                    case NAudio.MmResult.BadDeviceId:
                    case NAudio.MmResult.NoDriver:
                        return "Microphone not found. Check that it is connected and selected in Settings > Audio.";
                    case NAudio.MmResult.AlreadyAllocated:
                        return "Microphone is in use by another application.";
                    case NAudio.MmResult.NotEnabled:
                    case NAudio.MmResult.NotSupported:
                        return "Microphone access is blocked. On Windows 10/11 open Settings > Privacy & security > Microphone and allow desktop apps to access the microphone.";
                }
            }
            if (ex is UnauthorizedAccessException)
                return "Microphone access denied. On Windows 10/11 open Settings > Privacy & security > Microphone and allow desktop apps to access the microphone.";
            return "Microphone could not be opened (" + ex.Message + "). On Windows 10/11 also check Settings > Privacy & security > Microphone.";
        }

        void OnData(object sender, WaveInEventArgs e)
        {
            int n = e.BytesRecorded / 2;
            if (n <= 0) return;
            double sum = 0; int maxAbs = 0;
            var b = e.Buffer;
            for (int i = 0; i < n; i++)
            {
                int s = (short)(b[i * 2] | (b[i * 2 + 1] << 8));
                sum += (double)s * s;
                int a = s < 0 ? -s : s;
                if (a > maxAbs) maxAbs = a;
            }
            float dt = n / 16000f;
            double rms = Math.Sqrt(sum / n) / 32768.0;
            float db = rms > 1e-5 ? (float)(20.0 * Math.Log10(rms)) : -100f;
            LevelDb = db;

            // Windows 10/11 privacy block delivers pure digital silence instead of failing: detect and explain.
            if (maxAbs == 0) _silentSeconds += dt; else { _silentSeconds = 0; _sawSignal = true; }
            if (!_sawSignal && _silentSeconds > 3.0 && Error == null)
                Error = "Microphone delivers no signal. On Windows 10/11 check Settings > Privacy & security > Microphone (allow desktop apps), and that the microphone is not muted.";
            else if (_sawSignal && Error != null && Error.StartsWith("Microphone delivers no signal")) Error = null;

            // sensitivity 0..1 moves the noise floor: 0 => -35 dBFS needed, 1 => -70 dBFS already registers
            float sens = Math.Max(0f, Math.Min(1f, _settings.MicrophoneSensitivity));
            float floor = -35f - 35f * sens;
            float ceil = -6f - 14f * sens;
            float lvl = (db - floor) / (ceil - floor);
            if (lvl < 0f) lvl = 0f; else if (lvl > 1f) lvl = 1f;

            float attack = 1f - (float)Math.Exp(-dt / 0.03f), release = 1f - (float)Math.Exp(-dt / 0.25f);
            _smoothed += (lvl - _smoothed) * (lvl > _smoothed ? attack : release);
            Level = _smoothed;

            if (lvl >= Peak) { Peak = lvl; _peakHoldTime = 0.5f; }
            else
            {
                _peakHoldTime -= dt;
                if (_peakHoldTime <= 0f) Peak = Math.Max(lvl, Peak - dt * 1.5f);
            }
        }

        void OnStopped(object sender, StoppedEventArgs e)
        {
            if (e.Exception != null)
            {
                Error = "Microphone stopped: " + DescribeError(e.Exception);
                Log.Warn(Error);
            }
            IsActive = false;
            Level = 0; Peak = 0;
        }

        void StopInternal()
        {
            lock (_micGate)
            {
                if (_wave != null) { try { _wave.StopRecording(); } catch (Exception) { } }
                CleanupLocked();
            }
        }

        void CleanupLocked()
        {
            var w = _wave; _wave = null;
            if (w != null)
            {
                w.DataAvailable -= OnData;
                w.RecordingStopped -= OnStopped;
                try { w.Dispose(); } catch (Exception) { }
            }
            IsActive = false;
            Level = 0; Peak = 0;
        }
    }
}
