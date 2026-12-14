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
// <ascii-class-name>`. `StreamOffset` is the byte position of the leading
// 0xFFFF in the Graphics stream; `BodyLength` spans from there to the next
// object marker (or end of stream) — the opaque serialized body in between
// is what a future decoder will read x/y/width/height from. `BodyPreviewHex`
// captures the first 16 body bytes right after the class name so the UI and
// empirical-analysis tooling can look at the header without re-reading the
// whole stream.
public sealed record OleGraphObject(
    string ClassName,
    int StreamOffset,
    ushort Schema,
    int BodyLength,
    string BodyPreviewHex);

public enum GraphicKind { Vbd, Sub, Fpt }
public enum ImageKind { Png, Jpeg, Gif, Bmp }
