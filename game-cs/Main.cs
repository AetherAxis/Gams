using Godot;

namespace Gams.CsGame;

/// <summary>
/// 修仙录 CS · 主控（世界百科容器 + 未来玩法挂点）：
///   • TabsView（货品目录/丹方器谱/生态/修炼）＝ wiki 的游戏内镜像——数据同读 content/*.yaml 正本；
///   • WorldBridge 保留：QiCycle 引用链自检（启动时打印一条）。
/// 架构分层（game-cs 内三卷）：
///   Content/  GameContent——内容包门面（UI 只读它，不直触 QiCycle.ContentPack）；
///   UI/       各页 Control——纯读模型渲染，无游戏逻辑；
///   World/    （未来）WildsWorld 桥——逐息演化、玩家操作通道。
/// </summary>
public partial class Main : Node
{
    public override void _Ready()
    {
        GD.Print($"修仙录 CS · QiCycle 引用链：{typeof(QiCycle.Domain.Wilds.WildsWorld).Assembly.GetName().Name}");

        var tabs = new UI.TabsView();
        tabs.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(tabs);

        var goods = Content.GameContent.Goods.Count;
        var recipes = Content.GameContent.Recipes.Count;
        GD.Print($"内容包就绪：货品 {goods} 味 · 配方 {recipes} 方（content/*.yaml 正本·与实验室同读一份）");
    }
}
