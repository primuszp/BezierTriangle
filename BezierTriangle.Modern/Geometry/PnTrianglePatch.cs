using BezierTriangle.Modern.Rendering;
using OpenTK.Mathematics;

namespace BezierTriangle.Modern.Geometry;

internal sealed class PnTrianglePatch
{
    private readonly Vector3 _p0;
    private readonly Vector3 _p1;
    private readonly Vector3 _p2;
    private readonly Vector3 _n0;
    private readonly Vector3 _n1;
    private readonly Vector3 _n2;
    private readonly Vector3 _n200;
    private readonly Vector3 _n020;
    private readonly Vector3 _n002;
    private readonly Vector3 _n110;
    private readonly Vector3 _n011;
    private readonly Vector3 _n101;

    private readonly Vector3 _b300;
    private readonly Vector3 _b030;
    private readonly Vector3 _b003;
    private readonly Vector3 _b210;
    private readonly Vector3 _b120;
    private readonly Vector3 _b201;
    private readonly Vector3 _b102;
    private readonly Vector3 _b021;
    private readonly Vector3 _b012;
    private Vector3 _b111;

    public PnTrianglePatch(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 n0, Vector3 n1, Vector3 n2)
    {
        _p0 = p0;
        _p1 = p1;
        _p2 = p2;
        _n0 = NormalizeSafe(n0);
        _n1 = NormalizeSafe(n1);
        _n2 = NormalizeSafe(n2);
        _n200 = _n0;
        _n020 = _n1;
        _n002 = _n2;

        _b300 = _p0;
        _b030 = _p1;
        _b003 = _p2;

        _b210 = ((2f * _p0) + _p1 - Dot(_p1 - _p0, _n0) * _n0) / 3f;
        _b120 = ((2f * _p1) + _p0 - Dot(_p0 - _p1, _n1) * _n1) / 3f;
        _b021 = ((2f * _p1) + _p2 - Dot(_p2 - _p1, _n1) * _n1) / 3f;
        _b012 = ((2f * _p2) + _p1 - Dot(_p1 - _p2, _n2) * _n2) / 3f;
        _b102 = ((2f * _p2) + _p0 - Dot(_p0 - _p2, _n2) * _n2) / 3f;
        _b201 = ((2f * _p0) + _p2 - Dot(_p2 - _p0, _n0) * _n0) / 3f;

        var edgeAverage = (_b210 + _b120 + _b021 + _b012 + _b102 + _b201) / 6f;
        var vertexAverage = (_p0 + _p1 + _p2) / 3f;
        _b111 = edgeAverage + 0.5f * (edgeAverage - vertexAverage);

        _n110 = EvaluateNormalControlPoint(_p0, _p1, _n0, _n1);
        _n011 = EvaluateNormalControlPoint(_p1, _p2, _n1, _n2);
        _n101 = EvaluateNormalControlPoint(_p2, _p0, _n2, _n0);
    }

    public Vector3 Centroid => (_p0 + _p1 + _p2) / 3f;

    public Vector3 B111 => _b111;

    public void SetB111(Vector3 value) => _b111 = value;

    // Az él két belső (nem sarok) kontrollpontja – a G1 középső feltételhez kell.
    // Edge 0 (u=0): b021, b012  |  Edge 1 (v=0): b102, b201  |  Edge 2 (w=0): b210, b120
    public (Vector3 E0, Vector3 E1) GetEdgeMidControlPoints(int edgeIndex) => edgeIndex switch
    {
        0 => (_b021, _b012),
        1 => (_b102, _b201),
        _ => (_b210, _b120),
    };

