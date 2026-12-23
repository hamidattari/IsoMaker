using System.Drawing.Drawing2D;

namespace IsoMaker;

internal static class Theme
{
    public static readonly Color Background = Color.FromArgb(24, 25, 29);
    public static readonly Color Surface = Color.FromArgb(33, 35, 41);
    public static readonly Color SurfaceAlt = Color.FromArgb(27, 29, 34);
    public static readonly Color Input = Color.FromArgb(23, 25, 29);
    public static readonly Color Border = Color.FromArgb(58, 62, 72);
    public static readonly Color BorderHover = Color.FromArgb(88, 95, 110);
    public static readonly Color Separator = Color.FromArgb(38, 41, 48);
    public static readonly Color Text = Color.FromArgb(232, 234, 239);
    public static readonly Color Muted = Color.FromArgb(148, 155, 168);
    public static readonly Color Accent = Color.FromArgb(76, 141, 255);
    public static readonly Color AccentHover = Color.FromArgb(108, 162, 255);
    public static readonly Color AccentPressed = Color.FromArgb(56, 118, 226);
    public static readonly Color AccentSoft = Color.FromArgb(47, 59, 82);
    public static readonly Color Folder = Color.FromArgb(240, 178, 74);
    public static readonly Color DisabledText = Color.FromArgb(96, 102, 114);
    public static readonly Color DisabledSurface = Color.FromArgb(38, 40, 46);

    public static GraphicsPath RoundedRect(Rectangle r, int radius)
    {
        var path = new GraphicsPath();
        var d = Math.Max(1, radius * 2);
        if (d > r.Width) d = r.Width;
        if (d > r.Height) d = r.Height;
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    public static void FillRounded(Graphics g, Rectangle r, int radius, Color color)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = RoundedRect(r, radius);
        using var brush = new SolidBrush(color);
        g.FillPath(brush, path);
    }

    public static void DrawRounded(Graphics g, Rectangle r, int radius, Color fill, Color border)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = RoundedRect(r, radius);
        using var brush = new SolidBrush(fill);
        using var pen = new Pen(border, 1f);
        g.FillPath(brush, path);
        g.DrawPath(pen, path);
    }
}

internal enum ButtonKind
{
    Secondary,
    Primary,
    Ghost,
}

internal sealed class ModernButton : Button
{
    private bool _hover;
    private bool _pressed;

    public ButtonKind Kind { get; set; } = ButtonKind.Secondary;

    public ModernButton()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                 ControlStyles.SupportsTransparentBackColor, true);
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        BackColor = Color.Transparent;
        UseVisualStyleBackColor = false;
        Font = new Font("Segoe UI", 9.5f);
        Cursor = Cursors.Hand;
        Margin = new Padding(0, 0, 8, 0);
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; _pressed = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _pressed = true; Invalidate(); } base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { _pressed = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

    public override Size GetPreferredSize(Size proposedSize)
    {
        var text = TextRenderer.MeasureText(Text, Font, new Size(int.MaxValue, int.MaxValue),
            TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
        return new Size(text.Width + 28 + Padding.Horizontal, Math.Max(32, text.Height + 14 + Padding.Vertical));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Theme.Background);

        Color fill, border, textColor;
        if (!Enabled)
        {
            fill = Kind == ButtonKind.Ghost ? Color.Transparent : Theme.DisabledSurface;
            border = Kind == ButtonKind.Ghost ? Color.Transparent : Color.FromArgb(48, 51, 59);
            textColor = Theme.DisabledText;
        }
        else if (Kind == ButtonKind.Primary)
        {
            fill = _pressed ? Theme.AccentPressed : _hover ? Theme.AccentHover : Theme.Accent;
            border = fill;
            textColor = Color.White;
        }
        else
        {
            fill = _pressed ? Color.FromArgb(38, 41, 49) : _hover ? Color.FromArgb(44, 48, 57) : Color.FromArgb(35, 38, 45);
            border = _hover || _pressed ? Theme.BorderHover : Theme.Border;
            textColor = Theme.Text;
        }

        var bounds = new Rectangle(0, 0, Width - 1, Height - 1);
        if (fill != Color.Transparent)
            Theme.DrawRounded(g, bounds, 7, fill, border);
        else if (_hover && Enabled)
            Theme.DrawRounded(g, bounds, 7, Color.FromArgb(35, 38, 45), Color.Transparent);

        if (Focused && ShowFocusCues && Enabled)
        {
            var ring = new Rectangle(1, 1, Width - 3, Height - 3);
            using var path = Theme.RoundedRect(ring, 6);
            using var pen = new Pen(Kind == ButtonKind.Primary ? Color.FromArgb(190, 214, 255) : Theme.Accent, 1f);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.DrawPath(pen, path);
        }

        TextRenderer.DrawText(g, Text, Font, bounds, textColor,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
            TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
    }
}

internal sealed class FieldBox : Panel
{
    private bool _focused;

    private TextBox _box;

    public TextBox Box
    {
        get => _box;
        set
        {
            if (value is null || ReferenceEquals(_box, value)) return;
            Controls.Remove(_box);
            _box = value;
            AttachBox(_box);
            Controls.Add(_box);
            PerformLayout();
        }
    }

    public FieldBox()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                 ControlStyles.SupportsTransparentBackColor, true);
        _box = new TextBox();
        AttachBox(_box);
        Controls.Add(_box);
        BackColor = Color.Transparent;
        Padding = new Padding(10, 0, 10, 0);
        Height = 32;
        Margin = new Padding(0);
    }

    public FieldBox(TextBox box) : this()
    {
        Box = box;
    }

    private void AttachBox(TextBox box)
    {
        box.BorderStyle = BorderStyle.None;
        box.BackColor = Theme.Input;
        box.ForeColor = Theme.Text;
        box.Font = new Font("Segoe UI", 9.5f);
        box.AutoSize = false;
        box.GotFocus += (_, _) => { _focused = true; Invalidate(); };
        box.LostFocus += (_, _) => { _focused = false; Invalidate(); };
        box.EnabledChanged += (_, _) => { Invalidate(); };
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (_box is null) return;
        _box.BackColor = _box.Enabled ? Theme.Input : Theme.DisabledSurface;
        _box.ForeColor = _box.Enabled ? Theme.Text : Theme.DisabledText;
        var h = _box.PreferredHeight;
        _box.SetBounds(Padding.Left, Math.Max(0, (ClientSize.Height - h) / 2),
            Math.Max(10, ClientSize.Width - Padding.Horizontal), h);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Theme.Surface);
        var enabled = _box?.Enabled ?? false;
        var fill = enabled ? Theme.Input : Theme.DisabledSurface;
        var border = !enabled ? Theme.Border : _focused ? Theme.Accent : Theme.Border;
        Theme.DrawRounded(g, new Rectangle(0, 0, Width - 1, Height - 1), 7, fill, border);
    }
}

