using System;
using System.IO;
using NVorbis;

namespace BirdEngine.Audio
{
    /// <summary>
    /// Decodes .ogg (Vorbis, via NVorbis) and .wav (PCM 8/16/24/32-bit int, 32/64-bit float, WAVE_FORMAT_EXTENSIBLE)
    /// into interleaved float samples. Everything here may run on any thread.
    /// </summary>
    public static class AudioDecoder
    {
        /// <summary>Fully decodes a file. Returns interleaved samples (1 or 2 channels; more channels are down-mixed to stereo).</summary>
        public static float[] DecodeFile(string path, out int channels, out int sampleRate)
        {
            string ext = Path.GetExtension(path).ToLowerInvariant();
            if (ext == ".wav") return DecodeWav(File.ReadAllBytes(path), out channels, out sampleRate);
            using (var reader = new VorbisReader(path))
            {
                int ch = reader.Channels;
                sampleRate = reader.SampleRate;
                long total = reader.TotalSamples;
                var list = new float[total > 0 ? total * ch + ch * 4096 : ch * 44100];
                int count = 0;
                var buf = new float[ch * 4096];
                while (true)
                {
                    int n = reader.ReadSamples(buf, 0, buf.Length);
                    if (n <= 0) break;
                    if (count + n > list.Length) Array.Resize(ref list, Math.Max(list.Length * 2, count + n));
                    Array.Copy(buf, 0, list, count, n);
                    count += n;
                }
                if (count != list.Length) Array.Resize(ref list, count);
                return ToMonoOrStereo(list, ch, out channels);
            }
        }

        /// <summary>Folds >2 channel data into stereo (front L/R + centre). Mono/stereo pass through.</summary>
        internal static float[] ToMonoOrStereo(float[] data, int ch, out int channels)
        {
            if (ch <= 2) { channels = ch; return data; }
            int frames = data.Length / ch;
            var o = new float[frames * 2];
            for (int i = 0; i < frames; i++)
            {
                float l = data[i * ch], r = data[i * ch + 1];
                float c = ch > 2 ? data[i * ch + 2] * 0.707f : 0f;
                o[i * 2] = l + c; o[i * 2 + 1] = r + c;
            }
            channels = 2;
            return o;
        }

        public static float[] DecodeWav(byte[] bytes, out int channels, out int sampleRate)
        {
            if (bytes.Length < 44 || bytes[0] != 'R' || bytes[1] != 'I' || bytes[2] != 'F' || bytes[3] != 'F' ||
                bytes[8] != 'W' || bytes[9] != 'A' || bytes[10] != 'V' || bytes[11] != 'E')
                throw new InvalidDataException("Not a RIFF/WAVE file");
            int pos = 12;
            int format = 0, ch = 0, rate = 0, bits = 0;
            int dataOff = -1, dataLen = 0;
            while (pos + 8 <= bytes.Length)
            {
                string tag = new string(new[] { (char)bytes[pos], (char)bytes[pos + 1], (char)bytes[pos + 2], (char)bytes[pos + 3] });
                int len = BitConverter.ToInt32(bytes, pos + 4);
                int body = pos + 8;
                if (len < 0 || body + len > bytes.Length) len = bytes.Length - body; // tolerate truncated files
                if (tag == "fmt ")
                {
                    format = BitConverter.ToUInt16(bytes, body);
                    ch = BitConverter.ToUInt16(bytes, body + 2);
                    rate = BitConverter.ToInt32(bytes, body + 4);
                    bits = BitConverter.ToUInt16(bytes, body + 14);
                    if (format == 0xFFFE && len >= 26) format = BitConverter.ToUInt16(bytes, body + 24); // sub-format GUID first 2 bytes
                }
                else if (tag == "data") { dataOff = body; dataLen = len; break; }
                pos = body + len + (len & 1);
            }
            if (dataOff < 0 || ch <= 0 || rate <= 0) throw new InvalidDataException("WAV missing fmt/data chunk");
            int bytesPer = bits / 8;
            if (bytesPer <= 0) throw new InvalidDataException("WAV bad bit depth");
            int n = dataLen / bytesPer;
            n -= n % ch;
            var o = new float[n];
            int p = dataOff;
            if (format == 1)
            {
                switch (bits)
                {
                    case 8: for (int i = 0; i < n; i++, p++) o[i] = (bytes[p] - 128) / 128f; break;
                    case 16: for (int i = 0; i < n; i++, p += 2) o[i] = (short)(bytes[p] | (bytes[p + 1] << 8)) / 32768f; break;
                    case 24:
                        for (int i = 0; i < n; i++, p += 3)
                        {
                            int v = (bytes[p] << 8) | (bytes[p + 1] << 16) | (bytes[p + 2] << 24);
                            o[i] = (v >> 8) / 8388608f;
                        }
                        break;
                    case 32: for (int i = 0; i < n; i++, p += 4) o[i] = BitConverter.ToInt32(bytes, p) / 2147483648f; break;
                    default: throw new InvalidDataException("Unsupported PCM bit depth " + bits);
                }
            }
            else if (format == 3)
            {
                if (bits == 32) for (int i = 0; i < n; i++, p += 4) o[i] = BitConverter.ToSingle(bytes, p);
                else if (bits == 64) for (int i = 0; i < n; i++, p += 8) o[i] = (float)BitConverter.ToDouble(bytes, p);
                else throw new InvalidDataException("Unsupported float bit depth " + bits);
            }
            else throw new InvalidDataException("Unsupported WAV format " + format);
            sampleRate = rate;
            return ToMonoOrStereo(o, ch, out channels);
        }

        /// <summary>Writes a 16-bit PCM WAV (used by tools/tests; never used for microphone data).</summary>
        public static void WriteWav16(string path, float[] interleaved, int channels, int sampleRate)
        {
            using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write))
            using (var w = new BinaryWriter(fs))
            {
                int dataLen = interleaved.Length * 2;
                w.Write(new[] { (byte)'R', (byte)'I', (byte)'F', (byte)'F' }); w.Write(36 + dataLen);
                w.Write(new[] { (byte)'W', (byte)'A', (byte)'V', (byte)'E' });
                w.Write(new[] { (byte)'f', (byte)'m', (byte)'t', (byte)' ' }); w.Write(16);
                w.Write((short)1); w.Write((short)channels); w.Write(sampleRate); w.Write(sampleRate * channels * 2);
                w.Write((short)(channels * 2)); w.Write((short)16);
                w.Write(new[] { (byte)'d', (byte)'a', (byte)'t', (byte)'a' }); w.Write(dataLen);
                for (int i = 0; i < interleaved.Length; i++)
                {
                    float v = Math.Max(-1f, Math.Min(1f, interleaved[i]));
                    w.Write((short)Math.Round(v * 32767f));
                }
            }
        }
    }
}
