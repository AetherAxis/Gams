#nullable enable
using System;
using Godot;
using QiCycle.Domain.Wilds;
using Gams.CsGame.World;

namespace Gams.CsGame.UI;

/// <summary>
/// 鱼泽面板（v11·渔路切片）：野钓入泽（下竿）＋捞大留小（家养之宰）。
/// 按地点（E 交互）打开：药园鱼泽水畔。
/// 规则全走领域公共 API（与 NPC 渔户同一条路）：FishPond.AddWildFish/SlaughterOne——
/// 捕而不杀（野鱼零蕴灵入潭·泽中自吸长大）· 季末群蕴灵 ≥200 繁殖翻倍至潭容 16 ·
/// 饱和不食（蕴灵帽 1200）· 捞大留小（留一尾续繁·宰一尾得 220 缕）。
/// 竭泽自惩：贪捞到 1 尾＝引擎自毁（恢复以年计）——不需要额外的冷却规则。
/// </summary>
public partial class FishPanel : Control
{
    private readonly WorldHost _host;
    private readonly Action<string> _log;
    private readonly Action _refreshHud;
    private readonly Action _refreshFarmViews;
    private VBoxContainer? _list;

    public FishPanel(WorldHost host, Action<string> log, Action refreshHud, Action refreshFarmViews)
    {
        _host = host;
        _log = log;
        _refreshHud = refreshHud;
        _refreshFarmViews = refreshFarmViews;
    }

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var bg = new ColorRect { Color = new Color(0.08f, 0.08f, 0.1f, 0.97f) };
        AddChild(bg);
        bg.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var box = new VBoxContainer();
        AddChild(box);
        box.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        box.OffsetLeft = 36; box.OffsetRight = -36; box.OffsetTop = 24; box.OffsetBottom = -24;
        box.AddThemeConstantOverride("separation", 2);
        var head = new Label { Text = "鱼泽 · 下竿（野钓入泽）/ 捞大留小（家养之宰）" };
        head.AddThemeFontSizeOverride("font_size", 20);
        box.AddChild(head);
        box.AddChild(new Label
        {
            Text = "（点右上角「✕ 关闭」）——捕而不杀（野鱼零蕴灵入潭·泽中自吸长大）· 鱼汛七季一至（与渔户同律）· 季末群蕴灵 ≥200 繁殖翻倍至潭容 16 · 饱和不食 1200 · 捞大留小（留一尾续繁）· 竭泽自惩——贪捞到 1 尾，恢复以年计",
            Modulate = new Color(0.7f, 0.7f, 0.7f),
        });
        var scroll = new ScrollContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        box.AddChild(scroll);
        _list = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        scroll.AddChild(_list);
        RebuildList();
    }

    private void RebuildList()
    {
        var l = _list!;
        foreach (var child in l.GetChildren()) { l.RemoveChild(child); child.QueueFree(); }
        if (!_host.IsPlayerAlive)
        {
            l.AddChild(new Label { Text = "（已身死——转世后再来。鱼泽是天地容器，鱼还在潭里）" });
            return;
        }
        var pond = _host.Pond;
        if (pond == null)
        {
            l.AddChild(new Label { Text = "（此地无泽）" });
            return;
        }

        var info = new Label
        {
            Text = _host.PondSummary(),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(640, 0),
        };
        info.AddThemeFontSizeOverride("font_size", 14);
        info.Modulate = new Color(0.72f, 0.9f, 1f);
        l.AddChild(info);

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        l.AddChild(row);
        var cast = new Button { Text = "下竿（野钓入泽·远征一息）" };
        cast.Pressed += () => Act(_host.CastRod());
        row.AddChild(cast);

        var canSlaughter = pond.FishCount > 1 && pond.FishStored.Strands >= FishPondRules.Default.SlaughterQi;
        var slaughter = new Button { Text = canSlaughter ? "捞大留小·宰一尾（220 缕入体）" : "潭中无大鱼（未熟）" };
        slaughter.Disabled = !canSlaughter;
        slaughter.Pressed += () => Act(_host.SlaughterFish());
        row.AddChild(slaughter);

        l.AddChild(new HSeparator());
        var hint = new Label
        {
            Text = "（鱼泽的引擎是繁殖不是野钓：野钓只是种子。换灵晶的卖货通道待坊市玩家侧卖接线〔⬜①〕——宰得之肉先自用养气）",
            Modulate = new Color(0.6f, 0.62f, 0.66f),
        };
        hint.AddThemeFontSizeOverride("font_size", 12);
        l.AddChild(hint);
    }

    private void Act(string result)
    {
        _log("▸ " + result);
        _refreshHud();
        _refreshFarmViews();
        RebuildList();
    }
}
