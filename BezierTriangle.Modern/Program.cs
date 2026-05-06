using BezierTriangle.Modern;
using OpenTK.Mathematics;
using OpenTK.Windowing.Common;
using OpenTK.Windowing.Desktop;

var nativeSettings = new NativeWindowSettings
{
    Title = "Bezier Triangle",
    ClientSize = new Vector2i(1600, 1000),
    StartVisible = true,
    Flags = ContextFlags.ForwardCompatible,
    Profile = ContextProfile.Core,
    NumberOfSamples = 4
};

using var window = new BezierTriangleWindow(GameWindowSettings.Default, nativeSettings);
window.Run();
