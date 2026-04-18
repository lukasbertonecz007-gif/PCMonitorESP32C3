namespace PcMonitorHost;

internal sealed class SparklineGraph : Control
{
    private const int MaxPoints = 48;

    private readonly List<float> _values = new();
    private Color _lineColor = Color.FromArgb(0, 200, 140);
    private Color _fillColor = Color.FromArgb(30, 0, 200, 140);
    private float _maximum = 100f;
    private bool _showGrid = true;
    private Color _gridColor = Color.FromArgb(48, 54, 64);

    public SparklineGraph()
    {
        SetStyle(
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw |
            ControlStyles.UserPaint |
            ControlStyles.SupportsTransparentBackColor,
            true);

        DoubleBuffered = true;
        Height = 60;
        BackColor = Color.Transparent;
    }

    public IReadOnlyList<float> Values => _values;

    public Color LineColor
    {
        get => _lineColor;
        set
        {
            _lineColor = value;
            Invalidate();
        }
    }

    public Color FillColor
    {
        get => _fillColor;
        set
        {
            _fillColor = value;
            Invalidate();
        }
    }

    public float Maximum
    {
        get => _maximum;
        set
        {
            _maximum = value > 0f ? value : 100f;
            Invalidate();
        }
    }

    public bool ShowGrid
    {
        get => _showGrid;
        set
        {
            _showGrid = value;
            Invalidate();
        }
    }

    public Color GridColor
    {
        get => _gridColor;
        set
        {
            _gridColor = value;
            Invalidate();
        }
    }

    public void AddValue(float value)
    {
        _values.Add(Math.Max(0f, value));
        if (_values.Count > MaxPoints)
        {
            _values.RemoveAt(0);
        }

        Invalidate();
    }

    public void SetValues(IEnumerable<float> values)
    {
        _values.Clear();

        foreach (float value in values)
        {
            _values.Add(Math.Max(0f, value));
        }

        if (_values.Count > MaxPoints)
        {
            _values.RemoveRange(0, _values.Count - MaxPoints);
        }

        Invalidate();
    }

    public void Clear()
    {
        _values.Clear();
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

        Rectangle rect = ClientRectangle;
        if (rect.Width <= 1 || rect.Height <= 1)
        {
            return;
        }

        int left = 0;
        int top = 0;
        int width = rect.Width - 1;
        int height = rect.Height - 1;

        if (_showGrid)
        {
            using var gridPen = new Pen(_gridColor, 1f);
            for (int i = 1; i < 4; i++)
            {
                float y = top + (height * i / 4f);
                e.Graphics.DrawLine(gridPen, left, y, left + width, y);
            }
        }

        if (_values.Count == 0)
        {
            return;
        }

        float maxValue = _maximum > 0f ? _maximum : Math.Max(1f, _values.Max());

        if (_values.Count == 1)
        {
            float singleY = top + height - (_values[0] / maxValue * height);
            using var dotBrush = new SolidBrush(_lineColor);
            e.Graphics.FillEllipse(dotBrush, left + width - 4, singleY - 4, 8, 8);
            return;
        }

        float stepX = width / (float)Math.Max(1, _values.Count - 1);
        var points = new PointF[_values.Count];

        for (int i = 0; i < _values.Count; i++)
        {
            float normalized = Math.Clamp(_values[i] / maxValue, 0f, 1f);
            float x = left + (stepX * i);
            float y = top + height - (normalized * height);
            points[i] = new PointF(x, y);
        }

        var fillPoints = new PointF[points.Length + 2];
        Array.Copy(points, fillPoints, points.Length);
        fillPoints[^2] = new PointF(points[^1].X, top + height);
        fillPoints[^1] = new PointF(points[0].X, top + height);

        using var fillBrush = new SolidBrush(_fillColor);
        e.Graphics.FillPolygon(fillBrush, fillPoints);

        using var linePen = new Pen(_lineColor, 1.8f);
        e.Graphics.DrawLines(linePen, points);

        using var dotPen = new Pen(Color.FromArgb(28, 30, 36), 2f);
        using var dotBrush2 = new SolidBrush(_lineColor);
        PointF lastPoint = points[^1];
        e.Graphics.FillEllipse(dotBrush2, lastPoint.X - 3.5f, lastPoint.Y - 3.5f, 7f, 7f);
        e.Graphics.DrawEllipse(dotPen, lastPoint.X - 3.5f, lastPoint.Y - 3.5f, 7f, 7f);
    }
}