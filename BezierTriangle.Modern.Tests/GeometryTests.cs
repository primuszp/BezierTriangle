using BezierTriangle.Modern.Geometry;
using OpenTK.Mathematics;
using System.Reflection;
using Xunit;

namespace BezierTriangle.Modern.Tests;

public class GeometryTests
{
    [Fact]
    public void PnTrianglePatch_Evaluate_ReturnsTriangleVerticesAtCorners()
    {
        var p0 = new Vector3(1f, 2f, 3f);
        var p1 = new Vector3(-2f, 0.5f, 4f);
        var p2 = new Vector3(0.25f, -1f, 5f);
        var n0 = Vector3.UnitX;
        var n1 = Vector3.UnitY;
        var n2 = Vector3.UnitZ;

        var patch = new PnTrianglePatch(p0, p1, p2, n0, n1, n2);

        Assert.Equal(p0, patch.EvaluateBarycentric(new Vector3(1f, 0f, 0f)));
        Assert.Equal(p1, patch.EvaluateBarycentric(new Vector3(0f, 1f, 0f)));
        Assert.Equal(p2, patch.EvaluateBarycentric(new Vector3(0f, 0f, 1f)));
    }

    [Fact]
    public void PnTrianglePatch_EvaluateNormal_ReturnsCornerNormalsAtVertices()
    {
        var p0 = Vector3.Zero;
        var p1 = Vector3.UnitX;
        var p2 = Vector3.UnitY;
        var n0 = Vector3.Normalize(new Vector3(1f, 1f, 0f));
        var n1 = Vector3.Normalize(new Vector3(-1f, 1f, 0f));
        var n2 = Vector3.UnitZ;

        var patch = new PnTrianglePatch(p0, p1, p2, n0, n1, n2);

        Assert.Equal(Vector3.Normalize(n0), patch.EvaluateNormalBarycentric(new Vector3(1f, 0f, 0f)));
        Assert.Equal(Vector3.Normalize(n1), patch.EvaluateNormalBarycentric(new Vector3(0f, 1f, 0f)));
        Assert.Equal(Vector3.Normalize(n2), patch.EvaluateNormalBarycentric(new Vector3(0f, 0f, 1f)));
    }

    [Fact]
    public void TriangleMesh_Validate_AllowsSimpleManifoldMesh()
    {
        var mesh = new TriangleMesh(
            new[]
            {
                Vector3.Zero,
                Vector3.UnitX,
                Vector3.UnitY,
            },
            new[]
            {
                new TriangleFace(0, 1, 2),
            });

        mesh.Validate();
    }

    [Fact]
    public void CreateScene_RejectsNonManifoldEdge()
    {
        var mesh = new TriangleMesh(
            new[]
            {
                new Vector3(0f, 0f, 0f),
                new Vector3(1f, 0f, 0f),
                new Vector3(0f, 1f, 0f),
                new Vector3(0f, 0f, 1f),
            },
            new[]
            {
                new TriangleFace(0, 1, 2),
                new TriangleFace(1, 0, 3),
                new TriangleFace(0, 1, 3),
            });

        var ex = Assert.Throws<InvalidOperationException>(() => DemoPatchFactory.CreateScene(mesh));
        Assert.Contains("must be manifold", ex.Message);
    }

    [Fact]
    public void BlendedPatchNetwork_RoundsEdgeSamples_WhenBlendIsEnabled()
    {
        var scene = DemoPatchFactory.CreateScene();
        var network = new BlendedPatchNetwork(scene);

        var nearEdgeBary = new Vector3(0.05f, 0.475f, 0.475f);
        var baseSample = scene.Patches[0].Patch.EvaluateBarycentric(nearEdgeBary);
        var blendedSample = InvokeEvaluatePosition(network, 0, nearEdgeBary, 0.10f);

        Assert.NotEqual(baseSample, blendedSample);
    }

    [Fact]
    public void ComputeBlend_IsMaxAtEdge_AndZeroOutsideBlendRegion()
    {
        var edgeBlend = InvokeComputeBlend(new Vector3(0f, 0.5f, 0.5f), 0, 0.10f);
        var nearEdgeBlend = InvokeComputeBlend(new Vector3(0.02f, 0.48f, 0.50f), 0, 0.10f);
        var outsideBlend = InvokeComputeBlend(new Vector3(0.20f, 0.35f, 0.45f), 0, 0.10f);

        Assert.InRange(edgeBlend, 0.49f, 0.51f);
        Assert.InRange(nearEdgeBlend, 0f, 0.5f);
        Assert.Equal(0f, outsideBlend);
        Assert.True(nearEdgeBlend < edgeBlend);
    }

    [Fact]
    public void BuildSurfaceMesh_UsesPurePatchGeometry_WhenBlendExtentIsZero()
    {
        var scene = DemoPatchFactory.CreateScene();
        var patch = scene.Patches[0].Patch;
        var network = new BlendedPatchNetwork(scene);

        var baseSample = patch.EvaluateBarycentric(new Vector3(0.5f, 0f, 0.5f));
        var blended = network.BuildSurfaceMesh(1, 0f);
        var blendedSample = blended.Vertices[3].Position;

        Assert.Equal(baseSample, blendedSample);
    }

    [Fact]
    public void Evaluate_RoundsEdgePositions_WhenBlendIsEnabled()
    {
        var scene = DemoPatchFactory.CreateScene();
        var network = new BlendedPatchNetwork(scene);

        var barycentric = new Vector3(0.05f, 0.475f, 0.475f);
        var samplePosition = InvokeEvaluatePosition(network, 0, barycentric, 0.10f);

        Assert.NotEqual(scene.Patches[0].Patch.EvaluateBarycentric(barycentric), samplePosition);
    }

    [Fact]
    public void Evaluate_MovesInteriorPositions_WhenBlendIsEnabled()
    {
        var scene = DemoPatchFactory.CreateScene();
        var network = new BlendedPatchNetwork(scene);

        var barycentric = new Vector3(0.01f, 0.49f, 0.50f);
        var expected = scene.Patches[0].Patch.EvaluateBarycentric(barycentric);
        var samplePosition = InvokeEvaluatePosition(network, 0, barycentric, 0.10f);

        Assert.NotEqual(expected, samplePosition);
    }

    private static float InvokeComputeBlend(Vector3 barycentric, int edgeIndex, float h)
    {
        var method = typeof(BlendedPatchNetwork).GetMethod("ComputeBlend", BindingFlags.NonPublic | BindingFlags.Static);
        Assert.NotNull(method);

        return (float)method!.Invoke(null, new object[] { barycentric, edgeIndex, h })!;
    }

    private static Vector3 InvokeEvaluatePosition(BlendedPatchNetwork network, int patchIndex, Vector3 barycentric, float h)
    {
        var method = typeof(BlendedPatchNetwork).GetMethod("Evaluate", BindingFlags.NonPublic | BindingFlags.Instance);
        Assert.NotNull(method);

        var result = method!.Invoke(network, new object[] { patchIndex, barycentric, h })!;
        var positionProperty = result.GetType().GetProperty("Position");
        Assert.NotNull(positionProperty);

        return (Vector3)positionProperty!.GetValue(result)!;
    }
}
