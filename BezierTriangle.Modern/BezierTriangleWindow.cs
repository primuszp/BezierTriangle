using BezierTriangle.Modern.Camera;
using BezierTriangle.Modern.Geometry;
using BezierTriangle.Modern.Rendering;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using OpenTK.Windowing.Common;
using OpenTK.Windowing.Desktop;
using OpenTK.Windowing.GraphicsLibraryFramework;

namespace BezierTriangle.Modern;

internal sealed class BezierTriangleWindow : GameWindow
{
    private readonly OrbitCamera _camera = new();
    private readonly Vector3 _lightDirection = Vector3.Normalize(new Vector3(-0.35f, -0.55f, -0.75f));
    private readonly Vector4 _controlColor = new(0.16f, 0.71f, 0.91f, 1f);
    private readonly Vector4 _controlPointColor = new(1.00f, 0.86f, 0.28f, 1f);
    private readonly Vector4 _normalColor = new(0.95f, 0.95f, 0.95f, 1f);
    private readonly Matrix4 _patchModel =
        Matrix4.CreateRotationX(MathHelper.DegreesToRadians(-82f)) *
        Matrix4.CreateRotationZ(MathHelper.DegreesToRadians(-8f));
    private readonly Matrix4 _gridModel = Matrix4.Identity;

    private ShaderProgram? _litShader;
    private ShaderProgram? _colorShader;
    private MeshBuffer<LitVertex>? _surfaceMesh;
    private MeshBuffer<ColorVertex>? _wireframeMesh;
    private MeshBuffer<ColorVertex>? _controlMesh;
    private MeshBuffer<ColorVertex>? _controlPointMesh;
    private MeshBuffer<ColorVertex>? _normalMesh;
    private MeshBuffer<ColorVertex>? _normalArrowMesh;
    private MeshBuffer<ColorVertex>? _gridMesh;

    private DemoScene _scene = DemoPatchFactory.CreateScene();
    private BlendedPatchNetwork _blendedNetwork;
    private const int MaxDetailLevel = 10;
    private int _detailLevel = 2;
    private float _blendExtent = 0.10f;
    private bool _useArticleBlending;
    private bool _showControlNet = true;
    private bool _showNormals = true;
    private bool _showGrid = true;
    private Vector2 _lastMousePosition;
    private bool _hasLastMousePosition;

    public BezierTriangleWindow(GameWindowSettings gameSettings, NativeWindowSettings nativeSettings)
        : base(gameSettings, nativeSettings)
    {
        _blendedNetwork = new BlendedPatchNetwork(_scene);
    }

    protected override void OnLoad()
    {
        base.OnLoad();

        GL.ClearColor(0.06f, 0.07f, 0.09f, 1f);
        GL.Enable(EnableCap.DepthTest);
        GL.DepthFunc(DepthFunction.Lequal);
        GL.Enable(EnableCap.Multisample);
        GL.Disable(EnableCap.CullFace);

        _litShader = new ShaderProgram(VertexShaders.LitVertex, FragmentShaders.LitFragment);
        _colorShader = new ShaderProgram(VertexShaders.ColorVertex, FragmentShaders.ColorFragment);

        ApplyHomeCamera();

        RebuildScene();
        _gridMesh = BuildGridMesh();
    }

    protected override void OnUnload()
    {
        _surfaceMesh?.Dispose();
        _wireframeMesh?.Dispose();
        _controlMesh?.Dispose();
        _controlPointMesh?.Dispose();
        _normalMesh?.Dispose();
        _normalArrowMesh?.Dispose();
        _gridMesh?.Dispose();
        _litShader?.Dispose();
        _colorShader?.Dispose();

        base.OnUnload();
    }

    protected override void OnResize(ResizeEventArgs e)
    {
        base.OnResize(e);
        GL.Viewport(0, 0, Size.X, Size.Y);
    }

    protected override void OnUpdateFrame(FrameEventArgs args)
    {
        base.OnUpdateFrame(args);

        if (!IsFocused)
        {
            return;
        }

        var keyboard = KeyboardState;
        if (keyboard.IsKeyPressed(Keys.PageUp) || keyboard.IsKeyPressed(Keys.Equal) || keyboard.IsKeyPressed(Keys.KeyPadAdd))
        {
            SetDetailLevel(_detailLevel + 1);
        }

        if (keyboard.IsKeyPressed(Keys.PageDown) || keyboard.IsKeyPressed(Keys.Minus) || keyboard.IsKeyPressed(Keys.KeyPadSubtract))
        {
            SetDetailLevel(Math.Max(0, _detailLevel - 1));
        }

        var mouse = MouseState;
        var mousePosition = mouse.Position;
        if (!_hasLastMousePosition)
        {
            _lastMousePosition = mousePosition;
            _hasLastMousePosition = true;
        }

        var delta = mousePosition - _lastMousePosition;
        _lastMousePosition = mousePosition;

        if (mouse.IsButtonDown(MouseButton.Left))
        {
            _camera.Rotate(delta.X, delta.Y);
        }
        else if (mouse.IsButtonDown(MouseButton.Right))
        {
            _camera.Pan(delta.X, delta.Y);
        }
        else if (mouse.IsButtonDown(MouseButton.Middle))
        {
            _camera.Zoom(-delta.Y);
        }

        if (mouse.ScrollDelta.Y != 0)
        {
            _camera.Zoom(-mouse.ScrollDelta.Y * 2f);
        }

        var mode = _useArticleBlending ? "blend" : "G1 PN";
        Title = $"Bezier Triangle  |  mode={mode}  |  detail={_detailLevel}  |  h={_blendExtent:0.00}  |  FPS={1f / Math.Max((float)args.Time, 0.0001f):0}";
    }

