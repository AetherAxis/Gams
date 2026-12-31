#nullable enable
using System;
using System.Collections.Generic;
using Godot;
using QiCycle.Domain.Wilds;
using Gams.CsGame.World;

namespace Gams.CsGame.UI;

/// <summary>
/// 2D 世界视图 v3（Demo2D/World.gd 移植＋游戏接线）：TileMap 运行时构建（terrain-v7 草地/泥土
/// ＋整格碰撞层）·森林/石壁边界·地标·出口光门（踩近切图）·LPC 分层玩家（WASD/Shift/R）。
/// **游戏接线**：荒野（十万大山）的草与兽＝世界账实体（HerbsAt/BeastsAt 逐株生成——
/// 玩家看到的每株草都是账上那一株）；E 交互＝远征一息（BeginTick→玩家回合→EndTick）；
/// 家（帐篷）E＝宿营；坊市地标 E＝开店。行走＝世界暂停（在场不推 tick）。
/// </summary>
public partial class WorldView : Node2D
{
    private const int Tile = MapsData.Tile;
    private const int GrassSrc = 0, WallSrc = 1;
    private const int GrassRow = 12, DirtRow = 5;
    private static readonly Vector2I WallAtlas = new(0, 12);
    private const float ExitRadius = 28f;
    private const float SwitchLock = 0.4f;
    private const float InteractRadius = 46f;

    // LPC 图集（assets/LPC/Terrain/·来源与许可见同目录 NOTICE.md / CREDITS-*.txt）
    private static readonly Texture2D TexTerrain = ResourceLoader.Load<Texture2D>("res://assets/LPC/Terrain/terrain-v7.png");
    private static readonly Texture2D TexPlants = ResourceLoader.Load<Texture2D>("res://assets/LPC/Terrain/plants.png");
    private static readonly Texture2D TexOutside = ResourceLoader.Load<Texture2D>("res://assets/LPC/Terrain/outside.png");
    private static readonly Texture2D TexOre = ResourceLoader.Load<Texture2D>("res://assets/LPC/Terrain/spr_ore.png");
    private static readonly Texture2D TexGrass = ResourceLoader.Load<Texture2D>("res://assets/Terrain/Grass.png");
    private static readonly Texture2D TexRock = ResourceLoader.Load<Texture2D>("res://assets/Environment/Rock.png");

    // 精灵在源图中的像素区域（按连通块实测 bbox·32px 网格——Demo2D 原值平移）
    private static readonly Rect2[] SprTrees = { new(288, 962, 32, 59), new(333, 960, 36, 59), new(398, 970, 34, 45) };
    private static readonly Rect2 SprStump = new(36, 811, 50, 41);
    private static readonly Rect2[] SprBigTrees = { new(194, 0, 94, 80), new(290, 16, 94, 80) };
    private static readonly Rect2[] SprPines = { new(196, 101, 85, 91), new(294, 117, 85, 91) };
    private static readonly Rect2 SprCherry = new(390, 128, 107, 128);
    private static readonly Vector2I[] FlowerCells =
    {
        new(0, 0), new(1, 0), new(2, 0), new(3, 0), new(4, 0), new(5, 0),
        new(0, 1), new(1, 1), new(2, 1), new(3, 1), new(4, 1), new(5, 1),
    };
    private static readonly Rect2 SprStoneWall = new(512, 352, 64, 64);

    private static readonly Dictionary<string, Texture2D> LandmarkTex = new()
    {
        ["tent"] = ResourceLoader.Load<Texture2D>("res://assets/LPC/Terrain/spr_tent.png"),
        ["fence"] = ResourceLoader.Load<Texture2D>("res://assets/LPC/Terrain/spr_fence.png"),
        ["barrel"] = ResourceLoader.Load<Texture2D>("res://assets/LPC/Terrain/spr_barrel.png"),
        ["sacks"] = ResourceLoader.Load<Texture2D>("res://assets/LPC/Terrain/spr_sacks.png"),
        ["grain"] = ResourceLoader.Load<Texture2D>("res://assets/LPC/Terrain/spr_grain.png"),
        ["logs"] = ResourceLoader.Load<Texture2D>("res://assets/LPC/Terrain/spr_logs.png"),
        ["cart"] = ResourceLoader.Load<Texture2D>("res://assets/LPC/Terrain/spr_cart.png"),
        ["market"] = ResourceLoader.Load<Texture2D>("res://assets/LPC/Terrain/spr_sacks.png"),
    };

