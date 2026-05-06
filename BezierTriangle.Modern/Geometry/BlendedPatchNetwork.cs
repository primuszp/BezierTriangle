using BezierTriangle.Modern.Rendering;
using OpenTK.Mathematics;

namespace BezierTriangle.Modern.Geometry;

internal sealed class BlendedPatchNetwork
{
    private readonly DemoScene _scene;
    private readonly EdgeNeighbor[,] _neighbors;

    public BlendedPatchNetwork(DemoScene scene)
    {
        _scene = scene;
        _neighbors = BuildNeighbors(scene.Patches);
    }

    public (LitVertex[] Vertices, uint[] TriangleIndices, uint[] LineIndices) BuildSurfaceMesh(int subdivisions, float blendExtent)
    {
        var level = subdivisions <= 0 ? 1 : 1 << subdivisions;
        var vertices = new List<LitVertex>(_scene.Patches.Length * (level + 1) * (level + 2) / 2);
        var triangleIndices = new List<uint>(_scene.Patches.Length * level * level * 6);
        var lineIndices = new List<uint>(_scene.Patches.Length * level * level * 18);

        uint vertexOffset = 0;
        for (var patchIndex = 0; patchIndex < _scene.Patches.Length; patchIndex++)
        {
            var patch = _scene.Patches[patchIndex];
            var rowOffsets = new int[level + 1];
            var localIndex = 0;

            for (var row = 0; row <= level; row++)
            {
                rowOffsets[row] = localIndex;
                var u = row / (float)level;
                for (var col = 0; col <= level - row; col++)
                {
                    var v = col / (float)level;
                    var barycentric = new Vector3(u, v, 1f - u - v);
                    var sample = Evaluate(patchIndex, barycentric, blendExtent);
                    vertices.Add(new LitVertex(sample.Position, sample.Normal, patch.Color));
                    localIndex++;
                }
            }

            for (var row = 0; row < level; row++)
            {
                var rowCount = level - row + 1;
                for (var col = 0; col < rowCount - 1; col++)
                {
                    var a = vertexOffset + (uint)(rowOffsets[row] + col);
                    var b = vertexOffset + (uint)(rowOffsets[row + 1] + col);
                    var c = vertexOffset + (uint)(rowOffsets[row] + col + 1);
                    AddTriangle(triangleIndices, a, b, c);
                    AddLineTriangle(lineIndices, a, b, c);

                    if (col < rowCount - 2)
                    {
                        var d = vertexOffset + (uint)(rowOffsets[row + 1] + col + 1);
                        AddTriangle(triangleIndices, b, d, c);
                        AddLineTriangle(lineIndices, b, d, c);
                    }
                }
            }

            vertexOffset += (uint)localIndex;
        }

        return (vertices.ToArray(), triangleIndices.ToArray(), lineIndices.ToArray());
    }

    private SurfaceSample Evaluate(int patchIndex, Vector3 barycentric, float blendExtent)
    {
        var patch = _scene.Patches[patchIndex].Patch;
        var basePosition = patch.EvaluateBarycentric(barycentric);
        var baseNormal = patch.EvaluateNormalBarycentric(barycentric);
        var edgeIndex = FindSmallestCoordinate(barycentric);
        var neighbor = _neighbors[patchIndex, edgeIndex];
        if (!neighbor.HasNeighbor)
        {
            return new SurfaceSample(basePosition, baseNormal);
        }

        var blend = ComputeBlend(barycentric, edgeIndex, blendExtent);
        if (blend <= 0f)
        {
            return new SurfaceSample(basePosition, baseNormal);
        }

        var neighborBarycentric = ToNeighborBarycentric(barycentric, edgeIndex, neighbor);
        var neighborPatch = _scene.Patches[neighbor.PatchIndex].Patch;
        var neighborPosition = neighborPatch.EvaluateBarycentric(neighborBarycentric);
        var neighborNormal = neighborPatch.EvaluateNormalBarycentric(neighborBarycentric);

        var position = Vector3.Lerp(basePosition, neighborPosition, blend);
        var normal = SlerpNormal(baseNormal, neighborNormal, blend);
        return new SurfaceSample(position, normal);
    }

    private static float ComputeBlend(Vector3 barycentric, int edgeIndex, float h)
    {
        if (h <= 0f)
        {
            return 0f;
        }

        h = MathF.Min(h, MathF.Sqrt(2f) / 4f);
        var edge = GetOppositeEdge(edgeIndex);
        var start = UnitBarycentric(edge.Start);
        var end = UnitBarycentric(edge.End);
        var offset = barycentric - start;
        var direction = end - start;
        var edgeLength = direction.Length;
        var s = Vector3.Dot(offset, direction) / edgeLength;
        var distanceSquared = MathF.Max(0f, offset.LengthSquared - s * s);
        var d = MathF.Sqrt(distanceSquared);
        var r = BlendRegionRadius(s, h);
        if (r <= 1e-6f || d > r)
        {
            return 0f;
        }

        var t = 0.5f * (1f - d / r);
        return QuinticBlend(t);
    }

    private static float BlendRegionRadius(float s, float h)
    {
        var root2 = MathF.Sqrt(2f);
        if (s <= 0f || s >= root2)
        {
            return 0f;
        }

        if (s < 1.5f * h)
        {
            return s / MathF.Sqrt(3f);
        }

        if (s < 2f * h)
        {
            return MathF.Sqrt(MathF.Max(0f, h * h - (2f * h - s) * (2f * h - s)));
        }

        if (s < root2 - 2f * h)
        {
            return h;
        }

        if (s < root2 - 1.5f * h)
        {
            return MathF.Sqrt(MathF.Max(0f, h * h - (s - root2 + 2f * h) * (s - root2 + 2f * h)));
        }

        return (root2 - s) / MathF.Sqrt(3f);
    }

