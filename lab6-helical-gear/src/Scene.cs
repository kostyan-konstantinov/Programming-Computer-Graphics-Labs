namespace LR6;

internal enum ViewKind { Perspective, XY, XZ, YZ }

internal sealed class Scene
{
    public Mesh Mesh { get; }
    public Vec3[] Vertices { get; }
    public bool Mirrored { get; }
    public Vec3 AxisStart { get; }
    public Vec3 AxisEnd { get; }
    public Vec3 Light { get; }
    public Vec3 Center { get; }
    public double Radius { get; }
    public Vec3 Minimum { get; }
    public Vec3 Maximum { get; }
    public Vec3 Mean { get; }
    public double Area { get; }

    public Scene(Mesh mesh, Matrix4 model, bool mirrored, Vec3 axisStart, Vec3 axisEnd, Vec3 light)
    {
        Mesh = mesh;
        Mirrored = mirrored;
        AxisStart = axisStart;
        AxisEnd = axisEnd;
        Light = light;

        Vertices = new Vec3[mesh.Vertices.Length];
        Vec3 min = model.Apply(mesh.Vertices[0]).Xyz, max = min, sum = default;
        for (int i = 0; i < Vertices.Length; i++)
        {
            Vec3 p = model.Apply(mesh.Vertices[i]).Xyz;
            Vertices[i] = p;
            min = new(Math.Min(min.X, p.X), Math.Min(min.Y, p.Y), Math.Min(min.Z, p.Z));
            max = new(Math.Max(max.X, p.X), Math.Max(max.Y, p.Y), Math.Max(max.Z, p.Z));
            sum += p;
        }
        Minimum = min;
        Maximum = max;
        Center = (min + max) * 0.5;
        Radius = Math.Max(1, (max - min).Length * 0.5);
        Mean = sum * (1.0 / Vertices.Length);
        foreach (Triangle t in mesh.Triangles)
            Area += (Vertices[t.B] - Vertices[t.A]).Cross(Vertices[t.C] - Vertices[t.A]).Length * 0.5;
    }
}

internal sealed record CameraView(Matrix4 ViewProjection, Vec3 Eye, Vec3 TowardCamera, bool Perspective,
    double MidU, double MidV, double HalfWidth, double HalfHeight)
{
    public static CameraView Create(Scene scene, ViewKind kind, double aspect,
        double azimuth, double elevation, double zoom)
    {
        if (kind == ViewKind.Perspective)
        {
            Vec3 direction = new(Math.Cos(elevation) * Math.Cos(azimuth),
                Math.Cos(elevation) * Math.Sin(azimuth), Math.Sin(elevation));
            Vec3 eye = scene.Center + direction * (scene.Radius * zoom);
            Matrix4 view = Matrix4.LookAt(eye, scene.Center, new(0, 0, 1));
            Matrix4 projection = Matrix4.Perspective(42, aspect, scene.Radius * 0.035, scene.Radius * 20);
            return new(projection * view, eye, direction, true, 0, 0, 0, 0);
        }

        (Vec3 Right, Vec3 Up, Vec3 Toward) axes = kind switch
        {
            ViewKind.XY => (new(1, 0, 0), new(0, 1, 0), new(0, 0, -1)),
            ViewKind.XZ => (new(1, 0, 0), new(0, 0, 1), new(0, -1, 0)),
            _ => (new(0, 1, 0), new(0, 0, 1), new(1, 0, 0))
        };
        var (right, up, toward) = axes;
        double minU = Math.Min(0, scene.Minimum.Dot(right)), maxU = Math.Max(0, scene.Maximum.Dot(right));
        double minV = Math.Min(0, scene.Minimum.Dot(up)), maxV = Math.Max(0, scene.Maximum.Dot(up));
        double midU = (minU + maxU) * 0.5, midV = (minV + maxV) * 0.5;
        double halfHeight = Math.Max(1, Math.Max((maxV - minV) / 2, (maxU - minU) / (2 * aspect))) * 1.2;
        double halfWidth = halfHeight * aspect;
        Vec3 position = right * midU + up * midV + toward * (scene.Center.Dot(toward) + scene.Radius * 2);
        Matrix4 orthographicView = new(
            right.X, right.Y, right.Z, -right.Dot(position),
            up.X, up.Y, up.Z, -up.Dot(position),
            toward.X, toward.Y, toward.Z, -toward.Dot(position),
            0, 0, 0, 1);
        Matrix4 projectionOrtho = Matrix4.Orthographic(halfWidth, halfHeight, 0, scene.Radius * 4);
        return new(projectionOrtho * orthographicView, position, toward, false, midU, midV, halfWidth, halfHeight);
    }
}
