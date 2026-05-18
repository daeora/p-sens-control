using System.ComponentModel;
using System.Windows;

namespace APGeControl.App;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        // Hide-to-tray instead of exit. Use tray menu "Exit" to actually quit.
        e.Cancel = true;
        Hide();
    }
}
