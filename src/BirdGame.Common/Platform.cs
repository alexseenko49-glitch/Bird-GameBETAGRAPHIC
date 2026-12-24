using System;

namespace BirdGame.Common
{
    /// <summary>
    /// What the game runs on. The phone build (src/BirdGame.Android) sets Mobile and Gles and fills in the hooks before the engine starts;
    /// on a PC everything keeps its default. For tests on a PC: BIRD_GLES=1 = OpenGL ES 3.0 context, BIRD_MOBILE=1 = phone interface and presets.
    /// </summary>
    public static class Platform
    {
        /// <summary>Touch controls, phone presets, no window settings.</summary>
        public static bool Mobile = Environment.GetEnvironmentVariable("BIRD_MOBILE") == "1";
        /// <summary>The context is OpenGL ES 3.x instead of desktop OpenGL 3.3.</summary>
        public static bool Gles = Environment.GetEnvironmentVariable("BIRD_GLES") == "1";

        /// <summary>Show / hide the on-screen keyboard; characters arrive through InputManager.HostChar and HostKeyTap.</summary>
        public static Action<bool> Keyboard;
        /// <summary>A short tick for a hit (milliseconds).</summary>
        public static Action<int> Vibrate;
        /// <summary>Puts text on the clipboard.</summary>
        public static Action<string> CopyText;
        /// <summary>GraphicsSettings.RenderHeight or FpsLimit changed.</summary>
        public static Action<GraphicsSettings> DisplayChanged;
        /// <summary>Pixels at the bottom covered by the on-screen keyboard.</summary>
        public static volatile int KeyboardHeight;
        /// <summary>How far the picture has moved up for the keyboard (pixels).</summary>
        public static float PanY;
        /// <summary>The phone reports that it is getting too hot.</summary>
        public static volatile bool Hot;
        /// <summary>Camera cut-out / rounded corners: pixels of the picture to keep free at the left and right edge.</summary>
        public static float SafeLeft, SafeRight;
    }
}
