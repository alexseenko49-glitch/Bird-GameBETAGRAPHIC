using System.Numerics;

namespace BirdEngine.Audio
{
    // TEMPORARY no-op implementation so the project builds. The Sound agent replaces this file with the real mixer.
    public sealed partial class AudioEngine
    {
        int _nextId = 1;
        void InitBackend() { OutputAvailable = false; }
        SoundHandle PlayInternal(string id, AudioBus bus, float volume, float pitch, float pan, bool loop, bool positional, Vector3 pos, float minD, float maxD) { return new SoundHandle { Id = _nextId++ }; }
        void PlayMusicInternal(string id, float fade, bool loop, float volume) { CurrentMusic = id; }
        void StopMusicInternal(float fade) { CurrentMusic = null; }
        void StopInternal(SoundHandle h, float fade) { }
        void SetVolumeInternal(SoundHandle h, float v) { }
        void SetPitchInternal(SoundHandle h, float p) { }
        void SetPositionInternal(SoundHandle h, Vector3 p) { }
        bool IsPlayingInternal(SoundHandle h) { return false; }
        void UpdateInternal(float dt) { }
        void DisposeInternal() { }
    }
}