    protected override void OnKeyDown(KeyboardKeyEventArgs e)
    {
        base.OnKeyDown(e);

        switch (e.Key)
        {
            case Keys.Escape:
                Close();
                break;
            case Keys.R:
                ApplyHomeCamera();
                break;
            case Keys.Equal:
            case Keys.KeyPadAdd:
            case Keys.KeyPadEqual:
                SetDetailLevel(_detailLevel + 1);
                break;
            case Keys.Minus:
            case Keys.KeyPadSubtract:
                SetDetailLevel(Math.Max(0, _detailLevel - 1));
                break;
            case Keys.LeftControl:
                SetBlendExtent(_blendExtent - 0.02f);
                break;
            case Keys.RightControl:
                SetBlendExtent(_blendExtent + 0.02f);
                break;
            case Keys.C:
                _showControlNet = !_showControlNet;
                break;
            case Keys.N:
                _showNormals = !_showNormals;
                break;
            case Keys.G:
                _showGrid = !_showGrid;
                break;
            case Keys.B:
                _useArticleBlending = !_useArticleBlending;
                RebuildScene();
                break;
        }
    }

    protected override void OnRenderFrame(FrameEventArgs args)
    {
        base.OnRenderFrame(args);

        GL.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);
        GL.LineWidth(1.2f);

        var view = _camera.GetViewMatrix();
        var projection = Matrix4.CreatePerspectiveFieldOfView(
            MathHelper.DegreesToRadians(45f),
            Math.Max(Size.X, 1) / (float)Math.Max(Size.Y, 1),
            0.05f,
            100f);

        if (_showGrid)
        {
            _colorShader!.Use();
            _colorShader.SetMatrix4("uModel", _gridModel);
            _colorShader.SetMatrix4("uView", view);
            _colorShader.SetMatrix4("uProjection", projection);
            _gridMesh!.Render();
        }

        GL.Enable(EnableCap.PolygonOffsetFill);
        GL.PolygonOffset(1f, 1f);
        _litShader!.Use();
        _litShader.SetMatrix4("uModel", _patchModel);
        _litShader.SetMatrix4("uView", view);
        _litShader.SetMatrix4("uProjection", projection);
        _litShader.SetVector3("uLightDirection", _lightDirection);
        _surfaceMesh!.Render();
        GL.Disable(EnableCap.PolygonOffsetFill);

        _colorShader!.Use();
        _colorShader.SetMatrix4("uModel", _patchModel);
        _colorShader.SetMatrix4("uView", view);
        _colorShader.SetMatrix4("uProjection", projection);
        GL.LineWidth(1.15f);
        _wireframeMesh!.Render();

        if (_showControlNet)
        {
            GL.LineWidth(1.2f);
            _controlMesh!.Render();
            _controlPointMesh!.Render();
        }

        if (_showNormals)
        {
            GL.LineWidth(1.5f);
            _normalMesh!.Render();
            _normalArrowMesh!.Render();
        }

