using System.IO;
using StbImageSharp;
using StbImageWriteSharp;

namespace BirdEngine.Graphics
{
    public static class ImageIO
    {
        /// <summary>Loads PNG/JPG/TGA/BMP as RGBA8, top row first.</summary>
        public static byte[] LoadRgba(string path, out int width, out int height)
        {
            using (var s = File.OpenRead(path))
            {
                var img = ImageResult.FromStream(s, StbImageSharp.ColorComponents.RedGreenBlueAlpha);
                width = img.Width; height = img.Height;
                return img.Data;
            }
        }

        public static void SavePng(string path, byte[] rgba, int width, int height, bool flipVertically)
        {
            byte[] data = rgba;
            if (flipVertically)
            {
                data = new byte[rgba.Length];
                int row = width * 4;
                for (int y = 0; y < height; y++) System.Buffer.BlockCopy(rgba, y * row, data, (height - 1 - y) * row, row);
            }
            // Force opaque alpha: the back buffer alpha is meaningless for screenshots.
            for (int i = 3; i < data.Length; i += 4) data[i] = 255;
            string dir = Path.GetDirectoryName(Path.GetFullPath(path));
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            using (var s = File.Create(path))
                new ImageWriter().WritePng(data, width, height, StbImageWriteSharp.ColorComponents.RedGreenBlueAlpha, s);
        }
    }
}
