#nullable enable
using Godot;

namespace Gams.CsGame.UI;

/// <summary>手机触屏布局：大按钮、默认收起日志给世界让位、附加虚拟摇杆与触控交互键。</summary>
public sealed class MobileUiLayout : UiLayout
{
    public override bool IsTouch => true;
    public override bool ShowTouchControls => true;
    public override bool LogSidebarDefaultOpen => false;
    public override Vector2 MenuButtonSize => new(440, 56);
    public override int MenuButtonFontSize => 20;
    public override int HudFontSize => 16;
    public override int HudSeparation => 4;
    public override Vector2 ActionButtonMinSize => new(0, 42);
    public override int ActionButtonFontSize => 17;
    public override int LogCollapsedFontSize => 19;
    public override AnchoredOffsets LogCollapsedOffsets => new(-100, -12, 58, 112);
    public override string HudInventoryText => "背包";
    public override string HudCampText => "宿营";
    public override string HudRebirthText => "转世";
    public override string HudMenuText => "菜单";
    public override string LogHint => "摇杆移动 · 交互键互动 · 顶栏背包/百科";
    public override Vector2 MapLabelPosition => new(12, 56);
    public override Vector2 PromptLabelPosition => new(12, 82);

    public override string MapHint(string mapTitle)
        => $"{mapTitle}  ·  摇杆移动 · 推到底疾行 · 点〔交互〕互动 · 走到光门切图";

    public override string FormatInteractPrompt(string prompt, PromptBrackets brackets)
        => $"〔交互〕{prompt}";
}
