using System.Drawing;

namespace Evrima_Server_RCON_Admin.Themes;

public static class AppTheme
{
    public static readonly Color Background = ColorTranslator.FromHtml("#101A15");
    public static readonly Color Sidebar = ColorTranslator.FromHtml("#17281E");
    public static readonly Color Panel = ColorTranslator.FromHtml("#1E3025");
    public static readonly Color Accent = ColorTranslator.FromHtml("#4CAF50");
    public static readonly Color Hover = ColorTranslator.FromHtml("#66BB6A");
    public static readonly Color PrimaryText = ColorTranslator.FromHtml("#E8EFE9");
    public static readonly Color SecondaryText = ColorTranslator.FromHtml("#A9B8AC");
    public static readonly Color Warning = ColorTranslator.FromHtml("#E6A23C");
    public static readonly Color Error = ColorTranslator.FromHtml("#D9534F");
    public static readonly Font BodyFont = new("Segoe UI", 10F, FontStyle.Regular, GraphicsUnit.Point);
    public static readonly Font HeadingFont = new("Segoe UI Semibold", 19F, FontStyle.Bold, GraphicsUnit.Point);
}
