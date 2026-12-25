using System.Linq;
using Godot;

namespace Gams.CsGame.UI;

/// <summary>
/// 修炼页（TabsView 之一）——境界天梯/品阶/灵根：
/// 三境层数/需求/采速/成数/寿元/门参数＋三品总表＋灵根谱，自 GameContent（content/realms.yaml）读。
/// </summary>
public partial class RealmsTab : Control
{
    public override void _Ready()
    {
        var root = new VBoxContainer { AnchorsPreset = (int)LayoutPreset.FullRect };
        AddChild(root);
        root.AddChild(new Label
        {
            Text = "生存与成长 · need = base × growth^层（逐层需求天梯）· 大境界是墙不是骰子——窗口/限次/冷却/门丹",
            Modulate = new Color(0.92f, 0.81f, 0.57f),
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        });
        var scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        root.AddChild(scroll);
        var list = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        scroll.AddChild(list);

        list.AddChild(new Label { Text = "── 境界天梯 ──", Modulate = new Color(0.92f, 0.81f, 0.57f) });
        foreach (var r in Content.GameContent.Realms)
        {
            list.AddChild(new Label
            {
                Text = $"{r.Name}（{r.Layers} 层 · base {r.Base} · 采速 {r.HarvestRate}/息 · 小层成数 {r.BreakChance:P0} · 寿 {r.LifespanYears} 岁）\n    层段对口：{r.StageSummary}\n    门：{r.GateSummary}",
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
            });
        }

        list.AddChild(new Label { Text = "── 三品总表（品阶＝载体吸灵上限）──", Modulate = new Color(0.92f, 0.81f, 0.57f) });
        foreach (var g in Content.GameContent.Grades)
            list.AddChild(new Label
            {
                Text = $"{g.Grade}（{g.Mult}）：灵植 {g.Plant} · 灵稻 {g.Rice} · 灵鱼 {g.Fish}",
            });

        list.AddChild(new Label { Text = "── 灵根谱（降生掷定·资质只决定快慢）──", Modulate = new Color(0.92f, 0.81f, 0.57f) });
        var roots = Content.GameContent.SpiritRoots;
        foreach (var r in roots)
            list.AddChild(new Label { Text = $"{r.Name}（×{r.Mult}·权重 {r.Weight}）" });
    }
}
