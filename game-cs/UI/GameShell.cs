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
///   ＋TAB 背包与合成配方表（content/recipes.yaml 全谱·实操在工坊地标 E 交互——v5 已接）
///   ＋百科降级为菜单参考书。世界视图是可替换槽——v3/v4 换 2D/HD-2D 场景，逻辑层不动
///   （成长路线见 docs/design/game-side/01-game-shell-roadmap.md）。
/// </summary>
public partial class GameShell : Control
{
    private readonly WorldHost _host = new();
    private Label? _hud;
    private RichTextLabel? _log;
    private Control? _openPanel;   // 当前浮层（背包/商店/百科）——TAB/Esc 关
    private ProgressBar? _loadingBar;
    private Label? _loadingLabel;
    private Control? _loadingOverlay;
    private bool _gameBuilt;

    public override void _Ready()
    {
        // v2 异步加载：先显示加载层，每帧推一步预推，完成后建游戏
        BuildLoadingOverlay();
    }

    public override void _Process(double delta)
    {
        if (!_gameBuilt)
        {
            var step = _host.PreRunStep();
            if (_loadingBar != null) _loadingBar.Value = _host.PreRunProgress;
            if (_loadingLabel != null)
            {
                var year = _host.Session.Tick / 12;
                _loadingLabel.Text = _host.Session.market == null
                    ? $"等待坊市开张…（第 {year} 年）"
                    : $"世界运转中…（第 {year} 年 · 推进 {step} 息）";
            }
            if (_host.PreRunDone)
            {
                if (_loadingOverlay != null)
                {
                    RemoveChild(_loadingOverlay);
                    _loadingOverlay.QueueFree();
                    _loadingOverlay = null;
                }
                _loadingBar = null;
                _loadingLabel = null;
                BuildGame();
            }
            return;
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is InputEventKey { Pressed: true, Keycode: Key.Tab }) TogglePanel(BuildInventoryPanel);
        else if (@event is InputEventKey { Pressed: true, Keycode: Key.Escape }) ClosePanel();
        else if (@event is InputEventKey { Pressed: true, Keycode: Key.F } && _gameBuilt)
        {
            _use3D = !_use3D;
            Append($"▸ 视图切换：{(_use3D ? "HD-2D 3D" : "2D 俯视")}");
            BuildWorldView();
        }
    }

    // ══════════ 加载层（v2 异步预推） ══════════

    private void BuildLoadingOverlay()
    {
        var overlay = new CenterContainer();
        overlay.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        overlay.Modulate = new Color(0.05f, 0.05f, 0.08f, 1.0f);
        _loadingOverlay = overlay;
        AddChild(overlay);
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 12);
        overlay.AddChild(box);
        var title = new Label { Text = "修仙录 · 荒野垦殖" };
        title.AddThemeFontSizeOverride("font_size", 28);
        box.AddChild(title);
        _loadingLabel = new Label { Text = "创世…", Modulate = new Color(0.7f, 0.7f, 0.7f) };
        box.AddChild(_loadingLabel);
        _loadingBar = new ProgressBar
        {
            MinValue = 0, MaxValue = 1, ShowPercentage = false,
            CustomMinimumSize = new Vector2(400, 20),
        };
        box.AddChild(_loadingBar);
    }

    // ══════════ 外壳布局 ══════════

    private void BuildGame()
    {
        _gameBuilt = true;
        BuildShell();
        Append(_host.OpeningLog());
        Append(_host.AuditLine());
        RefreshHud();
    }

    private void BuildShell()
    {
        // 世界视图 v4（HD-2D 3D 场景——默认）：F 键 2D/3D 切换
        BuildWorldView();

        // HUD 顶栏（覆盖层）
        var hudRow = new HBoxContainer();
        AddChild(hudRow);
        hudRow.SetAnchorsAndOffsetsPreset(LayoutPreset.TopWide);
        hudRow.OffsetLeft = 12; hudRow.OffsetTop = 8;
        hudRow.AddThemeConstantOverride("separation", 10);
        _hud = new Label { Text = "" };
        _hud.AddThemeFontSizeOverride("font_size", 16);
        _hud.AddThemeColorOverride("font_outline_color", Colors.Black);
        _hud.AddThemeConstantOverride("outline_size", 4);
        hudRow.AddChild(_hud);
        hudRow.AddChild(MakeButton("背包（TAB）", () => TogglePanel(BuildInventoryPanel)));
        hudRow.AddChild(MakeButton("百科", () => OpenPanel(BuildGuidePanel)));
        hudRow.AddChild(MakeButton("核账", () => Append("▸ " + _host.AuditLine())));
        hudRow.AddChild(MakeButton("宿营一夜", () => Append("▸ " + _host.Camp())));
        hudRow.AddChild(MakeButton("转世重开", ActRebirth));

        // 日志（世界播报流——底部覆盖层）
        _log = new RichTextLabel { ScrollFollowing = true };
        AddChild(_log);
        _log.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomWide);
        _log.OffsetTop = -190; _log.OffsetBottom = -10; _log.OffsetLeft = 12; _log.OffsetRight = -12;
        _log.Modulate = new Color(1, 1, 1, 0.92f);
    }

    private WorldView? _worldView2D;
    private WorldView3D? _worldView3D;
    private bool _use3D = true;   // v4 默认 HD-2D 3D 视图

    private void BuildWorldView()
    {
        if (_worldView2D != null) { RemoveChild(_worldView2D); _worldView2D.QueueFree(); _worldView2D = null; }
        if (_worldView3D != null) { RemoveChild(_worldView3D); _worldView3D.QueueFree(); _worldView3D = null; }
        if (_use3D)
        {
            _worldView3D = new WorldView3D(_host, text => Append(text), RefreshHud, () => OpenPanel(BuildShopPanel),
                craftKind => OpenPanel(() => new CraftPanel(_host, Append, RefreshHud, craftKind)));
            AddChild(_worldView3D);
        }
        else
        {
            _worldView2D = new WorldView(_host, text => Append(text), RefreshHud, () => OpenPanel(BuildShopPanel),
                craftKind => OpenPanel(() => new CraftPanel(_host, Append, RefreshHud, craftKind)));
            AddChild(_worldView2D);
        }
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
        _worldView3D?.SetHudVisible(false);
        _worldView2D?.SetHudVisible(false);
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
        _worldView3D?.SetHudVisible(true);
        _worldView2D?.SetHudVisible(true);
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