    /// <summary>可交互物：位置＋半径＋提示＋动作（草/兽/帐篷/坊市）。</summary>
    private sealed record Interactable(string Prompt, Vector2 Pos, float Radius, Action Act);

    private readonly WorldHost _host;
    private readonly Action<string> _log;
    private readonly Action _refreshHud;
    private readonly Action _openShop;
    private readonly Action<string> _openCraft;
    private readonly Action _openFarm;
    private readonly Action _openSociety;
    private readonly Action _openMine;
    private readonly Action _openFish;
    private readonly UiLayout _layout;
    private readonly TouchControls? _touchControls;

    private TileMapLayer _ground = new();
    private TileMapLayer _block = new();
    private Node2D _entities = new();
    private LpcPlayer _player = new();
    private Camera2D _cam = new();
    private Label _mapLabel = new();
    private Label _promptLabel = new();
    private CanvasLayer _uiLayer = new() { Layer = 2 };   // 世界 HUD（地图名/交互提示）——浮层打开时隐藏

    private string _currentMap = "";
    private float _lock;
    private Rect2 _worldRect;
    private int _cols, _rows;
    private readonly List<Interactable> _interactables = new();
    private readonly List<(Vector2 pos, string to, Vector2I spawn)> _exits = new();
    private bool _interactHeld;

    public WorldView(WorldHost host, Action<string> log, Action refreshHud, Action openShop, Action<string> openCraft,
        Action openFarm, Action openSociety, Action openMine, Action openFish, UiLayout layout, TouchControls? touchControls)
    {
        _host = host;
        _log = log;
        _refreshHud = refreshHud;
        _openShop = openShop;
        _openCraft = openCraft;
        _openFarm = openFarm;
        _openSociety = openSociety;
        _openMine = openMine;
        _openFish = openFish;
        _layout = layout;
        _touchControls = touchControls;
    }

    public override void _Ready()
    {
        var ts = BuildTileSet();
        _ground.TileSet = ts;
        _block.TileSet = ts;
        _block.Modulate = new Color(1, 1, 1, 0);   // 碰撞层只留物理·视觉由树精灵接管
        var world = new Node2D();
        AddChild(world);
        world.AddChild(_ground);
        world.AddChild(_block);
        _entities.YSortEnabled = true;
        world.AddChild(_entities);
        AddChild(_player);
        AddChild(_cam);
        var ui = _uiLayer;
        AddChild(ui);
        _mapLabel.Position = _layout.MapLabelPosition;
        _mapLabel.AddThemeFontSizeOverride("font_size", 15);
        _mapLabel.AddThemeColorOverride("font_outline_color", Colors.Black);
        _mapLabel.AddThemeConstantOverride("outline_size", 4);
        ui.AddChild(_mapLabel);
        _promptLabel.Position = _layout.PromptLabelPosition;
        _promptLabel.AddThemeFontSizeOverride("font_size", 15);
        _promptLabel.AddThemeColorOverride("font_color", new Color(1, 0.95f, 0.7f));
        _promptLabel.AddThemeColorOverride("font_outline_color", Colors.Black);
        _promptLabel.AddThemeConstantOverride("outline_size", 4);
        ui.AddChild(_promptLabel);
        GoTo("home", MapsData.Home.Spawn);
    }

    /// <summary>浮层（背包/商店/百科）打开时隐藏世界 HUD，避免两层 UI 叠印。</summary>
    public void SetHudVisible(bool visible) => _uiLayer.Visible = visible;

