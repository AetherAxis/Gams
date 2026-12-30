#nullable enable
using System;
using System.Linq;
using Godot;
using QiCycle.Domain.Wilds;
using Gams.CsGame.World;
using Gams.CsGame.Content;

namespace Gams.CsGame.UI;

/// <summary>
/// 游戏外壳 v1（2026-12-30 拍板「先像游戏」——生存游戏式交互骨架，占位视觉）：
///   HUD 顶栏（年份/灵晶/灵气/血气/战力）＋地点面板（坊市商店＝地点触发·猎林远征·宿营）
///   ＋TAB 背包与合成配方表（content/recipes.yaml 全谱——v1 展示，实操在工坊切片）
///   ＋百科降级为菜单参考书。世界视图是可替换槽——v3/v4 换 2D/HD-2D 场景，逻辑层不动
///   （成长路线见 docs/design/game-side/01-game-shell-roadmap.md）。
/// </summary>
public partial class GameShell : Control
{
    private readonly WorldHost _host = new();
    private Label? _hud;
    private RichTextLabel? _log;
    private Control? _openPanel;   // 当前浮层（背包/商店/百科）——TAB/Esc 关

    public override void _Ready()
    {
        BuildShell();
        Append(_host.OpeningLog());
        Append(_host.AuditLine());
        RefreshHud();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is InputEventKey { Pressed: true, Keycode: Key.Tab }) TogglePanel(BuildInventoryPanel);
        else if (@event is InputEventKey { Pressed: true, Keycode: Key.Escape }) ClosePanel();
    }

    // ══════════ 外壳布局 ══════════

    private void BuildShell()
    {
        var root = new VBoxContainer();
        AddChild(root);
        root.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        root.OffsetTop = 8; root.OffsetBottom = -8; root.OffsetLeft = 12; root.OffsetRight = -12;
        root.AddThemeConstantOverride("separation", 8);

        // HUD 顶栏
        var hudRow = new HBoxContainer();
        hudRow.AddThemeConstantOverride("separation", 10);
        root.AddChild(hudRow);
        _hud = new Label { Text = "" };
        _hud.AddThemeFontSizeOverride("font_size", 17);
        hudRow.AddChild(_hud);
        hudRow.AddChild(MakeButton("背包（TAB）", () => TogglePanel(BuildInventoryPanel)));
        hudRow.AddChild(MakeButton("百科", () => OpenPanel(BuildGuidePanel)));
        hudRow.AddChild(MakeButton("核账", () => Append("▸ " + _host.AuditLine())));

        var title = new Label { Text = "修仙录 · 荒野垦殖（聚居地 · 第 {0} 年）" };
        title.AddThemeFontSizeOverride("font_size", 21);
        root.AddChild(title);

        // 世界视图 v1：地点面板（占位——v3 换 2D 场景）
        var world = new PanelContainer();
        root.AddChild(world);
        world.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        var worldRow = new HBoxContainer();
        worldRow.AddThemeConstantOverride("separation", 10);
        world.AddChild(worldRow);
        worldRow.AddChild(MakeButton("🏪 坊市（开张·买卖丹药）", () => OpenPanel(BuildShopPanel)));
        worldRow.AddChild(MakeButton("🌾 采野粟（远征一息·寄售）", () => Act(_host.GatherAndConsignYeSu)));
        worldRow.AddChild(MakeButton("🐗 兽情（远征一息）", () => Act(_host.BeastReport)));
        worldRow.AddChild(MakeButton("⚔ 猎杀最弱兽（远征一息）", () => Act(_host.HuntWeakest)));
        worldRow.AddChild(MakeButton("💤 宿营一夜（世界推 12 息）", () => Act(_host.Camp)));
        worldRow.AddChild(MakeButton("☠ 转世重开", ActRebirth));

        // 日志（世界播报流）
        _log = new RichTextLabel { SizeFlagsVertical = Control.SizeFlags.ExpandFill, ScrollFollowing = true };
        root.AddChild(_log);
        _log.SizeFlagsStretchRatio = 0.6f;
    }

    private void Act(Func<string> action)
    {
        Append("▸ " + action());
        RefreshHud();
    }

    private void ActRebirth()
    {
        if (_host.IsPlayerAlive) { Append("▸ 你还活着——无需转世"); return; }
        Append("▸ " + _host.Rebirth());
        RefreshHud();
    }

    private void RefreshHud()
        => _hud!.Text = _host.IsPlayerAlive
            ? $"第 {_host.Year} 年 ｜ {_host.Player.LiquidStones} 灵晶 ｜ 灵气 {_host.Player.Qi.Strands} ｜ 血气 {_host.Player.BloodPower} ｜ 战力 {_host.World.StrengthOf(_host.Player)}"
            : $"第 {_host.Year} 年 ｜ 你已身死（袋落原地）——「转世重开」再入轮回";

    private void Append(string text)
    {
        if (text.Length == 0) return;
        _log!.AppendText(text + "\n");
        GD.Print(text);
    }

    // ══════════ 浮层管理 ══════════

    private void OpenPanel(Func<Control> build)
    {
        ClosePanel();
        _openPanel = build();
        AddChild(_openPanel);
    }

    private void TogglePanel(Func<Control> build)
    {
        if (_openPanel != null) ClosePanel();
        else OpenPanel(build);
    }

    private void ClosePanel()
    {
        if (_openPanel == null) return;
        _openPanel.QueueFree();
        _openPanel = null;
    }

    // ══════════ 背包＋合成配方（TAB） ══════════

    private Control BuildInventoryPanel()
    {
        var (overlay, box) = BuildOverlay("背包 · 合成配方");
        var p = _host.Player;
        box.AddChild(new Label
        {
            Text = _host.IsPlayerAlive
                ? $"灵晶 {p.LiquidStones} ｜ 随身灵气 {p.Qi.Strands} 缕 ｜ 血气 {p.BloodPower} ｜ 战力 {_host.World.StrengthOf(p)}"
                : "（已身死——转世重开后再看背包）"
        });
        var pills = p.Pills.GroupBy(x => x.Name).ToList();
        box.AddChild(new Label
        {
            Text = pills.Count == 0 ? "随身丹药：无" : "随身丹药：" + string.Join(" · ", pills.Select(g => $"{g.Key}×{g.Count()}（{g.First().Qi.Strands} 缕/粒）"))
        });
        box.AddChild(new HSeparator());
        box.AddChild(new Label { Text = "合成配方（全谱 43 方——TAB 查看·实操在工坊〔丹房/器坊〕切片接入）：" });
        var recipes = new RichTextLabel { SizeFlagsVertical = Control.SizeFlags.ExpandFill, ScrollFollowing = false };
        box.AddChild(recipes);
        foreach (var r in GameContent.Recipes)
            recipes.AppendText($"〔{r.Craft}〕{r.Product}（{r.Grade}阶）· {r.Ingredients} · 手艺 {r.Mastery}\n");
        return overlay;
    }

    // ══════════ 坊市商店（地点触发） ══════════

    private Control BuildShopPanel()
    {
        var (overlay, box) = BuildOverlay("坊市 · 丹架（纯交易场所——买家付款当笔全归卖家）");
        var market = _host.Market;
        if (market == null)
        {
            box.AddChild(new Label { Text = "（坊市尚未开张——荒年自产自销）" });
            return overlay;
        }
        var shelf = market.PillShelf.GroupBy(p => p.Name).OrderBy(g => g.Key).ToList();
        var listing = new RichTextLabel { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        box.AddChild(listing);
        listing.AppendText("在架：\n");
        foreach (var g in shelf)
            listing.AppendText($"  {g.Key} ×{g.Count()} · 价 {ChiefMarket.PriceOfPill(AlchemyRules.Standard, g.First())} 灵晶\n");

        var buyRow = new HBoxContainer();
        buyRow.AddThemeConstantOverride("separation", 8);
        box.AddChild(buyRow);
        var input = new LineEdit { Text = "纳气丹", CustomMinimumSize = new Vector2(160, 0) };
        buyRow.AddChild(input);
        buyRow.AddChild(MakeButton("买入一粒", () =>
        {
            var pill = market.BuyPill(_host.Player, input.Text);
            Append(pill == null
                ? $"▸ 坊市：{input.Text} 无货或灵晶不足"
                : $"▸ 买入 {pill.Name}（{pill.Qi.Strands} 缕·随身）——服下请在猎林行动后宿营蕴藏");
            RefreshHud();
        }));
        box.AddChild(new Label { Text = $"你的灵晶 {_host.Player.LiquidStones} ｜ 寄售在队（野粟 FIFO——回款以年计，长线零钱）" });
        return overlay;
    }

    // ══════════ 百科（菜单参考书） ══════════

    private Control BuildGuidePanel()
    {
        var overlay = new Control();
        overlay.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var guide = new GuideBrowser();
        overlay.AddChild(guide);
        guide.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var back = new Button { Text = "← 返回游戏（Esc）" };
        overlay.AddChild(back);
        back.SetAnchorsAndOffsetsPreset(LayoutPreset.TopRight);
        back.Pressed += ClosePanel;
        return overlay;
    }

    private (Control overlay, VBoxContainer box) BuildOverlay(string title)
    {
        var overlay = new Control();
        overlay.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        overlay.Modulate = new Color(0.08f, 0.08f, 0.1f, 0.97f);
        var box = new VBoxContainer();
        overlay.AddChild(box);
        box.SetAnchorsAndOffsetsPreset(LayoutPreset.Center);
        box.OffsetTop = -300; box.OffsetBottom = 300; box.OffsetLeft = -420; box.OffsetRight = 420;
        box.AddThemeConstantOverride("separation", 6);
        var head = new Label { Text = title };
        head.AddThemeFontSizeOverride("font_size", 20);
        box.AddChild(head);
        box.AddChild(new Label { Text = "（TAB / Esc 关闭）", Modulate = new Color(0.7f, 0.7f, 0.7f) });
        return (overlay, box);
    }

    private static Button MakeButton(string text, Action onClick)
    {
        var b = new Button { Text = text };
        b.Pressed += onClick;
        return b;
    }
}
