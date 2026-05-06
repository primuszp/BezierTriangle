using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;

namespace BezierTriangle.Modern.Rendering;

internal sealed class MeshBuffer<TVertex> : IDisposable
    where TVertex : unmanaged
{
    private readonly int _vao;
    private readonly int _vbo;
    private readonly int _ebo;
    private readonly PrimitiveType _primitiveType;
    private readonly int _indexCount;
    private readonly int _vertexCount;
    private bool _disposed;

    public MeshBuffer(
        TVertex[] vertices,
        uint[] indices,
        PrimitiveType primitiveType,
        Action<int> configureAttributes)
    {
        _primitiveType = primitiveType;

        _vao = GL.GenVertexArray();
        _vbo = GL.GenBuffer();
        _ebo = GL.GenBuffer();

        GL.BindVertexArray(_vao);

        GL.BindBuffer(BufferTarget.ArrayBuffer, _vbo);
        GL.BufferData(BufferTarget.ArrayBuffer, vertices.Length * System.Runtime.InteropServices.Marshal.SizeOf<TVertex>(), vertices, BufferUsageHint.StaticDraw);
        _vertexCount = vertices.Length;

        GL.BindBuffer(BufferTarget.ElementArrayBuffer, _ebo);
        GL.BufferData(BufferTarget.ElementArrayBuffer, indices.Length * sizeof(uint), indices, BufferUsageHint.StaticDraw);
        _indexCount = indices.Length;

        configureAttributes(System.Runtime.InteropServices.Marshal.SizeOf<TVertex>());

        GL.BindVertexArray(0);
    }

    public void Render()
    {
        GL.BindVertexArray(_vao);
        if (_indexCount > 0)
        {
            GL.DrawElements(_primitiveType, _indexCount, DrawElementsType.UnsignedInt, 0);
        }
        else
        {
            GL.DrawArrays(_primitiveType, 0, _vertexCount);
        }
        GL.BindVertexArray(0);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        GL.DeleteBuffer(_ebo);
        GL.DeleteBuffer(_vbo);
        GL.DeleteVertexArray(_vao);
        _disposed = true;
        GC.SuppressFinalize(this);
    }
}
