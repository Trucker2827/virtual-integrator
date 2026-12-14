namespace VirtualIntegrator.Core.Xif;

// Parsed subset of a LonMark External Interface File (XIF v4). Captures the
// identity bits our tools care about today: program id, device self-doc
// friendly name, and the full variable list. Lower-level capability bytes
// and functional-block declarations are not yet decoded.
public sealed record XifDocument(
    string? FileHeader,
    string? ProgramId,
    string? SelfDoc,
    string? DeviceName,
    IReadOnlyList<XifVariable> Variables);

public sealed record XifVariable(string Name, int Index, IReadOnlyList<int> Flags);
