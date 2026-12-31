#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using QiCycle.Domain.Wilds;
using Gams.CsGame.World;

namespace Gams.CsGame.UI;

/// <summary>
/// 3D 世界视图 v4（HD-2D·Demo3D 模式移植）：小倾角正交相机＋sprite billboard 角色＋光照烘焙。
/// 与 2D WorldView 共享 MapsData 与交互系统——地图/光门/地标/草兽实体/远征交互同一套。
/// 核心差异：平面地形（PlaneMesh）·3D 光照（DirectionalLight）·LPC 四层 Sprite3D 公告板
/// （行序按相机相对方位——Demo3D/LpcVisual.gd 平移）·相机臂防穿地（Demo3D/CameraRig.gd 平移）。
/// Intel 核显 gl_compatibility：光照简单（无后处理 DOF/bloom——靠烘焙与构图）。
/// </summary>
public partial class WorldView3D : Node3D
{
    private const int Tile = MapsData.Tile;
    private const float ExitRadius = 40f;
    private const float InteractRadius = 52f;
    private const float MoveSpeed = 220f;
    private const float SprintMultiplier = 1.8f;

    // HD-2D 相机：小倾角正交（36° 俯角，能看见屋檐与树冠侧面）＋视野向北留量（避开顶栏 HUD）
    private const float CameraPitchDeg = 36f;
    private const float CameraOrthoSize = 252f;
    private const float CameraNorthBias = -56f;

    // LPC 帧表（64×64·9 列×4 行·行序 上(0)/左(1)/下(2)/右(3)——Demo3D/LpcVisual.gd 平移）
    private const int FrameSize = 64;
    private const int WalkFrames = 9;
    private const int RowUp = 0, RowLeft = 1, RowDown = 2, RowRight = 3;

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

    // 3D 节点
    private Camera3D _cam = new();
    private SpringArm3D _camRig = new();
    private DirectionalLight3D _sun = new();
    private Node3D _player = new();
    private readonly List<Sprite3D> _playerLayers = new();
    private Node3D _entities = new();

    // 状态
    private string _currentMap = "";
    private float _lock;
    private int _cols, _rows;
    private readonly List<(Vector3 pos, string to, Vector2I spawn)> _exits = new();
    private readonly List<(string Prompt, Vector3 Pos, float Radius, Action Act)> _interactables = new();
    private readonly HashSet<Vector2I> _pathCells = new();
    private bool _interactHeld;
    private int _playerRow = RowDown;
    private int _playerFrame;
    private float _animAccum;
    private Label3D? _promptLabel;
    private float _rightInsetPx;

    /// <summary>右侧被 UI 侧栏占用的像素宽度——正交相机水平偏移，让世界视野中心落在剩余画面中央。</summary>
    public void SetRightInset(float pixels)
    {
        _rightInsetPx = pixels;
        ApplyRightInset();
    }

    private void ApplyRightInset()
    {
        var vh = GetViewport().GetVisibleRect().Size.Y;
        if (vh <= 1f) return;
        // HOffset 正值把取景中心右移→世界画面左移，正好避开右侧日志栏
        _cam.HOffset = _rightInsetPx * 0.5f * (_cam.Size / vh);
    }

    public WorldView3D(WorldHost host, Action<string> log, Action refreshHud, Action openShop, Action<string> openCraft,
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
        // 地面采样对照（v0.2）：-- --ground-nearest / --ground-linear / --ground-nearmip / --ground-linearmip
        foreach (var arg in OS.GetCmdlineUserArgs())
        {
            switch (arg)
            {
                case "--ground-nearest": Hd2DArt.GroundFilter = Hd2DArt.GroundFilterMode.Nearest; break;
                case "--ground-linear": Hd2DArt.GroundFilter = Hd2DArt.GroundFilterMode.Linear; break;
                case "--ground-nearmip": Hd2DArt.GroundFilter = Hd2DArt.GroundFilterMode.NearestMipmap; break;
                case "--ground-linearmip": Hd2DArt.GroundFilter = Hd2DArt.GroundFilterMode.LinearMipmap; break;
            }
        }

        // 光照（HD-2D 暖阳斜照＋冷调天光——明暗对比拉出纵深与屋檐投影）
        _sun.Rotation = new Vector3(Mathf.DegToRad(-46), Mathf.DegToRad(-32), 0);
        _sun.LightColor = new Color(1.0f, 0.92f, 0.75f);
        _sun.LightEnergy = 1.28f;
        _sun.ShadowEnabled = true;
        _sun.ShadowBlur = 1.4f;
        AddChild(_sun);
        var ambient = new WorldEnvironment();
        var env = new Godot.Environment();
        env.BackgroundMode = Godot.Environment.BGMode.Color;
        env.BackgroundColor = new Color(0.06f, 0.10f, 0.10f);
        env.AmbientLightSource = Godot.Environment.AmbientSource.Color;
        env.AmbientLightColor = new Color(0.54f, 0.64f, 0.80f);
        env.AmbientLightEnergy = 0.58f;
        ambient.Environment = env;
        AddChild(ambient);

        // 玩家（LPC 五层 billboard）
        BuildPlayer();
        AddChild(_player);

        // 相机臂（Demo3D/CameraRig.gd 平移——SpringArm 防穿地）
        // 正交相机沿视轴平移不改变成像，但相机必须抬到地面之上：视半高 124×cos36≈100，
        // 臂长 250×sin36≈147 > 100，否则视锥下半截视点在路面以下→半屏只显示背景色（露底）。
        _camRig.SpringLength = 250f;
        _camRig.Rotation = new Vector3(Mathf.DegToRad(-CameraPitchDeg), 0, 0);   // HD-2D 俯角
        _camRig.Position = new Vector3(0, 1.5f, CameraNorthBias);   // 视野略向北，让家/坊市/工坊落进顶栏下方
        _player.AddChild(_camRig);
        _cam.Projection = Camera3D.ProjectionType.Orthogonal;
        _cam.Size = CameraOrthoSize;   // 正交视野范围（世界单位：地面纵深约 9.6 格·宽约 15 格）
        _camRig.AddChild(_cam);
        ApplyRightInset();

        // 实体层
        _entities = new Node3D();
        AddChild(_entities);

        // 交互提示（3D 标签）
        _promptLabel = new Label3D
        {
            Font = GameFont.Regular,
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            NoDepthTest = true,
            FixedSize = false,
            Modulate = new Color(1, 0.95f, 0.7f),
        };
        _promptLabel.FontSize = 22;
        _promptLabel.PixelSize = 0.28f;
        AddChild(_promptLabel);

        GoTo("home", MapsData.Home.Spawn);
    }

