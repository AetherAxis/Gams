using Godot;

namespace Gams.CsGame.UI;

/// <summary>
/// 生态页（TabsView 之一）——物种/作物一览：
/// 具名妖兽（分解掉落表）＋培育作物，自 GameContent（content/ecology.yaml 正本）读。
/// </summary>
public partial class EcologyTab : Control
{
    public override void _Ready()
    {
        var root = new VBoxContainer { AnchorsPreset = (int)LayoutPreset.FullRect };
        AddChild(root);
        root.AddChild(new Label
        {
            Text = "自然生态 · 旷野不设固定地理——野草自生、游兽噬人、杀兽即分解（掉落＝蕴灵合计·一缕不多）",
            Modulate = new Color(0.92f, 0.81f, 0.57f),
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        });
        var scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        root.AddChild(scroll);
        var list = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        scroll.AddChild(list);

        var species = Content.GameContent.Species;
        list.AddChild(new Label { Text = $"── 具名妖兽（分解掉落表）──", Modulate = new Color(0.92f, 0.81f, 0.57f) });
        foreach (var s in species)
        {
            if (string.IsNullOrEmpty(s.Drops)) continue;
            list.AddChild(new Label
            {
                Text = $"{s.Name}（{s.Grade}）\n    {s.Drops}",
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
            });
        }
        list.AddChild(new Label { Text = "── 培育作物（灵田）──", Modulate = new Color(0.92f, 0.81f, 0.57f) });
        foreach (var s in species)
        {
            if (!string.IsNullOrEmpty(s.Drops)) continue;
            list.AddChild(new Label
            {
                Text = $"{s.Name}（{s.Habitat}）",
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
            });
        }
    }
}
