using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Lavagon.Core;

namespace Lavagon.UI
{
    /// <summary>Shows what is missing and installs it, after the user agreed, with the package manager.</summary>
    public class SetupPanel : StackPanel
    {
        private readonly MainWindow _window;
        private readonly TextBlock _text = Make.Text("");
        private readonly SelectableTextBlock _command = new SelectableTextBlock { FontFamily = new FontFamily("Menlo,DejaVu Sans Mono,Consolas,monospace"), FontSize = 12, TextWrapping = TextWrapping.Wrap };
        private readonly Border _commandBox;
        private readonly ProgressBar _bar = new ProgressBar { IsIndeterminate = true, IsVisible = false };
        private readonly StackPanel _buttons;
        private readonly Button _install;

        public bool Running { get; private set; }

        public SetupPanel(MainWindow window)
        {
            _window = window;
            Spacing = 12;
            Margin = new Thickness(116, 18, 60, 10);
            _commandBox = new Border { Background = Palette.ButtonHover, CornerRadius = new CornerRadius(6), Padding = new Thickness(12, 8), Child = _command };
            _install = new Button { Content = "Install" };
            _install.Click += (s, e) => window.Safe(() => Packages.ManagerName == null ? OpenHelp() : Install(Packages.Missing()));
            var later = new Button { Content = "Not now" };
            later.Click += (s, e) => IsVisible = false;
            _buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { _install, later } };
            Children.AddRange(new Control[] { _text, _commandBox, _bar, _buttons });
        }

        private static Task OpenHelp()
        {
            Proc.OpenUrl(Platform.IsMac ? "https://brew.sh" : Program.HomePage);
            return Task.CompletedTask;
        }

        public void Refresh()
        {
            if (Running) return;
            var missing = Packages.Missing();
            if (missing.Count == 0) { IsVisible = false; return; }
            bool manager = Packages.ManagerName != null;
            _text.Text = manager
                ? $"Lavagon needs a few components: {string.Join(", ", missing)}.\nInstall them with {Packages.ManagerName}?" + (Platform.IsLinux ? " You will be asked for your password." : "")
                : Packages.NoManagerText;
            _command.Text = Packages.Describe(missing);
            _commandBox.IsVisible = _command.Text.Length > 0;
            _install.Content = manager ? "Install" : Platform.IsMac ? "Open brew.sh" : "Help";
        }

        public async Task Install(IReadOnlyCollection<string> tools)
        {
            if (Running) return;
            Running = true;
            IsVisible = _bar.IsVisible = _commandBox.IsVisible = true;
            _buttons.IsVisible = false;
            _text.Text = $"Installing {string.Join(", ", tools)}. This can take a few minutes.";
            _command.Text = Packages.Describe(tools);

            bool agreed = true;
            bool ok = await _window.RunAsync("Installing...", () => agreed = Packages.Install(tools, line =>
                Dispatcher.UIThread.Post(() => { if (Running) _command.Text = line; })));

            Running = false;
            _bar.IsVisible = false;
            _buttons.IsVisible = true;
            _window.Rebuild();
            if (ok && agreed) _window.Notify(tools.All(Packages.IsInstalled) ? "Installed. Click Start All to begin." : "Some components could not be found after the installation.");
        }
    }
}
