#nullable enable
using Godot;

namespace Gams.CsGame.UI;

/// <summary>桌面键鼠布局：紧凑按钮、右侧日志默认展开、显示键盘快捷键提示。</summary>
public sealed class DesktopUiLayout : UiLayout
{
    public override bool IsTouch => false;
    public override bool ShowTouchControls => false;
    public override bool LogSidebarDefaultOpen => true;
    public override Vector2 MenuButtonSize => new(360, 38);
    public override int MenuButtonFontSize => 0;
    public override int HudFontSize => 14;
    public override int HudSeparation => 6;
    public override Vector2 ActionButtonMinSize => Vector2.Zero;
    public override int ActionButtonFontSize => 0;
    public override int LogCollapsedFontSize => 0;
    public override AnchoredOffsets LogCollapsedOffsets => new(-66, -10, 52, 84);
    public override string HudInventoryText => "背包（TAB）";
    public override string HudCampText => "宿营一夜";
    public override string HudRebirthText => "转世重开";
    public override string HudMenuText => "主菜单";
    public override string LogHint => "TAB 背包 · E 交互 · F 切换 2D/3D";
    // 2D 视图：顶栏 HUD/右侧日志占满上部，地图与交互提示放在左下空白区
    public override Vector2 MapLabelPosition => new(16, 586);
    public override Vector2 PromptLabelPosition => new(16, 612);

    public override string MapHint(string mapTitle)
        => $"{mapTitle}  ·  WASD 移动 · Shift 疾行 · R 换装 · E 交互 · 走到光门切图";

    public override string FormatInteractPrompt(string prompt, PromptBrackets brackets)
        => brackets == PromptBrackets.Square ? $"[E] {prompt}" : $"〔E〕{prompt}";
}
