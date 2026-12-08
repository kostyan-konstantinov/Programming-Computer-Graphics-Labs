using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace Lab6;

internal enum ViewKind { Perspective, XY, XZ, YZ }

public sealed class Viewport : FrameworkElement
{
    private static readonly Brush Background = Paint(248, 251, 255);
    private static readonly Brush Labels = Paint(72, 93, 116);
    private static readonly Pen GridPen = MakePen(223, 233, 245, 1);
    private static readonly Pen AxisPen = MakePen(127, 150, 178, 1.1);
    private static readonly Pen LetterPen = MakePen(36, 100, 174, 2);
    private static readonly Pen RotationPen = MakePen(79, 126, 179, 1.3, true);
    private static readonly Typeface Font = new("Segoe UI");

    private Point3[] vertices = [];
    private (int A, int B)[] edges = [];
    private Point3 p1, p2;
    private double yaw = 0.53, pitch = 0.32, zoom = 1;
    private Point lastMouse;

    internal ViewKind Kind { get; set; }

    internal void Show(Point3[] points, (int A, int B)[] lines, Point3 axisStart, Point3 axisEnd)
    {
        vertices = points;
        edges = lines;
        p1 = axisStart;
        p2 = axisEnd;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        Rect bounds = new(0, 0, ActualWidth, ActualHeight);
        dc.DrawRectangle(Background, null, bounds);
        if (vertices.Length == 0 || ActualWidth < 50 || ActualHeight < 50)
            return;

        dc.PushClip(new RectangleGeometry(bounds));
        if (Kind == ViewKind.Perspective)
            DrawPerspective(dc);
        else
            DrawOrthographic(dc);
        dc.Pop();
    }

    private void DrawOrthographic(DrawingContext dc)
    {
        (double U, double V) Plane(Point3 p) => Kind switch
        {
            ViewKind.XY => (p.X, p.Y),
            ViewKind.XZ => (p.X, p.Z),
            _ => (p.Y, p.Z)
        };

        double halfU = 90, halfV = 90;
        foreach (Point3 vertex in vertices)
        {
            var (u, v) = Plane(vertex);
            halfU = Math.Max(halfU, Math.Abs(u) * 1.08);
            halfV = Math.Max(halfV, Math.Abs(v) * 1.08);
        }
        double cx = ActualWidth / 2, cy = ActualHeight / 2;
        double scale = Math.Min((cx - 16) / halfU, (cy - 16) / halfV);
        double step = 10;
        while (step * scale < 36)
            step *= 2;

        for (double u = step; u * scale < cx - 10; u += step)
        {
            DrawVertical(u);
            DrawVertical(-u);
        }
        for (double v = step; v * scale < cy - 14; v += step)
        {
            DrawHorizontal(v);
            DrawHorizontal(-v);
        }
        dc.DrawLine(AxisPen, new(0, cy), new(ActualWidth, cy));
        dc.DrawLine(AxisPen, new(cx, 0), new(cx, ActualHeight));
        string horizontal = Kind == ViewKind.YZ ? "Y" : "X";
        string vertical = Kind == ViewKind.XY ? "Y" : "Z";
        Text(dc, horizontal, new(ActualWidth - 16, cy - 17));
        Text(dc, vertical, new(cx + 5, 3));
        Text(dc, "0", new(cx + 4, cy + 2));

        Point Project(Point3 p)
        {
            var (u, v) = Plane(p);
            return new(cx + u * scale, cy - v * scale);
        }
        DrawLetter(dc, Project);
        DrawRotationAxis(dc, Project);

        void DrawVertical(double u)
        {
            double x = cx + u * scale;
            dc.DrawLine(GridPen, new(x, 0), new(x, ActualHeight));
            Text(dc, u.ToString("0"), new(x + 2, cy + 2));
        }

        void DrawHorizontal(double v)
        {
            double y = cy - v * scale;
            dc.DrawLine(GridPen, new(0, y), new(ActualWidth, y));
            Text(dc, v.ToString("0"), new(cx + 4, y - 14));
        }
    }

