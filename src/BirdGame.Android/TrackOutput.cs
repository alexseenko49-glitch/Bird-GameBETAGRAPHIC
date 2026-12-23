using System;
using System.Threading;
using Android.Media;
using BirdGame.Common;

namespace BirdEngine.Audio
{
    /// <summary>Phone speaker: AudioTrack fed by its own thread. The blocking write sets the pace; paused while the game is in the background.</summary>
    internal sealed class AndroidAudioOutput : IAudioOutput
    {
        public static volatile bool Paused;
        readonly AudioMixer _mixer;
        readonly AudioTrack _track;
        readonly Thread _thread;
        volatile bool _quit, _failed;

        public static AndroidAudioOutput TryCreate(AudioMixer mixer)
        {
            try { return new AndroidAudioOutput(mixer); }
            catch (Exception ex) { Log.Warn("Audio device: " + ex.Message); return null; }
        }

        AndroidAudioOutput(AudioMixer mixer)
        {
            _mixer = mixer;
            int min = AudioTrack.GetMinBufferSize(AudioMixer.SampleRate, ChannelOut.Stereo, Encoding.Pcm16bit);
            int bytes = Math.Max(min, AudioMixer.SampleRate * 4 * 60 / 1000); // at least 60 ms
            _track = new AudioTrack.Builder()
                .SetAudioAttributes(new AudioAttributes.Builder().SetUsage(AudioUsageKind.Game).SetContentType(AudioContentType.Sonification).Build())
                .SetAudioFormat(new AudioFormat.Builder().SetEncoding(Encoding.Pcm16bit).SetSampleRate(AudioMixer.SampleRate).SetChannelMask(ChannelOut.Stereo).Build())
                .SetBufferSizeInBytes(bytes).SetTransferMode(AudioTrackMode.Stream).Build();
            if (_track.State != AudioTrackState.Initialized) throw new InvalidOperationException("AudioTrack not initialized");
            _track.Play();
            _thread = new Thread(Run) { IsBackground = true, Name = "BirdAudio", Priority = ThreadPriority.Highest };
            _thread.Start();
        }

        public string Name { get { return "AudioTrack"; } }
        public bool Failed { get { return _failed; } }
        public bool IsRealDevice { get { return true; } }

        void Run()
        {
            int frames = Math.Min(AudioMixer.MaxBlock, 512);
            var mix = new float[AudioMixer.MaxBlock * 2]; var pcm = new short[frames * 2];
            bool paused = false;
            try
            {
                while (!_quit)
                {
                    if (Paused != paused) { paused = Paused; if (paused) _track.Pause(); else _track.Play(); }
                    if (paused) { Thread.Sleep(50); continue; }
                    _mixer.Render(mix, 0, frames);
                    for (int i = 0; i < pcm.Length; i++) { float v = mix[i]; pcm[i] = (short)(v >= 1f ? 32767 : v <= -1f ? -32767 : v * 32767f); }
                    int n = _track.Write(pcm, 0, pcm.Length);
                    if (n < 0) { _failed = true; return; }
                    if (n == 0) Thread.Sleep(5);
                }
            }
            catch (Exception ex) { Log.Warn("Audio stopped: " + ex.Message); _failed = true; }
        }

        public void Dispose()
        {
            _quit = true;
            try { _thread.Join(300); _track.Release(); } catch (Exception) { }
        }
    }
}
