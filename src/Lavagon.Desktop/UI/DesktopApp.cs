using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls.Notifications;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Lavagon.Core;

namespace Lavagon.UI
{
    public class DesktopApp : Application
    {
        private MainWindow _window;
        private readonly List<IDisposable> _signals = new List<IDisposable>();

        public override void Initialize()
        {
            Name = Program.Name;
            RequestedThemeVariant = ThemeVariant.Light;
            Resources["ButtonBackgroundDisabled"] = Palette.ButtonFace;
            Resources["ButtonBorderBrushDisabled"] = Palette.CardBorder;
            Styles.Add(new FluentTheme { Palettes = { [ThemeVariant.Light] = new ColorPaletteResources { Accent = Palette.AccentColor } } });
        }

        public override void OnFrameworkInitializationCompleted()
        {
            if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            {
                _window = new MainWindow(() => desktop.Shutdown());
                // Setting desktop.MainWindow would always show it; "Run minimized" starts in the tray only.
                if (!Core.App.Settings.RunMinimized) _window.Show();
                // Quit from the Dock, or the session ends: stop the services first.
                desktop.ShutdownRequested += (s, e) => { if (!_window.Exiting) { e.Cancel = true; _window.ExitApp(); } };

                if (TryGetFeature(typeof(IActivatableLifetime)) is IActivatableLifetime activatable)
                    activatable.Activated += (s, e) => { if (e.Kind == ActivationKind.Reopen) _window.ShowMain(); };
                AddTrayIcon();

                // kill, Ctrl+C in a terminal or the end of the session: stop the services too.
                foreach (var signal in new[] { PosixSignal.SIGTERM, PosixSignal.SIGINT, PosixSignal.SIGHUP })
                    _signals.Add(PosixSignalRegistration.Create(signal, c => { c.Cancel = true; Dispatcher.UIThread.Post(_window.ExitApp); }));
            }
            base.OnFrameworkInitializationCompleted();
        }

        private void AddTrayIcon()
        {
            var menu = new NativeMenu();
            void Add(string text, Action click)
            {
                var item = new NativeMenuItem(text);
                item.Click += (s, e) => click();
                menu.Add(item);
            }
            Add("Open Lavagon", _window.ShowMain);
            menu.Add(new NativeMenuItemSeparator());
            Add("Start All", _window.StartAll);
            Add("Stop All", _window.StopAll);
            Add("Web", _window.OpenWeb);
            menu.Add(new NativeMenuItemSeparator());
            Add("Quit Lavagon", _window.ExitApp);

            var tray = new TrayIcon { Icon = Platform.IsMac ? Logo.MenuBarIcon() : Logo.Icon(64), ToolTipText = Program.Name, Menu = menu, IsVisible = true };
            MacOSProperties.SetIsTemplateIcon(tray, true);
            tray.Clicked += (s, e) => _window.ShowMain();
            TrayIcon.SetIcons(this, new TrayIcons { tray });
        }
    }
}
