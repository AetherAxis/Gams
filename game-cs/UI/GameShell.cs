#nullable enable
using System;
using System.Linq;
using Godot;
using QiCycle.Domain.Wilds;
using Gams.CsGame.World;
using Gams.CsGame.Content;

namespace Gams.CsGame.UI;

/// <summary>
/// 游戏外壳（2026-12-30 拍板「先像游戏」——生存游戏式交互骨架）：
///   v7 主菜单（开始新游戏/继续读档/返回当前世界/退出）＋确定性重放存档
///   （种子＋玩家行动日志→user://savegame.json；读档＝预推＋重放行动还原世界账）＋HUD 顶栏
///   （年份/灵晶/灵气/血气/战力·存档/主菜单）＋TAB 背包与合成配方表＋百科参考书。
///   世界视图是可替换槽——v3/v4 换 2D/HD-2D 场景，逻辑层不动
///   （成长路线见 docs/design/game-side/01-game-shell-roadmap.md）。
/// </summary>
public partial class GameShell : Control
{
    private WorldHost _host = null!;
    private WorldHost? _pausedHost;   // 返回主菜单时世界留在内存（暂停——世界不推 tick）
    private Control? _menuOverlay;
    private bool _pendingRestore;     // 读档：预推完成后重放行动日志
    private readonly System.Collections.Generic.List<Node> _shellNodes = new();
    private Label? _hud;
    private RichTextLabel? _log;
    private Label? _ticker;   // v8 传闻 ticker（领域事件流滚播）
    private readonly System.Collections.Generic.Queue<string> _rumors = new();
    private float _rumorTimer;
    private Control? _openPanel;   // 当前浮层（背包/商店/百科）——TAB/Esc 关
    private ProgressBar? _loadingBar;
    private Label? _loadingLabel;
    private Control? _loadingOverlay;
    private bool _gameBuilt;

    public override void _Ready()
    {
        // v7 主菜单（新游戏/继续/退出）；无头冒烟直接新开局（沿用旧冒烟路径）
        if (DisplayServer.GetName() == "headless") { StartNewGame(); return; }
        ShowMainMenu();
    }

    // ══════════ v7 主菜单（新游戏 / 继续读档 / 返回当前世界 / 退出） ══════════

    private void ShowMainMenu()
    {
        if (_menuOverlay != null) return;
        var overlay = new CenterContainer();
        overlay.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        overlay.Modulate = new Color(0.05f, 0.05f, 0.08f, 1.0f);
        AddChild(overlay);
        _menuOverlay = overlay;
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 12);
        overlay.AddChild(box);
        var title = new Label { Text = "修仙录 · 荒野垦殖" };
        title.AddThemeFontSizeOverride("font_size", 32);
        box.AddChild(title);
        box.AddChild(new Label { Text = "聚居地灵田 · 坊市丹架 · 十万大山猎草兽", Modulate = new Color(0.7f, 0.7f, 0.7f) });

