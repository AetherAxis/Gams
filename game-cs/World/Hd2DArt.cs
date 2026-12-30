#nullable enable
using System;
using System.Collections.Generic;
using Godot;

namespace Gams.CsGame.World;

/// <summary>
/// HD-2D 表现层美术工厂（纯 game-cs 表现层·不动 QiCycle 规则）：
/// ① 程序化像素地表纹理（草地/土路/灵田/矿岩——逐像素噪声＋草簇高光＋小花，最近点采样）；
/// ② LPC 图集切片（outside.png/plants.png 的真像素树/灌木/樱树/市集棚）；
/// ③ 地面椭圆软阴影与屏幕暗角（HD-2D 纵深与氛围）。
/// 所有纹理按需生成并缓存；仅在主线程调用。
/// </summary>
internal static class Hd2DArt
{
    public const string OutsideAtlas = "res://assets/LPC/Terrain/outside.png";
    public const string PlantsAtlas = "res://assets/LPC/Terrain/plants.png";

    private static readonly Dictionary<string, Texture2D> TexCache = new();
    private static readonly Dictionary<string, AtlasTexture> AtlasCache = new();
    private static readonly Dictionary<string, StandardMaterial3D> MatCache = new();

    // ══════════ 基础哈希（确定性） ══════════

    private static uint Hash(uint x)
    {
        x ^= x >> 16;
        x *= 0x7feb352d;
        x ^= x >> 15;
        x *= 0x846ca68b;
        x ^= x >> 16;
        return x;
    }

    private static float Rand(int x, int y, int seed)
        => (Hash((uint)(x * 374761393 + y * 668265263 + seed * 144665)) & 0xffff) / 65535f;

    private static Color Mix(Color a, Color b, float t)
        => new(a.R + (b.R - a.R) * t, a.G + (b.G - a.G) * t, a.B + (b.B - a.B) * t, 1f);

    // ══════════ 程序化像素地表 ══════════