    public override void _ExitTree()
    {
        if (_touchControls != null && GodotObject.IsInstanceValid(_touchControls))
            _touchControls.SetInteractAvailable(false);
    }

    public override void _PhysicsProcess(double delta)
    {
        var d = (float)delta;
        if (_lock > 0) _lock -= d;
        var pad = new Vector2(24, 24);
        _player.GlobalPosition = _player.GlobalPosition.Clamp(_worldRect.Position + pad, _worldRect.End - pad);
        _cam.GlobalPosition = _player.GlobalPosition;

        // 交互提示（最近的可交互物）
        Interactable? near = null;
        var bestDist = float.MaxValue;
        foreach (var it in _interactables)
        {
            var dist = _player.GlobalPosition.DistanceTo(it.Pos);
            if (dist <= it.Radius && dist < bestDist) { bestDist = dist; near = it; }
        }
        _promptLabel.Text = near == null ? "" : _layout.FormatInteractPrompt(near.Prompt, PromptBrackets.Corner);
        _touchControls?.SetInteractAvailable(near != null);
        var held = Input.IsActionPressed("interact");
        var interact = held && !_interactHeld;
        if (near != null && interact) near.Act();
        _interactHeld = held;

        if (_lock > 0) return;
        foreach (var (pos, to, spawn) in _exits)
            if (_player.GlobalPosition.DistanceTo(pos) <= ExitRadius)
            {
                GoTo(to, spawn);
                break;
            }
    }

    // ══════════ 建图 ══════════

    private static TileSet BuildTileSet()
    {
        var ts = new TileSet { TileSize = new Vector2I(Tile, Tile) };
        ts.AddPhysicsLayer();
        var ground = new TileSetAtlasSource { Texture = TexTerrain, TextureRegionSize = new Vector2I(32, 32) };
        ts.AddSource(ground, GrassSrc);
        for (var x = 0; x < 6; x++) ground.CreateTile(new Vector2I(x, GrassRow));
        for (var x = 0; x < 8; x++) ground.CreateTile(new Vector2I(x, DirtRow));
        var walls = new TileSetAtlasSource { Texture = TexTerrain, TextureRegionSize = new Vector2I(32, 32) };
        ts.AddSource(walls, WallSrc);
        walls.CreateTile(WallAtlas);
        var td = walls.GetTileData(WallAtlas, 0);
        var half = Tile / 2f;
        td.AddCollisionPolygon(0);
        td.SetCollisionPolygonPoints(0, 0, new[] { new Vector2(-half, -half), new Vector2(half, -half), new Vector2(half, half), new Vector2(-half, half) });
        return ts;
    }

    private static int Hash2(int x, int y)
    {
        var h = (x * 73856093) ^ (y * 19349663);
        h = (h ^ (h >> 13)) * 1274126177;
        h ^= h >> 16;
        return Math.Abs(h);
    }

