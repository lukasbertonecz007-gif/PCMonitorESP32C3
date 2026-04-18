namespace PcMonitorHost;

internal sealed class StatusIndicator : Control
{
    private readonly Label _label;
    private Color _dotColor = Color.Gray;
    private string _text = string.Empty;

    public StatusIndicator()
    {
        SetStyle(
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw |
            ControlStyles.UserPaint |
            ControlStyles.SupportsTransparentBackColor,
            true);

        DoubleBuffered = true;
        Height = 24;
        Width = 140;
        BackColor = Color.Transparent;

        _label = new Label
        {
            AutoSize = false,
            Dock = DockStyle.Fill,
            Font = new Font("Consolas", 8F, FontStyle.Bold),
            ForeColor = Color.FromArgb(200, 228, 255),
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(24, 0, 0, 0),
            BackColor = Color.Transparent,
            Text = string.Empty
        };

        Controls.Add(_label);
    }

    public Color DotColor
    {
        get => _dotColor;
        set
        {
            _dotColor = value;
            Invalidate();
        }
    }

    public new string Text
    {
        get => _text;
        set
        {
            _text = value ?? string.Empty;
            _label.Text = _text;
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

        Rectangle pillRect = new Rectangle(0, 1, Width - 1, Height - 3);
        using var backBrush = new SolidBrush(Color.FromArgb(5, 5, 15));
        using var glowPen2 = new Pen(Color.FromArgb(12, 0, 200, 220), 3f);
        using var glowPen1 = new Pen(Color.FromArgb(30, 0, 200, 220), 2f);
        using var borderPen = new Pen(Color.FromArgb(0, 150, 180), 1f);
        using var path = CreateRoundedRect(pillRect, 10);

        e.Graphics.FillPath(backBrush, path);
        e.Graphics.DrawPath(glowPen2, path);
        e.Graphics.DrawPath(glowPen1, path);
        e.Graphics.DrawPath(borderPen, path);

        // Outer glow halo
        using var outerGlowBrush = new SolidBrush(Color.FromArgb(25, _dotColor));
        e.Graphics.FillEllipse(outerGlowBrush, 3, 3, 16, 16);

        // Inner glow
        using var glowBrush = new SolidBrush(Color.FromArgb(80, _dotColor));
        e.Graphics.FillEllipse(glowBrush, 5, 5, 12, 12);

        // Dot
        using var dotBrush = new SolidBrush(_dotColor);
        e.Graphics.FillEllipse(dotBrush, 7, 7, 8, 8);

        using var dotBorderPen = new Pen(Color.FromArgb(3, 3, 8), 1f);
        e.Graphics.DrawEllipse(dotBorderPen, 7, 7, 8, 8);
    }

    private static System.Drawing.Drawing2D.GraphicsPath CreateRoundedRect(Rectangle rect, int radius)
    {
        int diameter = radius * 2;
        var path = new System.Drawing.Drawing2D.GraphicsPath();

        path.AddArc(rect.X, rect.Y, diameter, diameter, 180, 90);
        path.AddArc(rect.Right - diameter, rect.Y, diameter, diameter, 270, 90);
        path.AddArc(rect.Right - diameter, rect.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(rect.X, rect.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();

        return path;
    }
}