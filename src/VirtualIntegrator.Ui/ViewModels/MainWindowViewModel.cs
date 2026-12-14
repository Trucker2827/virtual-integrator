using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using Avalonia.Media.Imaging;
using VirtualIntegrator.Core.Sites;

namespace VirtualIntegrator.Ui.ViewModels;

public sealed class MainWindowViewModel : INotifyPropertyChanged
{
    public ObservableCollection<TreeNodeViewModel> RootNodes { get; } = new();

    private TreeNodeViewModel? _selectedNode;
    private Bitmap? _selectedPreview;

    public TreeNodeViewModel? SelectedNode
    {
        get => _selectedNode;
        set
        {
            if (!ReferenceEquals(_selectedNode, value))
            {
                _selectedNode = value;
                _selectedPreview?.Dispose();
                _selectedPreview = LoadPreview(value?.PreviewBytes);
                OnPropertyChanged();
                OnPropertyChanged(nameof(SelectedDetails));
                OnPropertyChanged(nameof(SelectedPreview));
                OnPropertyChanged(nameof(HasPreview));
            }
        }
    }

    public Bitmap? SelectedPreview => _selectedPreview;
    public bool HasPreview => _selectedPreview is not null;

    private static Bitmap? LoadPreview(byte[]? bytes)
    {
        if (bytes is null || bytes.Length == 0) return null;
        try
        {
            using var ms = new MemoryStream(bytes);
            return new Bitmap(ms);
        }
        catch
        {
            return null;
        }
    }

    private string _statusText = "No site loaded. File → Open Site…";
    public string StatusText
    {
        get => _statusText;
        private set { if (_statusText != value) { _statusText = value; OnPropertyChanged(); } }
    }

    private double _zoom = 1.0;
    public const double MinZoom = 0.1;
    public const double MaxZoom = 8.0;
    public double Zoom
    {
        get => _zoom;
        set
        {
            var clamped = Math.Clamp(value, MinZoom, MaxZoom);
            if (Math.Abs(_zoom - clamped) > 0.0001)
            {
                _zoom = clamped;
                OnPropertyChanged();
                OnPropertyChanged(nameof(ZoomPercent));
            }
        }
    }
    public string ZoomPercent => $"{Zoom * 100:F0}%";
    public void ResetZoom() => Zoom = 1.0;

    public string SelectedDetails => SelectedNode?.Details ?? string.Empty;

    public void LoadSite(string path)
    {
        var project = SiteLoader.Load(path);
        RootNodes.Clear();
        RootNodes.Add(TreeNodeViewModel.FromProject(project));
        StatusText = $"Loaded {project.Name} — {project.Subsystems.Count} subsystems";
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
