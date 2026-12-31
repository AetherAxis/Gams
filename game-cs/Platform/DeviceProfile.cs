#nullable enable
using System;
using Godot;

namespace Gams.CsGame.Platform;

/// <summary>当前运行平台采用的 UI 形态：桌面（键鼠）或移动（触屏）。</summary>
public enum UiLayoutMode
{
    Desktop,
    Mobile,
}

/// <summary>
/// 设备画像（Godot 惯例：平台差异集中在入口探测一次，其余层只读画像）：
///   • 平台：OS.HasFeature("mobile")（iOS/Android 导出特性标签）；
///   • 能力：DisplayServer.IsTouchscreenAvailable()（触屏本子也走触控）；
///   • 调试：--touch / --desktop 可在桌面预览另一套布局。
/// 类似 MAUI 的 DeviceInfo.Idiom，但由项目自己决定布局分流（Godot 没有内置 OnIdiom）。
/// </summary>
public sealed class DeviceProfile
{
    private static DeviceProfile? _current;

    public static DeviceProfile Current => _current ??= Detect();

    /// <summary>重新探测（测试或切换调试参数后调用；正常启动一次即可）。</summary>
    public static void Refresh() => _current = Detect();

    public bool IsHeadless { get; private init; }
    public bool IsMobilePlatform { get; private init; }
    public bool HasTouchscreen { get; private init; }
    public bool TouchOverride { get; private init; }
    public bool DesktopOverride { get; private init; }
    public string PlatformName { get; private init; } = "";

    /// <summary>启用触屏布局（手机平台 / 触屏设备 / --touch 调试）。</summary>
    public bool UseMobileLayout { get; private init; }

    public UiLayoutMode Layout => UseMobileLayout ? UiLayoutMode.Mobile : UiLayoutMode.Desktop;

    public string Describe()
        => $"平台={PlatformName} · mobile={IsMobilePlatform} · touch={HasTouchscreen}"
           + $" · 布局={Layout}"
           + (TouchOverride ? "（--touch）" : DesktopOverride ? "（--desktop）" : "");

    public static DeviceProfile Detect()
    {
        var headless = DisplayServer.GetName() == "headless";
        var platformName = OS.GetName();
        var mobilePlatform = OS.HasFeature("mobile") || platformName is "iOS" or "Android";
        var touchscreen = !headless && DisplayServer.IsTouchscreenAvailable();
        var touchOverride = HasUserArg("--touch");
        var desktopOverride = HasUserArg("--desktop");
        var useMobileLayout = !desktopOverride && (touchOverride || mobilePlatform || touchscreen);
        return new DeviceProfile
        {
            IsHeadless = headless,
            IsMobilePlatform = mobilePlatform,
            HasTouchscreen = touchscreen,
            TouchOverride = touchOverride,
            DesktopOverride = desktopOverride,
            PlatformName = platformName,
            UseMobileLayout = useMobileLayout,
        };
    }

    private static bool HasUserArg(string flag)
    {
        foreach (var arg in OS.GetCmdlineUserArgs())
            if (arg == flag) return true;
        return false;
    }
}
