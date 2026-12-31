#nullable enable
using System;
using System.Linq;
using Godot;
using QiCycle.Domain.Wilds;
using Gams.CsGame.World;
using Gams.CsGame.Content;
using Gams.CsGame.Platform;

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
    private WorldHost? _warmHost;     // 主菜单后台预热的世界（点「开始新游戏」时若已就绪直接进场）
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
    private TouchControls? _touchControls;
    private Button? _panelCloseBtn;
    private bool _gameBuilt;
    private UiLayout _layout = null!;
    private HBoxContainer? _hudRow;
    // Godot 通用 UI 分层：HUD/浮层/触控层放进独立 CanvasLayer，2D 世界 Camera2D 不再平移界面。
    private readonly CanvasLayer _uiLayer = new() { Layer = 10 };
    private readonly Control _uiRoot = new();

    public override void _Ready()
    {
        _layout = UiLayout.Create(DeviceProfile.Current);
        Theme = GameFont.CreateTheme();
        _uiRoot.Theme = Theme;
        _uiRoot.MouseFilter = MouseFilterEnum.Ignore;
        _uiLayer.AddChild(_uiRoot);
        AddChild(_uiLayer);
        _uiRoot.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        // v7 主菜单（新游戏/继续/退出）；无头冒烟直接新开局（沿用旧冒烟路径）
        if (DisplayServer.GetName() == "headless") { StartNewGame(); return; }
        ShowMainMenu();
    }

    // ══════════ v7 主菜单（新游戏 / 继续读档 / 返回当前世界 / 退出） ══════════

    private void ShowMainMenu()
    {
        if (_menuOverlay != null) return;
        var backdrop = new ColorRect { Color = new Color(0.05f, 0.05f, 0.08f, 1.0f) };
        backdrop.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _uiRoot.AddChild(backdrop);
        _menuOverlay = backdrop;
        var overlay = new CenterContainer();
        overlay.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        backdrop.AddChild(overlay);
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
        {
            var disabled = new Button { Text = "继续游戏（无存档）", Disabled = true };
            _layout.StyleMenuButton(disabled);
            box.AddChild(disabled);
        }
        box.AddChild(MakeMenuButton("开始新游戏", StartNewGame));
        box.AddChild(MakeMenuButton("退出游戏", () => GetTree().Quit()));
        var hint = new Label
        {
            Text = "存档＝世界种子＋行动日志（读档时重放还原世界账）",
            Modulate = new Color(0.55f, 0.55f, 0.55f),
        };
        hint.AddThemeFontSizeOverride("font_size", 12);
        box.AddChild(hint);
        EnsureWarmHost();
    }

    /// <summary>主菜单期间后台预热「新游戏」世界——点开始新游戏时若已推演完则直接进场（无加载等待）。</summary>
    private void EnsureWarmHost()
    {
        if (DisplayServer.GetName() == "headless") return;
        if (_warmHost != null) return;
        _warmHost = new WorldHost();
        _warmHost.StartPreRunBackground();
    }

    private Button MakeMenuButton(string text, Action onClick)
    {
        var b = new Button { Text = text };
        _layout.StyleMenuButton(b);
        b.Pressed += onClick;
        return b;
    }

    private void CloseMenu()
    {
        if (_menuOverlay == null) return;
        _menuOverlay.GetParent()?.RemoveChild(_menuOverlay);
        _menuOverlay.QueueFree();
        _menuOverlay = null;
    }

    private void StartNewGame()
    {
        CloseMenu();
        _pausedHost = null;
        _pendingRestore = false;
        _gameBuilt = false;
        if (_warmHost != null) { _host = _warmHost; _warmHost = null; }
        else _host = new WorldHost();
        if (DisplayServer.GetName() == "headless")
        {
            // 无头冒烟：同步预推（`--quit-after` 按帧计，必须在一帧内完成）
            while (!_host.PreRunDone) _host.PreRunStep();
            BuildGame();
            return;
        }
        if (_host.PreRunDone)
        {
            // 预热完毕：直接进游戏界面，不弹加载层
            BuildGame();
            return;
        }
        _host.StartPreRunBackground();
        BuildLoadingOverlay();
    }

    private void ContinueFromSave()
    {
        var save = SaveSystem.Load();
        if (save == null) return;
        CloseMenu();
        _pausedHost = null;
        _pendingRestore = true;
        _gameBuilt = false;
        if (_warmHost != null && _warmHost.Seed == save.Seed && _warmHost.Commands.Count == 0)
        {
            // 复用主菜单预热中的世界（同种子、尚未玩过）：挂上读档日志，推演完直接重放
            _host = _warmHost;
            _warmHost = null;
            _host.AttachReplay(save);
        }
        else
        {
            _host = new WorldHost(save);
            _host.StartPreRunBackground();
        }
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
            if (_loadingBar != null) _loadingBar.Value = _host.PreRunProgress;
            if (_loadingLabel != null)
            {
                var year = _host.PreRunYear;
                _loadingLabel.Text = _pendingRestore
                    ? $"读取存档 · 重放世界…（第 {year} / {_host.PreRunTargetYear} 年）"
                    : !_host.PreRunMarketOpen
                        ? $"开市前夜…（第 {year} / {_host.PreRunTargetYear} 年）"
                        : $"正在进入世界…（第 {year} / {_host.PreRunTargetYear} 年）";
            }
            if (_host.PreRunDone)
            {
                if (_host.PreRunError != null)
                {
                    GD.PrintErr("[预演失败] " + _host.PreRunError);
                    Append("▸ 世界预演失败：" + _host.PreRunError.Message);
                }
                var note = _pendingRestore ? _host.ReplayPending() : "";
                _pendingRestore = false;
                if (_loadingOverlay != null)
                {
                    _loadingOverlay.GetParent()?.RemoveChild(_loadingOverlay);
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
        if (@event.IsActionPressed("toggle_inventory")) TogglePanel(BuildInventoryPanel);
        else if (@event.IsActionPressed("ui_cancel")) ClosePanel();
        else if (@event.IsActionPressed("toggle_view") && _gameBuilt) ToggleView();
    }

    private void ToggleView()
    {
        if (!_gameBuilt || _openPanel != null) return;
        _use3D = !_use3D;
        Append($"▸ 视图切换：{(_use3D ? "HD-2D 3D" : "2D 俯视")}");
        BuildWorldView();
    }

    // ══════════ 加载层（v2 异步预推） ══════════

    private void BuildLoadingOverlay()
    {
        var backdrop = new ColorRect { Color = new Color(0.05f, 0.05f, 0.08f, 1.0f) };
        backdrop.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _loadingOverlay = backdrop;
        _uiRoot.AddChild(backdrop);
        var overlay = new CenterContainer();
        overlay.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        backdrop.AddChild(overlay);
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

    private const int LogSidebarWidth = 320;
    private bool _logOpen = true;
    private Control? _logSidebar;
    private Button? _logCollapsedBtn;

    private void BuildShell()
    {
        // 移动端触控层（--touch 桌面预览或真实触屏）：先建好并交给世界视图提示交互就绪
        if (_layout.ShowTouchControls)
        {
            _touchControls = new TouchControls(ToggleView);
            _uiRoot.AddChild(_touchControls);
            _shellNodes.Add(_touchControls);
            _touchControls.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        }

        // 世界视图 v4（HD-2D 3D 场景——默认）：F 键 / 视角键 2D/3D 切换
        BuildWorldView();

        // HUD 顶栏（覆盖层·右侧给日志栏留位）
        var hudRow = new HBoxContainer();
        _hudRow = hudRow;
        _uiRoot.AddChild(hudRow);
        _shellNodes.Add(hudRow);
        hudRow.SetAnchorsAndOffsetsPreset(LayoutPreset.TopWide);
        hudRow.OffsetLeft = 12; hudRow.OffsetRight = -LogSidebarWidth - 8; hudRow.OffsetTop = 8;
        hudRow.AddThemeConstantOverride("separation", _layout.HudSeparation);
        hudRow.AddThemeFontSizeOverride("font_size", _layout.HudFontSize);
        _hud = new Label { Text = "" };
        _hud.AddThemeFontSizeOverride("font_size", _layout.HudFontSize);
        _hud.AddThemeColorOverride("font_outline_color", Colors.Black);
        _hud.AddThemeConstantOverride("outline_size", 4);
        _hud.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        hudRow.AddChild(_hud);
        hudRow.AddChild(MakeButton(_layout.HudInventoryText, () => TogglePanel(BuildInventoryPanel)));
        hudRow.AddChild(MakeButton("百科", () => OpenPanel(BuildGuidePanel)));
        hudRow.AddChild(MakeButton("核账", () => Append("▸ " + _host.AuditLine())));
        hudRow.AddChild(MakeButton(_layout.HudCampText, () => Append("▸ " + _host.Camp())));
        hudRow.AddChild(MakeButton(_layout.HudRebirthText, ActRebirth));
        hudRow.AddChild(MakeButton("存档", ActSave));
        hudRow.AddChild(MakeButton(_layout.HudMenuText, ActReturnToMenu));

        // 日志专用侧栏（右侧固定面板·不遮挡世界主画面；3D 相机会把视野中心左移让出侧栏）
        var sidebar = new PanelContainer();
        _uiRoot.AddChild(sidebar);
        _shellNodes.Add(sidebar);
        sidebar.AnchorLeft = 1; sidebar.AnchorRight = 1; sidebar.AnchorTop = 0; sidebar.AnchorBottom = 1;
        sidebar.OffsetLeft = -LogSidebarWidth; sidebar.OffsetRight = 0; sidebar.OffsetTop = 0; sidebar.OffsetBottom = 0;
        sidebar.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = new Color(0.035f, 0.05f, 0.06f, 0.90f),
            BorderWidthLeft = 2,
            BorderColor = new Color(0.62f, 0.52f, 0.30f, 0.65f),
            CornerRadiusTopLeft = 10,
            ContentMarginLeft = 10, ContentMarginRight = 10,
            ContentMarginTop = 10, ContentMarginBottom = 10,
        });
        _logSidebar = sidebar;
        var sidebarBox = new VBoxContainer();
        sidebarBox.AddThemeConstantOverride("separation", 6);
        sidebar.AddChild(sidebarBox);
        var header = new HBoxContainer();
        sidebarBox.AddChild(header);
        var logTitle = new Label { Text = "日志 · 世界播报", Modulate = new Color(0.93f, 0.84f, 0.60f) };
        logTitle.AddThemeFontSizeOverride("font_size", 15);
        header.AddChild(logTitle);
        var spacer = new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        header.AddChild(spacer);
        var collapseBtn = new Button { Text = "收起" };
        collapseBtn.AddThemeFontSizeOverride("font_size", 12);
        collapseBtn.Pressed += () => SetLogSidebarOpen(false);
        header.AddChild(collapseBtn);
        sidebarBox.AddChild(new HSeparator());
        _log = new RichTextLabel { ScrollFollowing = true, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        _log.AddThemeFontSizeOverride("normal_font_size", 12);
        _log.AddThemeFontSizeOverride("bold_font_size", 12);
        _log.Modulate = new Color(0.92f, 0.94f, 0.96f, 0.96f);
        sidebarBox.AddChild(_log);
        var logHint = new Label
        {
            Text = _layout.LogHint,
            Modulate = new Color(0.55f, 0.58f, 0.62f),
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        };
        logHint.AddThemeFontSizeOverride("font_size", 11);
        sidebarBox.AddChild(logHint);

        // 侧栏收起时右侧边缘的小按钮（随时展开）
        _logCollapsedBtn = new Button { Text = "日志", Visible = false };
        _uiRoot.AddChild(_logCollapsedBtn);
        _shellNodes.Add(_logCollapsedBtn);
        _logCollapsedBtn.AnchorLeft = 1; _logCollapsedBtn.AnchorRight = 1;
        var collapsed = _layout.LogCollapsedOffsets;
        _logCollapsedBtn.OffsetLeft = collapsed.Left;
        _logCollapsedBtn.OffsetRight = collapsed.Right;
        _logCollapsedBtn.OffsetTop = collapsed.Top;
        _logCollapsedBtn.OffsetBottom = collapsed.Bottom;
        if (_layout.LogCollapsedFontSize > 0)
            _logCollapsedBtn.AddThemeFontSizeOverride("font_size", _layout.LogCollapsedFontSize);
        _logCollapsedBtn.Pressed += () => SetLogSidebarOpen(true);

        // v8 传闻 ticker（右上角·领域事件滚播——右侧日志栏以内）
        _ticker = new Label
        {
            Text = "",
            Modulate = new Color(1f, 0.9f, 0.6f, 0.92f),
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            HorizontalAlignment = HorizontalAlignment.Right,
        };
        _ticker.AddThemeFontSizeOverride("font_size", 13);
        _ticker.AddThemeColorOverride("font_outline_color", Colors.Black);
        _ticker.AddThemeConstantOverride("outline_size", 4);
        _uiRoot.AddChild(_ticker);
        _ticker.SetAnchorsAndOffsetsPreset(LayoutPreset.TopRight);
        _ticker.OffsetLeft = -LogSidebarWidth - 440; _ticker.OffsetRight = -LogSidebarWidth - 12;
        _ticker.OffsetTop = 44; _ticker.OffsetBottom = 108;
        _shellNodes.Add(_ticker);

        // 手机端默认收起日志栏，把画面让给世界与触屏操作；随时点右缘「日志」展开。
        SetLogSidebarOpen(_layout.LogSidebarDefaultOpen);
    }

    /// <summary>日志侧栏开合：展开占右侧 320px（3D 视野中心同步左移）；收起只留右缘「日志」小按钮。</summary>
    private void SetLogSidebarOpen(bool open)
    {
        _logOpen = open;
        if (_logSidebar != null) _logSidebar.Visible = open;
        if (_logCollapsedBtn != null) _logCollapsedBtn.Visible = !open;
        var inset = open ? LogSidebarWidth : 0f;
        _worldView3D?.SetRightInset(inset);
        _touchControls?.SetRightInset(inset);
        // HUD 与传闻 ticker 同步让位/回收右侧空间（手机端日志展开时顶栏不被侧栏压住）。
        if (_hudRow != null) _hudRow.OffsetRight = open ? -LogSidebarWidth - 8 : -8;
        if (_ticker != null)
        {
            var right = open ? -LogSidebarWidth - 12 : -12;
            _ticker.OffsetRight = right;
            _ticker.OffsetLeft = right - 428f;
        }
    }

    private WorldView? _worldView2D;
    private WorldView3D? _worldView3D;
    private Control? _vignette;
    private bool _use3D = true;   // v4 默认 HD-2D 3D 视图

    private void BuildWorldView()
    {
        if (_worldView2D != null) { RemoveChild(_worldView2D); _worldView2D.QueueFree(); _worldView2D = null; }
        if (_worldView3D != null) { RemoveChild(_worldView3D); _worldView3D.QueueFree(); _worldView3D = null; }
        if (_vignette != null)
        {
            _shellNodes.Remove(_vignette);
            _vignette.GetParent()?.RemoveChild(_vignette);
            _vignette.QueueFree();
            _vignette = null;
        }
        if (_use3D)
        {
            _worldView3D = new WorldView3D(_host, text => Append(text), RefreshHud, () => OpenPanel(BuildShopPanel),
                craftKind => OpenPanel(() => new CraftPanel(_host, Append, RefreshHud, craftKind)),
                () => OpenPanel(() => new FarmPanel(_host, Append, RefreshHud)),
                () => OpenPanel(() => new SocietyPanel(_host, Append, RefreshHud)),
                OpenMinePanel, OpenFishPanel, _layout, _touchControls);
            AddChild(_worldView3D);
            MoveChild(_worldView3D, 0);
            _shellNodes.Add(_worldView3D);
            // HD-2D 屏幕暗角（只压四周边缘·不挡交互）
            _vignette = new TextureRect
            {
                Texture = Hd2DArt.VignetteTexture(),
                StretchMode = TextureRect.StretchModeEnum.Scale,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            _vignette.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            _uiRoot.AddChild(_vignette);
            _uiRoot.MoveChild(_vignette, 0);
            _shellNodes.Add(_vignette);
        }
        else
        {
            _worldView2D = new WorldView(_host, text => Append(text), RefreshHud, () => OpenPanel(BuildShopPanel),
                craftKind => OpenPanel(() => new CraftPanel(_host, Append, RefreshHud, craftKind)),
                () => OpenPanel(() => new FarmPanel(_host, Append, RefreshHud)),
                () => OpenPanel(() => new SocietyPanel(_host, Append, RefreshHud)),
                OpenMinePanel, OpenFishPanel, _layout, _touchControls);
            AddChild(_worldView2D);
            MoveChild(_worldView2D, 0);
            _shellNodes.Add(_worldView2D);
        }
    }

    // ══════════ v9 矿路（矿山图→MinePanel） ══════════

    private void OpenMinePanel()
        => OpenPanel(() => new MinePanel(_host, Append, RefreshHud, RefreshMineViews));

    /// <summary>矿务面板动作后刷新矿山图（在役/自掘标签与可掘之处——玩家原地不动）。</summary>
    private void RefreshMineViews()
    {
        _worldView3D?.RefreshMineEntities();
        _worldView2D?.RefreshMineEntities();
    }

    // ══════════ v11 渔路（药园鱼泽→FishPanel） ══════════

    private void OpenFishPanel()
        => OpenPanel(() => new FishPanel(_host, Append, RefreshHud, RefreshFarmViews));

    /// <summary>鱼泽面板动作后刷新药园图（鱼泽标签随账更新——玩家原地不动）。</summary>
    private void RefreshFarmViews()
    {
        _worldView3D?.RefreshFarmEntities();
        _worldView2D?.RefreshFarmEntities();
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
        _touchControls?.SetEnabled(false);
        _pausedHost = _host;
        foreach (var n in _shellNodes)
        {
            n.GetParent()?.RemoveChild(n);
            n.QueueFree();
        }
        _shellNodes.Clear();
        _worldView2D = null;
        _worldView3D = null;
        _vignette = null;
        _hud = null;
        _log = null;
        _logSidebar = null;
        _logCollapsedBtn = null;
        _logOpen = _layout.LogSidebarDefaultOpen;
        _ticker = null;
        _hudRow = null;
        _touchControls = null;
        _panelCloseBtn = null;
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
        _uiRoot.AddChild(_openPanel);
        // 触屏没有 Esc：所有浮层右上角固定一个可点关闭键（同时覆盖键盘 Esc）。
        _panelCloseBtn = MakePanelCloseButton();
        _uiRoot.AddChild(_panelCloseBtn);
        _touchControls?.SetEnabled(false);
        _worldView3D?.SetHudVisible(false);
        _worldView2D?.SetHudVisible(false);
        SetShellChromeVisible(false);
    }

    /// <summary>浮层打开时收起顶栏/日志/传闻，既避免叠印，也防止关闭键与底下 HUD 按钮重叠误触。</summary>
    private void SetShellChromeVisible(bool visible)
    {
        if (_hudRow != null) _hudRow.Visible = visible;
        if (_ticker != null) _ticker.Visible = visible;
        if (_logSidebar != null) _logSidebar.Visible = visible && _logOpen;
        if (_logCollapsedBtn != null) _logCollapsedBtn.Visible = visible && !_logOpen;
    }

    private Button MakePanelCloseButton()
    {
        var b = new Button { Text = "✕ 关闭" };
        b.AnchorLeft = 1; b.AnchorRight = 1; b.AnchorTop = 0; b.AnchorBottom = 0;
        b.OffsetLeft = -144; b.OffsetRight = -16; b.OffsetTop = 12; b.OffsetBottom = 60;
        b.AddThemeFontSizeOverride("font_size", 18);
        b.AddThemeStyleboxOverride("normal", new StyleBoxFlat
        {
            BgColor = new Color(0.12f, 0.14f, 0.17f, 0.94f),
            BorderWidthLeft = 1, BorderWidthRight = 1, BorderWidthTop = 1, BorderWidthBottom = 1,
            BorderColor = new Color(0.75f, 0.62f, 0.34f, 0.8f),
            CornerRadiusTopLeft = 8, CornerRadiusTopRight = 8,
            CornerRadiusBottomLeft = 8, CornerRadiusBottomRight = 8,
        });
        b.Pressed += ClosePanel;
        return b;
    }

    private void TogglePanel(Func<Control> build)
    {
        if (_openPanel != null) ClosePanel();
        else OpenPanel(build);
    }

    private void ClosePanel()
    {
        if (_openPanel == null) return;
        _openPanel.GetParent()?.RemoveChild(_openPanel);
        _openPanel.QueueFree();
        _openPanel = null;
        if (_panelCloseBtn != null)
        {
            _panelCloseBtn.GetParent()?.RemoveChild(_panelCloseBtn);
            _panelCloseBtn.QueueFree();
            _panelCloseBtn = null;
        }
        if (_gameBuilt) _touchControls?.SetEnabled(true);
        _worldView3D?.SetHudVisible(true);
        _worldView2D?.SetHudVisible(true);
        SetShellChromeVisible(true);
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
        box.AddChild(new Label { Text = "合成配方（全谱 43 方——实操在工坊〔丹房/器坊〕切片接入）：" });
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
        return overlay;
    }

    private (Control overlay, VBoxContainer box) BuildOverlay(string title)
    {
        var overlay = new Control();
        overlay.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var bg = new ColorRect { Color = new Color(0.08f, 0.08f, 0.1f, 0.97f) };
        overlay.AddChild(bg);
        bg.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var box = new VBoxContainer();
        overlay.AddChild(box);
        box.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        box.OffsetLeft = 36; box.OffsetRight = -36; box.OffsetTop = 24; box.OffsetBottom = -24;
        box.AddThemeConstantOverride("separation", 6);
        var head = new Label { Text = title };
        head.AddThemeFontSizeOverride("font_size", 20);
        box.AddChild(head);
        box.AddChild(new Label
        {
            Text = "（点右上角「✕ 关闭」）",
            Modulate = new Color(0.7f, 0.7f, 0.7f),
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        });
        return (overlay, box);
    }

    private Button MakeButton(string text, Action onClick)
    {
        var b = new Button { Text = text };
        _layout.StyleActionButton(b);
        b.Pressed += onClick;
        return b;
    }
}
