#nullable enable
using System;
using System.Linq;
using Godot;
using QiCycle.Domain.Wilds;
using Gams.CsGame.World;

namespace Gams.CsGame.UI;

/// <summary>
/// 坊市面板（v12·玩家侧卖）：丹架买入（点选代手输）＋寄售卖出（随身灵气折货品上架——
/// 与 NPC 卖货同一条路：SellGoodsOrConsignInUnits）＋寄售在途（FIFO·回款以年计）。
/// 按地点（E 交互）打开：聚居地坊市。纯交易场所口径：买家付款全归卖家（市不垫灵晶不截留）。
/// 平价 1 缕灵气＝1 灵晶——卖什么货都同价；挂单（喊价撮合）仍待接（⬜）。
/// </summary>
public partial class ShopPanel : Control
{
    private readonly WorldHost _host;
    private readonly Action<string> _log;
    private readonly Action _refreshHud;
    private VBoxContainer? _list;

    public ShopPanel(WorldHost host, Action<string> log, Action refreshHud)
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
        var head = new Label { Text = $"坊市 · 丹架买入 / 寄售卖出（你的灵晶 {_host.Player.LiquidStones}）" };
        head.AddThemeFontSizeOverride("font_size", 20);
        box.AddChild(head);
        box.AddChild(new Label
        {
            Text = "（点右上角「✕ 关闭」）——纯交易场所：买家付款全归卖家（市不垫灵晶不截留）· 寄售＝货入仓代卖·FIFO 回款以年计（宿营推进的夜里成交）· 平价 1 缕灵气＝1 灵晶",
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
        var market = _host.Market;
        if (market == null)
        {
            l.AddChild(new Label { Text = "（坊市尚未开张——荒年自产自销）" });
            return;
        }
        if (!_host.IsPlayerAlive)
        {
            l.AddChild(new Label { Text = "（已身死——转世后再来。你的在途寄售还在架上）" });
            return;
        }
        var player = _host.Player;

        // ── 买入 · 丹架（点选——替代旧手输丹名）──
        AddSection(l, "买入 · 丹架", new Color(0.85f, 0.9f, 1f));
        var shelf = market.PillShelf.GroupBy(p => p.Name).OrderBy(g => g.Key).ToList();
        if (shelf.Count == 0)
            l.AddChild(new Label { Text = "　丹架空置（等丹师上架——工坊合炼即寄售）" });
        foreach (var g in shelf)
        {
            var row = MakeRow(l);
            var info = new Label
            {
                Text = $"{g.Key} ×{g.Count()} · 价 {ChiefMarket.PriceOfPill(AlchemyRules.Standard, g.First())} 灵晶/粒",
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                CustomMinimumSize = new Vector2(560, 0),
            };
            info.AddThemeFontSizeOverride("font_size", 14);
            row.AddChild(info);
            var name = g.Key;
            AddButton(row, "买入一粒", () => Act(_host.BuyPill(name)));
        }
        var quick = MakeRow(l);
        AddButton(quick, "买血气丹·即服（淬体）", () => Act(_host.BuyAndEatBloodQi()));
        AddButton(quick, "买口粮丹·即服（蕴藏）", () => Act(_host.BuyAndEatRationPill()));

        l.AddChild(new HSeparator());

        // ── 卖出 · 寄售（随身灵气折货品上架——与 NPC 卖货同一条路）──
        AddSection(l, $"卖出 · 寄售（随身灵气 {player.Qi.Strands} 缕——收成/渔获/猎料先入体）", new Color(0.93f, 0.84f, 0.6f));
        foreach (var family in GoodCatalog.Raw.GroupBy(u => u.Family))
        {
            foreach (var u in family)
            {
                var roomUnits = market.GranaryCapUnitsOf(u.Crop) - market.GranaryUnitsOf(u.Crop);
                var canOne = player.Qi.Strands >= u.QiPerUnit && roomUnits >= 1;
                var allUnits = Math.Min(player.Qi.Strands / u.QiPerUnit, roomUnits);
                var row = MakeRow(l);
                var info = new Label
                {
                    Text = $"{u.Crop}（{u.Family}·{u.Unit}含灵 {u.QiPerUnit} 缕·平价 {u.QiPerUnit} 灵晶）· 仓 {market.GranaryUnitsOf(u.Crop)}/{market.GranaryCapUnitsOf(u.Crop)}",
                    SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                    CustomMinimumSize = new Vector2(560, 0),
                };
                info.AddThemeFontSizeOverride("font_size", 13);
                info.Modulate = canOne ? new Color(0.9f, 0.92f, 0.96f) : new Color(0.62f, 0.64f, 0.68f);
                row.AddChild(info);
                var crop = u.Crop;
                var one = new Button { Text = $"寄售 1 {u.Unit}", Disabled = !canOne };
                one.Pressed += () => Act(_host.SellGoodsAtMarket(crop, 1));
                row.AddChild(one);
                var all = new Button
                {
                    Text = allUnits > 1 ? $"全部寄售（{allUnits} {u.Unit}）" : "全部寄售",
                    Disabled = allUnits < 1,
                };
                all.Pressed += () => Act(_host.SellGoodsAtMarket(crop, allUnits));
                row.AddChild(all);
            }
        }

        l.AddChild(new HSeparator());

        // ── 寄售在途（FIFO——回款以年计，宿营的夜里成交入账）──
        AddSection(l, "寄售在途（FIFO·买家成交时全款归你——宿营推进的夜里成交）", new Color(0.7f, 0.85f, 0.8f));
        var anyTransit = false;
        foreach (var u in GoodCatalog.Raw)
        {
            var strands = market.ConsignedStrandsOf(player, u.Crop);
            if (strands <= 0) continue;
            anyTransit = true;
            var info = new Label
            {
                Text = $"　{u.Crop} {GoodCatalog.UnitsIn(u.Crop, strands)} {u.Unit}在途（含灵 {strands} 缕·值 {strands} 灵晶）",
            };
            info.AddThemeFontSizeOverride("font_size", 13);
            info.Modulate = new Color(0.75f, 0.9f, 0.85f);
            l.AddChild(info);
        }
        if (!anyTransit)
            l.AddChild(new Label { Text = "　（无在途寄售——采成株野粟/收成/宰鱼后寄售，回款走这里）" });
    }

    private static void AddSection(VBoxContainer l, string title, Color color)
    {
        var label = new Label { Text = title, Modulate = color };
        label.AddThemeFontSizeOverride("font_size", 15);
        l.AddChild(label);
    }

    private static HBoxContainer MakeRow(VBoxContainer l)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 6);
        l.AddChild(row);
        return row;
    }

    private void AddButton(HBoxContainer row, string text, Action onClick)
    {
        var b = new Button { Text = text };
        b.Pressed += onClick;
        row.AddChild(b);
    }

    private void Act(string result)
    {
        _log("▸ " + result);
        _refreshHud();
        RebuildList();
    }
}