    private void DrawPerspective(DrawingContext dc)
    {
        // камера смотрит на начало координат и ось Y направлена вверх
        Point3 toward = new(Math.Sin(yaw) * Math.Cos(pitch), Math.Sin(pitch), Math.Cos(yaw) * Math.Cos(pitch));
        Point3 forward = toward * -1;
        Point3 right = forward.Cross(new(0, 1, 0)).Unit();
        Point3 up = right.Cross(forward);
        double axisSize = Math.Max(90, vertices.Max(p => p.Length) * 1.1);
        double distance = Math.Max(Math.Max(300, axisSize * 2.4) * zoom, axisSize * 1.35);
        double focal = Math.Min(ActualWidth, ActualHeight) * 1.5;

        Point Project(Point3 p)
        {
            double depth = distance - toward.Dot(p);
            return new(ActualWidth / 2 + focal * right.Dot(p) / depth,
                       ActualHeight / 2 - focal * up.Dot(p) / depth);
        }

        Point origin = Project(default);
        Axis(new(axisSize, 0, 0), "X");
        Axis(new(0, axisSize, 0), "Y");
        Axis(new(0, 0, axisSize), "Z");
        Text(dc, "0", new(origin.X + 4, origin.Y + 2));
        DrawLetter(dc, Project);

        if (distance - toward.Dot(p1) > 1 && distance - toward.Dot(p2) > 1)
            DrawRotationAxis(dc, Project);

        void Axis(Point3 end, string label)
        {
            Point point = Project(end);
            dc.DrawLine(AxisPen, origin, point);
            Text(dc, label, new(point.X + 4, point.Y - 14));
        }
    }

    private void DrawLetter(DrawingContext dc, Func<Point3, Point> project)
    {
        Point[] points = Array.ConvertAll(vertices, p => project(p));
        foreach (var (a, b) in edges)
            dc.DrawLine(LetterPen, points[a], points[b]);
    }

    private void DrawRotationAxis(DrawingContext dc, Func<Point3, Point> project)
    {
        Point a = project(p1), b = project(p2);
        dc.DrawLine(RotationPen, a, b);
        dc.DrawEllipse(Background, RotationPen, a, 2.5, 2.5);
        dc.DrawEllipse(Background, RotationPen, b, 2.5, 2.5);
        Text(dc, "P₁", new(a.X + 4, a.Y - 15));
        Text(dc, "P₂", new(b.X + 4, b.Y - 15));
    }

    private void Text(DrawingContext dc, string label, Point position)
    {
        FormattedText text = new(label, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
            Font, 11, Labels, VisualTreeHelper.GetDpi(this).PixelsPerDip);
        dc.DrawText(text, position);
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        if (Kind != ViewKind.Perspective)
            return;
        lastMouse = e.GetPosition(this);
        CaptureMouse();
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (!IsMouseCaptured)
            return;
        Point p = e.GetPosition(this);
        yaw -= (p.X - lastMouse.X) * 0.012;
        pitch = Math.Clamp(pitch + (p.Y - lastMouse.Y) * 0.012, -1.5, 1.5);
        lastMouse = p;
        InvalidateVisual();
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        if (IsMouseCaptured)
            ReleaseMouseCapture();
    }

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        if (Kind != ViewKind.Perspective)
            return;
        zoom = Math.Clamp(zoom * Math.Pow(0.9, e.Delta / 120.0), 0.45, 6);
        InvalidateVisual();
        e.Handled = true;
    }

    private static Brush Paint(byte r, byte g, byte b)
    {
        SolidColorBrush brush = new(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    private static Pen MakePen(byte r, byte g, byte b, double width, bool dashed = false)
    {
        Pen pen = new(Paint(r, g, b), width);
        if (dashed)
            pen.DashStyle = DashStyles.Dash;
        pen.Freeze();
        return pen;
    }
}
