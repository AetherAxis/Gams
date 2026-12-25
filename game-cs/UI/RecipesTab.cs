using System;
using System.Linq;
using Godot;

namespace Gams.CsGame.UI;

/// <summary>
/// 丹方器谱（TabsView 之一）——附录B 的游戏化：
/// 丹房/器坊/阵坊/绘符四门配方全列，每方一行：品名·用料·掌握败数·口径（合炼守恒/绘符引灵）。
/// 数据自 GameContent（content/recipes.yaml 正本）读——加一方＝改包，谱上自动多一行。
/// </summary>
public partial class RecipesTab : Control
{
    private VBoxContainer _list = null!;

    public override void _Ready()
    {
        var root = new VBoxContainer { AnchorsPreset = (int)LayoutPreset.FullRect };
        AddChild(root);
        root.AddChild(new Label
        {
            Text = "配方谱系 · 配方全公开，掌握靠单人烧料试错（失败 N 次方成；同门已掌握的种类越多下一方越省败）",
            Modulate = new Color(0.92f, 0.81f, 0.57f),
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        });
        var scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        root.AddChild(scroll);
        _list = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        scroll.AddChild(_list);

        var all = Content.GameContent.Recipes;
        foreach (var craft in all.GroupBy(r => r.Craft))
        {
            _list.AddChild(new Label { Text = $"── {craft.Key}（{craft.Count()} 方）──", Modulate = new Color(0.92f, 0.81f, 0.57f) });
            foreach (var r in craft)
                _list.AddChild(new Label
                {
                    Text = $"{r.Product}（{GradeText(r.Grade)}）＝ {r.Ingredients}\n    掌握需败 {r.Mastery} 次 · {r.Note}",
                    AutowrapMode = TextServer.AutowrapMode.WordSmart,
                });
        }
    }

    private static string GradeText(int grade) => grade switch
    {
        0 => "凡品", 1 => "一阶", 2 => "二阶", 3 => "三阶", 4 => "四阶",
        _ => $"{grade} 阶",
    };
}
