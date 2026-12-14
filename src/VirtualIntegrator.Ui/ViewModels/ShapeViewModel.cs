namespace VirtualIntegrator.Ui.ViewModels;

public sealed record ShapeViewModel(
    double X,
    double Y,
    double Width,
    double Height,
    string FillColorHex,
    string StrokeColorHex,
    string Label);
