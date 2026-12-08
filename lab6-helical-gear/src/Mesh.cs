namespace LR6;

internal readonly record struct Triangle(int A, int B, int C)
{
    public Triangle Reversed => new(A, C, B);
}

internal readonly record struct Edge(int A, int B)
{
    public static Edge Between(int a, int b) => a < b ? new(a, b) : new(b, a);
}

internal sealed record Shape(int Teeth, int Corners, double Outer, double Inner,
    double Radius, double Height, double Twist, double Taper);

internal sealed class Mesh(Vec4[] vertices, Triangle[] triangles, Shape shape)
{
    public Vec4[] Vertices { get; } = vertices;
    public Triangle[] Triangles { get; } = triangles;
    public Shape Shape { get; } = shape;
    public bool Closed { get; private set; }
    public Edge[] Edges { get; private set; } = [];
    public int Euler => Vertices.Length - Edges.Length + Triangles.Length;

    public static Mesh Create(int seed, int subdivisions)
    {
        Random random = new(seed);
        double Next(double min, double max) => min + random.NextDouble() * (max - min);

        int teeth = random.Next(5, 9), corners = random.Next(3, 7);
        double outer = Next(94, 106), inner = Next(58, 75), radius = Next(18, 30);
        // Пропускаем прежние значения смещения, чтобы параметры глубины и закрутки сохранились для Seed.
        _ = random.NextDouble();
        _ = random.NextDouble();
        Shape shape = new(teeth, corners, outer, inner, radius,
            Next(40, 80), Next(15, 45), Next(0.75, 0.95));

        int outerCount = 2 * teeth;
        int layer = outerCount + corners;
        List<Vec4> vertices = new(2 * layer);
        for (int i = 0; i < outerCount; i++)
        {
            double angle = i * 2 * Math.PI / outerCount;
            double r = i % 2 == 0 ? outer : inner;
            vertices.Add(new(r * Math.Cos(angle), r * Math.Sin(angle), 0, 1));
        }
        for (int i = 0; i < corners; i++)
        {
            double angle = i * 2 * Math.PI / corners;
            vertices.Add(new(radius * Math.Cos(angle), radius * Math.Sin(angle), 0, 1));
        }

        Matrix4 back = Matrix4.Move(new(0, 0, shape.Height)) *
            Matrix4.Rotate(new(0, 0, 1), shape.Twist) *
            Matrix4.Scale(new(shape.Taper, shape.Taper, 1));
        for (int i = 0; i < layer; i++)
            vertices.Add(back.Apply(vertices[i]));

        List<Triangle> triangles = new(4 * layer);
        AddWalls(triangles, 0, outerCount, layer, false);
        AddWalls(triangles, outerCount, corners, layer, true);

        int left = ExtremeX(vertices, 0, outerCount, false);
        int right = ExtremeX(vertices, 0, outerCount, true);
        int holeLeft = ExtremeX(vertices, outerCount, corners, false);
        int holeRight = ExtremeX(vertices, outerCount, corners, true);
        List<Triangle> cap = [];
        // Два моста делят кольцо на многоугольники, к которым можно применить отсечение ушей.
        AddCapPart(left, right, holeRight, holeLeft);
        AddCapPart(right, left, holeLeft, holeRight);
        foreach (Triangle t in cap)
        {
            triangles.Add(t.Reversed);
            triangles.Add(new(t.A + layer, t.B + layer, t.C + layer));
        }

        for (int i = 0; i < subdivisions; i++)
            triangles = Subdivide(vertices, triangles);

        Mesh mesh = new(vertices.ToArray(), triangles.ToArray(), shape);
        mesh.CheckEdges();
        return mesh;

        void AddCapPart(int outerStart, int outerEnd, int holeStart, int holeEnd)
        {
            List<int> polygon = RingPart(outerStart, outerEnd, 0, outerCount, 1);
            polygon.AddRange(RingPart(holeStart, holeEnd, outerCount, corners, -1));
            ClipEars(vertices, polygon, cap);
        }
    }

