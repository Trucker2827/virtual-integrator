using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using VirtualIntegrator.Ui.ViewModels;

namespace VirtualIntegrator.Ui.Views;

public partial class MainWindow : Window
{
    private readonly MainWindowViewModel _vm;

    public MainWindow()
    {
        InitializeComponent();
        _vm = new MainWindowViewModel();
        DataContext = _vm;
    }

    private async void OnOpenSiteClick(object? sender, RoutedEventArgs e)
    {
        var folder = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = "Select a Visual Integrator site folder (the 'vi' folder)",
            AllowMultiple = false,
        });
        if (folder.Count == 0) return;
        var path = folder[0].Path.LocalPath;
        try
        {
            _vm.LoadSite(path);
        }
        catch (Exception ex)
        {
            await new Window
            {
                Title = "Load failed",
                Width = 500, Height = 160,
                Content = new TextBlock { Text = ex.Message, Margin = new Avalonia.Thickness(16), TextWrapping = Avalonia.Media.TextWrapping.Wrap },
            }.ShowDialog(this);
        }
    }

    private void OnExitClick(object? sender, RoutedEventArgs e)
    {
        if (Avalonia.Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.Shutdown();
        }
    }

    private void OnFloorPointerWheelChanged(object? sender, PointerWheelEventArgs e)
    {
        if ((e.KeyModifiers & KeyModifiers.Control) == 0) return;
        var factor = e.Delta.Y > 0 ? 1.15 : 1.0 / 1.15;
        _vm.Zoom *= factor;
        e.Handled = true;
    }

    private void OnResetZoomClick(object? sender, RoutedEventArgs e) => _vm.ResetZoom();

    private async void OnAboutClick(object? sender, RoutedEventArgs e)
    {
        await new Window
        {
            Title = "About Virtual Integrator",
            Width = 420, Height = 180,
            Content = new TextBlock
            {
                Text = "Virtual Integrator — cross-platform rewrite of Circon Visual Integrator.\n\nhttps://github.com/Trucker2827/virtual-integrator",
                Margin = new Avalonia.Thickness(16),
                TextWrapping = Avalonia.Media.TextWrapping.Wrap,
            },
        }.ShowDialog(this);
    }
}
