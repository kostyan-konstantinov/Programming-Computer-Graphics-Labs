namespace LR6;

internal readonly record struct Vec3(double X, double Y, double Z)
{
    public static Vec3 operator +(Vec3 a, Vec3 b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
    public static Vec3 operator -(Vec3 a, Vec3 b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
    public static Vec3 operator *(Vec3 a, double k) => new(a.X * k, a.Y * k, a.Z * k);

    public double Dot(Vec3 other) => X * other.X + Y * other.Y + Z * other.Z;
    public Vec3 Cross(Vec3 other) => new(Y * other.Z - Z * other.Y,
        Z * other.X - X * other.Z, X * other.Y - Y * other.X);

    public double Length => Math.Sqrt(Dot(this));
    public Vec3 Normalized() => this * (1 / Length);
}

internal readonly record struct Vec4(double X, double Y, double Z, double W)
{
    public Vec4(Vec3 p) : this(p.X, p.Y, p.Z, 1) { }
    public Vec3 Xyz => new(X, Y, Z);

    public static Vec4 Lerp(Vec4 a, Vec4 b, double t) => new(
        a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t,
        a.Z + (b.Z - a.Z) * t, a.W + (b.W - a.W) * t);
}

internal sealed class Matrix4(params double[] values)
{
    public double this[int row, int col] => values[row * 4 + col];
    public static Matrix4 Identity { get; } = Scale(new(1, 1, 1));

    public static Matrix4 operator *(Matrix4 a, Matrix4 b)
    {
        double[] product = new double[16];
        for (int row = 0; row < 4; row++)
            for (int col = 0; col < 4; col++)
                for (int k = 0; k < 4; k++)
                    product[row * 4 + col] += a[row, k] * b[k, col];
        return new(product);
    }

    public Vec4 Apply(Vec4 v) => new(
        values[0] * v.X + values[1] * v.Y + values[2] * v.Z + values[3] * v.W,
        values[4] * v.X + values[5] * v.Y + values[6] * v.Z + values[7] * v.W,
        values[8] * v.X + values[9] * v.Y + values[10] * v.Z + values[11] * v.W,
        values[12] * v.X + values[13] * v.Y + values[14] * v.Z + values[15] * v.W);

    public static Matrix4 Move(Vec3 t) => new(
        1, 0, 0, t.X,
        0, 1, 0, t.Y,
        0, 0, 1, t.Z,
        0, 0, 0, 1);

    public static Matrix4 Scale(Vec3 s) => new(
        s.X, 0, 0, 0,
        0, s.Y, 0, 0,
        0, 0, s.Z, 0,
        0, 0, 0, 1);

    public static Matrix4 Rotate(Vec3 axis, double degrees)
    {
        var (x, y, z) = axis.Normalized();
        double radians = degrees * Math.PI / 180;
        double c = Math.Cos(radians), s = Math.Sin(radians), t = 1 - c;
        return new(
            c + x * x * t, x * y * t - z * s, x * z * t + y * s, 0,
            y * x * t + z * s, c + y * y * t, y * z * t - x * s, 0,
            z * x * t - y * s, z * y * t + x * s, c + z * z * t, 0,
            0, 0, 0, 1);
    }

    public static Matrix4 RotateAround(Vec3 p1, Vec3 p2, double degrees) =>
        Move(p1) * Rotate(p2 - p1, degrees) * Move(p1 * -1);

    public static Matrix4 LookAt(Vec3 eye, Vec3 target, Vec3 up)
    {
        Vec3 forward = (target - eye).Normalized();
        Vec3 right = forward.Cross(up).Normalized();
        Vec3 correctedUp = right.Cross(forward);
        return new(
            right.X, right.Y, right.Z, -right.Dot(eye),
            correctedUp.X, correctedUp.Y, correctedUp.Z, -correctedUp.Dot(eye),
            -forward.X, -forward.Y, -forward.Z, forward.Dot(eye),
            0, 0, 0, 1);
    }

    public static Matrix4 Perspective(double fov, double aspect, double near, double far)
    {
        double f = 1 / Math.Tan(fov * Math.PI / 360);
        return new(
            f / aspect, 0, 0, 0,
            0, f, 0, 0,
            0, 0, (far + near) / (near - far), 2 * far * near / (near - far),
            0, 0, -1, 0);
    }

    public static Matrix4 Orthographic(double halfWidth, double halfHeight, double near, double far) => new(
        1 / halfWidth, 0, 0, 0,
        0, 1 / halfHeight, 0, 0,
        0, 0, -2 / (far - near), -(far + near) / (far - near),
        0, 0, 0, 1);
}