    private void GoTo(string mapId, Vector2I spawnCell)
    {
        _currentMap = mapId;
        _lock = SwitchLock;
        var map = MapsData.Of(mapId);
        _cols = map.Rows[0].Length;
        _rows = map.Rows.Length;
        _worldRect = new Rect2(0, 0, _cols * Tile, _rows * Tile);
        _ground.Clear();
        _block.Clear();
        foreach (var child in _entities.GetChildren())
        {
            _entities.RemoveChild(child);
            child.QueueFree();
        }
        _interactables.Clear();
        _exits.Clear();

        for (var y = 0; y < _rows; y++)
            for (var x = 0; x < _cols; x++)
            {
                var ch = map.Rows[y][x];
                var cell = new Vector2I(x, y);
                var h = Hash2(x, y);
                switch (ch)
                {
                    case '#':
                        _block.SetCell(cell, WallSrc, WallAtlas);
                        if (map.WallStyle == "stone") SpawnStoneWall(cell);
                        else SpawnForestTree(cell, h);
                        break;
                    case '.':
                        _ground.SetCell(cell, GrassSrc, new Vector2I(map.GrassPalette + h % 3, GrassRow));
                        if (h % 100 < 4) SpawnFlower(cell, h);
                        break;
                    case 'D':
                        _ground.SetCell(cell, GrassSrc, new Vector2I(h % 8, DirtRow));
                        break;
                    case 'T':
                        _ground.SetCell(cell, GrassSrc, new Vector2I(map.GrassPalette + h % 3, GrassRow));
                        SpawnTree(cell, h);
                        break;
                    case 'R':
                        _ground.SetCell(cell, GrassSrc, new Vector2I(map.GrassPalette + h % 3, GrassRow));
                        SpawnStump(cell, h);
                        break;
                    case 'O':
                        _ground.SetCell(cell, GrassSrc, new Vector2I(map.GrassPalette + h % 3, GrassRow));
                        SpawnOre(cell, h);
                        break;
                    default:
                        _ground.SetCell(cell, GrassSrc, new Vector2I(map.GrassPalette + h % 3, GrassRow));
                        break;
                }
            }

        if (map.WallStyle != "stone")
            for (var y = -1; y <= _rows; y++)
                for (var x = -1; x <= _cols; x++)
                {
                    if (x >= 0 && x < _cols && y >= 0 && y < _rows) continue;
                    SpawnForestTree(new Vector2I(x, y), Hash2(x + 911, y + 577));
                }

        foreach (var ex in map.Exits) SpawnExit(ex);
        foreach (var lm in map.Landmarks) SpawnLandmark(lm);
        if (mapId == "wilds") SpawnWildEntities();
        if (mapId == "home") SpawnHomeInteractables();
        if (mapId == "farm") SpawnFarmInteractable();
        if (mapId == "mine") SpawnMineInteractables();

        _player.GlobalPosition = CellCenter(spawnCell);
        _player.Velocity = Vector2.Zero;
        _cam.LimitLeft = (int)_worldRect.Position.X;
        _cam.LimitTop = (int)_worldRect.Position.Y;
        _cam.LimitRight = (int)_worldRect.End.X;
        _cam.LimitBottom = (int)_worldRect.End.Y;
        _cam.GlobalPosition = _player.GlobalPosition;
        _cam.ResetSmoothing();
        _mapLabel.Text = _layout.MapHint(map.Title);
    }

    private static Vector2 CellCenter(Vector2I cell) => new(cell.X * Tile + Tile * 0.5f, cell.Y * Tile + Tile * 0.5f);
    private static Vector2 CellTopLeft(Vector2I cell) => new(cell.X * Tile, cell.Y * Tile);

    // ══════════ 游戏接线：荒野实体与家交互 ══════════

