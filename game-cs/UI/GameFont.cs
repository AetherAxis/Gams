#nullable enable
using Godot;

namespace Gams.CsGame.UI;

/// <summary>
/// 中文字体门面：随包内置 Noto Sans CJK SC（OFL）——桌面端原本靠系统字体回退，
/// iOS 上系统回退不可靠，默认字体会把中文渲染成方框/乱码；项目设置 gui/theme/custom_font
/// 指向同一字体保证全局生效，这里再给游戏内主题与 3D 标签提供同一字体与加粗变体。
/// </summary>
public static class GameFont
{
    private const string RegularPath = "res://assets/fonts/NotoSansSC-Regular.otf";

    private static Font? _regular;
    private static Font? _bold;

    public static Font Regular => _regular ??= GD.Load<Font>(RegularPath);

    public static Font Bold => _bold ??= new FontVariation
    {
        BaseFont = Regular,
        VariationEmbolden = 0.8f,
    };

    /// <summary>游戏外壳根节点主题：默认字体/字号＋RichTextLabel 常规/加粗/斜体/等宽全套走中文字体。</summary>
    public static Theme CreateTheme()
    {
        var theme = new Theme
        {
            DefaultFont = Regular,
            DefaultFontSize = 16,
        };
        theme.SetFont("normal_font", "RichTextLabel", Regular);
        theme.SetFont("italics_font", "RichTextLabel", Regular);
        theme.SetFont("bold_font", "RichTextLabel", Bold);
        theme.SetFont("bold_italics_font", "RichTextLabel", Bold);
        theme.SetFont("mono_font", "RichTextLabel", Regular);
        return theme;
    }
}