    public (LitVertex[] Vertices, uint[] TriangleIndices, uint[] LineIndices) BuildSurfaceMesh(int subdivisions, Vector4 color)
    {
        if (subdivisions <= 0)
        {
            var corners = new[]
            {
                new LitVertex(_b300, _n0, color),
                new LitVertex(_b030, _n1, color),
                new LitVertex(_b003, _n2, color),
            };

            return (
                corners,
                new uint[] { 0, 1, 2 },
                new uint[] { 0, 1, 1, 2, 2, 0 });
        }

        var level = 1 << subdivisions;
        var vertices = new List<LitVertex>((level + 1) * (level + 2) / 2);
        var rowOffsets = new int[level + 1];

        var index = 0;
        for (var row = 0; row <= level; row++)
        {
            rowOffsets[row] = index;
            var u = row / (float)level;
            for (var col = 0; col <= level - row; col++)
            {
                var v = col / (float)level;
                var position = Evaluate(u, v);
                var normal = EvaluateNormal(u, v);
                vertices.Add(new LitVertex(position, normal, color));
                index++;
            }
        }

        var triangleIndices = new List<uint>(level * level * 6);
        var lineIndices = new List<uint>(level * level * 18);
        for (var row = 0; row < level; row++)
        {
            var rowCount = level - row + 1;
            for (var col = 0; col < rowCount - 1; col++)
            {
                var a = (uint)(rowOffsets[row] + col);
                var b = (uint)(rowOffsets[row + 1] + col);
                var c = (uint)(rowOffsets[row] + col + 1);
                triangleIndices.Add(a);
                triangleIndices.Add(b);
                triangleIndices.Add(c);
                AddLineTriangle(lineIndices, a, b, c);

                if (col < rowCount - 2)
                {
                    var d = (uint)(rowOffsets[row + 1] + col + 1);
                    triangleIndices.Add(b);
                    triangleIndices.Add(d);
                    triangleIndices.Add(c);
                    AddLineTriangle(lineIndices, b, d, c);
                }
            }
        }

        return (vertices.ToArray(), triangleIndices.ToArray(), lineIndices.ToArray());
    }

    public ColorVertex[] BuildControlNet(Vector4 color)
    {
        var outline = color;
        var handles = new Vector4(0.16f, 0.86f, 0.38f, 1f);
        var vertices = new List<ColorVertex>();

        AddSegment(vertices, _p0, _p1, outline);
        AddSegment(vertices, _p1, _p2, outline);
        AddSegment(vertices, _p2, _p0, outline);

        AddSegment(vertices, _p0, _b210, handles);
        AddSegment(vertices, _b210, _b120, handles);
        AddSegment(vertices, _b120, _p1, handles);

        AddSegment(vertices, _p1, _b021, handles);
        AddSegment(vertices, _b021, _b012, handles);
        AddSegment(vertices, _b012, _p2, handles);

        AddSegment(vertices, _p2, _b102, handles);
        AddSegment(vertices, _b102, _b201, handles);
        AddSegment(vertices, _b201, _p0, handles);

        return vertices.ToArray();
    }

    public ColorVertex[] BuildControlPointMarkers(Vector4 color)
    {
        const float radius = 0.055f;
        var vertices = new List<ColorVertex>();
        foreach (var point in GetControlPoints())
        {
            AddSphere(vertices, point, radius, color);
        }

        return vertices.ToArray();
    }

    public ColorVertex[] BuildNormalVectors(Vector4 color)
    {
        const float scale = 0.75f;
        var vertices = new List<ColorVertex>();
        AddSegment(vertices, _p0, _p0 + _n0 * scale, color);
        AddSegment(vertices, _p1, _p1 + _n1 * scale, color);
        AddSegment(vertices, _p2, _p2 + _n2 * scale, color);

        return vertices.ToArray();
    }

    public ColorVertex[] BuildNormalArrowHeads(Vector4 color)
    {
        const float scale = 0.75f;
        const float headLength = 0.18f;
        const float headRadius = 0.06f;

        var vertices = new List<ColorVertex>();
        AddCone(vertices, _p0 + _n0 * scale, _n0, headLength, headRadius, color);
        AddCone(vertices, _p1 + _n1 * scale, _n1, headLength, headRadius, color);
        AddCone(vertices, _p2 + _n2 * scale, _n2, headLength, headRadius, color);

        return vertices.ToArray();
    }

    public Vector3 Evaluate(float u, float v)
    {
        var w = 1f - u - v;
        return EvaluateBarycentric(new Vector3(u, v, w));
    }

    public Vector3 EvaluateBarycentric(Vector3 barycentric)
    {
        var u = barycentric.X;
        var v = barycentric.Y;
        var w = barycentric.Z;

        return
            _b300 * (u * u * u) +
            _b030 * (v * v * v) +
            _b003 * (w * w * w) +
            _b210 * (3f * u * u * v) +
            _b120 * (3f * u * v * v) +
            _b201 * (3f * u * u * w) +
            _b102 * (3f * u * w * w) +
            _b021 * (3f * v * v * w) +
            _b012 * (3f * v * w * w) +
            _b111 * (6f * u * v * w);
    }

    public Vector3 EvaluateNormal(float u, float v)
    {
        return EvaluateNormalBarycentric(new Vector3(u, v, 1f - u - v));
    }