    /// <summary>荒野实体＝世界账逐株生成（每株草都是账上那一株——a 档承诺）。</summary>
    private void SpawnWildEntities()
    {
        var rng = new Random(617);
        // 草：HerbsAt 逐株（熟草亮显＋提示；幼草暗淡）
        foreach (var herb in _host.World.HerbsAt("聚居地"))
        {
            var mature = herb.Stored.Strands >= 100;
            var pos = RandomWalkable(rng, 4, _rows - 4);
            var spr = MakeSprite(TexGrass, new Rect2(0, 0, TexGrass.GetWidth(), TexGrass.GetHeight()), pos);
            spr.Scale = mature ? new Vector2(0.8f, 0.8f) : new Vector2(0.45f, 0.45f);
            spr.Modulate = mature ? new Color(0.7f, 1.0f, 0.55f) : new Color(0.55f, 0.7f, 0.5f, 0.8f);
            if (mature)
            {
                // v10 成株提示：金环脉动（远处可见——野外采集的目标标识）
                var marker = new ExitMarker { Position = pos };
                _entities.AddChild(marker);
            }
            if (mature)
                _interactables.Add(new Interactable($"采集野粟寄售（远征一息·{herb.Stored.Strands} 缕整株易主）", pos, InteractRadius,
                    () => { Act(_host.GatherHerb(herb)); RefreshWildEntities(); }));
            else
                _interactables.Add(new Interactable($"采幼草自留（{herb.Stored.Strands} 缕入体·自断留青·耗一息）", pos, InteractRadius,
                    () => { Act(_host.GatherHerbSelf(herb)); RefreshWildEntities(); }));
        }
        // 兽：BeastsAt 逐头（占位石像＋蕴灵标签——真兽美术后置）
        foreach (var beast in _host.World.BeastsAt("聚居地"))
        {
            var pos = RandomWalkable(rng, 4, _rows - 4);
            var spr = MakeSprite(TexRock, new Rect2(0, 0, TexRock.GetWidth(), TexRock.GetHeight()), pos);
            spr.Scale = new Vector2(0.6f, 0.6f);
            spr.Modulate = new Color(1.4f, 0.5f, 0.45f);
            AddEntityLabel(spr, $"兽·蕴灵 {beast.Stored.Strands}");
            _interactables.Add(new Interactable($"猎杀（远征一息·蕴灵 {beast.Stored.Strands} vs 战力 {_host.World.StrengthOf(_host.Player)}）",
                pos, InteractRadius, () => { Act(_host.HuntBeast(beast)); RefreshWildEntities(); }));
        }
        // 兽情（无目标交互）：任意位置可看的兽情汇报
        _interactables.Add(new Interactable("环顾兽情（远征一息）", CellCenter(new Vector2I(20, 14)), InteractRadius,
            () => Act(_host.BeastReport())));
    }

    private void SpawnHomeInteractables()
    {
        var tentPos = CellCenter(new Vector2I(20, 8)) + new Vector2(0, 18);
        _interactables.Add(new Interactable("宿营一夜（世界推 12 息）", tentPos, InteractRadius + 10,
            () => Act(_host.Camp())));
        var marketPos = CellCenter(new Vector2I(23, 8)) + new Vector2(0, 18);
        _interactables.Add(new Interactable("进坊市（开店买卖）", marketPos, InteractRadius + 10,
            _openShop));
        // v5 工坊：丹台/器台/阵台→E 开各自合炼面板（CraftPanel）
        _interactables.Add(new Interactable("进丹房（合炼丹药）", CellCenter(new Vector2I(9, 9)) + new Vector2(0, 18), InteractRadius + 10,
            () => _openCraft("pill")));
        _interactables.Add(new Interactable("进器坊（铸器）", CellCenter(new Vector2I(33, 16)) + new Vector2(0, 18), InteractRadius + 10,
            () => _openCraft("good")));
        _interactables.Add(new Interactable("进阵坊（布阵）", CellCenter(new Vector2I(31, 9)) + new Vector2(0, 18), InteractRadius + 10,
            () => _openCraft("array")));
        // v6 田与社：灵田地标→FarmPanel；议事地标→SocietyPanel
        _interactables.Add(new Interactable("进灵田（下种/收成/夺田）", CellCenter(new Vector2I(16, 10)) + new Vector2(0, 18), InteractRadius + 10,
            _openFarm));
        _interactables.Add(new Interactable("聚居地议事（投靠/请辞/决斗）", CellCenter(new Vector2I(24, 12)) + new Vector2(0, 18), InteractRadius + 10,
            _openSociety));
    }

    /// <summary>v6 药园地图：田垄旁 E 开灵田面板（同一批世界账灵田）；v11 鱼泽水畔 E 开渔面板。</summary>
    private void SpawnFarmInteractable()
    {
        _interactables.Add(new Interactable("看灵田（下种/收成/夺田）", CellCenter(new Vector2I(20, 12)), InteractRadius + 10,
            _openFarm));
        if (_host.Pond is { } pond)
        {
            var pos = CellCenter(new Vector2I(5, 21));
            var marker = new PondMarker { Position = pos };
            _entities.AddChild(marker);
            AddEntityLabelAt(pos, $"鱼泽 · {pond.FishCount} 尾 · 蓄灵 {pond.FishStored.Strands} 缕", 90f);
            _interactables.Add(new Interactable("看鱼泽（下竿/捞大留小）", pos, InteractRadius + 10,
                _openFish));
        }
    }

