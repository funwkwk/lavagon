using System;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Lavagon.Core;

namespace Lavagon.UI
{
    public static class Dialogs
    {
        /// <summary>Shows a message; returns the text of the clicked button, or null when closed.</summary>
        public static async Task<string> Show(Window owner, string message, params string[] buttons)
        {
            var text = new SelectableTextBlock { Text = message, TextWrapping = TextWrapping.Wrap, FontSize = 13, Foreground = Palette.Text };
            var dlg = Create(new ScrollViewer { Content = text, MaxHeight = 420 }, 460);
            AddButtons(dlg, buttons.Length == 0 ? new[] { "OK" } : buttons, b => dlg.Close(b));
            return await dlg.ShowDialog<string>(owner);
        }

        public static Task Error(Window owner, Exception ex)
        {
            Log.Error(ex);
            return Show(owner, ex is LavagonException ? ex.Message : $"Something went wrong: {ex.Message}\n\nDetails are in {System.IO.Path.Combine(AppPaths.Logs, "lavagon.log")}");
        }

        /// <summary>Asks for one line of text; null when cancelled.</summary>
        public static async Task<string> Prompt(Window owner, string title, string label, string value = "", bool password = false)
        {
            var box = new TextBox { Text = value, PasswordChar = password ? '•' : default };
            var dlg = Create(new StackPanel { Spacing = 8, Children = { Make.Text(label), box } }, 380);
            dlg.Title = title;
            AddButtons(dlg, new[] { "OK", "Cancel" }, b => dlg.Close(b == "OK" ? box.Text ?? "" : null));
            dlg.Opened += (s, e) => { box.Focus(); box.SelectAll(); };
            return await dlg.ShowDialog<string>(owner);
        }

        public static async Task<string> PickFolder(Window owner, string title, string start)
        {
            var from = await owner.StorageProvider.TryGetFolderFromPathAsync(start);
            var picked = await owner.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = title, SuggestedStartLocation = from });
            return picked.FirstOrDefault()?.TryGetLocalPath();
        }

        private static Window Create(Control content, double width) => new Window
        {
            Title = Program.Name, Width = width, SizeToContent = SizeToContent.Height, CanResize = false, ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = Palette.Background, Icon = Logo.Icon(64),
            Content = new StackPanel { Margin = new Thickness(20), Spacing = 18, Children = { content } },
        };

        /// <summary>First button: Enter. Last of several: Escape.</summary>
        public static StackPanel ButtonRow(string[] buttons, Action<string> click)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
            for (int i = 0; i < buttons.Length; i++)
            {
                var name = buttons[i];
                var b = new Button { Content = name, MinWidth = 84, HorizontalContentAlignment = HorizontalAlignment.Center, IsDefault = i == 0, IsCancel = i == buttons.Length - 1 };
                b.Click += (s, e) => click(name);
                row.Children.Add(b);
            }
            return row;
        }

        private static void AddButtons(Window dlg, string[] buttons, Action<string> click) =>
            ((StackPanel)dlg.Content).Children.Add(ButtonRow(buttons, click));
    }
}