    public Vector3 EvaluateNormalBarycentric(Vector3 barycentric)
    {
        var u = barycentric.X;
        var v = barycentric.Y;
        var w = barycentric.Z;

        var normal =
            _n200 * (u * u) +
            _n020 * (v * v) +
            _n002 * (w * w) +
            _n110 * (2f * u * v) +
            _n011 * (2f * v * w) +
            _n101 * (2f * u * w);

        return NormalizeSafe(normal);
    }

    private static float Dot(Vector3 a, Vector3 b)
    {
        return Vector3.Dot(a, b);
    }

    private static Vector3 NormalizeSafe(Vector3 value)
    {
        return value.LengthSquared > 1e-8f ? Vector3.Normalize(value) : Vector3.UnitZ;
    }

    private static Vector3 EvaluateNormalControlPoint(Vector3 p0, Vector3 p1, Vector3 n0, Vector3 n1)
    {
        var edge = p1 - p0;
        var lengthSquared = edge.LengthSquared;
        if (lengthSquared <= 1e-8f)
        {
            return NormalizeSafe(n0 + n1);
        }

        var weight = 2f * Vector3.Dot(edge, n0 + n1) / lengthSquared;
        return NormalizeSafe(n0 + n1 - weight * edge);
    }

    private Vector3[] GetControlPoints()
    {
        return new[]
        {
            _b300,
            _b030,
            _b003,
            _b210,
            _b120,
            _b201,
            _b102,
            _b021,
            _b012,
            _b111,
        };
    }

    private static void AddSegment(List<ColorVertex> vertices, Vector3 start, Vector3 end, Vector4 color)
    {
        vertices.Add(new ColorVertex(start, color));
        vertices.Add(new ColorVertex(end, color));
    }

    private static void AddSphere(List<ColorVertex> vertices, Vector3 center, float radius, Vector4 color)
    {
        const int stacks = 6;
        const int slices = 10;

        for (var stack = 0; stack < stacks; stack++)
        {
            var theta0 = MathF.PI * stack / stacks;
            var theta1 = MathF.PI * (stack + 1) / stacks;

            for (var slice = 0; slice < slices; slice++)
            {
                var phi0 = MathHelper.TwoPi * slice / slices;
                var phi1 = MathHelper.TwoPi * (slice + 1) / slices;

                var p00 = SpherePoint(center, radius, theta0, phi0);
                var p10 = SpherePoint(center, radius, theta1, phi0);
                var p11 = SpherePoint(center, radius, theta1, phi1);
                var p01 = SpherePoint(center, radius, theta0, phi1);

                AddTriangle(vertices, p00, p10, p11, color);
                AddTriangle(vertices, p00, p11, p01, color);
            }
        }
    }

    private static Vector3 SpherePoint(Vector3 center, float radius, float theta, float phi)
    {
        var sinTheta = MathF.Sin(theta);
        return center + radius * new Vector3(
            sinTheta * MathF.Cos(phi),
            sinTheta * MathF.Sin(phi),
            MathF.Cos(theta));
    }

    private static void AddCone(List<ColorVertex> vertices, Vector3 tip, Vector3 direction, float length, float radius, Vector4 color)
    {
        const int slices = 12;
        var forward = NormalizeSafe(direction);
        var helper = MathF.Abs(Vector3.Dot(forward, Vector3.UnitZ)) > 0.92f ? Vector3.UnitY : Vector3.UnitZ;
        var right = NormalizeSafe(Vector3.Cross(forward, helper));
        var up = NormalizeSafe(Vector3.Cross(right, forward));
        var baseCenter = tip - forward * length;

        var first = baseCenter + radius * right;
        var previous = first;
        for (var slice = 1; slice <= slices; slice++)
        {
            var angle = MathHelper.TwoPi * slice / slices;
            var current = baseCenter + radius * (MathF.Cos(angle) * right + MathF.Sin(angle) * up);
            AddTriangle(vertices, tip, previous, current, color);
            AddTriangle(vertices, baseCenter, current, previous, color);
            previous = current;
        }
    }

    private static void AddTriangle(List<ColorVertex> vertices, Vector3 a, Vector3 b, Vector3 c, Vector4 color)
    {
        vertices.Add(new ColorVertex(a, color));
        vertices.Add(new ColorVertex(b, color));
        vertices.Add(new ColorVertex(c, color));
    }

    private static void AddLineTriangle(List<uint> lineIndices, uint a, uint b, uint c)
    {
        lineIndices.Add(a);
        lineIndices.Add(b);
        lineIndices.Add(b);
        lineIndices.Add(c);
        lineIndices.Add(c);
        lineIndices.Add(a);
    }
}
