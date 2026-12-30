using Godot;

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
    public override void _Ready()
    {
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