    public override void _PhysicsProcess(double delta)
    {
        var d = (float)delta;
        ApplyRightInset();
        if (_lock > 0) _lock -= d;

        // InputMap 动作由键盘 WASD/方向键与触屏虚拟摇杆共同驱动（3D 世界坐标——XZ 平面）
        var axis = Input.GetVector("move_left", "move_right", "move_up", "move_down", 0.12f);
        var input = new Vector3(axis.X, 0, axis.Y);
        var speed = MoveSpeed * (Input.IsActionPressed("sprint") ? SprintMultiplier : 1f);
        var velocity = input * speed * d;
        _player.Position += velocity;

        // 钳制在地图内
        var margin = Tile * 0.8f;
        _player.Position = new Vector3(
            Mathf.Clamp(_player.Position.X, margin, _cols * Tile - margin),
            0,
            Mathf.Clamp(_player.Position.Z, margin, _rows * Tile - margin));

        // LPC 动画（速度驱动帧＋相机方位驱动行）
        UpdateLpcAnimation(input, d);

        // 交互
        (string Prompt, Vector3 Pos, float Radius, Action Act)? near = null;
        var bestDist = float.MaxValue;
        foreach (var it in _interactables)
        {
            var dist = _player.Position.DistanceTo(it.Pos);
            if (dist <= it.Radius && dist < bestDist) { bestDist = dist; near = it; }
        }
        _touchControls?.SetInteractAvailable(near != null);
        if (_promptLabel != null)
        {
            _promptLabel.Text = near == null ? "" : _layout.FormatInteractPrompt(near.Value.Prompt, PromptBrackets.Square);
            _promptLabel.Position = _player.Position + new Vector3(0, 42, 0);
        }
        var held = Input.IsActionPressed("interact");
        var interact = held && !_interactHeld;
        if (near != null && interact) near.Value.Act();
        _interactHeld = held;

        if (_lock > 0) return;
        foreach (var (pos, to, spawn) in _exits)
            if (_player.Position.DistanceTo(pos) <= ExitRadius)
            {
                GoTo(to, spawn);
                break;
            }
    }

    // ══════════ 玩家 LPC ══════════

    private const float PlayerPixelSize = 0.46f;

