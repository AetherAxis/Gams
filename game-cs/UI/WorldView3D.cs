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
    private bool _eHeld;
    private int _playerRow = RowDown;
    private int _playerFrame;
    private float _animAccum;
    private Label3D? _promptLabel;

    public WorldView3D(WorldHost host, Action<string> log, Action refreshHud, Action openShop, Action<string> openCraft,
        Action openFarm, Action openSociety)
    {
        _host = host;
        _log = log;
        _refreshHud = refreshHud;
        _openShop = openShop;
        _openCraft = openCraft;
        _openFarm = openFarm;
        _openSociety = openSociety;
    }

    public override void _Ready()
    {
        // 光照
        _sun.Rotation = new Vector3(Mathf.DegToRad(-50), Mathf.DegToRad(-30), 0);
        _sun.LightEnergy = 1.2f;
        _sun.ShadowEnabled = true;
        AddChild(_sun);
        var ambient = new WorldEnvironment();
        var env = new Godot.Environment();
        env.BackgroundMode = Godot.Environment.BGMode.Color;
        env.BackgroundColor = new Color(0.12f, 0.16f, 0.1f);
        env.AmbientLightSource = Godot.Environment.AmbientSource.Color;
        env.AmbientLightColor = new Color(0.4f, 0.45f, 0.35f);
        env.AmbientLightEnergy = 0.8f;
        ambient.Environment = env;
        AddChild(ambient);

        // 玩家（LPC 四层 billboard）
        BuildPlayer();
        AddChild(_player);

        // 相机臂（Demo3D/CameraRig.gd 平移——SpringArm 防穿地）
        _camRig.SpringLength = 8f;
        _camRig.Rotation = new Vector3(Mathf.DegToRad(-35), 0, 0);   // HD-2D 俯角
        _player.AddChild(_camRig);
        _cam.Projection = Camera3D.ProjectionType.Orthogonal;
        _cam.Size = 14;   // 正交视野范围
        _camRig.AddChild(_cam);

        // 实体层
        _entities = new Node3D();
        AddChild(_entities);

        // 交互提示（3D 标签）
        _promptLabel = new Label3D
        {
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            NoDepthTest = true,
            FixedSize = false,
            Modulate = new Color(1, 0.95f, 0.7f),
        };
        _promptLabel.FontSize = 32;
        AddChild(_promptLabel);

        GoTo("home", MapsData.Home.Spawn);
    }

    public override void _PhysicsProcess(double delta)
    {
        var d = (float)delta;
        if (_lock > 0) _lock -= d;

        // WASD 移动（3D 世界坐标——XZ 平面）
        var x = KeyAxis(Key.D, Key.Right, Key.A, Key.Left);
        var z = KeyAxis(Key.S, Key.Down, Key.W, Key.Up);
        var input = new Vector3(x, 0, z);
        var speed = MoveSpeed * (Input.IsKeyPressed(Key.Shift) ? SprintMultiplier : 1f);
        var velocity = input.Normalized() * speed * d;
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
        if (_promptLabel != null)
        {
            _promptLabel.Text = near == null ? "" : $"[E] {near.Value.Prompt}";
            _promptLabel.Position = _player.Position + new Vector3(0, 90, 0);
        }
        if (near != null && Input.IsKeyPressed(Key.E) && !_eHeld) { _eHeld = true; near.Value.Act(); }
        if (!Input.IsKeyPressed(Key.E)) _eHeld = false;

        if (_lock > 0) return;
        foreach (var (pos, to, spawn) in _exits)
            if (_player.Position.DistanceTo(pos) <= ExitRadius)
            {
                GoTo(to, spawn);
                break;
            }
    }

    private static float KeyAxis(Key positive, Key positiveAlt, Key negative, Key negativeAlt)
        => (Input.IsKeyPressed(positive) || Input.IsKeyPressed(positiveAlt) ? 1 : 0)
           - (Input.IsKeyPressed(negative) || Input.IsKeyPressed(negativeAlt) ? 1 : 0);

    // ══════════ 玩家 LPC ══════════

    private void BuildPlayer()
    {
        var prefixes = new[] { "legs", "body", "torso", "head" };
        var modulates = new[]
        {
            new Color(0.84f, 0.9f, 1.0f),   // 青衫 legs
            Colors.White,                     // body
            new Color(0.58f, 0.84f, 0.92f),   // 青衫 torso
            Colors.White,                     // head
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
                PixelSize = 0.4f,
                Shaded = true,
                DoubleSided = false,
                TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
            };
            spr.Hframes = tex.GetWidth() / FrameSize;
            spr.Vframes = tex.GetHeight() / FrameSize;
            spr.Modulate = modulates[i];
            spr.Position = new Vector3(0, 32 * 0.4f, 0);   // 抬到脚底线上
            _player.AddChild(spr);
            _playerLayers.Add(spr);
        }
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

        // 地面（一整块草地平面——比逐格 3D tile 便宜且更 HD-2D）
        var ground = new MeshInstance3D();
        var groundMesh = new BoxMesh { Size = new Vector3(_cols * Tile, 2, _rows * Tile) };
        ground.Mesh = groundMesh;
        ground.Position = new Vector3(_cols * Tile * 0.5f, -1, _rows * Tile * 0.5f);
        var mat = new StandardMaterial3D
        {
            AlbedoColor = mapId == "farm" ? new Color(0.3f, 0.42f, 0.2f) : new Color(0.22f, 0.35f, 0.15f),
            Roughness = 0.9f,
        };
        ground.MaterialOverride = mat;
        _entities.AddChild(ground);

        // 边界（四面矮墙）
        BuildBoundary(map);

        // 地图内容（树/障碍/道具/光门——全 billboard）
        for (var y = 0; y < _rows; y++)
            for (var x = 0; x < _cols; x++)
            {
                var ch = map.Rows[y][x];
                var h = Hash2(x, y);
                switch (ch)
                {
                    case 'T': SpawnBillboard("res://assets/Terrain/Grass.png", CellTo3D(x, y), 1.6f, tint: new Color(0.4f, 0.7f, 0.3f)); break;
                    case 'R': SpawnBillboard("res://assets/Environment/Rock.png", CellTo3D(x, y), 0.8f); break;
                    case 'O': SpawnBillboard("res://assets/Environment/Rock.png", CellTo3D(x, y), 1.2f, tint: new Color(1.3f, 1.1f, 0.6f)); break;
                    case 'E': break;   // 光门按 exits 数据生成
                }
            }

        foreach (var ex in map.Exits) SpawnExit(ex);
        foreach (var lm in map.Landmarks) SpawnLandmark(lm);
        if (mapId == "wilds") SpawnWildEntities();
        if (mapId == "home") SpawnHomeInteractables();
        if (mapId == "farm") SpawnFarmInteractable();

        // 玩家出生点
        _player.Position = CellTo3D(spawnCell.X, spawnCell.Y);
        _camRig.GlobalPosition = _player.Position + new Vector3(0, 1.5f, 0);
    }

    private void BuildBoundary(MapsData.MapDef map)
    {
        var wallColor = new Color(0.15f, 0.25f, 0.1f);
        var walls = new (Vector3 size, Vector3 pos)[]
        {
            (new Vector3(_cols * Tile, 60, 16), new Vector3(_cols * Tile * 0.5f, 30, 0)),
            (new Vector3(_cols * Tile, 60, 16), new Vector3(_cols * Tile * 0.5f, 30, _rows * Tile)),
            (new Vector3(16, 60, _rows * Tile), new Vector3(0, 30, _rows * Tile * 0.5f)),
            (new Vector3(16, 60, _rows * Tile), new Vector3(_cols * Tile, 30, _rows * Tile * 0.5f)),
        };
        foreach (var (size, pos) in walls)
        {
            var wall = new MeshInstance3D();
            wall.Mesh = new BoxMesh { Size = size };
            wall.Position = pos;
            wall.MaterialOverride = new StandardMaterial3D { AlbedoColor = wallColor };
            _entities.AddChild(wall);
        }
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

    private Sprite3D SpawnBillboard(string path, Vector3 pos, float scale = 1f, Color? tint = null)
    {
        if (!ResourceLoader.Exists(path)) return new Sprite3D();
        var tex = ResourceLoader.Load<Texture2D>(path);
        var spr = new Sprite3D
        {
            Texture = tex,
            Billboard = BaseMaterial3D.BillboardModeEnum.FixedY,
            PixelSize = 0.3f * scale,
            Shaded = true,
            DoubleSided = false,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
        };
        spr.Position = pos + new Vector3(0, tex.GetHeight() * 0.3f * scale * 0.5f, 0);
        if (tint.HasValue) spr.Modulate = tint.Value;
        _entities.AddChild(spr);
        return spr;
    }

    private void SpawnExit(MapsData.Exit ex)
    {
        var pos = CellTo3D(ex.Cell.X, ex.Cell.Y);
        // 光门＝金色发光 billboard（无 3D 模型——圆环用 ArcMesh 简化为发光圆柱）
        var ring = new MeshInstance3D();
        ring.Mesh = new CylinderMesh { TopRadius = 20, BottomRadius = 20, Height = 4 };
        ring.Position = pos + new Vector3(0, 2, 0);
        ring.MaterialOverride = new StandardMaterial3D
        {
            AlbedoColor = new Color(1, 0.9f, 0.4f, 0.5f),
            Emission = new Color(1, 0.9f, 0.4f, 0.3f),
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        };
        _entities.AddChild(ring);
        var lbl = new Label3D
        {
            Text = $"→ {ex.Label}",
            Position = pos + new Vector3(0, 40, 0),
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            FontSize = 24,
            Modulate = new Color(1, 0.95f, 0.6f),
        };
        _entities.AddChild(lbl);
        _exits.Add((pos, ex.To, ex.Spawn));
    }

    private void SpawnLandmark(MapsData.Landmark lm)
    {
        var texPath = lm.Kind switch
        {
            "tent" => "res://assets/LPC/Terrain/spr_tent.png",
            "fence" => "res://assets/LPC/Terrain/spr_fence.png",
            "barrel" => "res://assets/LPC/Terrain/spr_barrel.png",
            "sacks" => "res://assets/LPC/Terrain/spr_sacks.png",
            "grain" => "res://assets/LPC/Terrain/spr_grain.png",
            "logs" => "res://assets/LPC/Terrain/spr_logs.png",
            "cart" => "res://assets/LPC/Terrain/spr_cart.png",
            "market" => "res://assets/LPC/Terrain/spr_sacks.png",
            _ => "",
        };
        if (texPath.Length > 0)
        {
            var spr = SpawnBillboard(texPath, CellTo3D(lm.Cell.X, lm.Cell.Y), 1.2f);
            if (lm.Kind == "market") spr.Modulate = new Color(1.1f, 1.0f, 0.8f);
        }
        if (lm.Label.Length > 0)
        {
            var lbl = new Label3D
            {
                Text = lm.Label,
                Position = CellTo3D(lm.Cell.X, lm.Cell.Y) + new Vector3(0, 60, 0),
                Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
                FontSize = 20,
                };
            _entities.AddChild(lbl);
        }
    }

    private void SpawnWildEntities()
    {
        var rng = new Random(617);
        foreach (var herb in _host.World.HerbsAt("聚居地"))
        {
            var mature = herb.Stored.Strands >= 100;
            var pos = RandomWalkable3D(rng);
            var spr = SpawnBillboard("res://assets/Terrain/Grass.png", pos, mature ? 1.0f : 0.5f,
                mature ? new Color(0.7f, 1.0f, 0.55f) : new Color(0.5f, 0.65f, 0.45f, 0.7f));
            if (mature)
                _interactables.Add(($"采集野粟（远征一息·{herb.Stored.Strands} 缕整株易主）", pos, InteractRadius,
                    () => { _log("▸ " + _host.GatherHerb(herb)); _refreshHud(); RefreshWildEntities(); }));
        }
        foreach (var beast in _host.World.BeastsAt("聚居地"))
        {
            var pos = RandomWalkable3D(rng);
            var spr = SpawnBillboard("res://assets/Environment/Rock.png", pos, 0.7f, new Color(1.4f, 0.5f, 0.45f));
            var lbl = new Label3D
            {
                Text = $"兽·蕴灵 {beast.Stored.Strands}",
                Position = pos + new Vector3(0, 40, 0),
                Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
                FontSize = 18,
                    Modulate = new Color(1, 0.7f, 0.6f),
            };
            _entities.AddChild(lbl);
            _interactables.Add(($"猎杀（远征一息·蕴灵 {beast.Stored.Strands} vs 战力 {_host.World.StrengthOf(_host.Player)}）",
                pos, InteractRadius, () => { _log("▸ " + _host.HuntBeast(beast)); _refreshHud(); RefreshWildEntities(); }));
        }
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
    }

    private void RefreshWildEntities()
    {
        if (_currentMap != "wilds") return;
        GoTo("wilds", MapsData.Wilds.Spawn);
    }

    private Vector3 RandomWalkable3D(Random rng)
    {
        for (var guard = 0; guard < 200; guard++)
        {
            var x = rng.Next(4, Math.Max(5, _rows - 4));
            var y = rng.Next(4, Math.Max(5, _rows - 4));
            var ch = MapsData.Wilds.Rows[y][x];
            if (ch is '.' or 'T' or 'R' or 'E')
                return CellTo3D(x, y) + new Vector3(rng.Next(-8, 8), 0, rng.Next(-4, 8));
        }
        return CellTo3D(20, 14);
    }

    /// <summary>浮层打开时隐藏世界提示标签。</summary>
    public void SetHudVisible(bool visible) => _promptLabel!.Visible = visible;
}
