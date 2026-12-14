namespace VirtualIntegrator.Core.Sites;

public sealed record Project(string Name, string RootPath, IReadOnlyList<Subsystem> Subsystems);

public sealed record Subsystem(
    string Name,
    string Path,
    IReadOnlyList<GraphicPage> Pages,
    IReadOnlyList<DeviceInstance> Devices,
    IReadOnlyList<Subsystem> Children);

public sealed record GraphicPage(
    string Name,
    string Path,
    GraphicKind Kind,
    IReadOnlyList<CarvedImage> EmbeddedImages,
    IReadOnlyList<string> Labels,
    IReadOnlyList<string> ObjectClasses,
    IReadOnlyList<OleGraphObject> Objects);

public sealed record DeviceInstance(
    string Name,
    string Path,
    IReadOnlyList<CarvedImage> EmbeddedImages,
    IReadOnlyList<string> Labels,
    IReadOnlyList<OleGraphObject> Objects);

public sealed record CarvedImage(ImageKind Kind, int StreamOffset, ReadOnlyMemory<byte> Bytes);

// One serialized object instance inside a .vbd/.sub/.app Graphics stream,
// identified by the MFC CArchive new-class marker `0xFFFF <schema:2> <len:2>
// <ascii-class-name>`. Position/geometry decoding is deferred — this record
// is the structural boundary we can confidently extract today.
public sealed record OleGraphObject(string ClassName, int StreamOffset, ushort Schema);

public enum GraphicKind { Vbd, Sub, Fpt }
public enum ImageKind { Png, Jpeg, Gif, Bmp }