    private static void AddWalls(List<Triangle> triangles, int start, int count, int layer, bool inner)
    {
        for (int i = 0; i < count; i++)
        {
            int a = start + i, b = start + (i + 1) % count;
            Triangle first = new(a, b, a + layer);
            Triangle second = new(b, b + layer, a + layer);
            triangles.Add(inner ? first.Reversed : first);
            triangles.Add(inner ? second.Reversed : second);
        }
    }

    private static int ExtremeX(List<Vec4> vertices, int start, int count, bool maximum)
    {
        int result = start;
        for (int i = start + 1; i < start + count; i++)
            if (maximum ? vertices[i].X > vertices[result].X : vertices[i].X < vertices[result].X)
                result = i;
        return result;
    }

    private static List<int> RingPart(int first, int last, int start, int count, int step)
    {
        List<int> path = [first];
        while (path[^1] != last)
            path.Add(start + (path[^1] - start + step + count) % count);
        return path;
    }

    private static double Side(Vec4 a, Vec4 b, Vec4 p) =>
        (b.X - a.X) * (p.Y - a.Y) - (b.Y - a.Y) * (p.X - a.X);

    private static void ClipEars(List<Vec4> vertices, List<int> polygon, List<Triangle> result)
    {
        const double epsilon = 1e-9;
        while (polygon.Count > 3)
        {
            bool clipped = false;
            for (int i = 0; i < polygon.Count; i++)
            {
                int a = polygon[(i + polygon.Count - 1) % polygon.Count];
                int b = polygon[i];
                int c = polygon[(i + 1) % polygon.Count];
                Vec4 va = vertices[a], vb = vertices[b], vc = vertices[c];
                if (Side(va, vb, vc) <= epsilon)
                    continue;
                bool containsVertex = false;
                foreach (int j in polygon)
                {
                    if (j == a || j == b || j == c)
                        continue;
                    Vec4 p = vertices[j];
                    if (Side(va, vb, p) >= -epsilon && Side(vb, vc, p) >= -epsilon &&
                        Side(vc, va, p) >= -epsilon)
                    {
                        containsVertex = true;
                        break;
                    }
                }
                if (containsVertex)
                    continue;

                result.Add(new(a, b, c));
                polygon.RemoveAt(i);
                clipped = true;
                break;
            }
            if (!clipped)
                throw new InvalidOperationException("Не удалось триангулировать крышку.");
        }
        result.Add(new(polygon[0], polygon[1], polygon[2]));
    }

    private static List<Triangle> Subdivide(List<Vec4> vertices, List<Triangle> triangles)
    {
        Dictionary<Edge, int> midpoints = new();
        List<Triangle> result = new(triangles.Count * 4);
        foreach (Triangle t in triangles)
        {
            int ab = Midpoint(t.A, t.B), bc = Midpoint(t.B, t.C), ca = Midpoint(t.C, t.A);
            result.Add(new(t.A, ab, ca));
            result.Add(new(ab, t.B, bc));
            result.Add(new(ca, bc, t.C));
            result.Add(new(ab, bc, ca));
        }
        return result;

        int Midpoint(int a, int b)
        {
            Edge edge = Edge.Between(a, b);
            if (midpoints.TryGetValue(edge, out int index))
                return index;
            index = vertices.Count;
            vertices.Add(Vec4.Lerp(vertices[a], vertices[b], 0.5));
            midpoints.Add(edge, index);
            return index;
        }
    }

    private void CheckEdges()
    {
        Dictionary<Edge, (int Count, int Direction)> incidences = new();
        foreach (Triangle t in Triangles)
        {
            Add(t.A, t.B);
            Add(t.B, t.C);
            Add(t.C, t.A);
        }
        Edges = incidences.Keys.ToArray();
        Closed = incidences.Values.All(edge => edge.Count == 2 && edge.Direction == 0);

        void Add(int a, int b)
        {
            Edge edge = Edge.Between(a, b);
            var (count, direction) = incidences.GetValueOrDefault(edge);
            incidences[edge] = (count + 1, direction + (a < b ? 1 : -1));
        }
    }
}