    // ══════════ v9 矿山（在役矿洞情报位＋可掘之处＋自掘矿洞入口） ══════════

    private void SpawnMineInteractables()
    {
        for (var i = 0; i < MapsData.NpcMineCells.Length && i < _host.Mines.Count; i++)
        {
            var mine = _host.Mines[i];
            var pos = CellCenter(MapsData.NpcMineCells[i]);
            AddEntityLabelAt(pos, _host.MineTag(mine), 100f);
            _interactables.Add(new Interactable($"看矿务（{mine.Name}·在役矿工年满即采）", pos, InteractRadius + 8,
                _openMine));
        }

        if (_host.PlayerMines.Count < MapsData.DigCells.Length)
        {
            var cell = MapsData.DigCells[_host.PlayerMines.Count];
            var pos = CellCenter(cell);
            var marker = new ExitMarker { Position = pos };
            _entities.AddChild(marker);
            AddEntityLabelAt(pos, "〔可掘之处〕掘一口矿洞（耗一息）", 120f);
            _interactables.Add(new Interactable("掘一口矿洞（远征一息·无席位绑定——投工年满自采）", pos, InteractRadius + 6,
                () => { Act(_host.DigMine()); RefreshMineEntities(); }));
        }

        for (var i = 0; i < _host.PlayerMines.Count; i++)
        {
            var mine = _host.PlayerMines[i];
            var cell = MapsData.DigCells[i];
            var pos = CellCenter(cell);
            var spr = MakeWholeSprite(TexOre, pos + new Vector2(0, 16));
            spr.Scale = new Vector2(1.25f, 1.25f);
            spr.Modulate = new Color(1.05f, 0.98f, 0.84f);
            AddEntityLabelAt(pos, _host.MineTag(mine), 100f);
            _interactables.Add(new Interactable($"矿务（{mine.Name}·投工/采掘）", pos, InteractRadius + 6,
                _openMine));
        }
    }

    /// <summary>矿务动作后刷新矿山图（玩家原地不动——标签/入口/可掘之处随账更新）。</summary>
    public void RefreshMineEntities()
    {
        if (_currentMap != "mine") return;
        var cell = new Vector2I(
            Mathf.Clamp((int)(_player.GlobalPosition.X / Tile), 0, _cols - 1),
            Mathf.Clamp((int)(_player.GlobalPosition.Y / Tile), 0, _rows - 1));
        GoTo("mine", cell);
    }

    /// <summary>鱼泽动作后刷新药园图（玩家原地不动——鱼泽标签随账更新）。</summary>
    public void RefreshFarmEntities()
    {
        if (_currentMap != "farm") return;
        var cell = new Vector2I(
            Mathf.Clamp((int)(_player.GlobalPosition.X / Tile), 0, _cols - 1),
            Mathf.Clamp((int)(_player.GlobalPosition.Y / Tile), 0, _rows - 1));
        GoTo("farm", cell);
    }

    /// <summary>动作后刷新荒野实体（远征一息后世界账变了——草被采/兽被杀/新兽至）。</summary>
    private void RefreshWildEntities()
    {
        if (_currentMap != "wilds") return;
        GoTo("wilds", MapsData.Wilds.Spawn);
    }

    private void Act(string result)
    {
        _log("▸ " + result);
        _refreshHud();
    }

    private Vector2 RandomWalkable(Random rng, int margin, int limit)
    {
        for (var guard = 0; guard < 200; guard++)
        {
            var x = rng.Next(margin, Math.Max(margin + 1, limit));
            var y = rng.Next(margin, Math.Max(margin + 1, limit));
            var ch = MapsData.Wilds.Rows[y][x];
            if (ch is '.' or 'T' or 'R' or 'E') return CellCenter(new Vector2I(x, y)) + new Vector2(rng.Next(-8, 8), rng.Next(-4, 8));
        }
        return CellCenter(new Vector2I(20, 14));
    }

