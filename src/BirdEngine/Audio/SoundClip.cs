using System;
using System.Threading;
using BirdGame.Common;

namespace BirdEngine.Audio
{
    /// <summary>A fully decoded sound held in memory (short SFX). Loaded asynchronously so the game thread never decodes.</summary>
    internal sealed class SoundClip
    {
        public const int StateLoading = 0, StateReady = 1, StateFailed = 2;

        public readonly string Path;
        public float[] Data;
        public int Channels = 1;
        public int SampleRate = AudioMixer.SampleRate;
        public int Frames;
        int _state;
        int _requested;

        public SoundClip(string path) { Path = path; }

        public int State { get { return Volatile.Read(ref _state); } }

        /// <summary>Starts loading on the thread pool (once). With sync = true, loads on the calling thread.</summary>
        public void Request(bool sync)
        {
            if (Interlocked.Exchange(ref _requested, 1) == 1) return;
            if (sync) Load();
            else ThreadPool.QueueUserWorkItem(_ => Load());
        }

        void Load()
        {
            try
            {
                int ch, rate;
                var d = AudioDecoder.DecodeFile(Path, out ch, out rate);
                Data = d; Channels = ch; SampleRate = rate; Frames = d.Length / Math.Max(1, ch);
                Volatile.Write(ref _state, StateReady);
            }
            catch (Exception ex)
            {
                Log.Warn("Audio: cannot decode " + Path + " (" + ex.Message + ")");
                Volatile.Write(ref _state, StateFailed);
            }
        }
    }
}
