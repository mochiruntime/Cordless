using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Cordless.Tray;

internal static partial class ModernMenuTheme
{
    private const string PersonalizeKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    private const int DwmwaWindowCornerPreference = 33;
    private const int DwmwcpRound = 2;

    public static bool IsSystemLightTheme()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(PersonalizeKeyPath, writable: false);
            var value = key?.GetValue("SystemUsesLightTheme");
            return value is int intValue && intValue != 0;
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or System.Security.SecurityException)
        {
            return false;
        }
    }

    public static void ApplyRoundedCorners(IntPtr handle)
    {
        if (handle == IntPtr.Zero || !OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000))
        {
            return;
        }

        var preference = DwmwcpRound;
        _ = DwmSetWindowAttribute(handle, DwmwaWindowCornerPreference, ref preference, sizeof(int));
    }

    public static Font CreateMenuFont()
    {
        try
        {
            var font = new Font("Segoe UI Variable Text", 9.5f, FontStyle.Regular);
            if (font.Name.Equals("Segoe UI Variable Text", StringComparison.OrdinalIgnoreCase))
            {
                return font;
            }

            font.Dispose();
        }
        catch (ArgumentException)
        {
            // Fall back to Segoe UI on older Windows builds.
        }

        return new Font("Segoe UI", 9.5f, FontStyle.Regular);
    }

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);
}

internal sealed class ModernMenuRenderer : ToolStripProfessionalRenderer
{
    private readonly bool _isLight;
    private readonly Color _surface;
    private readonly Color _hover;
    private readonly Color _border;
    private readonly Color _text;
    private readonly Color _muted;
    private readonly Color _separator;
    private readonly Color _checkAccent;

    public ModernMenuRenderer(bool isLight)
        : base(new ModernColorTable(isLight))
    {
        _isLight = isLight;
        RoundedEdges = false;

        if (isLight)
        {
            _surface = Color.FromArgb(249, 249, 251);
            _hover = Color.FromArgb(232, 234, 239);
            _border = Color.FromArgb(209, 213, 219);
            _text = Color.FromArgb(24, 24, 27);
            _muted = Color.FromArgb(113, 113, 122);
            _separator = Color.FromArgb(228, 228, 231);
            _checkAccent = Color.FromArgb(88, 101, 242);
        }
        else
        {
            _surface = Color.FromArgb(43, 45, 49);
            _hover = Color.FromArgb(62, 65, 71);
            _border = Color.FromArgb(66, 69, 76);
            _text = Color.FromArgb(242, 243, 245);
            _muted = Color.FromArgb(156, 163, 175);
            _separator = Color.FromArgb(63, 65, 71);
            _checkAccent = Color.FromArgb(114, 137, 218);
        }
    }

    protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
    {
        using var brush = new SolidBrush(_surface);
        e.Graphics.FillRectangle(brush, e.AffectedBounds);
    }

    protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
    {
        using var pen = new Pen(_border, 1f);
        var rect = new Rectangle(0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
        e.Graphics.DrawRectangle(pen, rect);
    }

    protected override void OnRenderImageMargin(ToolStripRenderEventArgs e)
    {
        // Clean flat background instead of the classic WinForms gutter gradient.
    }

    protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
    {
        if (!e.Item.Selected || !e.Item.Enabled)
        {
            return;
        }

        e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        var rect = new Rectangle(6, 2, e.Item.Width - 12, e.Item.Height - 4);
        using var path = CreateRoundedRect(rect, 6);
        using var brush = new SolidBrush(_hover);
        e.Graphics.FillPath(brush, path);
    }

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        e.TextColor = e.Item.Enabled ? _text : _muted;
        e.TextRectangle = new Rectangle(
            e.TextRectangle.X + 4,
            e.TextRectangle.Y,
            e.TextRectangle.Width,
            e.TextRectangle.Height);
        base.OnRenderItemText(e);
    }

    protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
    {
        e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        var box = new Rectangle(e.ImageRectangle.X + 4, e.ImageRectangle.Y + 2, 16, 16);
        using var boxPath = CreateRoundedRect(box, 4);
        using var fill = new SolidBrush(_checkAccent);
        e.Graphics.FillPath(fill, boxPath);

        using var pen = new Pen(Color.White, 1.8f)
        {
            StartCap = System.Drawing.Drawing2D.LineCap.Round,
            EndCap = System.Drawing.Drawing2D.LineCap.Round,
            LineJoin = System.Drawing.Drawing2D.LineJoin.Round,
        };
        e.Graphics.DrawLines(pen,
        [
            new PointF(box.X + 4f, box.Y + 8.5f),
            new PointF(box.X + 7f, box.Y + 11.5f),
            new PointF(box.X + 12f, box.Y + 5f),
        ]);
    }

    protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
    {
        var y = e.Item.Height / 2;
        using var pen = new Pen(_separator, 1f);
        e.Graphics.DrawLine(pen, 12, y, e.Item.Width - 12, y);
    }

    private static System.Drawing.Drawing2D.GraphicsPath CreateRoundedRect(Rectangle bounds, int radius)
    {
        var path = new System.Drawing.Drawing2D.GraphicsPath();
        var diameter = radius * 2;
        path.AddArc(bounds.X, bounds.Y, diameter, diameter, 180, 90);
        path.AddArc(bounds.Right - diameter, bounds.Y, diameter, diameter, 270, 90);
        path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
    }

    private sealed class ModernColorTable(bool isLight) : ProfessionalColorTable
    {
        private readonly Color _surface = isLight ? Color.FromArgb(249, 249, 251) : Color.FromArgb(43, 45, 49);
        private readonly Color _border = isLight ? Color.FromArgb(209, 213, 219) : Color.FromArgb(66, 69, 76);

        public override Color ToolStripDropDownBackground => _surface;
        public override Color ImageMarginGradientBegin => _surface;
        public override Color ImageMarginGradientMiddle => _surface;
        public override Color ImageMarginGradientEnd => _surface;
        public override Color MenuBorder => _border;
        public override Color MenuItemBorder => Color.Transparent;
        public override Color MenuItemSelected => Color.Transparent;
    }
}