internal sealed class ModernCheckBox : CheckBox
{
    private bool _hover;

    public ModernCheckBox()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                 ControlStyles.SupportsTransparentBackColor, true);
        AutoSize = true;
        BackColor = Color.Transparent;
        ForeColor = Theme.Text;
        Font = new Font("Segoe UI", 9.5f);
        Cursor = Cursors.Hand;
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnCheckedChanged(EventArgs e) { Invalidate(); base.OnCheckedChanged(e); }
    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

    public override Size GetPreferredSize(Size proposedSize)
    {
        var text = TextRenderer.MeasureText(Text, Font, new Size(int.MaxValue, int.MaxValue),
            TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
        return new Size(20 + 8 + text.Width + 2, Math.Max(22, text.Height + 4));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Theme.Surface);

        const int boxSize = 18;
        var box = new Rectangle(0, (Height - boxSize) / 2, boxSize, boxSize);
        g.SmoothingMode = SmoothingMode.AntiAlias;

        if (Checked)
        {
            var fill = !Enabled ? Theme.DisabledText : _hover ? Theme.AccentHover : Theme.Accent;
            Theme.DrawRounded(g, new Rectangle(box.X, box.Y, box.Width - 1, box.Height - 1), 5, fill, fill);
            using var pen = new Pen(Enabled ? Color.White : Color.FromArgb(190, 195, 204), 2f)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round,
                LineJoin = LineJoin.Round,
            };
            var points = new[]
            {
                new PointF(box.X + 4.2f, box.Y + 9.3f),
                new PointF(box.X + 7.7f, box.Y + 12.7f),
                new PointF(box.X + 13.6f, box.Y + 5.6f),
            };
            g.DrawLines(pen, points);
        }
        else
        {
            var fill = _hover && Enabled ? Color.FromArgb(43, 47, 56) : Theme.Input;
            var border = !Enabled ? Color.FromArgb(48, 51, 59) : _hover ? Theme.BorderHover : Theme.Border;
            Theme.DrawRounded(g, new Rectangle(box.X, box.Y, box.Width - 1, box.Height - 1), 5, fill, border);
        }

        if (Focused && ShowFocusCues && Enabled)
        {
            using var path = Theme.RoundedRect(new Rectangle(0, 0, Width - 1, Height - 1), 6);
            using var pen = new Pen(Theme.Accent, 1f);
            g.DrawPath(pen, path);
        }

        var textLeft = boxSize + 8;
        var textRect = new Rectangle(textLeft, 0, Math.Max(0, Width - textLeft), Height);
        TextRenderer.DrawText(g, Text, Font, textRect, Enabled ? Theme.Text : Theme.DisabledText,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
            TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
    }
}

internal sealed class ModernProgress : Control
{
    private int _maximum = 100;
    private int _value;

    public int Maximum
    {
        get => _maximum;
        set { _maximum = Math.Max(1, value); _value = Math.Clamp(_value, 0, _maximum); Invalidate(); }
    }

    public int Value
    {
        get => _value;
        set { _value = Math.Clamp(value, 0, _maximum); Invalidate(); }
    }

    public ModernProgress()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                 ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        Height = 8;
        TabStop = false;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Theme.Background);
        var rect = new Rectangle(0, 0, Width, Height);
        var radius = Math.Max(1, Height / 2);
        Theme.FillRounded(g, rect, radius, Theme.SurfaceAlt);

        if (_value <= 0 || Width <= 0) return;
        var fraction = (double)_value / _maximum;
        var fillWidth = (int)Math.Round(Width * fraction);
        if (fillWidth <= 0) return;
        fillWidth = Math.Min(Width, Math.Max(Height, fillWidth));
        Theme.FillRounded(g, new Rectangle(0, 0, fillWidth, Height), radius, Theme.Accent);
    }
}

internal sealed class CardPanel : Panel
{
    public int Radius { get; set; } = 10;

    public CardPanel()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Surface;
        ForeColor = Theme.Text;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Theme.Background);
        Theme.DrawRounded(g, new Rectangle(0, 0, Width - 1, Height - 1), Radius, Theme.Surface, Theme.Border);
    }
}
