#nullable enable
using System;
using System.Linq;
using Godot;
using QiCycle.Domain.Mortals;
using QiCycle.Domain.Wilds;
using Gams.CsGame.World;

namespace Gams.CsGame.UI;

/// <summary>
/// 灵田面板（v6·田与社切片）：聚居地灵田的正主——下种/收成/夺田/雇佃/退佃。
/// 按地点（E 交互）打开：聚居地「灵田」地标或药园田垄旁。
/// 每块田一行：田名（作物·种苗价·季长）· 主/佃 · 株数（熟株）＋按钮
/// → Plant/HarvestAll/SeizeLand/HireTenant/ClearTenant（领域规则全走：
/// 下种即占·一年一熟·夺产不夺命·同田 12 息冷却·佃五主五）。
/// </summary>
public partial class FarmPanel : Control
{
    private readonly WorldHost _host;
    private readonly Action<string> _log;
    private readonly Action _refreshHud;
    private VBoxContainer? _list;

    public FarmPanel(WorldHost host, Action<string> log, Action refreshHud)
    {
        _host = host;
        _log = log;
        _refreshHud = refreshHud;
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
        var head = new Label { Text = "灵田 · 下种 / 收成 / 夺田 / 雇佃" };
        head.AddThemeFontSizeOverride("font_size", 20);
        box.AddChild(head);
        box.AddChild(new Label
        {
            Text = "（点右上角「✕ 关闭」/ Esc 关闭）——下种即占（无主田播种即成主）· 一年一熟（12 息·宿营推进）· 夺产不夺命 · 佃五主五",
            Modulate = new Color(0.7f, 0.7f, 0.7f)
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
        var player = _host.Player;
        if (!_host.IsPlayerAlive) { l.AddChild(new Label { Text = "（已身死——转世后再来）" }); return; }

        var plots = _host.Plots;
        for (var i = 0; i < plots.Count; i++)
        {
            var plot = plots[i];
            var holder = _host.HolderOf(plot);
            var tenant = _host.TenantOf(plot);
            var mine = holder != null && holder.Id == player.Id;
            var free = holder == null;
            var ripe = plot.Crops.Any(c => plot.Tick - c.PlantedTick >= c.SeasonTicks);

            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 6);
            l.AddChild(row);
            var info = new Label
            {
                Text = _host.PlotSummary(plot),
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                CustomMinimumSize = new Vector2(640, 0),
            };
            info.AddThemeFontSizeOverride("font_size", 14);
            info.Modulate = mine ? new Color(0.8f, 1f, 0.8f) : free ? new Color(0.9f, 0.9f, 1f) : new Color(0.85f, 0.85f, 0.85f);
            row.AddChild(info);

            var plant = new Button
            {
                Text = free ? "下种（占田）" : "下种一株",
                Disabled = !(mine || free) || plot.Crops.Count >= FarmRules.Standard.PlotCapacity,
            };
            var p = plot;
            plant.Pressed += () => Act(_host.Plant(p));
            row.AddChild(plant);

            var harvest = new Button { Text = ripe ? "收成" : "未熟", Disabled = plot.Crops.Count == 0 };
            harvest.Pressed += () => Act(_host.Harvest(p));
            row.AddChild(harvest);

            if (!mine && holder != null)
            {
                var seize = new Button { Text = "夺田" };
                seize.Pressed += () => Act(_host.SeizePlot(p));
                row.AddChild(seize);
            }

            if (mine)
            {
                if (tenant != null)
                {
                    var clear = new Button { Text = $"退佃（{tenant.LedgerName}）" };
                    clear.Pressed += () => Act(_host.ClearTenant(p));
                    row.AddChild(clear);
                }
                else
                {
                    var weakest = _host.Neighbors.OrderBy(m => _host.World.StrengthOf(m)).FirstOrDefault();
                    var hire = new Button
                    {
                        Text = weakest == null ? "雇佃" : $"雇佃（{weakest.LedgerName}）",
                        Disabled = weakest == null,
                    };
                    if (weakest != null)
                    {
                        Cultivator target = weakest;
                        hire.Pressed += () => Act(_host.HireTenant(p, target));
                    }
                    row.AddChild(hire);
                }
            }

            l.AddChild(new HSeparator());
        }
    }

    private void Act(string result)
    {
        _log("▸ " + result);
        _refreshHud();
        RebuildList();
    }
}
