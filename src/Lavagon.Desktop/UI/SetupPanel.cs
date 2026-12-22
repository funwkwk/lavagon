using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Lavagon.Core;

namespace Lavagon.UI
{
    /// <summary>Shows what is missing and installs it, after the user agreed, with the package manager.</summary>
    public class SetupPanel : StackPanel
    {
        private readonly MainWindow _window;
        private readonly TextBlock _title = Make.Text("", size: 15);
        private readonly TextBlock _text = Make.Text("", Palette.MutedText, 12);
        private readonly StackPanel _list = new StackPanel();
        private readonly Border _badge, _card;
        private readonly SelectableTextBlock _command = new SelectableTextBlock
        {
            FontFamily = new FontFamily("Menlo,DejaVu Sans Mono,Consolas,monospace"), FontSize = 11, Foreground = Palette.MutedText, TextWrapping = TextWrapping.Wrap,
        };
        private readonly ProgressBar _bar = new ProgressBar { IsIndeterminate = true, IsVisible = false, Height = 4, MinHeight = 4, Background = Palette.CardBorder };
        private readonly StackPanel _buttons;
        private readonly Button _install;

        public bool Running { get; private set; }

        public SetupPanel(MainWindow window)
        {
            _window = window;
            Spacing = 12;
            Width = 460;
            Margin = new Thickness(0, 16, 0, 12);
            HorizontalAlignment = HorizontalAlignment.Center;

            _title.FontWeight = FontWeight.SemiBold;
            _badge = new Border
            {
                Width = 40, Height = 40, Margin = new Thickness(0, 0, 12, 0), VerticalAlignment = VerticalAlignment.Top, CornerRadius = new CornerRadius(10), Background = Palette.Accent,
                Child = Icons.Create(Icons.Install, 24, Brushes.White),
            };
            var heading = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center, Children = { _title, _text } };
            DockPanel.SetDock(_badge, Dock.Left);
            var header = new DockPanel { Children = { _badge, heading } };

            _card = new Border { Background = Palette.Background, BorderBrush = Palette.CardBorder, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Child = _list };

            _install = Button("Install");
            _install.Classes.Add("accent");
            _install.Click += (s, e) => window.Safe(() => Packages.ManagerName == null ? OpenHelp() : Install(Packages.Missing()));
            var later = Button("Not now");
            later.Background = Palette.ButtonFace;
            later.BorderBrush = Palette.ButtonBorder;
            later.BorderThickness = new Thickness(1);
            later.Click += (s, e) => IsVisible = false;
            _buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Children = { later, _install } };
            Children.AddRange(new Control[] { header, _card, _command, _bar, _buttons });
        }

        private static Button Button(string text) => new Button
        {
            Content = text, MinWidth = 84, Padding = new Thickness(14, 5), CornerRadius = new CornerRadius(7), HorizontalContentAlignment = HorizontalAlignment.Center,
        };

        private static Task OpenHelp()
        {
            Proc.OpenUrl(Platform.IsMac ? "https://brew.sh" : Program.HomePage);
            return Task.CompletedTask;
        }

        private static (string Title, string Icon) Describe(string tool) => tool switch
        {
            "apache" => ("Apache", Icons.Globe),
            "nginx" => ("Nginx", Icons.Globe),
            "php" => ("PHP", Icons.Code),
            "mysql" => (Platform.IsMac ? "MySQL" : "MariaDB", Icons.Database),
            "postgresql" => ("PostgreSQL", Icons.Database),
            "mongodb" => ("MongoDB", Icons.Database),
            "redis" => ("Redis", Icons.Database),
            "memcached" => ("Memcached", Icons.Database),
            "mailpit" => ("Mailpit", Icons.Mail),
            "composer" => ("Composer", Icons.Package),
            _ => (tool, Icons.Package),
        };

        /// <summary>One row per component, like a grouped list in System Settings.</summary>
        private void ShowTools(IEnumerable<string> tools)
        {
            _list.Children.Clear();
            foreach (var tool in tools)
            {
                if (_list.Children.Count > 0) _list.Children.Add(new Border { Height = 1, Background = Palette.CardBorder, Margin = new Thickness(42, 0, 0, 0) });
                var (title, icon) = Describe(tool);
                var image = Icons.Create(icon, 18, Palette.AccentDark);
                var name = Make.Text(title);
                name.Margin = new Thickness(12, 0, 0, 0);
                var package = Make.Text(Packages.PackageName(tool), Palette.MutedText, 12);
                DockPanel.SetDock(image, Dock.Left);
                DockPanel.SetDock(package, Dock.Right);
                _list.Children.Add(new DockPanel { Height = 29, Margin = new Thickness(12, 0), Children = { image, package, name } });
            }
            _card.IsVisible = _list.Children.Count > 0;
        }

        public void Refresh()
        {
            if (Running) return;
            var missing = Packages.Missing();
            if (missing.Count == 0) { IsVisible = false; return; }
            bool manager = Packages.ManagerName != null;
            _badge.IsVisible = _text.IsVisible = true;
            _title.Text = manager ? "Install components" : Platform.IsMac ? "Homebrew is needed" : "No package manager found";
            _text.Text = manager
                ? $"Lavagon needs these to run and installs them with {Packages.ManagerName}." + (Platform.IsLinux ? " You will be asked for your password." : "")
                : Packages.NoManagerText;
            ShowTools(manager ? missing : new List<string>());
            _command.Text = Packages.Describe(missing);
            _command.IsVisible = _command.Text.Length > 0;
            _install.Content = manager ? "Install" : Platform.IsMac ? "Open brew.sh" : "Help";
        }

        public async Task Install(IReadOnlyCollection<string> tools)
        {
            if (Running) return;
            Running = true;
            // Only a line of text and the bar; when it fails, the error shows the end of the output.
            IsVisible = _bar.IsVisible = true;
            _badge.IsVisible = _text.IsVisible = _card.IsVisible = _command.IsVisible = _buttons.IsVisible = false;
            _title.Text = tools.Count == 1 ? $"Installing {Describe(tools.First()).Title}..." : "Installing components...";

            bool agreed = true;
            bool ok = await _window.RunAsync("Installing...", () => agreed = Packages.Install(tools, _ => { }));

            Running = false;
            _bar.IsVisible = false;
            _buttons.IsVisible = true;
            _window.Rebuild();
            if (ok && agreed) _window.Notify(tools.All(Packages.IsInstalled) ? "Installed. Click Start All to begin." : "Some components could not be found after the installation.");
        }
    }
}
