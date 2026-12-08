using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace LR6;

public sealed class Viewport : FrameworkElement
{
    private static readonly Brush Background = Paint(248, 251, 255);
    private static readonly Brush Labels = Paint(72, 93, 116);
    private static readonly Pen GridLine = PenFor(223, 233, 245, 1);
    private static readonly Pen AxisLine = PenFor(116, 143, 173, 1);
    private static readonly Pen RotationLine = PenFor(26, 89, 173, 1.6, new DashStyle([3.5, 3.1], 0));
    private static readonly Pen RotationOutline = PenFor(255, 255, 255, 3.4, new DashStyle([1.65, 1.46], 0));
    private static readonly Typeface Font = new("Segoe UI");
    private Scene? scene;
    private bool showEdges;
    private Rasterizer? raster;
    private WriteableBitmap? bitmap;
    private Point lastMouse;
    private double azimuth = -0.86, elevation = 1.17, zoom = 2.65;

    internal ViewKind Kind { get; set; }

    internal void Show(Scene value, bool edges)
    {
        scene = value;
        showEdges = edges;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        Rect bounds = new(0, 0, ActualWidth, ActualHeight);
        dc.DrawRectangle(Background, null, bounds);
        if (scene is null || ActualWidth < 32 || ActualHeight < 32)
            return;

        int width = (int)Math.Ceiling(ActualWidth), height = (int)Math.Ceiling(ActualHeight);
        if (raster?.Width != width || raster?.Height != height || bitmap is null)
        {
            raster = new(width, height);
            bitmap = new(width, height, 96, 96, PixelFormats.Bgra32, null);
        }

        CameraView camera = CameraView.Create(scene, Kind, (double)width / height, azimuth, elevation, zoom);
        dc.PushClip(new RectangleGeometry(bounds));
        if (Kind != ViewKind.Perspective)
            DrawGrid(dc, camera);
        raster.Render(scene, camera, showEdges);
        bitmap.WritePixels(new Int32Rect(0, 0, width, height), raster.Pixels, width * 4, 0);
        dc.DrawImage(bitmap, new Rect(0, 0, width, height));
        if (Kind == ViewKind.Perspective)
            DrawWorldAxes(dc, scene, camera, width, height);
        DrawRotationAxis(dc, scene, camera, width, height);
        if (Kind == ViewKind.Perspective)
            DrawPerspectiveAxes(dc, camera);
        dc.Pop();
    }

    private static readonly Pen XAxisPen = PenFor(206, 61, 58, 2);
    private static readonly Pen YAxisPen = PenFor(38, 139, 77, 2);
    private static readonly Pen ZAxisPen = PenFor(45, 99, 197, 2);

    private void DrawPerspectiveAxes(DrawingContext dc, CameraView camera)
    {
        Vec3 forward = camera.TowardCamera * -1;
        Vec3 right = forward.Cross(new(0, 0, 1)).Normalized();
        Vec3 up = right.Cross(forward);
        const double length = 30;
        Point origin = new(45, ActualHeight - 45);

        DrawAxis(new(1, 0, 0), XAxisPen, "X", 4, 2);
        DrawAxis(new(0, 1, 0), YAxisPen, "Y", 4, -15);
        DrawAxis(new(0, 0, 1), ZAxisPen, "Z", -13, -15);

        void DrawAxis(Vec3 axis, Pen pen, string label, double dx, double dy)
        {
            Point end = new(origin.X + right.Dot(axis) * length,
                            origin.Y - up.Dot(axis) * length);
            dc.DrawLine(pen, origin, end);
            dc.DrawEllipse(pen.Brush, null, end, 2, 2);
            Text(dc, label, end.X + dx, end.Y + dy, true);
        }
    }

    private void DrawWorldAxes(DrawingContext dc, Scene current, CameraView camera, int width, int height)
    {
        double length = Math.Max(110, current.Radius * 1.4);
        Vec4 origin = camera.ViewProjection.Apply(new(0, 0, 0, 1));

        DrawAxis(new(length, 0, 0), "X");
        DrawAxis(new(0, length, 0), "Y");
        DrawAxis(new(0, 0, length), "Z");

        void DrawAxis(Vec3 end, string label)
        {
            Vec4 a = origin;
            Vec4 b = camera.ViewProjection.Apply(new(end));
            if (!Rasterizer.ClipLine(ref a, ref b) || a.W <= 0 || b.W <= 0)
                return;

            ScreenPoint start = ScreenPoint.FromClip(a, width, height);
            ScreenPoint finish = ScreenPoint.FromClip(b, width, height);
            dc.DrawLine(AxisLine, new(start.X, start.Y), new(finish.X, finish.Y));

            double x = Math.Clamp(finish.X + 4, 3, width - 17);
            double y = Math.Clamp(finish.Y - 15, 2, height - 16);
            Text(dc, label, x, y, true);
        }
    }

