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
            Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
            ForeColor = Color.FromArgb(231, 235, 240),
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(22, 0, 0, 0),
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
        using var backBrush = new SolidBrush(Color.FromArgb(18, 21, 27));
        using var borderPen = new Pen(Color.FromArgb(53, 60, 71), 1f);
        using var path = CreateRoundedRect(pillRect, 10);

        e.Graphics.FillPath(backBrush, path);
        e.Graphics.DrawPath(borderPen, path);

        using var dotBrush = new SolidBrush(_dotColor);
        e.Graphics.FillEllipse(dotBrush, 8, 8, 7, 7);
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
