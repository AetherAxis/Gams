using Godot;

namespace Gams.CsGame.UI;

/// <summary>
/// 主视图 · 目录标签页（世界百科的容器形态）：
/// 货品目录（坊市之价目）· 丹方器谱 · 生态 · 修炼 ——四页全自 content/*.yaml 读。
/// 世界规则页（铁律/生态位对照）文案量小且稳定，后续随玩法接线再加页。
/// </summary>
public partial class TabsView : TabContainer
{
    public override void _Ready()
    {
        AddTab("货品目录", new GoodsTab());
        AddTab("丹方器谱", new RecipesTab());
        AddTab("生态", new EcologyTab());
        AddTab("修炼", new RealmsTab());
    }

    private void AddTab(string title, Control child)
    {
        child.Name = title;
        AddChild(child);
        SetTabTitle(GetTabCount() - 1, title);
    }
}