    private void BuildPlayer()
    {
        var prefixes = new[] { "legs", "body", "torso", "head", "hair_bun" };
        var modulates = new[]
        {
            new Color(0.84f, 0.9f, 1.0f),   // 青衫 legs
            Colors.White,                     // body
            new Color(0.58f, 0.84f, 0.92f),   // 青衫 torso
            Colors.White,                     // head
            new Color(0.12f, 0.1f, 0.1f),     // hair_bun（与 2D 青衫同色）
        };
        for (var i = 0; i < prefixes.Length; i++)
        {
            var path = $"res://assets/LPC/{prefixes[i]}_walk.png";
            if (!ResourceLoader.Exists(path)) continue;
            var tex = ResourceLoader.Load<Texture2D>(path);
            var spr = new Sprite3D
            {
                Texture = tex,
                Billboard = BaseMaterial3D.BillboardModeEnum.FixedY,
                PixelSize = PlayerPixelSize,
                Shaded = true,
                DoubleSided = false,
                TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            spr.Hframes = tex.GetWidth() / FrameSize;
            spr.Vframes = tex.GetHeight() / FrameSize;
            spr.Modulate = modulates[i];
            spr.Position = new Vector3(0, 32 * PlayerPixelSize, 0);   // 抬到脚底线上
            _player.AddChild(spr);
            _playerLayers.Add(spr);
        }
        // 脚下软阴影（接地感）
        _player.AddChild(Hd2DArt.CreateShadowQuad(17f, 8f));
    }

    private void UpdateLpcAnimation(Vector3 velocity, float delta)
    {
        var v = new Vector2(velocity.X, velocity.Z);
        var moving = v.LengthSquared() > 0.01f;

        if (!moving)
        {
            _playerFrame = 0;
            ShowFrame();
            return;
        }

        // 行：相机相对角色方位（角色面向 Z 正方向——相机在 -Z 后方俯视）
        var toCam = -Vector3.Forward;   // 相机方向（俯视前方）
        var localX = v.X;
        var localZ = v.Y;
        if (MathF.Abs(localX) > MathF.Abs(localZ))
            _playerRow = localX > 0 ? RowRight : RowLeft;
        else
            _playerRow = localZ > 0 ? RowDown : RowUp;

        _animAccum += delta * 10f;
        if (_animAccum >= 1f)
        {
            _animAccum -= 1f;
            _playerFrame = (_playerFrame + 1) % WalkFrames;
        }
        ShowFrame();
    }

    private void ShowFrame()
    {
        foreach (var spr in _playerLayers)
            spr.FrameCoords = new Vector2I(Math.Min(_playerFrame, spr.Hframes - 1), Math.Min(_playerRow, spr.Vframes - 1));
    }

    // ══════════ 建图 ══════════

    private void GoTo(string mapId, Vector2I spawnCell)
    {
        _currentMap = mapId;
        _lock = 0.4f;
        var map = MapsData.Of(mapId);
        _cols = map.Rows[0].Length;
        _rows = map.Rows.Length;

        // 清空实体层
        foreach (var child in _entities.GetChildren())
        {
            _entities.RemoveChild(child);
            child.QueueFree();
        }
        _interactables.Clear();
        _exits.Clear();
        _pathCells.Clear();

        // 远景底地（地图外森林脚下的深色大地，遮住世界边缘）
        var skirt = new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = new Vector2(_cols * Tile + 520, _rows * Tile + 520) },
            Position = new Vector3(_cols * Tile * 0.5f, -0.6f, _rows * Tile * 0.5f),
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = mapId == "mine" ? new Color(0.16f, 0.14f, 0.13f) : new Color(0.07f, 0.14f, 0.09f),
                Roughness = 1f,
                SpecularMode = BaseMaterial3D.SpecularModeEnum.Disabled,
            },
        };
        _entities.AddChild(skirt);

        // 像素地表（最近点采样程序化草地/矿岩纹理——替代纯色地板）
        var ground = new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = new Vector2(_cols * Tile, _rows * Tile) },
            Position = new Vector3(_cols * Tile * 0.5f, 0f, _rows * Tile * 0.5f),
            MaterialOverride = Hd2DArt.GroundMaterial(mapId, _cols, _rows),
        };
        _entities.AddChild(ground);

        // 土路先铺（同时登记路面格——散景不落在路上；聚居地连家/坊市/灵田/议事/出口，其余连 spawn→出口）
        if (mapId == "home") SpawnHomePaths();
        else SpawnPathToExit(spawnCell);

        // 地图内容（树/灌木/岩石/矿脉/灵田土块/岩柱）
        int soilMinX = int.MaxValue, soilMinY = int.MaxValue, soilMaxX = -1, soilMaxY = -1;
        for (var y = 0; y < _rows; y++)
            for (var x = 0; x < _cols; x++)
            {
                var ch = map.Rows[y][x];
                var h = Hash2(x, y);
                switch (ch)
                {
                    case 'T': SpawnTree(x, y, h); break;
                    case 'R': SpawnRock(x, y, h); break;
                    case 'O': SpawnOre(x, y, h); break;
                    case 'D':
                        soilMinX = Math.Min(soilMinX, x); soilMinY = Math.Min(soilMinY, y);
                        soilMaxX = Math.Max(soilMaxX, x); soilMaxY = Math.Max(soilMaxY, y);
                        break;
                    case '#':
                        // 外圈边框由树篱/林带代替；内部岩块（矿洞岩柱/荒野巨石）用 3D 岩块
                        if (x > 0 && x < _cols - 1 && y > 0 && y < _rows - 1) SpawnCliffBlock(x, y, mapId, h);
                        break;
                    case 'E': break;   // 光门按 exits 数据生成
                    case '.':
                        var reserved = (x == spawnCell.X && y == spawnCell.Y)
                                       || map.Landmarks.Any(l => l.Cell.X == x && l.Cell.Y == y)
                                       || map.Exits.Any(e => e.Cell.X == x && e.Cell.Y == y)
                                       || (mapId == "wilds" && IsWildReserved(x, y))
                                       || (mapId == "mine" && IsMineReserved(x, y))
                                       || _pathCells.Contains(new Vector2I(x, y));
                        if (!reserved) SpawnScatter(x, y, mapId, h);
                        break;
                }
            }

        // 灵田土块覆盖
        if (soilMaxX >= soilMinX)
        {
            var w = (soilMaxX - soilMinX + 1) * Tile;
            var d = (soilMaxY - soilMinY + 1) * Tile;
            var soil = new MeshInstance3D
            {
                Mesh = new PlaneMesh { Size = new Vector2(w, d) },
                Position = new Vector3((soilMinX + (soilMaxX - soilMinX + 1) * 0.5f) * Tile, 0.04f,
                    (soilMinY + (soilMaxY - soilMinY + 1) * 0.5f) * Tile),
                MaterialOverride = Hd2DArt.SoilMaterial(w / (float)Tile, d / (float)Tile),
            };
            _entities.AddChild(soil);
        }

        BuildBoundsVisual(mapId);

        foreach (var ex in map.Exits) SpawnExit(ex);
        foreach (var lm in map.Landmarks) SpawnLandmark(lm);
        if (mapId == "wilds") SpawnWildEntities();
        if (mapId == "home") SpawnHomeInteractables();
        if (mapId == "farm") SpawnFarmInteractable();
        if (mapId == "mine") SpawnMineInteractables();

        // 玩家出生点
        _player.Position = CellTo3D(spawnCell.X, spawnCell.Y);
        _camRig.GlobalPosition = _player.Position + new Vector3(0, 1.5f, CameraNorthBias);
    }

    // ══════════ HD-2D 布景工厂 ══════════

    private void SpawnBillboardSprite(Texture2D tex, Vector3 pos, float pixelSize, Color? tint = null,
        float shadowWidth = 0f, float shadowDepth = 0f, bool withShadow = true)
    {
        var root = new Node3D { Position = pos };
        var hw = tex.GetWidth() * pixelSize;
        var hh = tex.GetHeight() * pixelSize;
        var spr = new Sprite3D
        {
            Texture = tex,
            Billboard = BaseMaterial3D.BillboardModeEnum.FixedY,
            PixelSize = pixelSize,
            Shaded = true,
            DoubleSided = false,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
            AlphaCut = SpriteBase3D.AlphaCutMode.Discard,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Position = new Vector3(0, hh * 0.5f - 1.0f, 0),   // 脚底贴地
        };
        if (tint.HasValue) spr.Modulate = tint.Value;
        root.AddChild(spr);
        if (withShadow)
        {
            var sw = shadowWidth > 0 ? shadowWidth : Math.Min(hw * 0.85f, Tile * 1.8f);
            var sd = shadowDepth > 0 ? shadowDepth : Math.Min(hw * 0.5f, Tile * 1.0f);
            if (sw > 2f) root.AddChild(Hd2DArt.CreateShadowQuad(sw, sd));
        }
        _entities.AddChild(root);
    }

    private void SpawnTree(int x, int y, int h)
    {
        var jx = ((h % 7) - 3) * 2.2f;
        var jz = (((h >> 3) % 7) - 3) * 1.8f;
        var pos = CellTo3D(x, y) + new Vector3(jx, 0, jz);
        var bush = h % 6 == 0;
        var tex = bush ? Hd2DArt.RoundBush() : Hd2DArt.PineTree();
        var px = bush ? 0.62f : 0.56f + (h % 3) * 0.05f;
        var shade = 0.86f + (h % 5) * 0.045f;
        SpawnBillboardSprite(tex, pos, px, new Color(shade, shade + 0.03f, shade), Tile * 1.6f, Tile * 0.9f);
    }

    private void SpawnRock(int x, int y, int h)
    {
        var jx = ((h % 5) - 2) * 2.6f;
        var jz = (((h >> 3) % 5) - 2) * 2.0f;
        var pos = CellTo3D(x, y) + new Vector3(jx, 0, jz);
        var tex = ResourceLoader.Exists("res://assets/LPC/Terrain/spr_ore.png")
            ? ResourceLoader.Load<Texture2D>("res://assets/LPC/Terrain/spr_ore.png")
            : Hd2DArt.RoundBush();
        var px = 0.50f + (h % 3) * 0.05f;
        SpawnBillboardSprite(tex, pos, px, new Color(0.72f, 0.75f, 0.78f), 30f, 16f);
    }

    private void SpawnOre(int x, int y, int h)
    {
        var tex = ResourceLoader.Load<Texture2D>("res://assets/LPC/Terrain/spr_ore.png");
        var pos = CellTo3D(x, y);
        SpawnBillboardSprite(tex, pos, 0.62f, new Color(1.0f, 0.92f, 0.72f), 32f, 18f);
    }

    private void SpawnScatter(int x, int y, string mapId, int h)
    {
        var jx = ((h % 9) - 4) * 1.8f;
        var jz = (((h >> 4) % 9) - 4) * 1.6f;
        var pos = CellTo3D(x, y) + new Vector3(jx, 0, jz);
        if (mapId == "mine")
        {
            if (h % 13 != 0) return;
            SpawnBillboardSprite(LpcTex("spr_ore.png", 64, 56), pos, 0.28f + (h % 3) * 0.04f,
                new Color(0.62f, 0.62f, 0.64f), 16f, 9f);
            return;
        }
        var kind = (h >> 5) % 100;
        if (mapId == "wilds")
        {
            if (kind < 22) SpawnBillboardSprite(Hd2DArt.GrassTuftTexture(h), pos, 0.62f + (h % 3) * 0.06f,
                new Color(0.82f, 0.95f, 0.82f), withShadow: false);
            else if (kind < 27) SpawnBillboardSprite(Hd2DArt.Flower(h), pos, 0.55f, new Color(0.85f, 0.92f, 0.82f), withShadow: false);
            else if (kind < 36) SpawnBillboardSprite(Hd2DArt.RoundBush(), pos, 0.34f + (h % 3) * 0.05f, new Color(0.85f, 0.95f, 0.85f), 22f, 12f);
            else if (kind < 43) SpawnBillboardSprite(Hd2DArt.LeafyBush(), pos, 0.28f, new Color(0.8f, 0.98f, 0.7f), 20f, 11f);
            else if (kind == 43) SpawnBillboardSprite(LpcTex("spr_ore.png", 64, 56), pos, 0.42f, new Color(0.7f, 0.72f, 0.74f), 24f, 13f);
            return;
        }
        // 草甸细景：薄草簇/野花打散大片纯色草地；灌木与岩石保持低密度，松树偶尔成景
        if (kind < 22)
            SpawnBillboardSprite(Hd2DArt.GrassTuftTexture(h), pos, 0.60f + (h % 3) * 0.05f,
                mapId == "farm" ? new Color(0.96f, 1.0f, 0.86f) : new Color(0.94f, 1.0f, 0.90f), withShadow: false);
        else if (kind < 27)
            SpawnBillboardSprite(Hd2DArt.Flower(h), pos, 0.56f, new Color(0.96f, 0.98f, 0.92f), withShadow: false);
        else if (kind < 31)
            SpawnBillboardSprite(Hd2DArt.LeafyBush(), pos, (mapId == "farm" ? 0.26f : 0.22f) + (h % 3) * 0.03f,
                new Color(0.86f, 1.0f, 0.8f), 18f, 10f);
        else if (kind < 35)
            SpawnBillboardSprite(Hd2DArt.RoundBush(), pos, 0.26f + (h % 3) * 0.03f,
                new Color(0.82f, 0.94f, 0.8f), 18f, 10f);
        else if (kind == 35)
            SpawnBillboardSprite(LpcTex("spr_ore.png", 64, 56), pos, 0.36f, new Color(0.7f, 0.72f, 0.74f), 20f, 11f);
        else if (kind == 36 && mapId == "home")
            SpawnBillboardSprite(Hd2DArt.PineTree(), pos, 0.42f + (h % 3) * 0.04f, new Color(0.84f, 0.96f, 0.84f), 34f, 18f);
    }

    private void SpawnCliffBlock(int x, int y, string mapId, int h)
    {
        var pos = CellTo3D(x, y);
        var baseCol = mapId == "mine" ? new Color(0.27f, 0.25f, 0.23f) : new Color(0.19f, 0.26f, 0.17f);
        var v = 0.88f + (h % 5) * 0.06f;
        var block = new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new Vector3(Tile * 0.94f, 26f, Tile * 0.94f) },
            Position = pos + new Vector3(0, 13f, 0),
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = new Color(baseCol.R * v, baseCol.G * v, baseCol.B * v),
                Roughness = 1f,
                SpecularMode = BaseMaterial3D.SpecularModeEnum.Disabled,
            },
        };
        _entities.AddChild(block);
    }

    private void SpawnForestSprite(float x, float z, int seed)
    {
        var h = Math.Abs(Hash2((int)x, (int)z) ^ seed);
        var tex = h % 7 == 0 ? Hd2DArt.RoundBush() : Hd2DArt.PineTree();
        var px = (h % 7 == 0 ? 0.78f : 0.70f) + (h % 4) * 0.07f;
        var shade = 0.72f + (h % 4) * 0.06f;
        SpawnBillboardSprite(tex, new Vector3(x, 0, z), px, new Color(shade * 0.92f, shade, shade * 0.92f),
            Tile * 1.7f, Tile * 0.9f);
    }

    private void BuildBoundsVisual(string mapId)
    {
        // 矮树篱边条（替代原先 60 高黑墙——不再挡画面）
        var hedgeColor = mapId == "mine" ? new Color(0.21f, 0.19f, 0.17f) : new Color(0.11f, 0.22f, 0.11f);
        var walls = new (Vector3 size, Vector3 pos)[]
        {
            (new Vector3(_cols * Tile, 10, 14), new Vector3(_cols * Tile * 0.5f, 5, 0)),
            (new Vector3(_cols * Tile, 10, 14), new Vector3(_cols * Tile * 0.5f, 5, _rows * Tile)),
            (new Vector3(14, 10, _rows * Tile), new Vector3(0, 5, _rows * Tile * 0.5f)),
            (new Vector3(14, 10, _rows * Tile), new Vector3(_cols * Tile, 5, _rows * Tile * 0.5f)),
        };
        foreach (var (size, pos) in walls)
        {
            var wall = new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = size },
                Position = pos,
                MaterialOverride = new StandardMaterial3D
                {
                    AlbedoColor = hedgeColor,
                    Roughness = 1f,
                    SpecularMode = BaseMaterial3D.SpecularModeEnum.Disabled,
                },
            };
            _entities.AddChild(wall);
        }

        // 地图外一圈森林（松树/圆灌木 billboard——构图上把场景围合起来）
        var rng = new Random(Hash2(_cols, _rows) ^ 9173);
        for (var x = -1; x <= _cols; x += 2)
        {
            SpawnForestSprite(x * Tile + rng.Next(-10, 10), -24 + rng.Next(-8, 8), 11);
            SpawnForestSprite(x * Tile + rng.Next(-10, 10), _rows * Tile + 24 + rng.Next(-8, 8), 23);
        }
        for (var y = 1; y < _rows; y += 2)
        {
            SpawnForestSprite(-24 + rng.Next(-8, 8), y * Tile + rng.Next(-10, 10), 37);
            SpawnForestSprite(_cols * Tile + 24 + rng.Next(-8, 8), y * Tile + rng.Next(-10, 10), 51);
        }
    }

    // ══════════ 土路 ══════════

    private void SpawnPathBetween(Vector3 a, Vector3 b, float width = 18f)
    {
        var dx = b.X - a.X;
        var dz = b.Z - a.Z;
        var len = MathF.Sqrt(dx * dx + dz * dz);
        if (len < 1f) return;
        var strip = new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = new Vector2(len, width) },
            Position = new Vector3((a.X + b.X) * 0.5f, 0.03f, (a.Z + b.Z) * 0.5f),
            Rotation = new Vector3(0, MathF.Atan2(-dz, dx), 0),
            MaterialOverride = Hd2DArt.DirtMaterial(len, width),
        };
        _entities.AddChild(strip);
    }

    private void SpawnPathCell(Vector2I a, Vector2I b, float width = 18f)
    {
        SpawnPathBetween(CellTo3D(a.X, a.Y), CellTo3D(b.X, b.Y), width);
        var steps = Math.Max(1, Math.Max(Math.Abs(b.X - a.X), Math.Abs(b.Y - a.Y)));
        for (var i = 0; i <= steps; i++)
        {
            var px = Mathf.RoundToInt(a.X + (b.X - a.X) * i / (float)steps);
            var py = Mathf.RoundToInt(a.Y + (b.Y - a.Y) * i / (float)steps);
            _pathCells.Add(new Vector2I(px, py));
        }
    }

    private void SpawnHomePaths()
    {
        SpawnPathCell(new Vector2I(20, 15), new Vector2I(20, 8));   // 主路：出生点→家（宿营）
        SpawnPathCell(new Vector2I(20, 8), new Vector2I(23, 8));    // 家→坊市
        SpawnPathCell(new Vector2I(16, 10), new Vector2I(20, 10));  // 支路：灵田
        SpawnPathCell(new Vector2I(20, 10), new Vector2I(20, 8));   // 灵田→主路
        SpawnPathCell(new Vector2I(24, 12), new Vector2I(24, 8));   // 支路：议事
        SpawnPathCell(new Vector2I(23, 8), new Vector2I(24, 8));    // 议事→坊市
        SpawnPathCell(new Vector2I(2, 15), new Vector2I(20, 15));   // 西出口（药园）
        SpawnPathCell(new Vector2I(20, 15), new Vector2I(37, 15));  // 东出口（矿山）
        SpawnPathCell(new Vector2I(20, 15), new Vector2I(20, 27));  // 南出口（荒野）
    }

    private void SpawnPathToExit(Vector2I spawnCell)
    {
        var map = MapsData.Of(_currentMap);
        foreach (var ex in map.Exits)
            SpawnPathCell(spawnCell, ex.Cell);
    }

    private static Vector3 CellTo3D(int x, int y) => new(x * Tile + Tile * 0.5f, 0, y * Tile + Tile * 0.5f);

    private static int Hash2(int x, int y)
    {
        var h = (x * 73856093) ^ (y * 19349663);
        h = (h ^ (h >> 13)) * 1274126177;
        h ^= h >> 16;
        return Math.Abs(h);
    }

    // ══════════ 实体工厂 ══════════

    private void SpawnExit(MapsData.Exit ex)
    {
        var pos = CellTo3D(ex.Cell.X, ex.Cell.Y);
        // 光门：金色光柱＋地面光圈（HD-2D 发光门）
        var pillarMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(1f, 0.86f, 0.45f, 0.16f),
            EmissionEnabled = true,
            Emission = new Color(1f, 0.82f, 0.36f),
            EmissionEnergyMultiplier = 1.8f,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        };
        var pillar = new MeshInstance3D
        {
            Mesh = new CylinderMesh { TopRadius = 8, BottomRadius = 11, Height = 96 },
            Position = pos + new Vector3(0, 48, 0),
            MaterialOverride = pillarMat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        _entities.AddChild(pillar);
        var disc = new MeshInstance3D
        {
            Mesh = new CylinderMesh { TopRadius = 24, BottomRadius = 24, Height = 1 },
            Position = pos + new Vector3(0, 0.9f, 0),
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = new Color(1f, 0.86f, 0.45f, 0.30f),
                EmissionEnabled = true,
                Emission = new Color(1f, 0.82f, 0.4f),
                EmissionEnergyMultiplier = 1.2f,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        _entities.AddChild(disc);
        var lbl = new Label3D
        {
            Font = GameFont.Regular,
            Text = $"→ {ex.Label}",
            Position = pos + new Vector3(0, 74, 0),
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            FontSize = 24,
            PixelSize = 0.42f,
            Modulate = new Color(1f, 0.95f, 0.65f),
            OutlineSize = 8,
            OutlineModulate = new Color(0, 0, 0, 0.85f),
        };
        _entities.AddChild(lbl);
        _exits.Add((pos, ex.To, ex.Spawn));
    }

    // ══════════ 3D 建筑（家/市集棚——真实受光体块：见墙、见檐、见投影） ══════════

    private static MeshInstance3D AddBox(Node3D parent, Vector3 size, Vector3 localPos, Material mat, bool castShadow = false)
    {
        var mi = new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = size },
            Position = localPos,
            MaterialOverride = mat,
            CastShadow = castShadow ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off,
        };
        parent.AddChild(mi);
        return mi;
    }

    /// <summary>家：石基＋米色墙＋木梁＋红瓦人字顶＋暖窗——正面朝南（+Z，镜头侧）。</summary>
    private void SpawnHouse3D(Vector3 pos)
    {
        var root = new Node3D { Position = pos };
        // 石基与墙身（约 2.5 倍人高——顶栏下方完整入镜）
        AddBox(root, new Vector3(88, 6, 66), new Vector3(0, 3, 0), Hd2DArt.HouseStoneMaterial(), castShadow: true);
        AddBox(root, new Vector3(80, 26, 58), new Vector3(0, 6 + 13, 0), Hd2DArt.HouseWallMaterial(), castShadow: true);
        // 木构梁柱（四角＋檐下一圈）
        var timber = Hd2DArt.HouseTimberMaterial();
        foreach (var (sx, sz) in new[] { (-1, -1), (1, -1), (-1, 1), (1, 1) })
            AddBox(root, new Vector3(4, 28, 4), new Vector3(sx * 38, 6 + 14, sz * 27), timber, castShadow: true);
        AddBox(root, new Vector3(84, 3.5f, 62), new Vector3(0, 32.2f, 0), timber);
        AddBox(root, new Vector3(84, 3, 62), new Vector3(0, 20, 0), timber);
        // 红瓦人字顶（PrismMesh：屋脊沿 X，镜头侧露出整片坡屋面与山墙檐口）
        var roof = new MeshInstance3D
        {
            Mesh = new PrismMesh { Size = new Vector3(96, 22, 70) },
            Position = new Vector3(0, 6 + 26 + 11, 0),
            MaterialOverride = Hd2DArt.HouseRoofMaterial(),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
        };
        root.AddChild(roof);
        // 烟囱
        AddBox(root, new Vector3(9, 20, 9), new Vector3(24, 44, -12), Hd2DArt.HouseStoneMaterial(), castShadow: true);
        // 正面门＋暖窗（+Z 面）
        AddBox(root, new Vector3(17, 20, 2.5f), new Vector3(0, 6 + 10, 30.5f), Hd2DArt.DoorMaterial());
        AddBox(root, new Vector3(19, 3, 3.5f), new Vector3(0, 27.5f, 30.8f), timber);
        var glow = Hd2DArt.WindowGlowMaterial();
        foreach (var wx in new[] { -24f, 24f })
        {
            AddBox(root, new Vector3(13, 9, 2.5f), new Vector3(wx, 21, 30.5f), glow);
            AddBox(root, new Vector3(13, 2, 3.5f), new Vector3(wx, 25.6f, 30.8f), timber);
            AddBox(root, new Vector3(2, 9, 3.5f), new Vector3(wx, 21, 30.8f), timber);
        }
        // 侧面窗（东西山墙）
        foreach (var wx in new[] { -41f, 41f })
            AddBox(root, new Vector3(2.5f, 9, 13), new Vector3(wx, 21, 2), glow);
        // 门阶
        AddBox(root, new Vector3(26, 3, 9), new Vector3(0, 1.5f, 34), Hd2DArt.HouseStoneMaterial());
        _entities.AddChild(root);
    }

    /// <summary>市集棚：木台＋四柱＋条纹布篷＋货箱/果蔬——低模受光，与 2D 图集的摊位对应。</summary>
    private void SpawnMarketStall3D(Vector3 pos)
    {
        var root = new Node3D { Position = pos };
        var wood = Hd2DArt.HouseTimberMaterial();
        var crate = Hd2DArt.CrateMaterial();
        AddBox(root, new Vector3(76, 18, 30), new Vector3(0, 9, 0), crate, castShadow: true);
        AddBox(root, new Vector3(82, 4, 34), new Vector3(0, 20, 0), wood, castShadow: true);
        foreach (var (sx, sz) in new[] { (-1, -1), (1, -1), (-1, 1), (1, 1) })
            AddBox(root, new Vector3(4, 42, 4), new Vector3(sx * 37, 21, sz * 15), wood, castShadow: true);
        AddBox(root, new Vector3(64, 4, 8), new Vector3(0, 30, -12), wood);
        // 条纹布篷（前低后高小坡）
        var awning = AddBox(root, new Vector3(92, 4, 54), new Vector3(0, 45, 0), Hd2DArt.StallAwningMaterial(), castShadow: true);
        awning.Rotation = new Vector3(Mathf.DegToRad(-5f), 0, 0);
        // 台面货品：木箱＋三色果蔬
        AddBox(root, new Vector3(15, 8, 12), new Vector3(-23, 26, 1), crate, castShadow: true);
        AddBox(root, new Vector3(14, 7, 10), new Vector3(-23, 33.5f, 1), Hd2DArt.ProduceMaterial(new Color(0.86f, 0.30f, 0.22f), "red"), castShadow: true);
        AddBox(root, new Vector3(14, 8, 10), new Vector3(0, 26, 1), Hd2DArt.ProduceMaterial(new Color(0.42f, 0.72f, 0.26f), "green"), castShadow: true);
        AddBox(root, new Vector3(14, 9, 10), new Vector3(22, 26.5f, 1), Hd2DArt.ProduceMaterial(new Color(0.94f, 0.72f, 0.24f), "gold"), castShadow: true);
        _entities.AddChild(root);
    }

    private void SpawnLandmark(MapsData.Landmark lm)
    {
        var pos = CellTo3D(lm.Cell.X, lm.Cell.Y);
        var labelY = 36f;
        var labelZ = 0f;
        switch (lm.Kind)
        {
            case "tent":
                SpawnHouse3D(pos);
                labelY = 29f;   // 门楣木牌（避免高悬的标签被顶栏 HUD 遮住）
                labelZ = 33f;
                break;
            case "fence":
                SpawnBillboardSprite(LpcTex("spr_fence.png", 128, 25), pos, 0.42f, null, 44f, 12f);
                break;
            case "barrel":
                SpawnBillboardSprite(LpcTex("spr_barrel.png", 58, 63), pos, 0.52f, null, 30f, 16f);
                labelY = 40f;
                break;
            case "sacks":
                SpawnBillboardSprite(LpcTex("spr_sacks.png", 60, 51), pos, 0.52f, null, 30f, 16f);
                break;
            case "grain":
                SpawnBillboardSprite(LpcTex("spr_grain.png", 60, 51), pos, 0.54f, null, 30f, 16f);
                break;
            case "logs":
                SpawnBillboardSprite(LpcTex("spr_logs.png", 52, 55), pos, 0.56f, null, 30f, 16f);
                break;
            case "cart":
                SpawnBillboardSprite(LpcTex("spr_cart.png", 80, 55), pos, 0.52f, null, 36f, 18f);
                break;
            case "market":
                SpawnMarketStall3D(pos);
                labelY = 45f;   // 布篷前沿招牌
                labelZ = 24f;
                break;
            case "cherry":
                SpawnBillboardSprite(Hd2DArt.CherryTree(), pos, 0.60f, new Color(1f, 0.95f, 0.97f), 46f, 24f);
                labelY = 82f;
                break;
            case "pond":
            {
                // v11 鱼泽水面：蓝盘微光（低粗糙度高光——水感靠光照反射，不靠后处理）
                var water = new MeshInstance3D
                {
                    Mesh = new CylinderMesh { TopRadius = 46, BottomRadius = 46, Height = 0.6f },
                    Position = pos + new Vector3(0, 0.35f, 0),
                    MaterialOverride = new StandardMaterial3D
                    {
                        AlbedoColor = new Color(0.15f, 0.4f, 0.55f, 0.9f),
                        EmissionEnabled = true,
                        Emission = new Color(0.08f, 0.28f, 0.42f),
                        EmissionEnergyMultiplier = 0.45f,
                        Roughness = 0.12f,
                        Metallic = 0.1f,
                    },
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                };
                _entities.AddChild(water);
                labelY = 30f;
                break;
            }
        }
        if (lm.Label.Length > 0)
        {
            var lbl = new Label3D
            {
                Font = GameFont.Regular,
                Text = lm.Label,
                Position = pos + new Vector3(0, labelY, labelZ),
                Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
                FontSize = 20,
                PixelSize = lm.Kind is "tent" or "market" ? 0.36f : 0.45f,
                OutlineSize = 6,
                OutlineModulate = new Color(0, 0, 0, 0.8f),
            };
            _entities.AddChild(lbl);
        }
    }

    private static Texture2D LpcTex(string file, int w, int h)
    {
        var path = "res://assets/LPC/Terrain/" + file;
        return ResourceLoader.Exists(path) ? ResourceLoader.Load<Texture2D>(path) : null!;
    }

    // 荒野初始镜头视野内的保证可见落点（spawn (20,4) 周围；均为 '.' 可行走格）
    private static readonly Vector2I[] NearHerbCells =
    {
        new(17, 2), new(15, 3), new(19, 3), new(16, 5), new(18, 5),
        new(21, 4), new(15, 7), new(20, 7), new(17, 8), new(21, 8),
    };
    private static readonly Vector2I[] NearBeastCells =
    {
        new(23, 4), new(16, 5), new(24, 6), new(14, 3), new(21, 8),
    };

    private static bool IsWildReserved(int x, int y)
    {
        if (x == 20 && y == 6) return true; // 兽径标记
        foreach (var c in NearHerbCells) if (c.X == x && c.Y == y) return true;
        foreach (var c in NearBeastCells) if (c.X == x && c.Y == y) return true;
        return false;
    }

    private static bool IsMineReserved(int x, int y)
    {
        foreach (var c in MapsData.NpcMineCells) if (c.X == x && c.Y == y) return true;
        foreach (var c in MapsData.DigCells) if (c.X == x && c.Y == y) return true;
        return false;
    }

    private Vector2I NextWildCell(Vector2I[] near, HashSet<Vector2I> used, int seed)
    {
        foreach (var c in near)
        {
            if (!used.Contains(c) && MapsData.Wilds.Rows[c.Y][c.X] == '.')
            {
                used.Add(c);
                return c;
            }
        }
        // 视野外补位：全图 '.' 格按确定性序取（跳过已占格）
        var free = new List<Vector2I>();
        for (var y = 1; y < _rows - 1; y++)
            for (var x = 1; x < _cols - 1; x++)
                if (MapsData.Wilds.Rows[y][x] == '.' && !used.Contains(new Vector2I(x, y)))
                    free.Add(new Vector2I(x, y));
        if (free.Count == 0) return MapsData.Wilds.Spawn;
        var pick = free[Math.Abs(seed) % free.Count];
        used.Add(pick);
        return pick;
    }

    private static Vector3 WildCellPos(Vector2I cell, int jitterSeed)
    {
        var jx = (jitterSeed % 7) - 3;
        var jz = ((jitterSeed / 7) % 7) - 3;
        return new Vector3(cell.X * Tile + Tile * 0.5f + jx, 0, cell.Y * Tile + Tile * 0.5f + jz);
    }

    private void SpawnWildEntities()
    {
        var used = new HashSet<Vector2I>();
        var herbs = _host.World.HerbsAt("聚居地");
        var hi = 0;
        foreach (var herb in herbs)
        {
            var strand = herb.Stored.Strands;
            var mature = strand >= 100;
            var nearly = strand >= 98;
            var cell = NextWildCell(NearHerbCells, used, hi * 13 + 5);
            var pos = WildCellPos(cell, hi * 31 + 7);
            hi++;
            SpawnBillboardSprite(Hd2DArt.HerbTexture(mature), pos, mature ? 0.74f : nearly ? 0.68f : 0.52f,
                mature ? new Color(1f, 1f, 0.86f) : nearly ? new Color(0.96f, 1f, 0.82f) : new Color(0.80f, 0.92f, 0.76f),
                24f, 12f);
            // v10 成株提示：金环地光（远处可见——野外采集的目标标识）
            if (mature)
            {
                var glow = new MeshInstance3D
                {
                    Mesh = new CylinderMesh { TopRadius = 15, BottomRadius = 15, Height = 0.8f },
                    Position = pos + new Vector3(0, 0.8f, 0),
                    MaterialOverride = new StandardMaterial3D
                    {
                        AlbedoColor = new Color(1f, 0.86f, 0.4f, 0.34f),
                        EmissionEnabled = true,
                        Emission = new Color(1f, 0.82f, 0.32f),
                        EmissionEnergyMultiplier = 1.1f,
                        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                    },
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                };
                _entities.AddChild(glow);
            }
            var lbl = new Label3D
            {
                Font = GameFont.Regular,
                Text = mature ? $"野草·{strand}缕（可采）" : nearly ? $"野草·{strand}缕（将熟）" : $"野草·{strand}缕",
                Position = pos + new Vector3(0, 28, 0),
                Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
                FontSize = 16,
                PixelSize = 0.38f,
                Modulate = mature ? new Color(1f, 0.93f, 0.55f) : nearly ? new Color(0.88f, 1f, 0.68f) : new Color(0.72f, 0.90f, 0.68f),
                OutlineSize = 6,
                OutlineModulate = new Color(0, 0, 0, 0.8f),
            };
            _entities.AddChild(lbl);
            // 幼草自留（全额入体·攒工本）——成株寄售（现状）·幼株本就不可寄（不满一份）
            if (mature)
                _interactables.Add(($"采野草寄售（{strand} 缕·耗一息）", pos, InteractRadius,
                    () => { _log("▸ " + _host.GatherHerb(herb)); _refreshHud(); RefreshWildEntities(); }));
            else
                _interactables.Add(($"采幼草自留（{strand} 缕入体·自断留青·耗一息）", pos, InteractRadius,
                    () => { _log("▸ " + _host.GatherHerbSelf(herb)); _refreshHud(); RefreshWildEntities(); }));
        }

        var beasts = _host.World.BeastsAt("聚居地");
        var bi = 0;
        foreach (var beast in beasts)
        {
            var tier = beast.SpeciesTier;
            if (tier <= 0) tier = beast.Stored.Strands switch { >= 800 => 4, >= 300 => 3, >= 100 => 2, _ => 1 };
            var species = BeastCatalog.SpeciesOfTier(tier, (int)(beast.Stored.Strands + bi * 17));
            var speciesName = species?.Name ?? "荒狼";
            var cell = NextWildCell(NearBeastCells, used, bi * 23 + 11);
            var pos = WildCellPos(cell, bi * 37 + 3);
            bi++;
            SpawnBillboardSprite(Hd2DArt.BeastTexture(tier), pos, 0.86f + tier * 0.08f, null,
                42f + tier * 7f, 22f + tier * 5f);
            var lbl = new Label3D
            {
                Font = GameFont.Regular,
                Text = $"妖兽·{speciesName}（T{tier}）·{beast.Stored.Strands}缕",
                Position = pos + new Vector3(0, 46 + tier * 5, 0),
                Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
                FontSize = 17,
                PixelSize = 0.36f,
                Modulate = new Color(1f, 0.78f, 0.62f),
                OutlineSize = 6,
                OutlineModulate = new Color(0, 0, 0, 0.85f),
            };
            _entities.AddChild(lbl);
            var power = _host.World.StrengthOf(_host.Player);
            var canBeat = power >= beast.Stored.Strands;
            _interactables.Add(($"猎杀妖兽（蕴灵 {beast.Stored.Strands} vs 战力 {power}{(canBeat ? "" : "·打不过")}·耗一息）",
                pos, InteractRadius + 4,
                () => { _log("▸ " + _host.HuntBeast(beast)); _refreshHud(); RefreshWildEntities(); }));
        }

        // 兽径（spawn→出口 路旁）：环顾兽情（远征一息）——推一息看新草/新兽（复刻 2D 版入口）
        var post = WildCellPos(new Vector2I(20, 6), 0);
        var postLbl = new Label3D
        {
            Font = GameFont.Regular,
            Text = "〔兽径〕环顾兽情",
            Position = post + new Vector3(0, 12, 0),
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            FontSize = 14,
            PixelSize = 0.34f,
            Modulate = new Color(1f, 0.85f, 0.55f),
            OutlineSize = 6,
            OutlineModulate = new Color(0, 0, 0, 0.8f),
        };
        _entities.AddChild(postLbl);
        var marker = new MeshInstance3D
        {
            Mesh = new CylinderMesh { TopRadius = 9, BottomRadius = 11, Height = 1.2f },
            Position = post + new Vector3(0, 1.2f, 0),
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = new Color(0.78f, 0.62f, 0.32f, 0.45f),
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                Roughness = 1f,
                SpecularMode = BaseMaterial3D.SpecularModeEnum.Disabled,
            },
        };
        _entities.AddChild(marker);
        _interactables.Add(("环顾兽情（耗一息）", post, InteractRadius + 8,
            () => { _log("▸ " + _host.BeastReport()); _refreshHud(); RefreshWildEntities(); }));
    }

    private void SpawnHomeInteractables()
    {
        _interactables.Add(("宿营一夜（世界推 12 息）", CellTo3D(20, 8), InteractRadius + 10,
            () => { _log("▸ " + _host.Camp()); _refreshHud(); }));
        _interactables.Add(("进坊市（开店买卖）", CellTo3D(23, 8), InteractRadius + 10,
            _openShop));
        _interactables.Add(("进丹房（合炼丹药）", CellTo3D(9, 9), InteractRadius + 10,
            () => _openCraft("pill")));
        _interactables.Add(("进器坊（铸器）", CellTo3D(33, 16), InteractRadius + 10,
            () => _openCraft("good")));
        _interactables.Add(("进阵坊（布阵）", CellTo3D(31, 9), InteractRadius + 10,
            () => _openCraft("array")));
        // v6 田与社：灵田地标→FarmPanel；议事地标→SocietyPanel
        _interactables.Add(("进灵田（下种/收成/夺田）", CellTo3D(16, 10), InteractRadius + 10,
            _openFarm));
        _interactables.Add(("聚居地议事（投靠/请辞/决斗）", CellTo3D(24, 12), InteractRadius + 10,
            _openSociety));
    }

    private void SpawnFarmInteractable()
    {
        _interactables.Add(("看灵田（下种/收成/夺田）", CellTo3D(20, 12), InteractRadius + 10,
            _openFarm));
        // v11 鱼泽（药园水畔）：活标签＝世界账（尾数/群蕴灵）＋E 开渔面板
        if (_host.Pond is { } pond)
        {
            var pos = CellTo3D(5, 21);
            var lbl = new Label3D
            {
                Font = GameFont.Regular,
                Text = $"鱼泽 · {pond.FishCount} 尾 · 蓄灵 {pond.FishStored.Strands} 缕",
                Position = pos + new Vector3(0, 22, 0),
                Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
                FontSize = 16,
                PixelSize = 0.36f,
                Modulate = new Color(0.72f, 0.92f, 1f),
                OutlineSize = 6,
                OutlineModulate = new Color(0, 0, 0, 0.8f),
            };
            _entities.AddChild(lbl);
            _interactables.Add(("看鱼泽（下竿/捞大留小）", pos, InteractRadius + 10, _openFish));
        }
    }

    // ══════════ v9 矿山（在役矿洞情报位＋可掘之处＋自掘矿洞入口） ══════════

    private void SpawnMineInteractables()
    {
        // 在役矿洞 1~6（前 6 座——各有矿工席位在役）：标签即世界账（工晶枚数/丰度/熟度）
        for (var i = 0; i < MapsData.NpcMineCells.Length && i < _host.Mines.Count; i++)
        {
            var mine = _host.Mines[i];
            var pos = CellTo3D(MapsData.NpcMineCells[i].X, MapsData.NpcMineCells[i].Y);
            var lbl = new Label3D
            {
                Font = GameFont.Regular,
                Text = _host.MineTag(mine),
                Position = pos + new Vector3(0, 40, -18),
                Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
                FontSize = 17,
                PixelSize = 0.36f,
                Modulate = new Color(0.82f, 0.84f, 0.92f),
                OutlineSize = 6,
                OutlineModulate = new Color(0, 0, 0, 0.85f),
            };
            _entities.AddChild(lbl);
            _interactables.Add(($"看矿务（{mine.Name}·在役矿工年满即采）", pos, InteractRadius + 8, _openMine));
        }

        // 可掘之处（下一口）：矿不自凝——洞本身零灵气，产出全看投工
        if (_host.PlayerMines.Count < MapsData.DigCells.Length)
        {
            var spot = MapsData.DigCells[_host.PlayerMines.Count];
            var pos = CellTo3D(spot.X, spot.Y);
            var marker = new MeshInstance3D
            {
                Mesh = new CylinderMesh { TopRadius = 10, BottomRadius = 12, Height = 1.2f },
                Position = pos + new Vector3(0, 1.2f, 0),
                MaterialOverride = new StandardMaterial3D
                {
                    AlbedoColor = new Color(0.82f, 0.66f, 0.34f, 0.45f),
                    Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                    Roughness = 1f,
                    SpecularMode = BaseMaterial3D.SpecularModeEnum.Disabled,
                },
            };
            _entities.AddChild(marker);
            var lbl = new Label3D
            {
                Font = GameFont.Regular,
                Text = "〔可掘之处〕掘一口矿洞",
                Position = pos + new Vector3(0, 16, 0),
                Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
                FontSize = 15,
                PixelSize = 0.34f,
                Modulate = new Color(1f, 0.85f, 0.55f),
                OutlineSize = 6,
                OutlineModulate = new Color(0, 0, 0, 0.8f),
            };
            _entities.AddChild(lbl);
            _interactables.Add(("掘一口矿洞（远征一息·无席位绑定——投工年满自采）", pos, InteractRadius + 6,
                () => { _log("▸ " + _host.DigMine()); _refreshHud(); RefreshMineEntities(); }));
        }

        // 自掘矿洞入口（已掘的每一口——依次落在可掘之处上）
        for (var i = 0; i < _host.PlayerMines.Count; i++)
        {
            var mine = _host.PlayerMines[i];
            var cell = MapsData.DigCells[i];
            var pos = CellTo3D(cell.X, cell.Y);
            SpawnBillboardSprite(LpcTex("spr_ore.png", 64, 56), pos, 0.92f, new Color(1.05f, 0.98f, 0.84f), 40f, 22f);
            var lbl = new Label3D
            {
                Font = GameFont.Regular,
                Text = _host.MineTag(mine),
                Position = pos + new Vector3(0, 44, 0),
                Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
                FontSize = 17,
                PixelSize = 0.36f,
                Modulate = new Color(1f, 0.93f, 0.62f),
                OutlineSize = 6,
                OutlineModulate = new Color(0, 0, 0, 0.85f),
            };
            _entities.AddChild(lbl);
            _interactables.Add(($"矿务（{mine.Name}·投工/采掘）", pos, InteractRadius + 6, _openMine));
        }
    }

    /// <summary>矿务动作后刷新矿山图（玩家原地不动——标签/入口/可掘之处随账更新）。</summary>
    public void RefreshMineEntities()
    {
        if (_currentMap != "mine") return;
        var cell = new Vector2I(
            Mathf.Clamp((int)(_player.Position.X / Tile), 0, _cols - 1),
            Mathf.Clamp((int)(_player.Position.Z / Tile), 0, _rows - 1));
        GoTo("mine", cell);
    }

    /// <summary>鱼泽动作后刷新药园图（玩家原地不动——鱼泽标签随账更新）。</summary>
    public void RefreshFarmEntities()
    {
        if (_currentMap != "farm") return;
        var cell = new Vector2I(
            Mathf.Clamp((int)(_player.Position.X / Tile), 0, _cols - 1),
            Mathf.Clamp((int)(_player.Position.Z / Tile), 0, _rows - 1));
        GoTo("farm", cell);
    }

    private void RefreshWildEntities()
    {
        if (_currentMap != "wilds") return;
        GoTo("wilds", MapsData.Wilds.Spawn);
    }

    /// <summary>浮层打开时隐藏世界提示标签。</summary>
    public void SetHudVisible(bool visible) => _promptLabel!.Visible = visible;

    public override void _ExitTree()
    {
        if (_touchControls != null && GodotObject.IsInstanceValid(_touchControls))
            _touchControls.SetInteractAvailable(false);
    }
}
