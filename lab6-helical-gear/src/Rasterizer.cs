namespace LR6;

internal readonly record struct ScreenPoint(double X, double Y, double Depth)
{
    public static ScreenPoint FromClip(Vec4 p, int width, int height)
    {
        double inverseW = 1 / p.W;
        return new((p.X * inverseW + 1) * width * 0.5,
            (1 - p.Y * inverseW) * height * 0.5, p.Z * inverseW);
    }
}

internal sealed class Rasterizer(int width, int height)
{
    public int Width { get; } = width;
    public int Height { get; } = height;
    public int[] Pixels { get; } = new int[width * height];
    private readonly float[] depth = new float[width * height];
    private Vec4[] clipVertices = [];
    private int[] codes = [];

    public void Render(Scene scene, CameraView camera, bool showEdges = false)
    {
        Array.Clear(Pixels);
        Array.Fill(depth, float.PositiveInfinity);
        if (clipVertices.Length != scene.Vertices.Length)
        {
            clipVertices = new Vec4[scene.Vertices.Length];
            codes = new int[clipVertices.Length];
        }
        for (int i = 0; i < clipVertices.Length; i++)
        {
            Vec4 p = camera.ViewProjection.Apply(new(scene.Vertices[i]));
            clipVertices[i] = p;
            codes[i] = Code(p);
        }

        Span<Vec4> polygon = stackalloc Vec4[10];
        Span<Vec4> buffer = stackalloc Vec4[10];
        foreach (Triangle triangle in scene.Mesh.Triangles)
        {
            int a = triangle.A, b = triangle.B, c = triangle.C;
            if ((codes[a] & codes[b] & codes[c]) != 0)
                continue;

            Vec3 p = scene.Vertices[a], q = scene.Vertices[b], r = scene.Vertices[c];
            Vec3 normal = (q - p).Cross(r - p);
            if (scene.Mirrored)
                normal *= -1;
            Vec3 center = (p + q + r) * (1.0 / 3);
            Vec3 toward = camera.Perspective ? camera.Eye - center : camera.TowardCamera;
            if (normal.Dot(toward) <= 0)
                continue;

            Vec3 light = scene.Light - center;
            double lightLength = light.Length;
            double diffuse = lightLength > 0 ? Math.Clamp(normal.Normalized().Dot(light) / lightLength, 0, 1) : 0;
            double brightness = 0.34 + 0.66 * diffuse;
            // Базовый цвет детали в BGRA, яркость постоянна для всего треугольника.
            int color = unchecked((int)0xFF000000) |
                ((int)(99 * brightness) << 16) | ((int)(200 * brightness) << 8) | (int)(132 * brightness);

            TriangleOutline? outline = null;
            if (showEdges)
            {
                ScreenPoint pa = ScreenPoint.FromClip(clipVertices[a], Width, Height);
                ScreenPoint pb = ScreenPoint.FromClip(clipVertices[b], Width, Height);
                ScreenPoint pc = ScreenPoint.FromClip(clipVertices[c], Width, Height);
                outline = new(EdgeBand.Between(pa, pb), EdgeBand.Between(pb, pc), EdgeBand.Between(pc, pa));
            }

            polygon[0] = clipVertices[a];
            polygon[1] = clipVertices[b];
            polygon[2] = clipVertices[c];
            int count = 3;
            int code = codes[a] | codes[b] | codes[c];
            for (int plane = 0; plane < 6 && count > 0; plane++)
            {
                if ((code & (1 << plane)) == 0)
                    continue;
                count = ClipPolygon(polygon[..count], buffer, plane);
                buffer[..count].CopyTo(polygon);
            }

            for (int i = 1; i + 1 < count; i++)
                Fill(ScreenPoint.FromClip(polygon[0], Width, Height),
                    ScreenPoint.FromClip(polygon[i], Width, Height),
                    ScreenPoint.FromClip(polygon[i + 1], Width, Height), color, outline);
        }
    }