    /// <summary>4×4 格像素草地块（256×256·每格 64px——与 32 单位/格配合，1 texel≈0.5 世界单位）。</summary>
    public static Texture2D GrassBlock(string mapId)
    {
        var key = "grass:" + mapId;
        if (TexCache.TryGetValue(key, out var cached)) return cached;
        Color dark, mid, light;
        switch (mapId)
        {
            case "mine":
                dark = new Color(0.24f, 0.22f, 0.20f);
                mid = new Color(0.37f, 0.34f, 0.30f);
                light = new Color(0.50f, 0.46f, 0.40f);
                break;
            case "wilds":
                dark = new Color(0.09f, 0.20f, 0.12f);
                mid = new Color(0.17f, 0.33f, 0.19f);
                light = new Color(0.27f, 0.46f, 0.27f);
                break;
            case "farm":
                dark = new Color(0.22f, 0.38f, 0.16f);
                mid = new Color(0.36f, 0.54f, 0.22f);
                light = new Color(0.52f, 0.68f, 0.30f);
                break;
            default: // home
                dark = new Color(0.16f, 0.34f, 0.15f);
                mid = new Color(0.28f, 0.49f, 0.21f);
                light = new Color(0.43f, 0.62f, 0.28f);
                break;
        }
        const int size = 256;
        const int tile = 64;
        var img = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
        var seed = mapId.GetHashCode() & 0xfff;
        for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var tx = x / tile;
                var ty = y / tile;
                var tileSeed = seed + tx * 31 + ty * 57;
                // 大块明暗（贴块级色调差）＋细噪
                var tileTone = Rand(tx, ty, tileSeed + 3);
                var n = Rand(x >> 1, y >> 1, tileSeed + 5) * 0.55f + Rand(x, y, tileSeed + 7) * 0.45f;
                var c = Mix(dark, mid, MathClamp01(0.22f + tileTone * 0.40f + n * 0.38f));
                if (n > 0.80f) c = Mix(c, light, (n - 0.80f) * 1.4f);
                // 草簇（小块暗色/亮色笔画）
                var tuft = Rand(x / 3, y / 4, tileSeed + 11);
                if (tuft > 0.86f) c = Mix(c, dark, 0.50f);
                else if (tuft < 0.04f) c = Mix(c, light, 0.45f);
                // 偶发小花（1px 白/黄）——只有 home/farm/wilds 的草（稀疏点缀）
                if (mapId != "mine")
                {
                    var flower = Rand(x / 7, y / 7, tileSeed + 23);
                    if (flower > 0.9992f)
                        c = ((x + y) & 1) == 0 ? new Color(0.94f, 0.92f, 0.82f) : new Color(0.93f, 0.82f, 0.42f);
                }
                img.SetPixel(x, y, c);
            }
        var tex = ImageTexture.CreateFromImage(img);
        TexCache[key] = tex;
        return tex;
    }

    /// <summary>灵田土块（4×4 格·深棕垄沟＋成排嫩苗像素）。</summary>
    public static Texture2D SoilBlock()
    {
        const string key = "soil";
        if (TexCache.TryGetValue(key, out var cached)) return cached;
        const int size = 256;
        var img = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
        for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var row = y % 32; // 每格两垄
                var n = Rand(x >> 1, y, 77) * 0.6f + Rand(x, y, 78) * 0.4f;
                Color c;
                if (row < 5) c = new Color(0.20f, 0.13f, 0.08f);                    // 沟影
                else if (row < 10) c = Mix(new Color(0.42f, 0.30f, 0.19f), new Color(0.55f, 0.40f, 0.25f), n);
                else
                {
                    c = Mix(new Color(0.31f, 0.22f, 0.14f), new Color(0.44f, 0.31f, 0.20f), n);
                    if (row is >= 13 and <= 22 && (x + (y / 32) * 7) % 16 < 4 && n > 0.35f)
                        c = Mix(new Color(0.24f, 0.48f, 0.18f), new Color(0.45f, 0.68f, 0.26f), n); // 嫩苗
                }
                img.SetPixel(x, y, c);
            }
        var tex = ImageTexture.CreateFromImage(img);
        TexCache[key] = tex;
        return tex;
    }

    /// <summary>土路（64×64 可平铺——暖棕土色＋碎石点）。</summary>
    public static Texture2D DirtBlock()
    {
        const string key = "dirt";
        if (TexCache.TryGetValue(key, out var cached)) return cached;
        const int size = 64;
        var img = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
        for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var n = Rand(x >> 1, y >> 1, 131) * 0.55f + Rand(x, y, 132) * 0.45f;
                var c = Mix(new Color(0.36f, 0.28f, 0.19f), new Color(0.56f, 0.44f, 0.29f), n);
                if (Rand(x / 2, y / 2, 133) > 0.94f) c = new Color(0.68f, 0.58f, 0.42f); // 碎石
                img.SetPixel(x, y, c);
            }
        var tex = ImageTexture.CreateFromImage(img);
        TexCache[key] = tex;
        return tex;
    }

    // ══════════ 荒野实体像素画：野草 / 妖兽 ══════════

    /// <summary>野草像素图（32×32）：成株开金花带灵光，幼株为青绿小苗——与布景灌木明显区分。</summary>
    public static Texture2D HerbTexture(bool mature)
    {
        var key = mature ? "herb:mature" : "herb:young";
        if (TexCache.TryGetValue(key, out var cached)) return cached;
        const int w = 32, h = 32;
        var img = Image.CreateEmpty(w, h, false, Image.Format.Rgba8);
        img.Fill(new Color(0, 0, 0, 0));
        void Px(int x, int y, Color c)
        {
            if (x >= 0 && y >= 0 && x < w && y < h) img.SetPixel(x, y, c);
        }
        var stem = mature ? new Color(0.26f, 0.62f, 0.26f) : new Color(0.30f, 0.52f, 0.26f);
        var leaf = mature ? new Color(0.44f, 0.84f, 0.34f) : new Color(0.40f, 0.70f, 0.32f);
        var leafDark = mature ? new Color(0.18f, 0.48f, 0.20f) : new Color(0.20f, 0.42f, 0.20f);
        for (var y = 28; y >= 12; y--) { Px(15, y, stem); Px(16, y, stem); }
        void Leaf(int cy, int dir, int len)
        {
            for (var i = 1; i <= len; i++)
            {
                var x = 16 + dir * i;
                var y = cy - i / 2;
                Px(x, y, leaf);
                Px(x, y + 1, leafDark);
                Px(x, y - 1, leafDark);
            }
        }
        Leaf(25, -1, 5); Leaf(25, 1, 5);
        Leaf(21, -1, 7); Leaf(21, 1, 7);
        if (mature) { Leaf(17, -1, 5); Leaf(17, 1, 5); }
        else { Leaf(18, -1, 4); Leaf(18, 1, 4); }
        if (mature)
        {
            var gold = new Color(1f, 0.86f, 0.35f);
            var goldHi = new Color(1f, 0.97f, 0.72f);
            var goldDark = new Color(0.90f, 0.62f, 0.22f);
            for (var dy = -4; dy <= 4; dy++)
                for (var dx = -4; dx <= 4; dx++)
                {
                    var d = dx * dx + dy * dy;
                    if (d > 16) continue;
                    Px(15 + dx, 8 + dy, d <= 3 ? goldHi : d <= 9 ? gold : goldDark);
                }
            foreach (var (sx, sy) in new[] { (8, 5), (23, 6), (10, 13), (22, 14), (15, 1) })
                Px(sx, sy, new Color(0.85f, 1f, 0.95f, 0.95f));
        }
        else
        {
            for (var dy = -2; dy <= 2; dy++)
                for (var dx = -2; dx <= 2; dx++)
                    if (dx * dx + dy * dy <= 5)
                        Px(15 + dx, 10 + dy, dx * dx + dy * dy <= 1
                            ? new Color(0.62f, 0.88f, 0.44f)
                            : new Color(0.34f, 0.62f, 0.30f));
        }
        var tex = ImageTexture.CreateFromImage(img);
        TexCache[key] = tex;
        return tex;
    }

    /// <summary>妖兽像素图（48×36·四段造型）：T1 荒狼 / T2 火狐 / T3 铁背猪 / T4 蛟龙。</summary>
    public static Texture2D BeastTexture(int tier)
    {
        tier = Math.Clamp(tier, 1, 4);
        var key = "beast:" + tier;
        if (TexCache.TryGetValue(key, out var cached)) return cached;
        const int w = 48, h = 36;
        var img = Image.CreateEmpty(w, h, false, Image.Format.Rgba8);
        img.Fill(new Color(0, 0, 0, 0));
        void Px(int x, int y, Color c)
        {
            if (x >= 0 && y >= 0 && x < w && y < h) img.SetPixel(x, y, c);
        }
        void Ellipse(int cx, int cy, int rx, int ry, Color c)
        {
            for (var dy = -ry; dy <= ry; dy++)
                for (var dx = -rx; dx <= rx; dx++)
                    if ((dx * dx) / (float)(rx * rx) + (dy * dy) / (float)(ry * ry) <= 1f) Px(cx + dx, cy + dy, c);
        }
        void Rect(int x0, int y0, int x1, int y1, Color c)
        {
            for (var y = y0; y <= y1; y++)
                for (var x = x0; x <= x1; x++) Px(x, y, c);
        }
        Color body, belly, dark, eye, accent;
        switch (tier)
        {
            case 2:
                body = new(0.78f, 0.40f, 0.16f); belly = new(0.95f, 0.74f, 0.42f);
                dark = new(0.46f, 0.20f, 0.08f); eye = new(1f, 0.92f, 0.35f); accent = new(1f, 0.68f, 0.25f);
                break;
            case 3:
                body = new(0.30f, 0.28f, 0.33f); belly = new(0.46f, 0.44f, 0.48f);
                dark = new(0.16f, 0.15f, 0.18f); eye = new(1f, 0.30f, 0.22f); accent = new(0.92f, 0.90f, 0.84f);
                break;
            case 4:
                body = new(0.30f, 0.22f, 0.48f); belly = new(0.46f, 0.58f, 0.66f);
                dark = new(0.14f, 0.10f, 0.24f); eye = new(0.40f, 1f, 0.86f); accent = new(0.95f, 0.80f, 0.35f);
                break;
            default:
                body = new(0.42f, 0.31f, 0.24f); belly = new(0.58f, 0.45f, 0.34f);
                dark = new(0.22f, 0.15f, 0.11f); eye = new(1f, 0.42f, 0.28f); accent = new(0.78f, 0.68f, 0.52f);
                break;
        }
        Ellipse(25, 20, 15, 9, dark);        // 剪影外沿
        Ellipse(25, 19, 13, 7, body);        // 躯干
        Ellipse(24, 23, 10, 4, belly);       // 腹
        Ellipse(12, 16, 7, 6, dark);         // 头剪影
        Ellipse(12, 16, 6, 5, body);
        Rect(4, 16, 9, 19, body);            // 吻
        Px(4, 17, dark); Px(4, 18, dark);
        if (tier == 4)
        {
            Rect(10, 6, 11, 11, accent);
            Rect(15, 6, 16, 11, accent);
            Px(10, 5, accent); Px(16, 5, accent);
        }
        else
        {
            Rect(8, 8, 10, 12, dark);
            Rect(14, 8, 16, 12, dark);
            Px(9, 9, body); Px(15, 9, body);
        }
        Rect(14, 26, 17, 33, dark); Rect(17, 27, 18, 33, body);
        Rect(23, 27, 26, 33, dark); Rect(26, 27, 27, 33, body);
        Rect(31, 26, 34, 33, dark); Rect(34, 27, 35, 33, body);
        Rect(37, 25, 39, 33, dark); Rect(39, 26, 40, 33, body);
        if (tier == 4)
        {
            for (var i = 0; i < 9; i++)
            {
                Px(38 + i, 18 - i / 2, dark);
                Px(38 + i, 19 - i / 2, body);
            }
            Px(46, 12, accent); Px(47, 11, accent);
        }
        else
        {
            for (var i = 0; i < 7; i++)
            {
                Px(38 + i / 2, 15 - i, dark);
                Px(39 + i / 2, 15 - i, body);
            }
        }
        if (tier >= 2)
            for (var i = 0; i < 5; i++) Px(18 + i * 3, 11 - (i % 2), accent);
        if (tier == 3) Rect(20, 12, 31, 13, accent); // 铁背
        if (tier == 3) { Px(5, 19, accent); Px(6, 20, accent); Px(4, 18, accent); } // 獠牙
        if (tier == 4) { Px(3, 14, accent); Px(2, 12, accent); Px(3, 12, accent); } // 须
        Px(9, 14, eye); Px(9, 15, eye); Px(10, 14, eye); Px(10, 15, eye);
        Px(9, 14, new Color(1f, 1f, 0.95f));
        var tex = ImageTexture.CreateFromImage(img);
        TexCache[key] = tex;
        return tex;
    }

    // ══════════ 软阴影 / 暗角 ══════════

    public static Texture2D ShadowTexture()
    {
        const string key = "shadow";
        if (TexCache.TryGetValue(key, out var cached)) return cached;
        const int size = 64;
        var img = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
        const float c = (size - 1) * 0.5f;
        for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var dx = (x - c) / c;
                var dy = (y - c) / c;
                var d = MathF.Sqrt(dx * dx + dy * dy);
                var a = MathF.Max(0f, 1f - d);
                a = MathF.Pow(a, 1.5f) * 0.55f;
                img.SetPixel(x, y, new Color(0.02f, 0.03f, 0.02f, a));
            }
        var tex = ImageTexture.CreateFromImage(img);
        TexCache[key] = tex;
        return tex;
    }

    public static Texture2D VignetteTexture()
    {
        const string key = "vignette";
        if (TexCache.TryGetValue(key, out var cached)) return cached;
        const int size = 128;
        var img = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
        const float c = (size - 1) * 0.5f;
        for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var dx = (x - c) / c;
                var dy = (y - c) / c;
                var d = MathF.Sqrt(dx * dx + dy * dy);
                var a = MathClamp01((d - 0.42f) / 0.72f);
                a = MathF.Pow(a, 1.6f) * 0.80f;
                img.SetPixel(x, y, new Color(0.02f, 0.035f, 0.045f, a));
            }
        var tex = ImageTexture.CreateFromImage(img);
        TexCache[key] = tex;
        return tex;
    }

    // ══════════ 材质 ══════════

    public static StandardMaterial3D GroundMaterial(string mapId, int cols, int rows)
    {
        var key = "groundmat:" + mapId + ":" + cols + "x" + rows;
        if (MatCache.TryGetValue(key, out var cached)) return cached;
        var mat = new StandardMaterial3D
        {
            AlbedoTexture = GrassBlock(mapId),
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
            TextureRepeat = true,
            Roughness = 1f,
            SpecularMode = BaseMaterial3D.SpecularModeEnum.Disabled,
            Uv1Scale = new Vector3(cols / 4f, rows / 4f, 1f),
        };
        MatCache[key] = mat;
        return mat;
    }

    public static StandardMaterial3D SoilMaterial(float tilesX, float tilesZ)
    {
        var key = $"soilmat:{tilesX}:{tilesZ}";
        if (MatCache.TryGetValue(key, out var cached)) return cached;
        var mat = new StandardMaterial3D
        {
            AlbedoTexture = SoilBlock(),
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
            TextureRepeat = true,
            Roughness = 1f,
            SpecularMode = BaseMaterial3D.SpecularModeEnum.Disabled,
            Uv1Scale = new Vector3(tilesX / 4f, tilesZ / 4f, 1f),
        };
        MatCache[key] = mat;
        return mat;
    }

    public static StandardMaterial3D DirtMaterial(float lengthTiles, float widthTiles)
    {
        var key = $"dirtmat:{lengthTiles:0.##}:{widthTiles:0.##}";
        if (MatCache.TryGetValue(key, out var cached)) return cached;
        var mat = new StandardMaterial3D
        {
            AlbedoTexture = DirtBlock(),
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
            TextureRepeat = true,
            Roughness = 1f,
            SpecularMode = BaseMaterial3D.SpecularModeEnum.Disabled,
            Uv1Scale = new Vector3(lengthTiles, widthTiles, 1f),
        };
        MatCache[key] = mat;
        return mat;
    }

    public static StandardMaterial3D ShadowMaterial()
    {
        const string key = "shadowmat";
        if (MatCache.TryGetValue(key, out var cached)) return cached;
        var mat = new StandardMaterial3D
        {
            AlbedoTexture = ShadowTexture(),
            AlbedoColor = new Color(1, 1, 1, 1),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Linear,
            DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        };
        MatCache[key] = mat;
        return mat;
    }

    /// <summary>平放地面的椭圆软阴影（QuadMesh·XZ 平面）。</summary>
    public static MeshInstance3D CreateShadowQuad(float width, float depth)
    {
        var mi = new MeshInstance3D
        {
            Mesh = new QuadMesh { Size = new Vector2(width, depth) },
            Rotation = new Vector3(-Mathf.Pi / 2f, 0, 0),
            MaterialOverride = ShadowMaterial(),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Position = new Vector3(0, 0.07f, 0),
        };
        return mi;
    }

    // ══════════ LPC 图集切片 ══════════

    public static AtlasTexture Atlas(string resPath, Rect2I region)
    {
        var key = resPath + "|" + region;
        if (AtlasCache.TryGetValue(key, out var cached)) return cached;
        var atlas = new AtlasTexture
        {
            Atlas = ResourceLoader.Load<Texture2D>(resPath),
            Region = region,
            FilterClip = true,
        };
        AtlasCache[key] = atlas;
        return atlas;
    }

    // 常用切片（坐标经截图核对）
    public static AtlasTexture PineTree() => Atlas(OutsideAtlas, new Rect2I(194, 92, 100, 112));
    public static AtlasTexture RoundBush() => Atlas(OutsideAtlas, new Rect2I(194, 0, 100, 94));
    public static AtlasTexture CherryTree() => Atlas(OutsideAtlas, new Rect2I(520, 2, 98, 130));
    public static AtlasTexture MarketStall() => Atlas(OutsideAtlas, new Rect2I(540, 544, 96, 190));
    public static AtlasTexture LeafyBush() => Atlas(PlantsAtlas, new Rect2I(186, 704, 80, 76));

    private static float MathClamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
}