    // ══════════ 精灵工厂（Demo2D 平移） ══════════

    private Sprite2D MakeSprite(Texture2D tex, Rect2 region, Vector2 anchor)
    {
        var spr = new Sprite2D { Texture = tex, RegionEnabled = true, RegionRect = region, Centered = false };
        spr.Position = anchor - new Vector2(region.Size.X * 0.5f, region.Size.Y);
        _entities.AddChild(spr);
        return spr;
    }

    private Sprite2D MakeWholeSprite(Texture2D tex, Vector2 anchor)
    {
        var spr = new Sprite2D { Texture = tex, Centered = false };
        spr.Position = anchor - new Vector2(tex.GetWidth() * 0.5f, tex.GetHeight());
        _entities.AddChild(spr);
        return spr;
    }

    private void AddEntityLabel(Node2D parent, string text)
    {
        var lbl = new Label { Text = text, Position = new Vector2(-text.Length * 7f, -30) };
        lbl.AddThemeFontSizeOverride("font_size", 13);
        lbl.AddThemeColorOverride("font_outline_color", Colors.Black);
        lbl.AddThemeConstantOverride("outline_size", 4);
        parent.AddChild(lbl);
    }

    private void AddCollision(Vector2 center, Vector2 size)
    {
        var body = new StaticBody2D { Position = center };
        var shape = new CollisionShape2D { Shape = new RectangleShape2D { Size = size } };
        body.AddChild(shape);
        _entities.AddChild(body);
    }

    private void SpawnForestTree(Vector2I cell, int h)
    {
        var anchor = CellTopLeft(cell) + new Vector2(Tile * 0.5f + h % 9 - 4, Tile * 0.86f + (h >> 5) % 7 - 3);
        var pick = h % 4;
        var region = pick switch
        {
            0 => SprPines[0],
            1 => SprPines[1],
            2 => SprBigTrees[0],
            _ => SprBigTrees[1],
        };
        MakeSprite(TexOutside, region, anchor);
    }

    private void SpawnStoneWall(Vector2I cell)
    {
        var spr = new Sprite2D { Texture = TexOutside, RegionEnabled = true, RegionRect = SprStoneWall, Centered = false, Scale = new Vector2(0.5f, 0.5f) };
        spr.Position = CellTopLeft(cell);
        _entities.AddChild(spr);
    }

    private void SpawnTree(Vector2I cell, int h)
    {
        var anchor = CellCenter(cell) + new Vector2(h % 9 - 4, 12);
        MakeSprite(TexPlants, SprTrees[h % SprTrees.Length], anchor);
        AddCollision(anchor + new Vector2(0, -6), new Vector2(14, 10));
    }

    private void SpawnStump(Vector2I cell, int h)
    {
        var anchor = CellCenter(cell) + new Vector2(h % 7 - 3, 12);
        MakeSprite(TexPlants, SprStump, anchor);
        AddCollision(anchor + new Vector2(0, -10), new Vector2(36, 18));
    }

    private void SpawnOre(Vector2I cell, int h)
    {
        var anchor = CellCenter(cell) + new Vector2(h % 7 - 3, 20);
        MakeWholeSprite(TexOre, anchor);
        AddCollision(anchor + new Vector2(0, -14), new Vector2(44, 24));
    }

    private void SpawnFlower(Vector2I cell, int h)
    {
        var cfg = FlowerCells[h % FlowerCells.Length];
        var region = new Rect2(cfg.X * 32, cfg.Y * 32, 32, 32);
        var center = CellCenter(cell) + new Vector2((h >> 3) % 13 - 6, (h >> 7) % 13 - 6);
        var spr = new Sprite2D { Texture = TexPlants, RegionEnabled = true, RegionRect = region, Centered = false };
        spr.Position = center - region.Size * 0.5f;
        _entities.AddChild(spr);
    }

