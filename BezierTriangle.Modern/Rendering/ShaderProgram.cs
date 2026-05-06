using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;

namespace BezierTriangle.Modern.Rendering;

internal sealed class ShaderProgram : IDisposable
{
    private readonly int _handle;
    private readonly Dictionary<string, int> _uniformLocations = new();
    private bool _disposed;

    public ShaderProgram(string vertexSource, string fragmentSource)
    {
        var vertexShader = Compile(ShaderType.VertexShader, vertexSource);
        var fragmentShader = Compile(ShaderType.FragmentShader, fragmentSource);

        _handle = GL.CreateProgram();
        GL.AttachShader(_handle, vertexShader);
        GL.AttachShader(_handle, fragmentShader);
        GL.LinkProgram(_handle);

        GL.GetProgram(_handle, GetProgramParameterName.LinkStatus, out var status);
        if (status == 0)
        {
            var infoLog = GL.GetProgramInfoLog(_handle);
            throw new InvalidOperationException($"Shader link failed: {infoLog}");
        }

        GL.DetachShader(_handle, vertexShader);
        GL.DetachShader(_handle, fragmentShader);
        GL.DeleteShader(vertexShader);
        GL.DeleteShader(fragmentShader);
    }

    public void Use()
    {
        GL.UseProgram(_handle);
    }

    public void SetMatrix4(string name, Matrix4 value)
    {
        GL.UniformMatrix4(GetUniformLocation(name), false, ref value);
    }

    public void SetVector3(string name, Vector3 value)
    {
        GL.Uniform3(GetUniformLocation(name), value);
    }

    private int GetUniformLocation(string name)
    {
        if (!_uniformLocations.TryGetValue(name, out var location))
        {
            location = GL.GetUniformLocation(_handle, name);
            _uniformLocations[name] = location;
        }

        return location;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        GL.DeleteProgram(_handle);
        _disposed = true;
        GC.SuppressFinalize(this);
    }

    private static int Compile(ShaderType type, string source)
    {
        var shader = GL.CreateShader(type);
        GL.ShaderSource(shader, source);
        GL.CompileShader(shader);

        GL.GetShader(shader, ShaderParameter.CompileStatus, out var status);
        if (status == 0)
        {
            var infoLog = GL.GetShaderInfoLog(shader);
            throw new InvalidOperationException($"{type} compilation failed: {infoLog}");
        }

        return shader;
    }
}
