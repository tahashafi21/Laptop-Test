using System.Drawing;
using System.Drawing.Drawing2D;

namespace LaptopInspector;

public sealed class TelemetryChart : Control
{
    private readonly Queue<double> _cpu = new();
    private readonly Queue<double> _ram = new();
    private const int Capacity = 90;

    public TelemetryChart()
    {
        DoubleBuffered = true;
        BackColor = Color.FromArgb(25, 34, 47);
        ForeColor = Color.White;
        MinimumSize = new Size(280, 150);
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
    }

    public void AddSample(double? cpu, double? ram)
    {
        _cpu.Enqueue(Math.Clamp(cpu ?? 0, 0, 100));
        _ram.Enqueue(Math.Clamp(ram ?? 0, 0, 100));
        while (_cpu.Count > Capacity) _cpu.Dequeue();
        while (_ram.Count > Capacity) _ram.Dequeue();
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var graphics = e.Graphics;
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.Clear(BackColor);
        var area = new Rectangle(48, 24, Math.Max(20, Width - 68), Math.Max(30, Height - 58));

        using var gridPen = new Pen(Color.FromArgb(55, 70, 90), 1);
        using var textBrush = new SolidBrush(Color.FromArgb(157, 172, 190));
        using var cpuPen = new Pen(Color.FromArgb(91, 211, 178), 2.2f);
        using var ramPen = new Pen(Color.FromArgb(112, 160, 255), 2.2f);
        using var font = new Font("Segoe UI", 8.5f);

        for (int i = 0; i <= 4; i++)
        {
            int y = area.Top + area.Height * i / 4;
            graphics.DrawLine(gridPen, area.Left, y, area.Right, y);
            graphics.DrawString((100 - i * 25).ToString(), font, textBrush, 8, y - 8);
        }
        graphics.DrawString("CPU", font, cpuPen.Brush, area.Left, Height - 26);
        graphics.DrawString("RAM", font, ramPen.Brush, area.Left + 52, Height - 26);
        if (_cpu.Count < 2) { graphics.DrawString("Collecting live samples…", font, textBrush, area.Left + 10, area.Top + 12); return; }

        DrawSeries(graphics, _cpu.ToArray(), area, cpuPen);
        DrawSeries(graphics, _ram.ToArray(), area, ramPen);
    }

    private static void DrawSeries(Graphics graphics, double[] values, Rectangle area, Pen pen)
    {
        if (values.Length < 2) return;
        var points = new PointF[values.Length];
        for (int i = 0; i < values.Length; i++)
        {
            float x = area.Left + (float)i / (values.Length - 1) * area.Width;
            float y = area.Bottom - (float)Math.Clamp(values[i], 0, 100) / 100f * area.Height;
            points[i] = new PointF(x, y);
        }
        graphics.DrawLines(pen, points);
    }
}