        SwapBuffers();
    }

    private void SetDetailLevel(int value)
    {
        value = Math.Clamp(value, 0, MaxDetailLevel);
        if (_detailLevel == value)
        {
            return;
        }

        _detailLevel = value;
        RebuildScene();
    }

    private void SetBlendExtent(float value)
    {
        var maxBlendExtent = MathF.Sqrt(2f) / 4f;
        value = MathHelper.Clamp(value, 0f, maxBlendExtent);
        if (MathF.Abs(_blendExtent - value) < 0.0001f)
        {
            return;
        }

        _blendExtent = value;
        if (_useArticleBlending)
        {
            RebuildScene();
        }
    }

    private void ApplyHomeCamera()
    {
        _camera.Target = _scene.Center;
        _camera.Distance = 8.25f;
        _camera.Yaw = -45f;
        _camera.Pitch = -15f;
    }

    private void RebuildScene()
    {
        _surfaceMesh?.Dispose();
        _wireframeMesh?.Dispose();
        _controlMesh?.Dispose();
        _controlPointMesh?.Dispose();
        _normalMesh?.Dispose();
        _normalArrowMesh?.Dispose();

        var surfaceVertices = new List<LitVertex>();
        var surfaceTriangleIndices = new List<uint>();
        var wireVertices = new List<ColorVertex>();
        var surfaceLineIndices = new List<uint>();
        var controlVertices = new List<ColorVertex>();
        var controlPointVertices = new List<ColorVertex>();
        var normalVertices = new List<ColorVertex>();
        var normalArrowVertices = new List<ColorVertex>();

        uint vertexOffset = 0;
        if (_useArticleBlending)
        {
            var surface = _blendedNetwork.BuildSurfaceMesh(_detailLevel, _blendExtent);
            surfaceVertices.AddRange(surface.Vertices);
            foreach (var vertex in surface.Vertices)
            {
                wireVertices.Add(new ColorVertex(vertex.Position, CreateWireColor(vertex.Color)));
            }

            surfaceTriangleIndices.AddRange(surface.TriangleIndices);
            surfaceLineIndices.AddRange(surface.LineIndices);
        }
        else
        {
            foreach (var patch in _scene.Patches)
            {
                var surface = patch.Patch.BuildSurfaceMesh(_detailLevel, patch.Color);
                surfaceVertices.AddRange(surface.Vertices);
                var wireColor = CreateWireColor(patch.Color);
                foreach (var vertex in surface.Vertices)
                {
                    wireVertices.Add(new ColorVertex(vertex.Position, wireColor));
                }

                AppendIndices(surfaceTriangleIndices, surface.TriangleIndices, vertexOffset);
                AppendIndices(surfaceLineIndices, surface.LineIndices, vertexOffset);
                vertexOffset += (uint)surface.Vertices.Length;
            }
        }

        foreach (var patch in _scene.Patches)
        {
            controlVertices.AddRange(patch.Patch.BuildControlNet(_controlColor));
            controlPointVertices.AddRange(patch.Patch.BuildControlPointMarkers(_controlPointColor));
            normalVertices.AddRange(patch.Patch.BuildNormalVectors(_normalColor));
            normalArrowVertices.AddRange(patch.Patch.BuildNormalArrowHeads(_normalColor));
        }

        _surfaceMesh = new MeshBuffer<LitVertex>(
            surfaceVertices.ToArray(),
            surfaceTriangleIndices.ToArray(),
            PrimitiveType.Triangles,
            stride =>
            {
                GL.EnableVertexAttribArray(0);
                GL.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, stride, 0);

                GL.EnableVertexAttribArray(1);
                GL.VertexAttribPointer(1, 3, VertexAttribPointerType.Float, false, stride, MarshalOffset<LitVertex>(nameof(LitVertex.Normal)));

                GL.EnableVertexAttribArray(2);
                GL.VertexAttribPointer(2, 4, VertexAttribPointerType.Float, false, stride, MarshalOffset<LitVertex>(nameof(LitVertex.Color)));
            });

        _wireframeMesh = new MeshBuffer<ColorVertex>(
            wireVertices.ToArray(),
            surfaceLineIndices.ToArray(),
            PrimitiveType.Lines,
            stride =>
            {
                GL.EnableVertexAttribArray(0);
                GL.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, stride, 0);

                GL.EnableVertexAttribArray(2);
                GL.VertexAttribPointer(2, 4, VertexAttribPointerType.Float, false, stride, MarshalOffset<ColorVertex>(nameof(ColorVertex.Color)));
            });

        _controlMesh = new MeshBuffer<ColorVertex>(
            controlVertices.ToArray(),
            Array.Empty<uint>(),
            PrimitiveType.Lines,
            stride =>
            {
                GL.EnableVertexAttribArray(0);
                GL.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, stride, 0);

                GL.EnableVertexAttribArray(2);
                GL.VertexAttribPointer(2, 4, VertexAttribPointerType.Float, false, stride, MarshalOffset<ColorVertex>(nameof(ColorVertex.Color)));
            });

        _controlPointMesh = new MeshBuffer<ColorVertex>(
            controlPointVertices.ToArray(),
            Array.Empty<uint>(),
            PrimitiveType.Triangles,
            stride =>
            {
                GL.EnableVertexAttribArray(0);
                GL.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, stride, 0);

                GL.EnableVertexAttribArray(2);
                GL.VertexAttribPointer(2, 4, VertexAttribPointerType.Float, false, stride, MarshalOffset<ColorVertex>(nameof(ColorVertex.Color)));
            });

        _normalMesh = new MeshBuffer<ColorVertex>(
            normalVertices.ToArray(),
            Array.Empty<uint>(),
            PrimitiveType.Lines,
            stride =>
            {
                GL.EnableVertexAttribArray(0);
                GL.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, stride, 0);

                GL.EnableVertexAttribArray(2);
                GL.VertexAttribPointer(2, 4, VertexAttribPointerType.Float, false, stride, MarshalOffset<ColorVertex>(nameof(ColorVertex.Color)));
            });

        _normalArrowMesh = new MeshBuffer<ColorVertex>(
            normalArrowVertices.ToArray(),
            Array.Empty<uint>(),
            PrimitiveType.Triangles,
            stride =>
            {
                GL.EnableVertexAttribArray(0);
                GL.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, stride, 0);

                GL.EnableVertexAttribArray(2);
                GL.VertexAttribPointer(2, 4, VertexAttribPointerType.Float, false, stride, MarshalOffset<ColorVertex>(nameof(ColorVertex.Color)));
            });
    }

    private static int MarshalOffset<T>(string fieldName)
        where T : unmanaged
    {
        return (int)System.Runtime.InteropServices.Marshal.OffsetOf<T>(fieldName);
    }

    private static void AppendIndices(List<uint> destination, uint[] source, uint offset)
    {
        for (var i = 0; i < source.Length; i++)
        {
            destination.Add(source[i] + offset);
        }
    }

    private static Vector4 CreateWireColor(Vector4 surfaceColor)
    {
        return new Vector4(
            MathHelper.Clamp(surfaceColor.X * 0.58f, 0f, 1f),
            MathHelper.Clamp(surfaceColor.Y * 0.58f, 0f, 1f),
            MathHelper.Clamp(surfaceColor.Z * 0.58f, 0f, 1f),
            1f);
    }

    private MeshBuffer<ColorVertex> BuildGridMesh()
    {
        const int half = 12;
        var grid = new List<ColorVertex>((half * 2 + 1) * 4);
        var gridColor = new Vector4(0.2f, 0.22f, 0.26f, 1f);
        for (var i = -half; i <= half; i++)
        {
            grid.Add(new ColorVertex(new Vector3(i, -half, 0f), gridColor));
            grid.Add(new ColorVertex(new Vector3(i, half, 0f), gridColor));
            grid.Add(new ColorVertex(new Vector3(-half, i, 0f), gridColor));
            grid.Add(new ColorVertex(new Vector3(half, i, 0f), gridColor));
        }

        return new MeshBuffer<ColorVertex>(
            grid.ToArray(),
            Array.Empty<uint>(),
            PrimitiveType.Lines,
            stride =>
            {
                GL.EnableVertexAttribArray(0);
                GL.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, stride, 0);

                GL.EnableVertexAttribArray(2);
                GL.VertexAttribPointer(2, 4, VertexAttribPointerType.Float, false, stride, MarshalOffset<ColorVertex>(nameof(ColorVertex.Color)));
            });
    }
}