    private void SpawnLandmark(MapsData.Landmark lm)
    {
        if (lm.Kind == "cherry")
        {
            var anchor = CellCenter(lm.Cell) + new Vector2(0, 16);
            MakeSprite(TexOutside, SprCherry, anchor);
            AddCollision(anchor + new Vector2(0, -8), new Vector2(16, 12));
            AddEntityLabelAt(anchor, lm.Label, 108f);
            return;
        }
        if (!LandmarkTex.TryGetValue(lm.Kind, out var tex)) return;
        var anchor2 = CellCenter(lm.Cell) + new Vector2(0, 18);
        MakeWholeSprite(tex, anchor2);
        AddCollision(anchor2 + new Vector2(0, -10), new Vector2(tex.GetWidth() * 0.6f, 16));
        if (lm.Kind == "market")
        {
            var spr = MakeWholeSprite(tex, anchor2);
            spr.Modulate = new Color(1.1f, 1.0f, 0.8f);
        }
        AddEntityLabelAt(anchor2, lm.Label, Math.Max(tex.GetWidth(), 60f) * 0.5f);
    }

    private void AddEntityLabelAt(Vector2 anchor, string text, float width)
    {
        if (text.Length == 0) return;
        var lbl = new Label { Text = text, Position = anchor + new Vector2(-width, -76f) };
        lbl.AddThemeFontSizeOverride("font_size", 14);
        lbl.AddThemeColorOverride("font_outline_color", Colors.Black);
        lbl.AddThemeConstantOverride("outline_size", 4);
        _entities.AddChild(lbl);
    }

    private void SpawnExit(MapsData.Exit ex)
    {
        var pos = CellCenter(ex.Cell);
        var marker = new ExitMarker { Position = pos };
        _entities.AddChild(marker);
        var lbl = new Label { Text = "→ " + ex.Label, Position = new Vector2(-24, -52) };
        lbl.AddThemeFontSizeOverride("font_size", 16);
        lbl.AddThemeColorOverride("font_outline_color", Colors.Black);
        lbl.AddThemeConstantOverride("outline_size", 4);
        marker.AddChild(lbl);
        _exits.Add((pos, ex.To, ex.Spawn));
    }

    /// <summary>出口光门：脉动圆环（Demo2D/ExitMarker.gd 平移）。</summary>
    private sealed partial class ExitMarker : Node2D
    {
        private float _t;

        public override void _Process(double delta)
        {
            _t += (float)delta;
            QueueRedraw();
        }

        public override void _Draw()
        {
            var pulse = 0.5f + 0.5f * MathF.Sin(_t * 3f);
            DrawCircle(Vector2.Zero, 26f, new Color(1f, 0.86f, 0.35f, 0.16f + 0.12f * pulse));
            DrawArc(Vector2.Zero, 22f, 0f, MathF.Tau, 32, new Color(1f, 0.9f, 0.45f, 0.85f), 3f);
            DrawArc(Vector2.Zero, 14f + pulse * 4f, 0f, MathF.Tau, 32, new Color(1f, 0.95f, 0.7f, 0.55f), 2f);
        }
    }

    /// <summary>鱼泽水面（v11）：蓝盘微澜——缓脉动的深水色（区别于金环光门）。</summary>
    private sealed partial class PondMarker : Node2D
    {
        private float _t;

        public override void _Process(double delta)
        {
            _t += (float)delta;
            QueueRedraw();
        }

        public override void _Draw()
        {
            var pulse = 0.5f + 0.5f * MathF.Sin(_t * 1.2f);
            DrawCircle(Vector2.Zero, 30f, new Color(0.14f, 0.38f, 0.55f, 0.55f));
            DrawArc(Vector2.Zero, 26f, 0f, MathF.Tau, 32, new Color(0.45f, 0.75f, 0.95f, 0.7f), 3f);
            DrawArc(Vector2.Zero, 12f + pulse * 6f, 0f, MathF.Tau, 24, new Color(0.75f, 0.95f, 1f, 0.45f), 2f);
        }
    }
}