    private void Fill(ScreenPoint a, ScreenPoint b, ScreenPoint c, int color, TriangleOutline? outline)
    {
        double area = Side(a, b, c.X, c.Y);
        if (Math.Abs(area) < 1e-9)
            return;
        if (area < 0)
        {
            (b, c) = (c, b);
            area = -area;
        }

        int left = Math.Max(0, (int)Math.Ceiling(Math.Min(a.X, Math.Min(b.X, c.X)) - 0.5));
        int right = Math.Min(Width - 1, (int)Math.Floor(Math.Max(a.X, Math.Max(b.X, c.X)) - 0.5));
        int top = Math.Max(0, (int)Math.Ceiling(Math.Min(a.Y, Math.Min(b.Y, c.Y)) - 0.5));
        int bottom = Math.Min(Height - 1, (int)Math.Floor(Math.Max(a.Y, Math.Max(b.Y, c.Y)) - 0.5));
        double dxA = b.Y - c.Y, dxB = c.Y - a.Y, dxC = a.Y - b.Y;
        double az = a.Depth / area, bz = b.Depth / area, cz = c.Depth / area;
        for (int y = top; y <= bottom; y++)
        {
            double wa = Side(b, c, left + 0.5, y + 0.5);
            double wb = Side(c, a, left + 0.5, y + 0.5);
            double wc = Side(a, b, left + 0.5, y + 0.5);
            int index = y * Width + left;
            for (int x = left; x <= right; x++, index++)
            {
                if (wa >= -1e-8 && wb >= -1e-8 && wc >= -1e-8)
                {
                    float z = (float)(wa * az + wb * bz + wc * cz);
                    if (z < depth[index])
                    {
                        depth[index] = z;
                        Pixels[index] = outline.HasValue && outline.Value.Touches(x + 0.5, y + 0.5)
                            ? unchecked((int)0xFFFFDD72) : color;
                    }
                }
                wa += dxA;
                wb += dxB;
                wc += dxC;
            }
        }
    }

    private readonly record struct TriangleOutline(EdgeBand AB, EdgeBand BC, EdgeBand CA)
    {
        public bool Touches(double x, double y) => AB.Touches(x, y) || BC.Touches(x, y) || CA.Touches(x, y);
    }

    private readonly record struct EdgeBand(double X, double Y, double C, double Limit)
    {
        public static EdgeBand Between(ScreenPoint a, ScreenPoint b)
        {
            double x = a.Y - b.Y, y = b.X - a.X;
            return new(x, y, -x * a.X - y * a.Y, 0.8 * Math.Sqrt(x * x + y * y));
        }

        public bool Touches(double x, double y) => Math.Abs(X * x + Y * y + C) < Limit;
    }

    private static double Side(ScreenPoint a, ScreenPoint b, double x, double y) =>
        (b.X - a.X) * (y - a.Y) - (b.Y - a.Y) * (x - a.X);

    private static double DistanceToPlane(Vec4 p, int plane) => plane switch
    {
        0 => p.W + p.X,
        1 => p.W - p.X,
        2 => p.W + p.Y,
        3 => p.W - p.Y,
        4 => p.W + p.Z,
        _ => p.W - p.Z
    };

    internal static int Code(Vec4 p)
    {
        int result = 0;
        for (int plane = 0; plane < 6; plane++)
            if (DistanceToPlane(p, plane) < 0)
                result |= 1 << plane;
        return result;
    }

    internal static bool ClipLine(ref Vec4 a, ref Vec4 b)
    {
        for (int plane = 0; plane < 6; plane++)
        {
            double da = DistanceToPlane(a, plane), db = DistanceToPlane(b, plane);
            if (da < 0 && db < 0)
                return false;
            if ((da < 0) == (db < 0))
                continue;
            Vec4 intersection = Vec4.Lerp(a, b, da / (da - db));
            if (da < 0)
                a = intersection;
            else
                b = intersection;
        }
        return true;
    }

    private static int ClipPolygon(ReadOnlySpan<Vec4> polygon, Span<Vec4> result, int plane)
    {
        int count = 0;
        Vec4 previous = polygon[^1];
        double previousDistance = DistanceToPlane(previous, plane);
        foreach (Vec4 current in polygon)
        {
            double distance = DistanceToPlane(current, plane);
            if ((previousDistance < 0) != (distance < 0))
                result[count++] = Vec4.Lerp(previous, current, previousDistance / (previousDistance - distance));
            if (distance >= 0)
                result[count++] = current;
            previous = current;
            previousDistance = distance;
        }
        return count;
    }
}
