using System.Drawing.Drawing2D;

namespace PcMonitorHost;

internal sealed class RoundedPanel : Panel
{
    private int _cornerRadius = 14;
    private Color _borderColor = Color.FromArgb(52, 56, 66);
    private bool _showBorder = true;

    public RoundedPanel()
    {
        SetStyle(
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw |
            ControlStyles.UserPaint,
            true);

        DoubleBuffered = true;
        BackColor = Color.FromArgb(30, 32, 38);
        Padding = new Padding(0);
        Margin = new Padding(0);
    }

    public int CornerRadius
    {
        get => _cornerRadius;
        set
        {
            _cornerRadius = Math.Max(1, value);
            Invalidate();
            UpdateRegion();
        }
    }

    public Color BorderColor
    {
        get => _borderColor;
        set
        {
            _borderColor = value;
            Invalidate();
        }
    }

    public bool ShowBorder
    {
        get => _showBorder;
        set
        {
            _showBorder = value;
            Invalidate();
        }
    }

    protected override void OnResize(EventArgs eventargs)
    {
        base.OnResize(eventargs);
        UpdateRegion();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

        Rectangle rect = ClientRectangle;
        rect.Width -= 1;
        rect.Height -= 1;

        using GraphicsPath path = CreateRoundedRect(rect, _cornerRadius);
        using var bgBrush = new SolidBrush(BackColor);
        e.Graphics.FillPath(bgBrush, path);

        if (_showBorder)
        {
            using var borderPen = new Pen(_borderColor, 1f);
            e.Graphics.DrawPath(borderPen, path);
        }
    }

    private void UpdateRegion()
    {
        if (Width <= 0 || Height <= 0)
        {
            return;
        }

        using GraphicsPath path = CreateRoundedRect(new Rectangle(0, 0, Width - 1, Height - 1), _cornerRadius);
        Region? oldRegion = Region;
        Region = new Region(path);
        oldRegion?.Dispose();
    }

    private static GraphicsPath CreateRoundedRect(Rectangle rect, int radius)
    {
        int diameter = radius * 2;
        var path = new GraphicsPath();

        path.AddArc(rect.X, rect.Y, diameter, diameter, 180, 90);
        path.AddArc(rect.Right - diameter, rect.Y, diameter, diameter, 270, 90);
        path.AddArc(rect.Right - diameter, rect.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(rect.X, rect.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();

        return path;
    }
}
