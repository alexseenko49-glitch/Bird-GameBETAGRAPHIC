using System.Collections.Generic;

namespace BirdEngine.Audio
{
    // TEMPORARY stub so the project builds. The Sound agent replaces this with the NAudio implementation.
    public sealed partial class Microphone
    {
        List<KeyValuePair<int, string>> ListDevicesInternal() { return new List<KeyValuePair<int, string>>(); }
        bool StartInternal() { Error = "Not implemented yet"; return false; }
        void StopInternal() { IsActive = false; }
    }
}
