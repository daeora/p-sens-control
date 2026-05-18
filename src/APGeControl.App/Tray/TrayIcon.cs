using System.Drawing;
using System.Windows;
using H.NotifyIcon.Core;
using DFontStyle = System.Drawing.FontStyle;
using APGeControl.App.ViewModels;
using APGeControl.Core.Models;

namespace APGeControl.App.Tray;

public sealed class TrayIcon : IDisposable
{
    private readonly TrayIconWithContextMenu _icon;
    private readonly MainViewModel _viewModel;
    private readonly Window _window;

    public TrayIcon(MainViewModel viewModel, Window window)
    {
        _viewModel = viewModel;
        _window = window;

        _icon = new TrayIconWithContextMenu
        {
            Icon = BuildIcon('?').Handle,
            ToolTip = "APGe-Control",
            ContextMenu = BuildMenu(),
        };
        _icon.MessageWindow.MouseEventReceived += (_, e) =>
        {
            if (e.MouseEvent == MouseEvent.IconLeftDoubleClick) ShowWindow();
        };

        _viewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(MainViewModel.CurrentMode))
            {
                UpdateIconLetter();
            }
        };

        _icon.Create();
    }

    private void UpdateIconLetter()
    {
        var letter = _viewModel.CurrentMode switch
        {
            ThermalMode.Auto => 'A',
            ThermalMode.Max => 'M',
            ThermalMode.Custom => 'C',
            _ => '?',
        };
        _icon.UpdateIcon(BuildIcon(letter).Handle);
    }

    private static Icon BuildIcon(char letter)
    {
        // Draw a tiny 16x16 icon with the mode letter. Avoids shipping
        // separate .ico files for each state.
        var bmp = new Bitmap(16, 16);
        using (var g = Graphics.FromImage(bmp))
        {
            g.Clear(Color.FromArgb(199, 37, 43)); // accent
            using var font = new Font(new FontFamily("Segoe UI"), 9, DFontStyle.Bold, GraphicsUnit.Pixel);
            using var brush = new SolidBrush(Color.White);
            var size = g.MeasureString(letter.ToString(), font);
            g.DrawString(letter.ToString(), font, brush,
                (16 - size.Width) / 2f, (16 - size.Height) / 2f);
        }
        var hIcon = bmp.GetHicon();
        return Icon.FromHandle(hIcon);
    }

    private PopupMenu BuildMenu()
    {
        var menu = new PopupMenu();

        menu.Items.Add(new PopupMenuItem("Show window", (_, _) => ShowWindow()));
        menu.Items.Add(new PopupMenuSeparator());
        menu.Items.Add(new PopupMenuItem("Mode: Auto", async (_, _) =>
            await _viewModel.SetModeCommand.ExecuteAsync(ThermalMode.Auto)));
        menu.Items.Add(new PopupMenuItem("Mode: Max", async (_, _) =>
            await _viewModel.SetModeCommand.ExecuteAsync(ThermalMode.Max)));
        menu.Items.Add(new PopupMenuItem("Mode: Custom", async (_, _) =>
            await _viewModel.SetModeCommand.ExecuteAsync(ThermalMode.Custom)));
        menu.Items.Add(new PopupMenuSeparator());
        menu.Items.Add(new PopupMenuItem("Exit", (_, _) =>
            Application.Current.Shutdown()));

        return menu;
    }

    private void ShowWindow()
    {
        Application.Current.Dispatcher.Invoke(() =>
        {
            if (!_window.IsVisible) _window.Show();
            if (_window.WindowState == WindowState.Minimized) _window.WindowState = WindowState.Normal;
            _window.Activate();
        });
    }

    public void Dispose() => _icon.Dispose();
}
