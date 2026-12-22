using Avalonia.Media;

namespace Lavagon.UI
{
    public static class Palette
    {
        public static readonly Color AccentColor = Color.Parse("#1E88FF");
        public static readonly IBrush Accent = new SolidColorBrush(AccentColor);
        public static readonly IBrush AccentDark = Brush("#0363E2");
        public static readonly IBrush Background = Brushes.White;
        public static readonly IBrush Text = Brush("#141414");
        public static readonly IBrush MutedText = Brush("#6E6E6E");
        public static readonly IBrush ToggleOff = Brush("#AFAFAF");
        public static readonly IBrush ButtonFace = Brush("#FDFDFD");
        public static readonly IBrush ButtonBorder = Brush("#D0D0D0");
        public static readonly IBrush ButtonHover = Brush("#EAF4FF");
        public static readonly IBrush CardBorder = Brush("#E4E4E6");
        public static readonly IBrush Green = Brush("#16963C");
        public static readonly IBrush Red = Brush("#E85656");

        private static IBrush Brush(string hex) => new SolidColorBrush(Color.Parse(hex)).ToImmutable();
    }
}