    private void DrawGrid(DrawingContext dc, CameraView view)
    {
        string horizontal = Kind == ViewKind.YZ ? "Y" : "X";
        string vertical = Kind == ViewKind.XY ? "Y" : "Z";
        double unitsPerPixel = Math.Max(view.HalfWidth * 2 / ActualWidth, view.HalfHeight * 2 / ActualHeight);
        double raw = unitsPerPixel * 62;
        double magnitude = Math.Pow(10, Math.Floor(Math.Log10(raw)));
        double unit = raw / magnitude;
        double step = magnitude * (unit < 1.5 ? 1 : unit < 3.5 ? 2 : unit < 7.5 ? 5 : 10);

        double X(double u) => (u - view.MidU + view.HalfWidth) / (2 * view.HalfWidth) * ActualWidth;
        double Y(double v) => (view.MidV + view.HalfHeight - v) / (2 * view.HalfHeight) * ActualHeight;
        double axisX = X(0), axisY = Y(0);
        for (int i = (int)Math.Ceiling((view.MidU - view.HalfWidth) / step);
            i * step <= view.MidU + view.HalfWidth; i++)
        {
            double x = X(i * step);
            dc.DrawLine(i == 0 ? AxisLine : GridLine, new(x, 0), new(x, ActualHeight));
            if (i != 0 && x > 4 && x < ActualWidth - 30)
                Text(dc, (i * step).ToString("0.##"), x + 3, Math.Clamp(axisY + 3, 4, ActualHeight - 16));
        }
        for (int i = (int)Math.Ceiling((view.MidV - view.HalfHeight) / step);
            i * step <= view.MidV + view.HalfHeight; i++)
        {
            double y = Y(i * step);
            dc.DrawLine(i == 0 ? AxisLine : GridLine, new(0, y), new(ActualWidth, y));
            if (i != 0 && y > 17 && y < ActualHeight - 12)
                Text(dc, (i * step).ToString("0.##"), Math.Clamp(axisX + 4, 4, ActualWidth - 31), y - 13);
        }
        Text(dc, "0", axisX + 4, axisY + 3);
        Text(dc, horizontal, ActualWidth - 15, Math.Clamp(axisY - 16, 2, ActualHeight - 16));
        Text(dc, vertical, Math.Clamp(axisX + 5, 4, ActualWidth - 15), 4);
    }

    private void DrawRotationAxis(DrawingContext dc, Scene current, CameraView camera, int width, int height)
    {
        Vec3 direction = (current.AxisEnd - current.AxisStart).Normalized();
        double reach = current.Radius * 3;
        Vec4 a = camera.ViewProjection.Apply(new(current.AxisStart - direction * reach));
        Vec4 b = camera.ViewProjection.Apply(new(current.AxisEnd + direction * reach));
        if (!Rasterizer.ClipLine(ref a, ref b))
            return;
        Point start = Project(a), end = Project(b);
        dc.DrawLine(RotationOutline, start, end);
        dc.DrawLine(RotationLine, start, end);
        Mark(current.AxisStart, "P₁");
        Mark(current.AxisEnd, "P₂");

        Point Project(Vec4 p)
        {
            ScreenPoint screen = ScreenPoint.FromClip(p, width, height);
            return new(screen.X, screen.Y);
        }

        void Mark(Vec3 point, string label)
        {
            Vec4 clip = camera.ViewProjection.Apply(new(point));
            if (Rasterizer.Code(clip) != 0)
                return;
            Point screen = Project(clip);
            dc.DrawEllipse(Brushes.White, AxisLine, screen, 3, 3);
            Text(dc, label, screen.X + 6, screen.Y - 15, true);
        }
    }

    private void Text(DrawingContext dc, string value, double x, double y, bool withBackground = false)
    {
        FormattedText text = new(value, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Font,
            11, Labels, VisualTreeHelper.GetDpi(this).PixelsPerDip);
        if (withBackground)
            dc.DrawRoundedRectangle(Background, null, new Rect(x - 2, y, text.Width + 4, text.Height), 2, 2);
        dc.DrawText(text, new Point(x, y));
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        if (Kind != ViewKind.Perspective)
            return;
        lastMouse = e.GetPosition(this);
        CaptureMouse();
        Cursor = Cursors.Hand;
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (!IsMouseCaptured)
            return;
        Point p = e.GetPosition(this);
        azimuth -= (p.X - lastMouse.X) * 0.012;
        elevation = Math.Clamp(elevation + (p.Y - lastMouse.Y) * 0.012, -1.52, 1.52);
        lastMouse = p;
        InvalidateVisual();
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        if (IsMouseCaptured)
            ReleaseMouseCapture();
    }

    protected override void OnLostMouseCapture(MouseEventArgs e) => Cursor = Cursors.SizeAll;

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        if (Kind != ViewKind.Perspective)
            return;
        zoom = Math.Clamp(zoom * Math.Pow(0.88, e.Delta / 120.0), 1.08, 12);
        InvalidateVisual();
        e.Handled = true;
    }

    private static Brush Paint(byte r, byte g, byte b)
    {
        SolidColorBrush brush = new(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    private static Pen PenFor(byte r, byte g, byte b, double width, DashStyle? dash = null)
    {
        Pen pen = new(Paint(r, g, b), width);
        if (dash is not null)
            pen.DashStyle = dash;
        pen.Freeze();
        return pen;
    }
}
