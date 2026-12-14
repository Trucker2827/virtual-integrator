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
    public IReadOnlyList<ShapeViewModel> PageShapes { get; }
    public double PageWidth { get; }
    public double PageHeight { get; }

    public TreeNodeViewModel(
        string name, string kind, string details, IEnumerable<TreeNodeViewModel> children,
        byte[]? previewBytes = null,
        IReadOnlyList<ShapeViewModel>? pageShapes = null,
        double pageWidth = 0, double pageHeight = 0)
    {
        Name = name;
        Kind = kind;
        Details = details;
        PreviewBytes = previewBytes;
        Children = new ObservableCollection<TreeNodeViewModel>(children);
        PageShapes = pageShapes ?? Array.Empty<ShapeViewModel>();
        PageWidth = pageWidth;
        PageHeight = pageHeight;
    }

    public bool HasShapes => PageShapes.Count > 0 && PageWidth > 0 && PageHeight > 0;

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
        var (shapes, w, h) = BuildShapes(p.Objects);
        return new TreeNodeViewModel(p.Name, "Page", details, Array.Empty<TreeNodeViewModel>(), FirstImageBytes(p.EmbeddedImages), shapes, w, h);
    }

    // Convert decoded OleGraphObjects into UI shapes. CHyperFrameOb gives the
    // page dimensions; every other object with a decoded Bounds becomes a
    // colored rectangle. If no HyperFrame is found we fall back to the
    // bounding extents of the other shapes.
    private static (IReadOnlyList<ShapeViewModel> shapes, double w, double h) BuildShapes(IReadOnlyList<OleGraphObject> objects)
    {
        if (objects.Count == 0) return (Array.Empty<ShapeViewModel>(), 0, 0);

        double pageW = 0, pageH = 0;
        foreach (var o in objects)
        {
            if (o.ClassName == "CHyperFrameOb" && o.Bounds is { } b)
            {
                pageW = Math.Max(pageW, b.Width);
                pageH = Math.Max(pageH, b.Height);
            }
        }

        var shapes = new List<ShapeViewModel>();
        foreach (var o in objects)
        {
            if (o.Bounds is not { } b) continue;
            if (o.ClassName == "CHyperFrameOb") continue; // page frame itself
            var (fill, stroke) = ColorFor(o.ClassName);
            shapes.Add(new ShapeViewModel(b.X, b.Y, b.Width, b.Height, fill, stroke, o.InstanceName ?? o.ClassName));
            if (pageW == 0)
            {
                pageW = Math.Max(pageW, b.X + b.Width);
                pageH = Math.Max(pageH, b.Y + b.Height);
            }
        }

        return (shapes, pageW, pageH);
    }

    private static (string fill, string stroke) ColorFor(string className) => className switch
    {
        "CRectOb" => ("#60C8E6FA", "#1E88E5"),
        "CGenericOcx" => ("#60FFD54F", "#F57C00"),
        "CBtnRteOb" => ("#60EF9A9A", "#C62828"),
        _ => ("#40BDBDBD", "#616161"),
    };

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
