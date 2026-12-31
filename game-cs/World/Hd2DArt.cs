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

    /// <summary>地面采样过滤对照模式（v0.2：默认 LinearWithMipmaps；LPC/像素角色保持 Nearest）。</summary>
    public enum GroundFilterMode { Nearest, Linear, NearestMipmap, LinearMipmap }

    /// <summary>地面材质采样过滤（可由命令行 --ground-nearest / --ground-linear / --ground-nearmip / --ground-linearmip 覆盖做对照测试）。</summary>
    public static GroundFilterMode GroundFilter = GroundFilterMode.LinearMipmap;

    private static BaseMaterial3D.TextureFilterEnum ToGodotFilter(GroundFilterMode mode) => mode switch
    {
        GroundFilterMode.Nearest => BaseMaterial3D.TextureFilterEnum.Nearest,
        GroundFilterMode.Linear => BaseMaterial3D.TextureFilterEnum.Linear,
        GroundFilterMode.NearestMipmap => BaseMaterial3D.TextureFilterEnum.NearestWithMipmaps,
        _ => BaseMaterial3D.TextureFilterEnum.LinearWithMipmaps,
    };

    /// <summary>4×4 格像素草地块（256×256·每格 64px——与 32 单位/格配合，1 texel≈0.5 世界单位）。
    /// v0.2：基础色占主体（低频柔光只做 ±小幅深浅）＋极稀疏细草叶笔触——去掉高频噪声与 64px 块状色差；
    /// 草簇与花朵改由独立 3D sprite 装饰，不再烘焙进地表；四张地图共用同一明度/饱和度体系。</summary>
    public static Texture2D GrassBlock(string mapId)
    {
        var key = "grass3:" + mapId;
        if (TexCache.TryGetValue(key, out var cached)) return cached;
        Color dark, mid, light;
        switch (mapId)
        {
            case "mine":
                dark = new Color(0.21f, 0.19f, 0.17f);
                mid = new Color(0.26f, 0.24f, 0.21f);
                light = new Color(0.33f, 0.30f, 0.26f);
                break;
            case "wilds":
                dark = new Color(0.12f, 0.24f, 0.15f);
                mid = new Color(0.16f, 0.29f, 0.18f);
                light = new Color(0.23f, 0.37f, 0.22f);
                break;
            case "farm":
                dark = new Color(0.22f, 0.33f, 0.16f);
                mid = new Color(0.28f, 0.40f, 0.20f);
                light = new Color(0.36f, 0.48f, 0.25f);
                break;
            default: // home
                dark = new Color(0.16f, 0.29f, 0.15f);
                mid = new Color(0.21f, 0.36f, 0.18f);
                light = new Color(0.29f, 0.45f, 0.24f);
                break;
        }
        const int size = 256;
        var seed = mapId switch { "mine" => 41, "wilds" => 17, "farm" => 29, _ => 7 };
        var img = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);

        // 低频平滑周期噪声（128/64·首尾无缝）＋极轻逐像素抖动：柔和的大面积色温起伏，无 16px 颗粒、无 64px 方块
        for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var low = PeriodicNoise(x, y, 128, size, seed) * 0.45f
                        + PeriodicNoise(x, y, 64, size, seed + 1) * 0.35f
                        + PeriodicNoise(x, y, 32, size, seed + 3) * 0.20f;
                var t = (low - 0.5f) * 1.15f;   // -0.575..0.575（低频柔光·基础色仍占主体）
                var c = t < 0f ? Mix(mid, dark, -t) : Mix(mid, light, t);
                var dither = (Rand(x, y, seed + 2) - 0.5f) * 0.014f;
                img.SetPixel(x, y, new Color(c.R + dither, c.G + dither, c.B + dither, 1f));
            }

        if (mapId == "mine")
        {
            // 矿岩地表：少量碎石/矿屑点（稀疏低对比）
            for (var i = 0; i < 72; i++)
            {
                var x = (int)(Rand(i, 1, seed + 11) * size) % size;
                var y = (int)(Rand(i, 2, seed + 12) * size) % size;
                var c = i % 3 == 0 ? light : dark;
                img.SetPixel(x, y, Mix(img.GetPixel(x, y), c, 0.42f));
                if (i % 4 == 0)
                    img.SetPixel((x + 1) % size, y, Mix(img.GetPixel((x + 1) % size, y), c, 0.26f));
            }
        }
        else
        {
            // 细草叶笔触：极稀疏短竖纹（少量、低对比），只做近看点缀；草簇/花朵由独立 sprite 承担
            var blades = mapId == "wilds" ? 320 : mapId == "farm" ? 270 : 240;
            for (var i = 0; i < blades; i++)
            {
                var bx = (int)(Rand(i, 3, seed + 21) * size);
                var by = (int)(Rand(i, 4, seed + 22) * size);
                var len = 2 + (int)(Rand(i, 5, seed + 23) * 2.4f);
                var lean = Rand(i, 6, seed + 24) > 0.5f ? 1 : 0;
                var bright = Rand(i, 8, seed + 26) > 0.5f;
                var col = bright ? light : dark;
                var blend = bright ? 0.34f : 0.30f;
                for (var k = 0; k < len; k++)
                {
                    var px = (bx + (k > 1 ? lean : 0) + size) % size;
                    var py = (by - k + size) % size;
                    img.SetPixel(px, py, Mix(img.GetPixel(px, py), col, blend));
                }
            }
        }
        img.GenerateMipmaps();   // 配合 LinearWithMipmaps 抑制远处闪烁
        var tex = ImageTexture.CreateFromImage(img);
        TexCache[key] = tex;
        return tex;
    }

    /// <summary>平滑周期值噪声（period 必须是 scale 的整数倍；四角平滑插值 → 无缝平铺）。</summary>
    private static float PeriodicNoise(int x, int y, int scale, int period, int seed)
    {
        var cells = Math.Max(1, period / scale);
        var fx = x / (float)scale;
        var fy = y / (float)scale;
        var x0 = (int)MathF.Floor(fx);
        var y0 = (int)MathF.Floor(fy);
        var tx = fx - x0;
        var ty = fy - y0;
        tx = tx * tx * (3f - 2f * tx);
        ty = ty * ty * (3f - 2f * ty);
        int W(int v) => ((v % cells) + cells) % cells;
        var a = Rand(W(x0), W(y0), seed);
        var b = Rand(W(x0 + 1), W(y0), seed);
        var c = Rand(W(x0), W(y0 + 1), seed);
        var d = Rand(W(x0 + 1), W(y0 + 1), seed);
        var top = a + (b - a) * tx;
        var bot = c + (d - c) * tx;
        return top + (bot - top) * ty;
    }

    /// <summary>草丛小立绘（16×18·三种变体）：3D 地表轻薄草簇，补足地面细节。</summary>
    public static Texture2D GrassTuftTexture(int variant)
    {
        variant = ((variant % 3) + 3) % 3;
        var key = "tuft:" + variant;
        if (TexCache.TryGetValue(key, out var cached)) return cached;
        const int w = 16, h = 18;
        var img = Image.CreateEmpty(w, h, false, Image.Format.Rgba8);
        img.Fill(new Color(0, 0, 0, 0));
        var seed = 50 + variant * 17;
        var palette = new[]
        {
            new Color(0.20f, 0.42f, 0.16f), new Color(0.32f, 0.58f, 0.22f),
            new Color(0.48f, 0.72f, 0.30f), new Color(0.62f, 0.82f, 0.42f),
        };
        for (var i = 0; i < 9; i++)
        {
            var baseX = 4 + (int)(Rand(i, 1, seed) * 8);
            var len = 5 + (int)(Rand(i, 2, seed) * 8);
            var lean = Rand(i, 3, seed) > 0.5f ? 1 : -1;
            if (i % 3 == 0) lean = 0;
            var col = palette[(int)(Rand(i, 4, seed) * palette.Length) % palette.Length];
            for (var k = 0; k < len; k++)
            {
                var x = baseX + (k >= len / 2 ? lean : 0);
                var y = h - 1 - k;
                if (x < 0 || x >= w || y < 0 || y >= h) continue;
                var shade = k == len - 1 ? 0.75f : 1f;
                img.SetPixel(x, y, new Color(col.R * shade, col.G * shade, col.B * shade, 1f));
            }
        }
        if (variant == 2)
        {
            img.SetPixel(8, 3, new Color(1f, 0.94f, 0.72f));
            img.SetPixel(7, 4, new Color(0.95f, 0.87f, 0.60f));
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

    /// <summary>土路（128×128 可平铺·代表 1 格=32 世界单位·1 texel≈0.25 世界单位）：
    /// v0.2 暖棕夯实土底占主体（低频柔光＋极轻抖动）＋稀疏碎石点点缀，消除旧 64px 噪点颗粒感。</summary>
    public static Texture2D DirtBlock()
    {
        const string key = "dirt2";
        if (TexCache.TryGetValue(key, out var cached)) return cached;
        const int size = 128;
        var dark = new Color(0.30f, 0.25f, 0.18f);
        var mid = new Color(0.36f, 0.30f, 0.21f);
        var light = new Color(0.44f, 0.37f, 0.27f);
        const int seed = 131;
        var img = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
        for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var low = PeriodicNoise(x, y, 64, size, seed) * 0.45f
                        + PeriodicNoise(x, y, 32, size, seed + 1) * 0.35f
                        + PeriodicNoise(x, y, 16, size, seed + 3) * 0.20f;
                var t = (low - 0.5f) * 1.10f;
                var c = t < 0f ? Mix(mid, dark, -t) : Mix(mid, light, t);
                var dither = (Rand(x, y, seed + 2) - 0.5f) * 0.012f;
                img.SetPixel(x, y, new Color(c.R + dither, c.G + dither, c.B + dither, 1f));
            }
        // 稀疏碎石：浅石点＋暗底边，低对比
        var pebbleLight = new Color(0.56f, 0.50f, 0.40f);
        var pebbleDark = new Color(0.26f, 0.22f, 0.16f);
        for (var i = 0; i < 56; i++)
        {
            var x = (int)(Rand(i, 1, seed + 11) * size) % size;
            var y = (int)(Rand(i, 2, seed + 12) * size) % size;
            var big = i % 3 == 0;
            img.SetPixel(x, y, Mix(img.GetPixel(x, y), pebbleLight, 0.62f));
            if (big)
            {
                img.SetPixel((x + 1) % size, y, Mix(img.GetPixel((x + 1) % size, y), pebbleLight, 0.45f));
                img.SetPixel(x, (y + 1) % size, Mix(img.GetPixel(x, (y + 1) % size), pebbleDark, 0.40f));
            }
        }
        img.GenerateMipmaps();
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
        var filter = GroundFilter;
        var key = $"groundmat:{mapId}:{cols}x{rows}:{filter}";
        if (MatCache.TryGetValue(key, out var cached)) return cached;
        var mat = new StandardMaterial3D
        {
            AlbedoTexture = GrassBlock(mapId),
            TextureFilter = ToGodotFilter(filter),
            TextureRepeat = true,
            Roughness = 1f,
            SpecularMode = BaseMaterial3D.SpecularModeEnum.Disabled,
            // 草地块 256px 覆盖 4×4 格；地面 PlaneMesh 尺寸 cols×Tile × rows×Tile（Tile=32）→ 精确平铺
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

    /// <summary>土路材质（v0.2：按世界尺寸算 UV——DirtBlock 128px 对应 32 世界单位/格，U 沿路长、V 沿路宽）。</summary>
    public static StandardMaterial3D DirtMaterial(float lengthWorld, float widthWorld)
    {
        var filter = GroundFilter;
        var key = $"dirtmat2:{lengthWorld:0.##}:{widthWorld:0.##}:{filter}";
        if (MatCache.TryGetValue(key, out var cached)) return cached;
        var mat = new StandardMaterial3D
        {
            AlbedoTexture = DirtBlock(),
            TextureFilter = ToGodotFilter(filter),
            TextureRepeat = true,
            Roughness = 1f,
            SpecularMode = BaseMaterial3D.SpecularModeEnum.Disabled,
            Uv1Scale = new Vector3(lengthWorld / 32f, widthWorld / 32f, 1f),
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

    private static QuadMesh? _shadowMesh;

    /// <summary>平放地面的椭圆软阴影（共享 1×1 QuadMesh·按宽深缩放——减少每实例网格分配）。</summary>
    public static MeshInstance3D CreateShadowQuad(float width, float depth)
    {
        _shadowMesh ??= new QuadMesh { Size = new Vector2(1f, 1f) };
        var mi = new MeshInstance3D
        {
            Mesh = _shadowMesh,
            Rotation = new Vector3(-Mathf.Pi / 2f, 0, 0),
            Scale = new Vector3(width, depth, 1f),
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

    public static AtlasTexture Flower(int index)
    {
        var i = ((index % 12) + 12) % 12;
        return Atlas(PlantsAtlas, new Rect2I((i % 6) * 32, (i / 6) * 32, 32, 32));
    }

    // ══════════ 3D 建筑材质（家/市集棚——低模受光，见墙见檐） ══════════

    private static StandardMaterial3D LitMaterial(string key, Color albedo, float roughness = 1f)
    {
        if (MatCache.TryGetValue(key, out var cached)) return cached;
        var mat = new StandardMaterial3D
        {
            AlbedoColor = albedo,
            Roughness = roughness,
            SpecularMode = BaseMaterial3D.SpecularModeEnum.Disabled,
        };
        MatCache[key] = mat;
        return mat;
    }

    public static StandardMaterial3D HouseWallMaterial() => LitMaterial("house_wall", new Color(0.86f, 0.79f, 0.64f));
    public static StandardMaterial3D HouseTimberMaterial() => LitMaterial("house_timber", new Color(0.31f, 0.21f, 0.13f));
    public static StandardMaterial3D HouseRoofMaterial() => LitMaterial("house_roof", new Color(0.47f, 0.23f, 0.17f));
    public static StandardMaterial3D HouseStoneMaterial() => LitMaterial("house_stone", new Color(0.44f, 0.42f, 0.39f));
    public static StandardMaterial3D DoorMaterial() => LitMaterial("house_door", new Color(0.24f, 0.16f, 0.10f));
    public static StandardMaterial3D CrateMaterial() => LitMaterial("stall_crate", new Color(0.52f, 0.36f, 0.20f));

    public static StandardMaterial3D WindowGlowMaterial()
    {
        const string key = "house_window";
        if (MatCache.TryGetValue(key, out var cached)) return cached;
        var mat = new StandardMaterial3D
        {
            AlbedoColor = new Color(1f, 0.86f, 0.50f),
            EmissionEnabled = true,
            Emission = new Color(1f, 0.74f, 0.34f),
            EmissionEnergyMultiplier = 1.35f,
            Roughness = 0.6f,
            SpecularMode = BaseMaterial3D.SpecularModeEnum.Disabled,
        };
        MatCache[key] = mat;
        return mat;
    }

    public static Texture2D StallStripeTexture()
    {
        const string key = "stall_stripe";
        if (TexCache.TryGetValue(key, out var cached)) return cached;
        const int size = 64;
        var img = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
        var cream = new Color(0.90f, 0.85f, 0.70f);
        var teal = new Color(0.22f, 0.47f, 0.48f);
        for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var stripe = (x / 8) % 2 == 0;
                var n = 0.92f + Rand(x >> 1, y >> 1, 61) * 0.12f;
                var c = stripe ? cream : teal;
                img.SetPixel(x, y, new Color(c.R * n, c.G * n, c.B * n, 1f));
            }
        var tex = ImageTexture.CreateFromImage(img);
        TexCache[key] = tex;
        return tex;
    }

    public static StandardMaterial3D StallAwningMaterial()
    {
        const string key = "stall_awning";
        if (MatCache.TryGetValue(key, out var cached)) return cached;
        var mat = new StandardMaterial3D
        {
            AlbedoTexture = StallStripeTexture(),
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
            TextureRepeat = true,
            Roughness = 0.95f,
            SpecularMode = BaseMaterial3D.SpecularModeEnum.Disabled,
            Uv1Scale = new Vector3(2f, 1f, 1f),
        };
        MatCache[key] = mat;
        return mat;
    }

    public static StandardMaterial3D ProduceMaterial(Color color, string key)
    {
        var k = "produce:" + key;
        if (MatCache.TryGetValue(k, out var cached)) return cached;
        var mat = LitMaterial(k, color);
        return mat;
    }

    private static float MathClamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
}
