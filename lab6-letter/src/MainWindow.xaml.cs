using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Lab6;

public partial class MainWindow : Window
{
    private readonly Point3[] original;
    private readonly (int A, int B)[] edges;
    private readonly Viewport[] views;
    private readonly TextBlock[] cells = new TextBlock[16];
    private bool ready;

    public MainWindow()
    {
        InitializeComponent();
        (original, edges) = Letter.Create();
        PerspectiveView.Kind = ViewKind.Perspective;
        XYView.Kind = ViewKind.XY;
        XZView.Kind = ViewKind.XZ;
        YZView.Kind = ViewKind.YZ;
        views = [PerspectiveView, XYView, XZView, YZView];

        for (int i = 0; i < cells.Length; i++)
        {
            cells[i] = new TextBlock
            {
                FontFamily = new("Consolas"),
                FontSize = 12,
                TextAlignment = TextAlignment.Right,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Padding = new(0, 3, 5, 3)
            };
            MatrixCells.Children.Add(cells[i]);
        }

        ready = true;
        UpdateScene();
    }

    private void SettingsChanged(object sender, TextChangedEventArgs e)
    {
        if (ready)
            UpdateScene();
    }

    private void ResetClick(object sender, RoutedEventArgs e)
    {
        ready = false;
        SX.Text = SY.Text = SZ.Text = "1";
        TX.Text = TY.Text = TZ.Text = Angle.Text = "0";
        P1X.Text = "22";
        P1Y.Text = "-30";
        P1Z.Text = "-24";
        P2X.Text = "-10";
        P2Y.Text = "34";
        P2Z.Text = "32";
        ready = true;
        UpdateScene();
    }

    private void UpdateScene()
    {
        if (!TryPoint(SX, SY, SZ, out Point3 scale) || !TryPoint(TX, TY, TZ, out Point3 shift) ||
            !TryPoint(P1X, P1Y, P1Z, out Point3 p1) || !TryPoint(P2X, P2Y, P2Z, out Point3 p2) ||
            !TryNumber(Angle, out double angle))
        {
            StatusText.Foreground = Brushes.Firebrick;
            StatusText.Text = "Введите числа от −100 000 до 100 000.";
            return;
        }

        if ((p2 - p1).Length < 1e-8)
        {
            StatusText.Foreground = Brushes.Firebrick;
            StatusText.Text = "Точки P₁ и P₂ должны быть разными.";
            return;
        }

        // Для вектора-столбца первым действует правый множитель.
        Matrix4 model = Matrix4.RotateAround(p1, p2, angle) * Matrix4.Translate(shift) * Matrix4.Scale(scale);
        Point3[] points = Array.ConvertAll(original, model.Apply);
        foreach (Viewport view in views)
            view.Show(points, edges, p1, p2);

        for (int i = 0; i < cells.Length; i++)
        {
            double value = model[i / 4, i % 4];
            if (Math.Abs(value) < 0.0005)
                value = 0;
            cells[i].Text = value.ToString(Math.Abs(value) < 1000 ? "0.000" : "0.###E+0");
            cells[i].ToolTip = model[i / 4, i % 4].ToString("G15");
        }
        StatusText.Foreground = Brushes.SlateGray;
        StatusText.Text = "Перспектива  ·  ЛКМ — вращение камеры  ·  Колесо — приближение";
    }

    private static bool TryNumber(TextBox box, out double value) =>
        double.TryParse(box.Text.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value)
        && Math.Abs(value) <= 100_000;

    private static bool TryPoint(TextBox x, TextBox y, TextBox z, out Point3 point)
    {
        bool okX = TryNumber(x, out double vx);
        bool okY = TryNumber(y, out double vy);
        bool okZ = TryNumber(z, out double vz);
        point = new(vx, vy, vz);
        return okX && okY && okZ;
    }
}
