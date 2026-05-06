using OpenTK.Mathematics;

namespace BezierTriangle.Modern.Geometry;

internal static class DemoPatchFactory
{
    public static DemoScene CreateScene()
    {
        return CreateScene(CreateTetrahedronMesh());
    }

    public static DemoScene CreateScene(TriangleMesh mesh)
    {
        mesh.Validate();

        var smoothNormals = ComputeAveragedNormals(mesh.Vertices, mesh.Faces);

        var patches = mesh.Faces
            .Select((face, index) =>
            {
                var p0 = mesh.Vertices[face.A];
                var p1 = mesh.Vertices[face.B];
                var p2 = mesh.Vertices[face.C];
                var n0 = smoothNormals[face.A];
                var n1 = smoothNormals[face.B];
                var n2 = smoothNormals[face.C];

                return new PatchSpec(
                    new PnTrianglePatch(p0, p1, p2, n0, n1, n2),
                    face,
                    PatchColor(index));
            })
            .ToArray();

        EnforceG1B111(patches, mesh.Faces);

        var center = ComputeCenter(mesh.Vertices);
        return new DemoScene(mesh, patches, center);
    }

    private static Vector3[] ComputeAveragedNormals(IReadOnlyList<Vector3> vertices, IReadOnlyList<TriangleFace> faces)
    {
        var accumulated = new Vector3[vertices.Count];

        foreach (var face in faces)
        {
            var edge1 = vertices[face.B] - vertices[face.A];
            var edge2 = vertices[face.C] - vertices[face.A];
            var weighted = Vector3.Cross(edge1, edge2); // hossza = 2 * háromszög területe
            accumulated[face.A] += weighted;
            accumulated[face.B] += weighted;
            accumulated[face.C] += weighted;
        }

        return accumulated.Select(NormalizeSafe).ToArray();
    }

    private static TriangleMesh CreateTetrahedronMesh()
    {
        const float scale = 2.35f;
        var vertices = new[]
        {
            NormalizeSafe(new Vector3(1f, 1f, 1f)) * scale,
            NormalizeSafe(new Vector3(-1f, -1f, 1f)) * scale,
            NormalizeSafe(new Vector3(-1f, 1f, -1f)) * scale,
            NormalizeSafe(new Vector3(1f, -1f, -1f)) * scale,
        };

        var faces = new[]
        {
            new TriangleFace(0, 2, 1),
            new TriangleFace(0, 1, 3),
            new TriangleFace(0, 3, 2),
            new TriangleFace(1, 2, 3),
        };

        return new TriangleMesh(vertices, faces);
    }

    private static Vector3 ComputeCenter(IReadOnlyList<Vector3> vertices)
    {
        var center = Vector3.Zero;
        for (var i = 0; i < vertices.Count; i++)
        {
            center += vertices[i];
        }

        return vertices.Count > 0 ? center / vertices.Count : Vector3.Zero;
    }

    private static void EnforceG1B111(PatchSpec[] patches, IReadOnlyList<TriangleFace> faces)
    {
        var neighborMap = BuildEdgeNeighborMap(faces);
        var newB111 = new Vector3[patches.Length];

        for (var i = 0; i < patches.Length; i++)
        {
            var patch = patches[i].Patch;
            var face = patches[i].Face;
            var sum = Vector3.Zero;
            var count = 0;

            for (var edgeIndex = 0; edgeIndex < 3; edgeIndex++)
            {
                var (va, vb) = GetEdgeVertexIndices(face, edgeIndex);
                if (!neighborMap.TryGetValue(new G1EdgeKey(va, vb), out var neighbor))
                {
                    continue;
                }

                var (e0, e1) = patch.GetEdgeMidControlPoints(edgeIndex);
                sum += e0 + e1 - patches[neighbor.PatchIndex].Patch.B111;
                count++;
            }

            newB111[i] = count > 0 ? sum / count : patch.B111;
        }

        for (var i = 0; i < patches.Length; i++)
        {
            patches[i].Patch.SetB111(newB111[i]);
        }
    }

