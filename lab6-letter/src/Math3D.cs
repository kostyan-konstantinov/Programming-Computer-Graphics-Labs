namespace Lab6;

internal readonly record struct Point3(double X, double Y, double Z)
{
    public static Point3 operator +(Point3 a, Point3 b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
    public static Point3 operator -(Point3 a, Point3 b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
    public static Point3 operator *(Point3 p, double k) => new(p.X * k, p.Y * k, p.Z * k);

    public double Dot(Point3 p) => X * p.X + Y * p.Y + Z * p.Z;

    public Point3 Cross(Point3 p) => new(Y * p.Z - Z * p.Y, Z * p.X - X * p.Z, X * p.Y - Y * p.X);

    public double Length => Math.Sqrt(Dot(this));

    public Point3 Unit() => this * (1 / Length);
}

internal sealed class Matrix4(double[,] values)
{
    public double this[int row, int column] => values[row, column];

    public static Matrix4 Scale(Point3 s) => new(new double[,]
    {
        { s.X, 0,   0,   0 },
        { 0,   s.Y, 0,   0 },
        { 0,   0,   s.Z, 0 },
        { 0,   0,   0,   1 }
    });

    public static Matrix4 Translate(Point3 t) => new(new double[,]
    {
        { 1, 0, 0, t.X },
        { 0, 1, 0, t.Y },
        { 0, 0, 1, t.Z },
        { 0, 0, 0, 1 }
    });

    public static Matrix4 RotateAround(Point3 p1, Point3 p2, double degrees)
    {
        // формула Родрига для единичного направления оси
        var (x, y, z) = (p2 - p1).Unit();
        double angle = (degrees % 360) * Math.PI / 180;
        double c = Math.Cos(angle), s = Math.Sin(angle), k = 1 - c;
        Matrix4 rotation = new(new double[,]
        {
            { c + x*x*k, x*y*k - z*s, x*z*k + y*s, 0 },
            { y*x*k + z*s, c + y*y*k, y*z*k - x*s, 0 },
            { z*x*k - y*s, z*y*k + x*s, c + z*z*k, 0 },
            { 0, 0, 0, 1 }
        });

        return Translate(p1) * rotation * Translate(p1 * -1);
    }

    public static Matrix4 operator *(Matrix4 a, Matrix4 b)
    {
        double[,] result = new double[4, 4];
        for (int row = 0; row < 4; row++)
            for (int column = 0; column < 4; column++)
                for (int i = 0; i < 4; i++)
                    result[row, column] += a[row, i] * b[i, column];
        return new(result);
    }

    // последняя координата 1
    public Point3 Apply(Point3 p) => new(
        this[0, 0] * p.X + this[0, 1] * p.Y + this[0, 2] * p.Z + this[0, 3],
        this[1, 0] * p.X + this[1, 1] * p.Y + this[1, 2] * p.Z + this[1, 3],
        this[2, 0] * p.X + this[2, 1] * p.Y + this[2, 2] * p.Z + this[2, 3]);
}
