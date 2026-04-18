using System.Drawing.Drawing2D;

namespace PcMonitorHost;

internal sealed class TelemetryCard : Control
{
    private static readonly Color CardBack = Color.FromArgb(10, 10, 25);
    private static readonly Color CardBorder = Color.FromArgb(0, 70, 90);
    private static readonly Color MutedText = Color.FromArgb(40, 100, 130);
    private static readonly Color TrackBack = Color.FromArgb(5, 20, 30);

    private readonly Label _eyebrowLabel;
    private readonly Label _valueLabel;
    private readonly Label _subtitleLabel;
    private readonly Panel _progressTrack;
    private readonly Panel _progressFill;
    private readonly SparklineGraph _sparkline;

    private string _title = "Metric";
    private string _unit = "%";
    private string _subtitle = string.Empty;
    private float _value;
    private float _maximum = 100f;
    private Color _accentColor = Color.FromArgb(0, 200, 140);
    private bool _showSparkline = true;

    public TelemetryCard()
    {
        SetStyle(
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw |
            ControlStyles.UserPaint,
            true);

        DoubleBuffered = true;
        BackColor = CardBack;
        ForeColor = Color.FromArgb(242, 244, 248);
        Size = new Size(220, 124);
        Padding = new Padding(16, 14, 16, 14);
        Margin = new Padding(0);

        _eyebrowLabel = new Label
        {
            AutoSize = false,
            Height = 18,
            Dock = DockStyle.Top,
            Font = new Font("Consolas", 8F, FontStyle.Bold),
            ForeColor = MutedText,
            TextAlign = ContentAlignment.MiddleLeft,
            Text = _title
        };

        _valueLabel = new Label
        {
            AutoSize = false,
            Height = 40,
            Dock = DockStyle.Top,
            Font = new Font("Consolas", 18F, FontStyle.Bold),
            ForeColor = _accentColor,
            TextAlign = ContentAlignment.BottomLeft,
            Text = "0%"
        };

        _subtitleLabel = new Label
        {
            AutoSize = false,
            Height = 18,
            Dock = DockStyle.Top,
            Font = new Font("Consolas", 7.5F, FontStyle.Regular),
            ForeColor = MutedText,
            TextAlign = ContentAlignment.MiddleLeft,
            Text = string.Empty
        };

        _progressFill = new Panel
        {
            BackColor = _accentColor,
            Dock = DockStyle.Left,
            Width = 0
        };

        _progressTrack = new Panel
        {
            Height = 8,
            Dock = DockStyle.Top,
            BackColor = TrackBack,
            Margin = new Padding(0, 8, 0, 0),
            Padding = new Padding(0)
        };
        _progressTrack.Controls.Add(_progressFill);

        _sparkline = new SparklineGraph
        {
            Dock = DockStyle.Fill,
            Maximum = _maximum,
            LineColor = _accentColor,
            FillColor = Color.FromArgb(42, _accentColor),
            ShowGrid = false,
            Margin = new Padding(0, 10, 0, 0)
        };

        Controls.Add(_sparkline);
        Controls.Add(_progressTrack);
        Controls.Add(_subtitleLabel);
        Controls.Add(_valueLabel);
        Controls.Add(_eyebrowLabel);

        UpdateDisplay();
    }

    public string Title
    {
        get => _title;
        set
        {
            _title = value ?? string.Empty;
            _eyebrowLabel.Text = _title;
        }
    }

    public float Value
    {
        get => _value;
        set
        {
            _value = value;
            UpdateDisplay();
        }
    }

    public float Maximum
    {
        get => _maximum;
        set
        {
            _maximum = value <= 0f ? 100f : value;
            _sparkline.Maximum = _maximum;
            UpdateDisplay();
        }
    }

    public string Unit
    {
        get => _unit;
        set
        {
            _unit = value ?? string.Empty;
            UpdateDisplay();
        }
    }

    public string Subtitle
    {
        get => _subtitle;
        set
        {
            _subtitle = value ?? string.Empty;
            _subtitleLabel.Text = _subtitle;
            _subtitleLabel.Visible = !string.IsNullOrWhiteSpace(_subtitle);
        }
    }

    public Color AccentColor
    {
        get => _accentColor;
        set
        {
            _accentColor = value;
            _valueLabel.ForeColor = value;
            _progressFill.BackColor = value;
            _sparkline.LineColor = value;
            _sparkline.FillColor = Color.FromArgb(42, value);
            Invalidate();
        }
    }

    public bool ShowSparkline
    {
        get => _showSparkline;
        set
        {
            _showSparkline = value;
            _sparkline.Visible = value;
            PerformLayout();
        }
    }

    public void AddSparklineValue(float value)
    {
        if (_showSparkline)
        {
            _sparkline.AddValue(value);
        }
    }

    public void ClearSparkline()
    {
        _sparkline.Clear();
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        UpdateProgressFillWidth();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

        Rectangle rect = ClientRectangle;
        rect.Width -= 1;
        rect.Height -= 1;

        using GraphicsPath path = CreateRoundedRect(rect, 14);

        // Background fill
        using var backBrush = new SolidBrush(CardBack);
        e.Graphics.FillPath(backBrush, path);

        // Neon glow layers (outer → inner, progressively brighter)
        using var glowPen3 = new Pen(Color.FromArgb(8, _accentColor), 5f);
        using var glowPen2 = new Pen(Color.FromArgb(18, _accentColor), 3f);
        using var glowPen1 = new Pen(Color.FromArgb(40, _accentColor), 2f);
        e.Graphics.DrawPath(glowPen3, path);
        e.Graphics.DrawPath(glowPen2, path);
        e.Graphics.DrawPath(glowPen1, path);

        // Crisp inner border
        using var borderPen = new Pen(Color.FromArgb(90, _accentColor), 1f);
        e.Graphics.DrawPath(borderPen, path);
    }

    private void UpdateDisplay()
    {
        _valueLabel.Text = _value < 0f ? "N/A" : $"{FormatValue(_value)}{_unit}";
        _subtitleLabel.Text = _subtitle;
        _subtitleLabel.Visible = !string.IsNullOrWhiteSpace(_subtitle);
        _sparkline.Maximum = _maximum;
        UpdateProgressFillWidth();
        Invalidate();
    }

    private void UpdateProgressFillWidth()
    {
        if (_progressTrack == null) return;

        int trackWidth = _progressTrack.ClientSize.Width;
        if (trackWidth <= 0)
        {
            return;
        }

        float normalized = _maximum <= 0f || _value < 0f ? 0f : Math.Clamp(_value / _maximum, 0f, 1f);
        _progressFill.Width = Math.Max(0, (int)Math.Round(trackWidth * normalized));
    }

    private string FormatValue(float value)
    {
        if (_unit == "GB" || _unit == "MB/s")
        {
            return value.ToString("0.0");
        }

        if (_unit == "°C" || _unit == "W")
        {
            return Math.Round(value).ToString("0");
        }

        return Math.Round(value).ToString("0");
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