    private static float QuinticBlend(float t)
    {
        t = MathHelper.Clamp(t, 0f, 1f);
        return (6f * t * t * t * t * t) - (15f * t * t * t * t) + (10f * t * t * t);
    }

    private static Vector3 ToNeighborBarycentric(Vector3 barycentric, int edgeIndex, EdgeNeighbor neighbor)
    {
        var result = Vector3.Zero;
        var oppositeValue = GetCoordinate(barycentric, edgeIndex);
        SetCoordinate(ref result, neighbor.OppositeLocalIndex, -oppositeValue);

        for (var i = 0; i < 3; i++)
        {
            if (i == edgeIndex)
            {
                continue;
            }

            var neighborLocal = neighbor.MapCurrentLocalToNeighborLocal[i];
            SetCoordinate(ref result, neighborLocal, GetCoordinate(barycentric, i) + oppositeValue);
        }

        return result;
    }

    private static EdgeNeighbor[,] BuildNeighbors(IReadOnlyList<PatchSpec> patches)
    {
        var result = new EdgeNeighbor[patches.Count, 3];
        var edges = new Dictionary<EdgeKey, EdgeRef>();

        for (var patchIndex = 0; patchIndex < patches.Count; patchIndex++)
        {
            var face = patches[patchIndex].Face;
            for (var edgeIndex = 0; edgeIndex < 3; edgeIndex++)
            {
                var edge = GetOppositeEdge(edgeIndex);
                var a = face[edge.Start];
                var b = face[edge.End];
                var key = new EdgeKey(a, b);
                var current = new EdgeRef(patchIndex, edgeIndex);
                if (edges.TryGetValue(key, out var previous))
                {
                    Connect(result, patches, current, previous);
                    Connect(result, patches, previous, current);
                }
                else
                {
                    edges.Add(key, current);
                }
            }
        }

        return result;
    }

    private static void Connect(EdgeNeighbor[,] neighbors, IReadOnlyList<PatchSpec> patches, EdgeRef current, EdgeRef adjacent)
    {
        var currentFace = patches[current.PatchIndex].Face;
        var adjacentFace = patches[adjacent.PatchIndex].Face;
        var map = new[] { -1, -1, -1 };
        for (var i = 0; i < 3; i++)
        {
            var vertex = currentFace[i];
            for (var j = 0; j < 3; j++)
            {
                if (adjacentFace[j] == vertex)
                {
                    map[i] = j;
                    break;
                }
            }
        }

        var adjacentOpposite = 0;
        for (var i = 0; i < 3; i++)
        {
            if (adjacentFace[i] != currentFace[0] && adjacentFace[i] != currentFace[1] && adjacentFace[i] != currentFace[2])
            {
                adjacentOpposite = i;
                break;
            }
        }

        neighbors[current.PatchIndex, current.EdgeIndex] = new EdgeNeighbor(adjacent.PatchIndex, adjacentOpposite, map);
    }

    private static int FindSmallestCoordinate(Vector3 barycentric)
    {
        if (barycentric.X <= barycentric.Y && barycentric.X <= barycentric.Z)
        {
            return 0;
        }

        return barycentric.Y <= barycentric.Z ? 1 : 2;
    }

    private static Vector3 SlerpNormal(Vector3 a, Vector3 b, float t)
    {
        var dot = MathHelper.Clamp(Vector3.Dot(a, b), -1f, 1f);
        var theta = MathF.Acos(dot);
        if (theta < 1e-6f)
        {
            return a;
        }

        var sinTheta = MathF.Sin(theta);
        return (MathF.Sin((1f - t) * theta) / sinTheta) * a + (MathF.Sin(t * theta) / sinTheta) * b;
    }

    private static Vector3 NormalizeSafe(Vector3 value)
    {
        return value.LengthSquared > 1e-8f ? Vector3.Normalize(value) : Vector3.UnitZ;
    }

    private static (int Start, int End) GetOppositeEdge(int edgeIndex)
    {
        return edgeIndex switch
        {
            0 => (1, 2),
            1 => (2, 0),
            _ => (0, 1),
        };
    }

    private static Vector3 UnitBarycentric(int index)
    {
        return index switch
        {
            0 => Vector3.UnitX,
            1 => Vector3.UnitY,
            _ => Vector3.UnitZ,
        };
    }

    private static float GetCoordinate(Vector3 value, int index)
    {
        return index switch
        {
            0 => value.X,
            1 => value.Y,
            _ => value.Z,
        };
    }

    private static void SetCoordinate(ref Vector3 value, int index, float coordinate)
    {
        switch (index)
        {
            case 0:
                value.X = coordinate;
                break;
            case 1:
                value.Y = coordinate;
                break;
            default:
                value.Z = coordinate;
                break;
        }
    }

    private static void AddTriangle(List<uint> indices, uint a, uint b, uint c)
    {
        indices.Add(a);
        indices.Add(b);
        indices.Add(c);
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

    private readonly record struct SurfaceSample(Vector3 Position, Vector3 Normal);

    private readonly record struct EdgeRef(int PatchIndex, int EdgeIndex);

    private readonly record struct EdgeNeighbor(int PatchIndex, int OppositeLocalIndex, int[] MapCurrentLocalToNeighborLocal)
    {
        public bool HasNeighbor => MapCurrentLocalToNeighborLocal is not null;
    }

    private readonly record struct EdgeKey
    {
        public EdgeKey(int a, int b)
        {
            A = Math.Min(a, b);
            B = Math.Max(a, b);
        }

        public int A { get; }

        public int B { get; }
    }
}