internal static class VertexShaders
{
    public const string LitVertex = """
#version 330 core
layout (location = 0) in vec3 aPosition;
layout (location = 1) in vec3 aNormal;
layout (location = 2) in vec4 aColor;

uniform mat4 uModel;
uniform mat4 uView;
uniform mat4 uProjection;

out vec3 vWorldPosition;
out vec3 vNormal;
out vec4 vColor;

void main()
{
    vec4 worldPosition = uModel * vec4(aPosition, 1.0);
    vWorldPosition = worldPosition.xyz;
    vNormal = mat3(uModel) * aNormal;
    vColor = aColor;
    gl_Position = uProjection * uView * worldPosition;
}
""";

    public const string ColorVertex = """
#version 330 core
layout (location = 0) in vec3 aPosition;
layout (location = 2) in vec4 aColor;

uniform mat4 uModel;
uniform mat4 uView;
uniform mat4 uProjection;

out vec4 vColor;

void main()
{
    vColor = aColor;
    gl_Position = uProjection * uView * uModel * vec4(aPosition, 1.0);
}
""";
}

internal static class FragmentShaders
{
    public const string LitFragment = """
#version 330 core
in vec3 vWorldPosition;
in vec3 vNormal;
in vec4 vColor;

uniform vec3 uLightDirection;

out vec4 FragColor;

void main()
{
    vec3 normal = normalize(vNormal);
    vec3 lightDir = normalize(-uLightDirection);
    float diffuse = max(dot(normal, lightDir), 0.0);
    float specular = pow(max(dot(reflect(-lightDir, normal), normalize(vec3(0.2, 0.35, 1.0))), 0.0), 24.0);
    vec3 ambient = 0.18 * vColor.rgb;
    vec3 lit = ambient + (0.82 * diffuse * vColor.rgb) + (0.18 * specular * vec3(1.0));
    FragColor = vec4(lit, vColor.a);
}
""";

    public const string ColorFragment = """
#version 330 core
in vec4 vColor;
out vec4 FragColor;
void main()
{
    FragColor = vColor;
}
""";
}
