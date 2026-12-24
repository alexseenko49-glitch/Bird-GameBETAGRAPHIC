using System;

namespace BirdEngine.Core
{
    /// <summary>
    /// Phones: lowers the resolution of the 3D picture when frames come too slowly and raises it again when there is room (menus and text
    /// always stay sharp). When a lower resolution does not help, the processor is the limit: the old value comes back and it waits.
    /// </summary>
    public sealed class AutoResolution
    {
        const float Step = 0.1f, Lowest = 0.4f;
        /// <summary>1 = the scale chosen in the settings.</summary>
        public float Factor { get; private set; } = 1f;
        float _time, _slowFor, _fastFor, _sum, _hold = 3f, _raiseWait = 6f, _sinceRaise = 1e9f, _beforeLowering;
        int _frames, _long, _crawl;
        /// <summary>The phone stayed below 20 pictures per second for three seconds: menus then stop redrawing their background.</summary>
        public bool TooSlow { get; private set; }

        /// <summary>frame = seconds since the last picture, target = seconds a picture may take, hot = the phone asks to slow down.</summary>
        public bool Update(float frame, float target, bool hot)
        {
            float top = hot ? 0.8f : 1f, old = Factor;
            _sinceRaise += frame;
            // one long frame is loading or coming back from the background; several in a row are a phone that cannot keep up
            _long = frame > 0.25f ? _long + 1 : 0;
            if (_long > 0 && _long < 4) { _sum = 0; _frames = 0; _time = 0; return false; }
            if (Factor > top) Factor = top;
            _time += frame; _sum += frame; _frames++;
            if (_time < 1f) return Factor != old;
            float avg = _sum / _frames;
            _time = 0; _sum = 0; _frames = 0;
            _crawl = avg > 0.05f ? _crawl + 1 : 0;
            if (_crawl >= 3) TooSlow = true;
            if (avg > target * 2f && Factor > Lowest && _beforeLowering <= 0f && _hold < 5f)
            {
                // far too slow: no small steps
                Factor = Math.Max(Lowest, Factor * 0.7f); _slowFor = _fastFor = 0; _hold = 1f; _beforeLowering = avg;
                return true;
            }
            if (_hold > 0f) { _hold -= 1f; return Factor != old; }
            if (_beforeLowering > 0f)
            {
                bool helped = avg < _beforeLowering * 0.96f || avg < target * 1.12f;
                _beforeLowering = 0f;
                if (!helped) { Factor = Math.Min(top, Factor + Step); _hold = 30f; return Factor != old; }
            }
            if (avg > target * 1.12f)
            {
                _fastFor = 0;
                if (++_slowFor >= 2 && Factor > Lowest)
                {
                    if (_sinceRaise < 8f) _raiseWait = Math.Min(120f, _raiseWait * 2f); // the last raise was too much
                    Factor = Math.Max(Lowest, Factor - Step); _slowFor = 0; _hold = 1f; _beforeLowering = avg;
                }
            }
            else
            {
                _slowFor = 0;
                if (avg < target * 1.04f && ++_fastFor >= _raiseWait && Factor < top) { Factor = Math.Min(top, Factor + Step); _fastFor = 0; _sinceRaise = 0f; _hold = 1f; }
            }
            return Factor != old;
        }
    }
}
