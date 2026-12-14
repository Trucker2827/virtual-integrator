using System.Collections.ObjectModel;
using VirtualIntegrator.Core.Sites;

namespace VirtualIntegrator.Ui.ViewModels;

public sealed class TreeNodeViewModel
{
    public string Name { get; }
    public string Kind { get; }
    public string Details { get; }
    public byte[]? PreviewBytes { get; }
    public ObservableCollection<TreeNodeViewModel> Children { get; }

    public TreeNodeViewModel(string name, string kind, string details, IEnumerable<TreeNodeViewModel> children, byte[]? previewBytes = null)
    {
        Name = name;
        Kind = kind;
        Details = details;
        PreviewBytes = previewBytes;
        Children = new ObservableCollection<TreeNodeViewModel>(children);
    }

    public static TreeNodeViewModel FromProject(Project p)
    {
        var subsystemNodes = p.Subsystems.Select(FromSubsystem);
        var details = $"Root: {p.RootPath}\nSubsystems: {p.Subsystems.Count}";
        return new TreeNodeViewModel(p.Name, "Project", details, subsystemNodes);
    }

    private static TreeNodeViewModel FromSubsystem(Subsystem s)
    {
        var children = new List<TreeNodeViewModel>();
        children.AddRange(s.Pages.Select(FromPage));
        children.AddRange(s.Devices.Select(FromDevice));
        children.AddRange(s.Children.Select(FromSubsystem));
        var imageCount = s.Pages.Sum(p => p.EmbeddedImages.Count) + s.Devices.Sum(d => d.EmbeddedImages.Count);
        var details = $"Path: {s.Path}\nPages: {s.Pages.Count}\nDevices: {s.Devices.Count}\nNested subsystems: {s.Children.Count}\nEmbedded images: {imageCount}";
        return new TreeNodeViewModel(s.Name, "Subsystem", details, children);
    }

    private static TreeNodeViewModel FromPage(GraphicPage p)
    {
        var details =
            $"Path: {p.Path}\n" +
            $"Kind: {p.Kind}\n" +
            $"Embedded images: {p.EmbeddedImages.Count}\n" +
            $"Labels: {p.Labels.Count}\n" +
            $"Object classes: {string.Join(", ", p.ObjectClasses)}\n" +
            FormatObjects(p.Objects);
        return new TreeNodeViewModel(p.Name, "Page", details, Array.Empty<TreeNodeViewModel>(), FirstImageBytes(p.EmbeddedImages));
    }

    private static TreeNodeViewModel FromDevice(DeviceInstance d)
    {
        var details =
            $"Path: {d.Path}\n" +
            $"Embedded images: {d.EmbeddedImages.Count}\n" +
            $"Labels: {d.Labels.Count}\n" +
            FormatObjects(d.Objects);
        return new TreeNodeViewModel(d.Name, "Device", details, Array.Empty<TreeNodeViewModel>(), FirstImageBytes(d.EmbeddedImages));
    }

    private static string FormatObjects(IReadOnlyList<OleGraphObject> objects)
    {
        if (objects.Count == 0) return "Object instances: (none)";
        var breakdown = string.Join(", ", objects
            .GroupBy(o => o.ClassName)
            .OrderByDescending(g => g.Count())
            .Select(g => $"{g.Key} × {g.Count()}"));
        var preview = string.Join(
            "\n",
            objects.Take(6).Select(o =>
            {
                var geom = o.Bounds is { } b
                    ? $"  [{b.X},{b.Y} {b.Width}×{b.Height}]"
                    : "  [bounds n/a]";
                var nm = o.InstanceName is { Length: > 0 } ? $" '{o.InstanceName}'" : "";
                return $"  +{o.StreamOffset,6:D} {o.ClassName,-18}{nm}{geom}  body={o.BodyLength}B";
            }));
        var more = objects.Count > 6 ? $"\n  … ({objects.Count - 6} more)" : string.Empty;
        return $"Object instances ({objects.Count}): {breakdown}\n{preview}{more}";
    }

    private static byte[]? FirstImageBytes(IReadOnlyList<CarvedImage> images) =>
        images.Count > 0 ? images[0].Bytes.ToArray() : null;
}
