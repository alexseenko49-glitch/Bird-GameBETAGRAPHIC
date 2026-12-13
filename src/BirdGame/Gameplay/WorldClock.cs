using System;
using System.Numerics;
using BirdEngine.Graphics;

namespace BirdGame.Gameplay
{
    /// <summary>
    /// Day/night cycle of Forest Valley. TimeOfDay 0..1 (0 = midnight, 0.25 = sunrise, 0.5 = noon, 0.75 = sunset).
    /// One full day lasts DayLengthSeconds (default 20 minutes). Drives the Lighting (sun/moon, sky, fog, ambient).
    /// </summary>
    public sealed class WorldClock
    {
        public float DayLengthSeconds = 1200f;
        public float TimeOfDay = 0.3f;
        public int Day = 1;
        /// <summary>Multiplier for testing (1 = normal).</summary>
        public float Speed = 1f;
        public bool Paused;

        /// <summary>Set for one update when the sun rises (a night was survived) / sets.</summary>
        public bool JustSunrise { get; private set; }
        public bool JustNightfall { get; private set; }

        public const float SunriseTime = 0.25f;
        public const float NightStart = 0.78f;
        public const float NightEnd = 0.22f;

        public void Update(float dt)
        {
            JustSunrise = JustNightfall = false;
            if (Paused) return;
            float prev = TimeOfDay;
            TimeOfDay += dt * Speed / DayLengthSeconds;
            if (TimeOfDay >= 1f) { TimeOfDay -= 1f; Day++; }
            if (Crossed(prev, TimeOfDay, SunriseTime)) JustSunrise = true;
            if (Crossed(prev, TimeOfDay, NightStart)) JustNightfall = true;
        }

        static bool Crossed(float a, float b, float mark)
        {
            if (b >= a) return a < mark && b >= mark;
            return a < mark || b >= mark; // wrapped past midnight
        }

        /// <summary>Sun height -1..1 (sine of elevation).</summary>
        public float SunHeight { get { return (float)Math.Sin((TimeOfDay - 0.25f) * Math.PI * 2); } }

        /// <summary>0 = day, 1 = night, smooth across dusk/dawn.</summary>
        public float NightFactor { get { return 1f - SmoothStep(-0.18f, 0.12f, SunHeight); } }
        public bool IsNight { get { return TimeOfDay >= NightStart || TimeOfDay < NightEnd; } }

        /// <summary>"HH:MM" for the HUD.</summary>
        public string ClockText
        {
            get
            {
                int minutes = (int)(TimeOfDay * 24 * 60);
                return (minutes / 60).ToString("00") + ":" + (minutes % 60).ToString("00");
            }
        }

        public Vector3 SunDirection
        {
            get
            {
                double a = (TimeOfDay - 0.25) * Math.PI * 2;
                return Vector3.Normalize(new Vector3((float)Math.Cos(a) * 0.85f, (float)Math.Sin(a), 0.35f));
            }
        }

        /// <summary>Writes sun/moon, sky, ambient and fog into the Lighting for the current time.</summary>
        public void ApplyTo(Lighting L)
        {
            float h = SunHeight;
            float day = SmoothStep(-0.1f, 0.3f, h);
            float night = NightFactor;
            float twilight = Clamp01(1f - Math.Abs(h) / 0.28f) * (1f - night * 0.6f);
            Vector3 sunDir = SunDirection;

            if (h > -0.05f)
            {
                L.SunDirection = new Vector3(sunDir.X, Math.Max(sunDir.Y, 0.06f), sunDir.Z);
                L.SunColor = Vector3.Lerp(new Vector3(1f, 0.95f, 0.86f), new Vector3(1f, 0.55f, 0.28f), twilight);
                L.SunIntensity = 0.4f + 2.6f * day;
            }
            else
            {
                // moonlight from the opposite side
                L.SunDirection = Vector3.Normalize(new Vector3(-sunDir.X, Math.Max(-sunDir.Y, 0.25f), -sunDir.Z + 0.2f));
                L.SunColor = new Vector3(0.55f, 0.65f, 1f);
                L.SunIntensity = 0.35f;
            }

            Vector3 dayZen = new Vector3(0.22f, 0.45f, 0.85f), dayHor = new Vector3(0.68f, 0.80f, 0.92f);
            Vector3 duskZen = new Vector3(0.25f, 0.28f, 0.52f), duskHor = new Vector3(0.98f, 0.58f, 0.36f);
            Vector3 nightZen = new Vector3(0.015f, 0.025f, 0.07f), nightHor = new Vector3(0.05f, 0.08f, 0.15f);
            Vector3 zen = Vector3.Lerp(Vector3.Lerp(dayZen, nightZen, night), duskZen, twilight * 0.7f);
            Vector3 hor = Vector3.Lerp(Vector3.Lerp(dayHor, nightHor, night), duskHor, twilight * 0.8f);
            L.SkyZenith = zen;
            L.SkyHorizon = hor;
            L.AmbientSky = Vector3.Lerp(new Vector3(0.45f, 0.55f, 0.72f), new Vector3(0.07f, 0.09f, 0.17f), night);
            L.AmbientGround = Vector3.Lerp(new Vector3(0.26f, 0.23f, 0.18f), new Vector3(0.03f, 0.03f, 0.05f), night);
            L.FogColor = Vector3.Lerp(hor * 0.95f, new Vector3(0.05f, 0.07f, 0.12f), night * 0.6f);
            L.TimeOfDay = TimeOfDay;
            L.Exposure = 1f + night * 0.35f;
        }

        static float Clamp01(float v) { return v < 0 ? 0 : v > 1 ? 1 : v; }
        static float SmoothStep(float e0, float e1, float x) { float t = Clamp01((x - e0) / (e1 - e0)); return t * t * (3 - 2 * t); }
    }
}
