#nullable enable
using Godot;
using Gams.CsGame.Platform;

namespace Gams.CsGame.UI;

/// <summary>交互提示括号风格：2D 用〔E〕，3D 用 [E]（仅桌面端；触屏统一为〔交互〕）。</summary>
public enum PromptBrackets
{
    Corner,
    Square,
}

/// <summary>贴右锚点的偏移量（与 Godot OffsetLeft/Right/Top/Bottom 对应）。</summary>
public readonly record struct AnchoredOffsets(float Left, float Right, float Top, float Bottom);

/// <summary>
/// 平台 UI 策略（替代散落各处的 if (触屏)）：
/// 桌面/手机两套实现只决定尺寸、文案、默认开合与附加控件，业务逻辑仍在 GameShell。
/// 对应 MAUI 的 OnIdiom/OnPlatform；Godot 没有声明式适配层，这是官方节点/主题体系上的通用做法。
/// </summary>
public abstract class UiLayout
{
    public abstract bool IsTouch { get; }
    public abstract bool ShowTouchControls { get; }
    public abstract bool LogSidebarDefaultOpen { get; }
    public abstract Vector2 MenuButtonSize { get; }
    public abstract int MenuButtonFontSize { get; }
    public abstract int HudFontSize { get; }
    public abstract int HudSeparation { get; }
    public abstract Vector2 ActionButtonMinSize { get; }
    public abstract int ActionButtonFontSize { get; }
    public abstract int LogCollapsedFontSize { get; }
    public abstract AnchoredOffsets LogCollapsedOffsets { get; }
    public abstract string HudInventoryText { get; }
    public abstract string HudCampText { get; }
    public abstract string HudRebirthText { get; }
    public abstract string HudMenuText { get; }
    public abstract string LogHint { get; }
    public abstract Vector2 MapLabelPosition { get; }
    public abstract Vector2 PromptLabelPosition { get; }
    public abstract string MapHint(string mapTitle);

    /// <summary>交互提示文案：桌面显示按键，触屏显示〔交互〕。</summary>
    public abstract string FormatInteractPrompt(string prompt, PromptBrackets brackets);

    public virtual void StyleMenuButton(Button button)
    {
        button.CustomMinimumSize = MenuButtonSize;
        if (MenuButtonFontSize > 0)
            button.AddThemeFontSizeOverride("font_size", MenuButtonFontSize);
    }

    public virtual void StyleActionButton(Button button)
    {
        if (ActionButtonMinSize != Vector2.Zero)
            button.CustomMinimumSize = ActionButtonMinSize;
        if (ActionButtonFontSize > 0)
            button.AddThemeFontSizeOverride("font_size", ActionButtonFontSize);
    }

    public static UiLayout Create(DeviceProfile profile)
        => profile.UseMobileLayout ? new MobileUiLayout() : new DesktopUiLayout();
}
