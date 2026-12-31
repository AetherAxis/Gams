#nullable enable
using System;
using System.Linq;
using Godot;
using QiCycle.Domain.Wilds;
using Gams.CsGame.World;

namespace Gams.CsGame.UI;

/// <summary>
/// 矿山面板（v9·矿路切片）：自掘矿洞（正主——徒手投工/投晶下井/年满采掘）＋在役矿洞（情报）。
/// 按地点（E 交互）打开：矿山图在役矿洞前/自掘矿洞入口。
/// 规则全走领域公共 API（与 NPC 矿工同一条路）：StoneMine.InvestLabour/InvestStone/HarvestAll——
/// 一年一采（12 息·宿营推进）· 谁采归谁（在役洞各有矿工席位，年满即被先采——投彼为他人作嫁）·
/// 未开脉浅挖（工本 10 缕/枚·产出折灵晶）·开脉深采（100 缕/枚·产出灵石实物）·矿脉每采衰 1%。
/// </summary>
public partial class MinePanel : Control
{
    private readonly WorldHost _host;
    private readonly Action<string> _log;
    private readonly Action _refreshHud;
    private readonly Action _refreshMineViews;
    private VBoxContainer? _list;

    public MinePanel(WorldHost host, Action<string> log, Action refreshHud, Action refreshMineViews)
    {
        _host = host;
        _log = log;
        _refreshHud = refreshHud;
        _refreshMineViews = refreshMineViews;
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
        var head = new Label { Text = "矿山 · 自掘矿洞（投工 / 采掘）" };
        head.AddThemeFontSizeOverride("font_size", 20);
        box.AddChild(head);
        box.AddChild(new Label
        {
            Text = "（点右上角「✕ 关闭」）——一年一采（12 息·宿营推进待熟）· 谁采归谁 · 浅挖工本 10 缕/枚（开脉后深采 100 缕·产出灵石实物）· 矿脉每采衰 1%（下限 25%）· 矿不自凝（没投工就没产出）",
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
            l.AddChild(new Label { Text = "（已身死——转世后再来。矿洞是天地容器，你掘的洞还在）" });
            return;
        }
        var player = _host.Player;
        var seedQi = MineRules.Standard.SeedQiOf(player.HasStartedCultivation);
        var mode = player.HasStartedCultivation ? "深采" : "浅挖";

        var ownTitle = new Label
        {
            Text = $"自掘矿洞（你掘的——无席位绑定·投工年满自采） · 工本 {mode} {seedQi} 缕或 {seedQi} 灵晶/枚",
            Modulate = new Color(0.93f, 0.84f, 0.6f),
        };
        ownTitle.AddThemeFontSizeOverride("font_size", 15);
        l.AddChild(ownTitle);

        if (_host.PlayerMines.Count == 0)
            l.AddChild(new Label { Text = "　尚无自掘矿洞——矿山图里「可掘之处」一锹一锹掘出（远征一息）" });

        for (var i = 0; i < _host.PlayerMines.Count; i++)
        {
            var mine = _host.PlayerMines[i];
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 6);
            l.AddChild(row);
            var info = new Label
            {
                Text = _host.MineSummary(mine),
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                CustomMinimumSize = new Vector2(640, 0),
            };
            info.AddThemeFontSizeOverride("font_size", 14);
            info.Modulate = new Color(0.9f, 1f, 0.85f);
            row.AddChild(info);

            var labour = new Button { Text = $"徒手投工（{mode}·{seedQi} 缕）" };
            labour.Pressed += () => Act(_host.InvestMineLabour(mine));
            row.AddChild(labour);

            var stone = new Button { Text = $"投晶下井（{seedQi} 灵晶）" };
            stone.Pressed += () => Act(_host.InvestMineStones(mine));
            row.AddChild(stone);

            var ripe = mine.Shaft.Any(s => mine.Tick - s.InvestedTick >= MineRules.Standard.SeasonTicks);
            var harvest = new Button { Text = ripe ? "采掘" : "未熟", Disabled = mine.Shaft.Count == 0 };
            harvest.Pressed += () => Act(_host.HarvestMine(mine));
            row.AddChild(harvest);

            l.AddChild(new HSeparator());
        }

        var npcTitle = new Label
        {
            Text = "在役矿洞（各有矿工席位——年满即被先采：投彼为他人作嫁，看就好）",
            Modulate = new Color(0.75f, 0.78f, 0.85f),
        };
        npcTitle.AddThemeFontSizeOverride("font_size", 15);
        l.AddChild(npcTitle);
        foreach (var mine in _host.Mines)
        {
            if (_host.PlayerMines.Contains(mine)) continue;
            var info = new Label { Text = "　" + _host.MineSummary(mine) };
            info.AddThemeFontSizeOverride("font_size", 13);
            info.Modulate = new Color(0.72f, 0.74f, 0.78f);
            l.AddChild(info);
        }
    }

    private void Act(string result)
    {
        _log("▸ " + result);
        _refreshHud();
        _refreshMineViews();
        RebuildList();
    }
}