        if (_pausedHost != null)
            box.AddChild(MakeMenuButton($"返回当前世界（第 {_pausedHost.Year} 年）", ResumePaused));
        var save = SaveSystem.Load();
        if (save != null)
            box.AddChild(MakeMenuButton($"继续游戏（存档 · 第 {save.Year} 年 · {save.Commands.Count} 条行动）", ContinueFromSave));
        else
            box.AddChild(new Button { Text = "继续游戏（无存档）", Disabled = true, CustomMinimumSize = new Vector2(360, 38) });
        box.AddChild(MakeMenuButton("开始新游戏", StartNewGame));
        box.AddChild(MakeMenuButton("退出游戏", () => GetTree().Quit()));
        var hint = new Label
        {
            Text = "存档＝世界种子＋行动日志（读档时重放还原世界账）",
            Modulate = new Color(0.55f, 0.55f, 0.55f),
        };
        hint.AddThemeFontSizeOverride("font_size", 12);
        box.AddChild(hint);
    }

    private static Button MakeMenuButton(string text, Action onClick)
    {
        var b = new Button { Text = text, CustomMinimumSize = new Vector2(360, 38) };
        b.Pressed += onClick;
        return b;
    }

    private void CloseMenu()
    {
        if (_menuOverlay == null) return;
        RemoveChild(_menuOverlay);
        _menuOverlay.QueueFree();
        _menuOverlay = null;
    }

    private void StartNewGame()
    {
        CloseMenu();
        _pausedHost = null;
        _host = new WorldHost();
        _pendingRestore = false;
        _gameBuilt = false;
        BuildLoadingOverlay();
    }

    private void ContinueFromSave()
    {
        var save = SaveSystem.Load();
        if (save == null) return;
        CloseMenu();
        _pausedHost = null;
        _host = new WorldHost(save);
        _pendingRestore = true;
        _gameBuilt = false;
        BuildLoadingOverlay();
    }

    private void ResumePaused()
    {
        if (_pausedHost == null) return;
        CloseMenu();
        _host = _pausedHost;
        _pausedHost = null;
        _pendingRestore = false;
        _gameBuilt = false;
        BuildGame(resumed: true);
    }

    public override void _Process(double delta)
    {
        if (!_gameBuilt && _host != null)
        {
            var step = _host.PreRunStep();
            if (_loadingBar != null) _loadingBar.Value = _host.PreRunProgress;
            if (_loadingLabel != null)
            {
                var year = _host.Session.Tick / 12;
                _loadingLabel.Text = _pendingRestore
                    ? $"读取存档 · 重放世界…（第 {year} 年）"
                    : _host.Session.market == null
                        ? $"等待坊市开张…（第 {year} 年）"
                        : $"世界运转中…（第 {year} 年 · 推进 {step} 息）";
            }
            if (_host.PreRunDone)
            {
                var note = _pendingRestore ? _host.ReplayPending() : "";
                _pendingRestore = false;
                if (_loadingOverlay != null)
                {
                    RemoveChild(_loadingOverlay);
                    _loadingOverlay.QueueFree();
                    _loadingOverlay = null;
                }
                _loadingBar = null;
                _loadingLabel = null;
                BuildGame();
                if (note.Length > 0) Append("▸ " + note);
            }
            return;
        }
        if (_gameBuilt && _host != null)
        {
            foreach (var line in _host.DrainRumors(6)) _rumors.Enqueue(line);
            _rumorTimer -= (float)delta;
            if (_rumorTimer <= 0f && _ticker != null)
            {
                _ticker.Text = _rumors.Count > 0 ? "〔传闻〕" + _rumors.Dequeue() : "";
                _rumorTimer = 4f;
            }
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

    private void BuildGame(bool resumed = false)
    {
        _gameBuilt = true;
        BuildShell();
        if (resumed)
        {
            _host.DrainLog();
            Append($"▸ 回到世界（第 {_host.Year} 年 · {_host.World.Cultivators.Count} 位修士在世）");
        }
        else Append(_host.OpeningLog());
        Append(_host.AuditLine());
        RefreshHud();
        _rumors.Clear();
        foreach (var line in _host.DrainRumors(6)) _rumors.Enqueue(line);
        _rumorTimer = 0f;
    }

    private void BuildShell()
    {
        // 世界视图 v4（HD-2D 3D 场景——默认）：F 键 2D/3D 切换
        BuildWorldView();

        // HUD 顶栏（覆盖层）
        var hudRow = new HBoxContainer();
        AddChild(hudRow);
        _shellNodes.Add(hudRow);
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
        hudRow.AddChild(MakeButton("存档", ActSave));
        hudRow.AddChild(MakeButton("主菜单", ActReturnToMenu));

        // 日志（世界播报流——底部覆盖层）
        _log = new RichTextLabel { ScrollFollowing = true };
        AddChild(_log);
        _shellNodes.Add(_log);
        _log.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomWide);
        _log.OffsetTop = -190; _log.OffsetBottom = -10; _log.OffsetLeft = 12; _log.OffsetRight = -12;
        _log.Modulate = new Color(1, 1, 1, 0.92f);

        // v8 传闻 ticker（右上角·领域事件滚播——谁毙了兽、夺了田、破了境）
        _ticker = new Label
        {
            Text = "",
            Modulate = new Color(1f, 0.9f, 0.6f, 0.92f),
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            HorizontalAlignment = HorizontalAlignment.Right,
        };
        _ticker.AddThemeFontSizeOverride("font_size", 14);
        _ticker.AddThemeColorOverride("font_outline_color", Colors.Black);
        _ticker.AddThemeConstantOverride("outline_size", 4);
        AddChild(_ticker);
        _ticker.SetAnchorsAndOffsetsPreset(LayoutPreset.TopRight);
        _ticker.OffsetLeft = -460; _ticker.OffsetRight = -12; _ticker.OffsetTop = 44; _ticker.OffsetBottom = 110;
        _shellNodes.Add(_ticker);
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
                craftKind => OpenPanel(() => new CraftPanel(_host, Append, RefreshHud, craftKind)),
                () => OpenPanel(() => new FarmPanel(_host, Append, RefreshHud)),
                () => OpenPanel(() => new SocietyPanel(_host, Append, RefreshHud)));
            AddChild(_worldView3D);
            _shellNodes.Add(_worldView3D);
        }
        else
        {
            _worldView2D = new WorldView(_host, text => Append(text), RefreshHud, () => OpenPanel(BuildShopPanel),
                craftKind => OpenPanel(() => new CraftPanel(_host, Append, RefreshHud, craftKind)),
                () => OpenPanel(() => new FarmPanel(_host, Append, RefreshHud)),
                () => OpenPanel(() => new SocietyPanel(_host, Append, RefreshHud)));
            AddChild(_worldView2D);
            _shellNodes.Add(_worldView2D);
        }
    }

    // ══════════ v7 存档 / 主菜单 ══════════

    private void ActSave()
    {
        if (!_gameBuilt) return;
        var ok = SaveSystem.Write(_host.BuildSave());
        Append(ok
            ? $"▸ 存档完成（第 {_host.Year} 年 · {_host.Commands.Count} 条行动记录）"
            : "▸ 存档失败（写入 user://savegame.json 失败）");
    }

    private void ActReturnToMenu()
    {
        if (!_gameBuilt) return;
        ClosePanel();
        _pausedHost = _host;
        foreach (var n in _shellNodes)
        {
            RemoveChild(n);
            n.QueueFree();
        }
        _shellNodes.Clear();
        _worldView2D = null;
        _worldView3D = null;
        _hud = null;
        _log = null;
        _ticker = null;
        _gameBuilt = false;
        ShowMainMenu();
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
        if (pills.Count == 0)
            box.AddChild(new Label { Text = "随身丹药：无" });
        else
        {
            box.AddChild(new Label { Text = "随身丹药（〔服下〕即时服用——潜伏 12 息·宿营推进到账）：" });
            foreach (var g in pills)
            {
                var row = new HBoxContainer();
                row.AddThemeConstantOverride("separation", 8);
                box.AddChild(row);
                row.AddChild(new Label
                {
                    Text = $"{g.Key} ×{g.Count()}（{g.First().Qi.Strands} 缕/粒）",
                    SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                });
                var pillName = g.Key;
                row.AddChild(MakeButton("服下一粒", () =>
                {
                    Append("▸ " + _host.EatPillFromBag(pillName));
                    RefreshHud();
                    OpenPanel(BuildInventoryPanel);
                }));
            }
        }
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
            Append("▸ " + _host.BuyPill(input.Text));
            RefreshHud();
        }));
        var quickRow = new HBoxContainer();
        quickRow.AddThemeConstantOverride("separation", 8);
        box.AddChild(quickRow);
        quickRow.AddChild(MakeButton("买血气丹·即服（淬体）", () =>
        {
            Append("▸ " + _host.BuyAndEatBloodQi());
            RefreshHud();
        }));
        quickRow.AddChild(MakeButton("买口粮丹·即服（蕴藏）", () =>
        {
            Append("▸ " + _host.BuyAndEatRationPill());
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
