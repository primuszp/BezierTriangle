using OpenTK.Mathematics;

namespace BezierTriangle.Modern.Camera;

internal sealed class OrbitCamera
{
    public Vector3 Target { get; set; } = Vector3.Zero;
    public float Yaw { get; set; } = -35f;
    public float Pitch { get; set; } = 25f;
    public float Distance { get; set; } = 7f;

    private const float RotateSpeed = 0.25f;
    private const float PanSpeed = 0.0018f;
    private const float ZoomSpeed = 0.12f;

    public void Reset()
    {
        Target = Vector3.Zero;
        Yaw = -35f;
        Pitch = 25f;
        Distance = 7f;
    }

    public void Rotate(float deltaX, float deltaY)
    {
        Yaw -= deltaX * RotateSpeed;
        Pitch = MathHelper.Clamp(Pitch - deltaY * RotateSpeed, -85f, 85f);
    }

    public void Pan(float deltaX, float deltaY)
    {
        var forward = GetForwardVector();
        var worldUp = GetWorldUp(forward);
        var right = Vector3.Cross(forward, worldUp);
        if (right.LengthSquared < 1e-8f)
        {
            worldUp = Vector3.UnitY;
            right = Vector3.Cross(forward, worldUp);
        }

        right = Vector3.Normalize(right);
        var up = Vector3.Normalize(Vector3.Cross(right, forward));
        var scale = Distance * PanSpeed;

        Target += (-right * deltaX + up * deltaY) * scale;
    }

    public void Zoom(float delta)
    {
        var factor = MathF.Exp(delta * ZoomSpeed);
        Distance = MathHelper.Clamp(Distance * factor, 1.5f, 50f);
    }

    public Matrix4 GetViewMatrix()
    {
        var forward = GetForwardVector();
        var position = Target - forward * Distance;
        return Matrix4.LookAt(position, Target, GetWorldUp(forward));
    }

    private static Vector3 GetWorldUp(Vector3 forward)
    {
        return MathF.Abs(forward.Z) > 0.95f ? Vector3.UnitY : Vector3.UnitZ;
    }

    private Vector3 GetForwardVector()
    {
        var yaw = MathHelper.DegreesToRadians(Yaw);
        var pitch = MathHelper.DegreesToRadians(Pitch);

        var cosPitch = MathF.Cos(pitch);
        return Vector3.Normalize(new Vector3(
            cosPitch * MathF.Cos(yaw),
            cosPitch * MathF.Sin(yaw),
            MathF.Sin(pitch)));
    }
}
