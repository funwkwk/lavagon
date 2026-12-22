using System;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;

namespace Lavagon.UI
{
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
