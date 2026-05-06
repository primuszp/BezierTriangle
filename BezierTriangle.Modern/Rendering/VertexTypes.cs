using OpenTK.Mathematics;
using System.Runtime.InteropServices;

namespace BezierTriangle.Modern.Rendering;

[StructLayout(LayoutKind.Sequential)]
internal struct LitVertex
{
    public LitVertex(Vector3 position, Vector3 normal, Vector4 color)
    {
        Position = position;
        Normal = normal;
        Color = color;
    }

    public Vector3 Position;
    public Vector3 Normal;
    public Vector4 Color;
}

[StructLayout(LayoutKind.Sequential)]
internal struct ColorVertex
{
    public ColorVertex(Vector3 position, Vector4 color)
    {
        Position = position;
        Color = color;
    }

    public Vector3 Position;
    public Vector4 Color;
}
