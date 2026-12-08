namespace Lab6;

internal static class Letter
{
    public static (Point3[] Vertices, (int A, int B)[] Edges) Create()
    {
        (double X, double Y)[] outline =
        [
            (-58, 70), (-33, 70), (5, 13), (37, 70), (63, 70),
            (5, -30), (-10, -52), (-24, -62), (-51, -62),
            (-51, -41), (-32, -41), (-19, -34), (-4, -13)
        ];
        const double halfDepth = 17;
        int count = outline.Length;
        Point3[] vertices = new Point3[2 * count];
        (int A, int B)[] edges = new (int, int)[3 * count];

        for (int i = 0; i < count; i++)
        {
            var (x, y) = outline[i];
            vertices[i] = new(x, y, halfDepth);
            vertices[i + count] = new(x, y, -halfDepth);

            int next = (i + 1) % count;
            edges[3 * i]     = (i, next);               
            edges[3 * i + 1] = (i + count, next + count);
            edges[3 * i + 2] = (i, i + count);
        }

        return (vertices, edges);
    }
}