    private static Dictionary<G1EdgeKey, G1EdgeRef> BuildEdgeNeighborMap(IReadOnlyList<TriangleFace> faces)
    {
        var edgeUseCounts = new Dictionary<G1EdgeKey, int>();
        for (var i = 0; i < faces.Count; i++)
        {
            for (var edgeIndex = 0; edgeIndex < 3; edgeIndex++)
            {
                var (a, b) = GetEdgeVertexIndices(faces[i], edgeIndex);
                var key = CanonicalEdgeKey(a, b);
                edgeUseCounts.TryGetValue(key, out var count);
                edgeUseCounts[key] = count + 1;
            }
        }

        foreach (var (key, count) in edgeUseCounts)
        {
            if (count > 2)
            {
                throw new InvalidOperationException($"Edge ({key.A}, {key.B}) is referenced by {count} faces; the mesh must be manifold.");
            }
        }

        var firstSeen = new Dictionary<G1EdgeKey, G1EdgeRef>();
        var result = new Dictionary<G1EdgeKey, G1EdgeRef>();

        for (var i = 0; i < faces.Count; i++)
        {
            for (var edgeIndex = 0; edgeIndex < 3; edgeIndex++)
            {
                var (a, b) = GetEdgeVertexIndices(faces[i], edgeIndex);
                var key = CanonicalEdgeKey(a, b);
                var current = new G1EdgeRef(i, edgeIndex);

                if (firstSeen.TryGetValue(key, out var previous))
                {
                    result[key] = previous;
                    result[new G1EdgeKey(b, a)] = current;
                }
                else
                {
                    firstSeen[key] = current;
                }
            }
        }

        return result;
    }

    private static G1EdgeKey CanonicalEdgeKey(int a, int b)
    {
        return a <= b ? new G1EdgeKey(a, b) : new G1EdgeKey(b, a);
    }

    // Az él csúcsindexei: edge 0 az u=0 él (v1-v2), edge 1 a v=0 él (v2-v0), edge 2 a w=0 él (v0-v1)
    private static (int A, int B) GetEdgeVertexIndices(TriangleFace face, int edgeIndex) => edgeIndex switch
    {
        0 => (face.B, face.C),
        1 => (face.C, face.A),
        _ => (face.A, face.B),
    };

    private static Vector3 NormalizeSafe(Vector3 value)
    {
        return value.LengthSquared > 1e-8f ? Vector3.Normalize(value) : Vector3.UnitZ;
    }

    private static Vector4 PatchColor(int index)
    {
        var palette = new[]
        {
            new Vector4(0.88f, 0.42f, 0.28f, 1f),
            new Vector4(0.28f, 0.62f, 0.88f, 1f),
            new Vector4(0.46f, 0.76f, 0.34f, 1f),
            new Vector4(0.86f, 0.72f, 0.24f, 1f),
        };

        return palette[index % palette.Length];
    }
}

internal sealed class TriangleMesh
{
    public TriangleMesh(IReadOnlyList<Vector3> vertices, IReadOnlyList<TriangleFace> faces)
    {
        Vertices = vertices;
        Faces = faces;
    }

    public IReadOnlyList<Vector3> Vertices { get; }

    public IReadOnlyList<TriangleFace> Faces { get; }

    public void Validate()
    {
        if (Vertices.Count == 0)
        {
            throw new InvalidOperationException("A triangle mesh must contain at least one vertex.");
        }

        for (var i = 0; i < Faces.Count; i++)
        {
            var face = Faces[i];
            if (!IsValidIndex(face.A) || !IsValidIndex(face.B) || !IsValidIndex(face.C))
            {
                throw new InvalidOperationException($"Face {i} references a vertex outside the mesh.");
            }

            if (face.A == face.B || face.B == face.C || face.C == face.A)
            {
                throw new InvalidOperationException($"Face {i} is degenerate.");
            }
        }
    }

    private bool IsValidIndex(int index)
    {
        return index >= 0 && index < Vertices.Count;
    }
}

internal readonly record struct TriangleFace(int A, int B, int C)
{
    public int this[int index] => index switch
    {
        0 => A,
        1 => B,
        2 => C,
        _ => throw new ArgumentOutOfRangeException(nameof(index)),
    };
}

internal readonly record struct PatchSpec(PnTrianglePatch Patch, TriangleFace Face, Vector4 Color);

internal sealed record DemoScene(TriangleMesh Mesh, PatchSpec[] Patches, Vector3 Center);

internal readonly record struct G1EdgeRef(int PatchIndex, int EdgeIndex);

internal readonly record struct G1EdgeKey
{
    public G1EdgeKey(int a, int b) { A = a; B = b; }
    public int A { get; }
    public int B { get; }
}
