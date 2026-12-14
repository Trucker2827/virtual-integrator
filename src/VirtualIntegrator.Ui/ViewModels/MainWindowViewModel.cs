using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using VirtualIntegrator.Core.Sites;

namespace VirtualIntegrator.Ui.ViewModels;

public sealed class MainWindowViewModel : INotifyPropertyChanged
{
    public ObservableCollection<TreeNodeViewModel> RootNodes { get; } = new();

    private TreeNodeViewModel? _selectedNode;
    public TreeNodeViewModel? SelectedNode
    {
        get => _selectedNode;
        set
        {
            if (!ReferenceEquals(_selectedNode, value))
            {
                _selectedNode = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(SelectedDetails));
            }
        }
    }

    private string _statusText = "No site loaded. File → Open Site…";
    public string StatusText
    {
        get => _statusText;
        private set { if (_statusText != value) { _statusText = value; OnPropertyChanged(); } }
    }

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
