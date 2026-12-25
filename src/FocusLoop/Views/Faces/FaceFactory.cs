using Avalonia;
using Avalonia.Controls;
using FocusLoop.Services;

namespace FocusLoop.Views.Faces;

/// <summary>Each design's layout, and the window size it was composed for.</summary>
public static class FaceFactory
{
    public static Control Create(AppDesign design) => design switch
    {
        AppDesign.Tide => new TideFace(),
        AppDesign.Instrument => new InstrumentFace(),
        _ => new ClassicFace(),
    };

    public static Size NormalSize(AppDesign design) => design switch
    {
        AppDesign.Tide => new Size(400, 600),
        AppDesign.Instrument => new Size(372, 572),
        _ => new Size(360, 500),
    };
}
