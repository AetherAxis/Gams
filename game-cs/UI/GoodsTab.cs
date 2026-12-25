using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Gams.CsGame.UI;

/// <summary>
/// 坊市 · 货品目录（TabsView 之一）——「类似商店的东西」：
/// 全量货品按族分列（原料/成品两册），每味一行：名·单位·含灵气·品阶·产地·价注。
/// 数据全部自 <see cref="Gams.CsGame.Content.GameContent"/>（content/*.yaml 正本）读，
/// 不硬编码一味——加一味＝改包，游戏目录自动多一行。
/// </summary>
public partial class GoodsTab : Control
{
    private LineEdit _search = null!;
    private VBoxContainer _list = null!;
    private Label _summary = null!;
    private IReadOnlyList<Content.GameContent.GoodRow> _all = Array.Empty<Content.GameContent.GoodRow>();

    private static readonly (string Label, string Kind)[] Sections =
    {
        ("原料 · 药材谷米鱼肉", "raw"),
        ("成品 · 丹药", "processed:丹药"),
        ("成品 · 百工（器/符/阵/法器）", "processed:other"),
    };

    public override void _Ready()
    {
        _all = Content.GameContent.Goods;

        var root = new VBoxContainer { AnchorsPreset = (int)LayoutPreset.FullRect };
        AddChild(root);

        _summary = new Label();
        root.AddChild(_summary);

        _search = new LineEdit { PlaceholderText = "搜味名（如：辟谷丹／碧穗参）…" };
        _search.TextChanged += _ => Rebuild();
        root.AddChild(_search);

        var scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        root.AddChild(scroll);
        _list = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        scroll.AddChild(_list);

        Rebuild();
    }

    private void Rebuild()
    {
        foreach (var child in _list.GetChildren()) child.QueueFree();
        var q = _search.Text.Trim();
        var rows = q.Length == 0 ? _all : _all.Where(g => g.Name.Contains(q) || g.Origin.Contains(q)).ToArray();

        var raw = _all.Count(g => g.Kind == "raw");
        var done = _all.Count - raw;
        _summary.Text = $"货品目录 {_all.Count} 味（原料 {raw}＋成品 {done}）· 1 石＝1 缕灵气 · 成品价＝平价×品阶溢价";

        foreach (var (label, kind) in Sections)
        {
            var section = kind.Contains(':')
                ? kind.Split(':')[1] == "丹药"
                    ? rows.Where(g => g.Kind != "raw" && g.Family == "丹药").ToArray()
                    : rows.Where(g => g.Kind != "raw" && g.Family != "丹药").ToArray()
                : rows.Where(g => g.Kind == "raw").ToArray();
            if (section.Length == 0) continue;

            _list.AddChild(MakeHeader($"{label}（{section.Length} 味）"));
            foreach (var g in section) _list.AddChild(MakeRow(g));
        }
    }

    private static Label MakeHeader(string text) => new()
    {
        Text = $"── {text} ──",
        Modulate = new Color(0.92f, 0.81f, 0.57f),
    };

    private static Label MakeRow(Content.GameContent.GoodRow g) => new()
    {
        Text = $"{g.Name}（{g.Unit}·含灵气 {g.Qi}·{GradeText(g.Grade)}）\n    {g.Origin} · {g.PriceNote}\n    {g.Note}",
        AutowrapMode = TextServer.AutowrapMode.WordSmart,
    };

    private static string GradeText(int grade) => grade switch
    {
        0 => "凡品", 1 => "一阶", 2 => "二阶", 3 => "三阶", 4 => "四阶", 5 => "五阶", 6 => "六阶",
        _ => $"{grade} 阶",
    };
}
