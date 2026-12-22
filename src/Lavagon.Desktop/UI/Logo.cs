using System;
using System.IO;
using Avalonia.Controls;
using Avalonia.Media.Imaging;

namespace Lavagon.UI
{
    /// <summary>The Lavagon rhino, embedded as a 512 px PNG.</summary>
    public static class Logo
    {
        private static Stream Open() => typeof(Logo).Assembly.GetManifestResourceStream("Lavagon.logo.png");

        public static Bitmap Render(int size)
        {
            using var s = Open();
            return Bitmap.DecodeToWidth(s, size, BitmapInterpolationMode.HighQuality);
        }

        public static WindowIcon Icon(int size)
        {
            using var ms = new MemoryStream(Png(size));
            return new WindowIcon(ms);
        }

        /// <summary>The rhino as a one-color shape; macOS paints it white or black to match the menu bar.</summary>
        public static WindowIcon MenuBarIcon()
        {
            using var s = typeof(Logo).Assembly.GetManifestResourceStream("Lavagon.menubar.png");
            return new WindowIcon(s);
        }

        private static byte[] Png(int size)
        {
            using var bmp = Render(size);
            using var ms = new MemoryStream();
            bmp.Save(ms);
            return ms.ToArray();
        }

        public static string PngDataUri(int size) => "data:image/png;base64," + Convert.ToBase64String(Png(size));
    }
}
