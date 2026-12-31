using Godot;
using Gams.CsGame.Platform;

namespace Gams.CsGame;

/// <summary>
/// 修仙录 CS · 主控（游戏内百科 + 未来玩法挂点）：
///   • GuideBrowser＝游戏内百科：侧栏 + 正文，页面全由 content/*.yaml 正本现场生成；
///     不读取 wiki/ 目录——wiki 未来退休后游戏内信息照常完整；
///   • WorldBridge 保留：QiCycle 引用链自检（启动时打印一条）。
/// 架构分层（game-cs 内三卷）：
///   Content/  GameContent 内容包门面 · GuideContent/GuideWidgets/GuideMarkdown 游戏内百科；
///   UI/       GuideBrowser——纯读模型渲染，无游戏逻辑；
///   World/    （未来）WildsWorld 桥——逐息演化、玩家操作通道。
/// </summary>
public partial class Main : Node
{
    private static readonly string[] ContentFiles =
        { "goods.yaml", "recipes.yaml", "ecology.yaml", "manuals.yaml", "realms.yaml" };

    /// <summary>
    /// 移动端导出包内 content 在 PCK 里（res://content_data/*.yaml），System.IO 读不到——
    /// 先释放到 user://content 再让 QiCycle.ContentPack 从那里读（桌面仍走仓库根定位）。
    /// </summary>
    private static void EnsureMobileContentPack()
    {
        if (!DeviceProfile.Current.IsMobilePlatform) return;
        var dir = ProjectSettings.GlobalizePath("user://content");
        DirAccess.MakeDirRecursiveAbsolute(dir);
        foreach (var file in ContentFiles)
        {
            using var src = FileAccess.Open($"res://content_data/{file}", FileAccess.ModeFlags.Read);
            if (src is null)
            {
                GD.PushError($"移动端内容包缺失：res://content_data/{file}");
                continue;
            }
            using var dst = FileAccess.Open($"{dir}/{file}", FileAccess.ModeFlags.Write);
            if (dst is null)
            {
                GD.PushError($"移动端内容包释放失败：{dir}/{file}");
                continue;
            }
            dst.StoreBuffer(src.GetBuffer((int)src.GetLength()));
        }
        QiCycle.Content.ContentPack.OverrideDirectory = dir;
        GD.Print($"移动端内容包已释放：{dir}");
    }

    public override void _Ready()
    {
        DeviceProfile.Refresh();
        EnsureMobileContentPack();
        GD.Print($"修仙录 CS · QiCycle 引用链：{typeof(QiCycle.Domain.Wilds.WildsWorld).Assembly.GetName().Name}");

        // 无头自检：godot-mono --headless --path game-cs -- --selftest
        foreach (var arg in OS.GetCmdlineUserArgs())
        {
            if (arg == "--selftest")
            {
                var ok = World.SelfTest.Run();
                GetTree().Quit(ok ? 0 : 1);
                return;
            }
        }

        // 设备画像：平台特性标签探测一次，GameShell 依此选择桌面/手机布局策略与 InputMap 动作
        GD.Print("设备画像：" + DeviceProfile.Current.Describe());

        // 游戏外壳 v1（2026-12-30 拍板「先像游戏」）：HUD＋地点面板＋TAB 背包/配方＋坊市商店（百科进菜单）
        var shell = new UI.GameShell();
        AddChild(shell);
        shell.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        var goods = Content.GameContent.Goods.Count;
        var recipes = Content.GameContent.Recipes.Count;
        var pages = Content.GuideContent.Pages;
        var emptyPages = 0;
        foreach (var page in pages)
        {
            if (Content.GuideMarkdown.ToBbcode(page.Markdown).Length < 80) emptyPages++;
        }
        GD.Print($"内容包就绪：货品 {goods} 味 · 配方 {recipes} 方（content/*.yaml 正本·与实验室同读一份）");
        GD.Print($"游戏内百科就绪：{pages.Count} 页（由 content/*.yaml 现场生成·不依赖 wiki；空页 {emptyPages}）");
    }
}
