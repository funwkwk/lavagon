using System;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;

namespace Lavagon.UI
{
    /// <summary>Line icons on a 24 x 24 grid.</summary>
    public static class Icons
    {
        public const string Start = "M 7,4 L 19,12 L 7,20 Z";
        public const string Stop = "M 5,5 H 19 V 19 H 5 Z";
        public const string Globe = "M 12,3 A 9,9 0 1 1 11.99,3 M 3,12 H 21 M 12,3 C 6.5,8.5 6.5,15.5 12,21 M 12,3 C 17.5,8.5 17.5,15.5 12,21";
        public const string Database = "M 4,6 A 8,3 0 1 1 20,6 A 8,3 0 1 1 4,6 M 4,6 V 18 A 8,3 0 0 0 20,18 V 6 M 4,12 A 8,3 0 0 0 20,12";
        public const string Terminal = "M 3,5 H 21 V 19 H 3 Z M 7,9 L 10,12 L 7,15 M 12,15 H 16";
        public const string Folder = "M 3,6 H 9 L 11,8 H 21 V 19 H 3 Z";
        public const string Gear = "M 12,8.5 A 3.5,3.5 0 1 1 11.99,8.5 M 12,5 A 7,7 0 1 1 11.99,5 M 12,2 V 5 M 12,19 V 22 M 2,12 H 5 M 19,12 H 22 M 4.9,4.9 L 7,7 M 17,17 L 19.1,19.1 M 4.9,19.1 L 7,17 M 17,7 L 19.1,4.9";
        public const string LockClosed = "M 5,11 H 19 V 21 H 5 Z M 8,11 V 7 A 4,4 0 0 1 16,7 V 11";
        public const string LockOpen = "M 5,11 H 19 V 21 H 5 Z M 8,11 V 7 A 4,4 0 0 1 15.5,5";
        public const string Mail = "M 3,5 H 21 V 19 H 3 Z M 3,6 L 12,13 L 21,6";

        public static Viewbox Create(string data, double size, IBrush brush) => new Viewbox
        {
            Width = size, Height = size,
            Child = new Canvas
            {
                Width = 24, Height = 24,
                Children = { new Path { Data = Geometry.Parse(data), Stroke = brush, StrokeThickness = 1.8, StrokeJoin = PenLineJoin.Round, StrokeLineCap = PenLineCap.Round } },
            },
        };
    }

    /// <summary>The small on/off switch in front of every service.</summary>
    public class Switch : TemplatedControl
    {
        private bool _on, _hover;
        public event Action Clicked;

        public Switch()
        {
            Width = 30;
            Height = 20;
            Focusable = true;
            Cursor = new Cursor(StandardCursorType.Hand);
        }

        public bool On
        {
            get => _on;
            set { if (_on == value) return; _on = value; InvalidateVisual(); }
        }

        public override void Render(DrawingContext g)
        {
            var brush = On ? Palette.Accent : _hover || IsFocused ? Palette.MutedText : Palette.ToggleOff;
            var pen = new Pen(brush, 1.4);
            g.DrawRectangle(Brushes.Transparent, null, new Rect(Bounds.Size)); // the whole area takes clicks
            g.DrawRectangle(On ? Palette.ButtonHover : Brushes.White, pen, new Rect(4, 4, 22, 12), 6, 6);
            g.DrawEllipse(On ? Brushes.White : brush, pen, new Point(On ? 20 : 10, 10), 2.6, 2.6);
        }

        protected override void OnPointerEntered(PointerEventArgs e) { _hover = true; InvalidateVisual(); }
        protected override void OnPointerExited(PointerEventArgs e) { _hover = false; InvalidateVisual(); }
        protected override void OnGotFocus(GotFocusEventArgs e) { base.OnGotFocus(e); InvalidateVisual(); }
        protected override void OnLostFocus(RoutedEventArgs e) { base.OnLostFocus(e); InvalidateVisual(); }

        protected override void OnPointerReleased(PointerReleasedEventArgs e)
        {
            if (e.InitialPressMouseButton == MouseButton.Left) { e.Handled = true; Clicked?.Invoke(); }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.Key is Key.Space or Key.Enter) { e.Handled = true; Clicked?.Invoke(); }
        }
    }

    public static class Make
    {
        /// <summary>A flat, borderless button around an icon or text.</summary>
        public static Button Link(object content, string tip, Action click, IBrush foreground = null)
        {
            var b = new Button
            {
                Content = content, Foreground = foreground ?? Palette.Text, Background = Brushes.Transparent, BorderThickness = default,
                Padding = new Thickness(4, 2), Cursor = new Cursor(StandardCursorType.Hand), VerticalAlignment = VerticalAlignment.Center,
            };
            if (tip != null)
            {
                ToolTip.SetTip(b, tip);
                AutomationProperties.SetName(b, tip);
            }
            b.Click += (s, e) => click();
            return b;
        }

        public static TextBlock Text(string text, IBrush brush = null, double size = 13) => new TextBlock
        {
            Text = text, Foreground = brush ?? Palette.Text, FontSize = size, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap,
        };
    }
}
