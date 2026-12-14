using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace LR6;

public partial class MainWindow : Window
{
    private readonly TextBlock[] matrixLabels = new TextBlock[16];
    private readonly Viewport[] views;
    private Mesh? mesh;
    private bool ready;
    private int seed = 42;

    private Settings settings = new(Matrix4.Identity, false, new(25, -25, -25), new(40, 35, 95), new(180, -210, 290));

    private sealed record Settings(Matrix4 Model, bool Mirrored, Vec3 P1, Vec3 P2, Vec3 Light);

    public MainWindow()
    {
        InitializeComponent();
        PerspectiveView.Kind = ViewKind.Perspective;
        FrontView.Kind = ViewKind.XY;
        TopView.Kind = ViewKind.XZ;
        SideView.Kind = ViewKind.YZ;
        views = [PerspectiveView, FrontView, TopView, SideView];
        for (int i = 0; i < matrixLabels.Length; i++)
        {
            TextBlock cell = new()
            {
                FontFamily = new("Consolas"), FontSize = 12, TextAlignment = TextAlignment.Right,
                Padding = new Thickness(2, 3, 5, 3), TextTrimming = TextTrimming.CharacterEllipsis
            };
            MatrixCells.Children.Add(cell);
            matrixLabels[i] = cell;
        }
        ready = true;
        Generate();
    }

    private void GenerateClick(object sender, RoutedEventArgs e) => Generate();

    private void SeedKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter)
            return;
        Generate();
        e.Handled = true;
    }

    private void Generate()
    {
        if (!int.TryParse(SeedInput.Text, out int nextSeed))
        {
            Error("Seed должен быть целым числом от −2 147 483 648 до 2 147 483 647.");
            SeedInput.Focus();
            return;
        }
        seed = nextSeed;
        MakeMesh();
    }

    private void DetailChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ready)
            MakeMesh();
    }

    private void MakeMesh()
    {
        mesh = Mesh.Create(seed, Detail.SelectedIndex);
        Shape p = mesh.Shape;
        ShapeText.Text = $"Seed {seed}    ·    зубьев {p.Teeth}    ·    углов отверстия {p.Corners}\n" +
            $"Rout {p.Outer:0.0}    Rin {p.Inner:0.0}    rhole {p.Radius:0.0}\n" +
            $"H {p.Height:0.0}    Закрутка {p.Twist:0.0}°    Конусность {p.Taper:0.000}";
        VertexCount.Text = mesh.Vertices.Length.ToString("N0");
        EdgeCount.Text = mesh.Edges.Length.ToString("N0");
        FaceCount.Text = mesh.Triangles.Length.ToString("N0");
        EulerCount.Text = mesh.Euler.ToString();
        bool valid = mesh.Closed && mesh.Euler == 0;
        TopologyText.Text = valid ? "Замкнутая сетка · проверка пройдена" : "Проверка сетки не пройдена";
        TopologyText.Foreground = valid ? Brushes.DarkGreen : Brushes.Firebrick;
        UpdateScene();
    }

    private void EdgesChanged(object sender, RoutedEventArgs e) => UpdateScene();

    private void SettingsChanged(object sender, TextChangedEventArgs e)
    {
        if (ready)
            UpdateScene();
    }

    private void ResetClick(object sender, RoutedEventArgs e)
    {
        ready = false;
        TX.Text = TY.Text = TZ.Text = RX.Text = RY.Text = RZ.Text = AxisAngle.Text = "0";
        SX.Text = SY.Text = SZ.Text = "1";
        ready = true;
        settings = settings with { Model = Matrix4.Identity, Mirrored = false };
        UpdateScene();
    }

    private string? ReadSettings()
    {
        if (!Read(TX, TY, TZ, out Vec3 t) || !Read(SX, SY, SZ, out Vec3 s) ||
            !Read(RX, RY, RZ, out Vec3 r) || !Read(A1X, A1Y, A1Z, out Vec3 p1) ||
            !Read(A2X, A2Y, A2Z, out Vec3 p2) || !Read(AxisAngle, out double angle) ||
            !Read(LX, LY, LZ, out Vec3 light))
            return "Введите числа от −1 000 000 до 1 000 000.";
        if (Math.Min(Math.Abs(s.X), Math.Min(Math.Abs(s.Y), Math.Abs(s.Z))) < 0.001 ||
            Math.Max(Math.Abs(s.X), Math.Max(Math.Abs(s.Y), Math.Abs(s.Z))) > 1000)
            return "Модуль масштаба по каждой оси должен быть от 0,001 до 1000.";
        if ((p2 - p1).Length < 1e-8)
            return "Для оси P₁P₂ укажите две разные точки.";

        Matrix4 rotation = Matrix4.Rotate(new(0, 0, 1), r.Z % 360) *
            Matrix4.Rotate(new(0, 1, 0), r.Y % 360) *
            Matrix4.Rotate(new(1, 0, 0), r.X % 360);
        Matrix4 model = Matrix4.RotateAround(p1, p2, angle % 360) *
            Matrix4.Move(t) * rotation * Matrix4.Scale(s);
        settings = new(model, (s.X < 0) ^ (s.Y < 0) ^ (s.Z < 0), p1, p2, light);
        return null;
    }

    private void UpdateScene()
    {
        if (mesh is null)
            return;
        string? error = ReadSettings();
        var (model, mirrored, p1, p2, light) = settings;
        Scene scene = new(mesh, model, mirrored, p1, p2, light);
        foreach (Viewport view in views)
            view.Show(scene, MeshEdges.IsChecked == true);

        for (int i = 0; i < matrixLabels.Length; i++)
        {
            double value = model[i / 4, i % 4];
            matrixLabels[i].Text = Math.Abs(value) >= 10000 ? value.ToString("0.##E+0") :
                (Math.Abs(value) < 0.0005 ? 0 : value).ToString("0.000");
            matrixLabels[i].ToolTip = value.ToString("G15");
        }

        Vec3 c = scene.Mean;
        CenterText.Text = $"({c.X:N2}; {c.Y:N2}; {c.Z:N2})";
        AreaText.Text = $"{scene.Area:N2} ед.²";
        if (error is not null)
        {
            Error(error);
            return;
        }
        StatusText.Foreground = Brushes.SlateGray;
        StatusText.Text = "Перспектива   ·   ЛКМ — вращение камеры   ·   Колесо — приближение";
    }

    private void Error(string message)
    {
        StatusText.Foreground = Brushes.Firebrick;
        StatusText.Text = message;
    }

    private static bool Read(TextBox input, out double value) =>
        double.TryParse(input.Text.Trim().Replace(',', '.'), NumberStyles.Float,
            CultureInfo.InvariantCulture, out value) && Math.Abs(value) <= 1_000_000;

    private static bool Read(TextBox x, TextBox y, TextBox z, out Vec3 value)
    {
        bool validX = Read(x, out double vx);
        bool validY = Read(y, out double vy);
        bool validZ = Read(z, out double vz);
        value = new(vx, vy, vz);
        return validX && validY && validZ;
    }
}
