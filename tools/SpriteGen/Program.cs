// SpriteGen——生成 Godot Demo 占位素材（草地/树/石头/修仙者·纯 System 无依赖）
using System;
using System.IO;
using System.Collections.Generic;

var root = args.Length > 0 ? args[0] : ".";
Directory.CreateDirectory(Path.Combine(root, "Assets/Characters"));
Directory.CreateDirectory(Path.Combine(root, "Assets/Terrain"));
Directory.CreateDirectory(Path.Combine(root, "Assets/Environment"));

Png(Path.Combine(root, "Assets/Terrain/Grass.png"), 256, 256, (x, y) =>
    ((byte)(86 + (x * 7 + y * 13) % 18), (byte)(140 + (x * 5 + y * 3) % 20), (byte)(60 + (x + y) % 14), (byte)255));

Png(Path.Combine(root, "Assets/Environment/Tree.png"), 96, 128, (x, y) =>
{
    int cx = 48, cy = 44;
    if ((x - cx) * (x - cx) + (y - cy) * (y - cy) < 34 * 34)
        return ((byte)46, (byte)(110 + (x + y) % 24), (byte)44, (byte)255);
    if (x >= 40 && x <= 56 && y >= 70 && y <= 124)
        return ((byte)110, (byte)74, (byte)46, (byte)255);
    return ((byte)0, (byte)0, (byte)0, (byte)0);
});

Png(Path.Combine(root, "Assets/Environment/Rock.png"), 72, 52, (x, y) =>
    ((x - 36) * (x - 36) / 900 + (y - 26) * (y - 26) / 400 <= 1)
        ? ((byte)(150 + (x + y) % 22), (byte)(150 + (x + y) % 22), (byte)148, (byte)255)
        : ((byte)0, (byte)0, (byte)0, (byte)0));

Png(Path.Combine(root, "Assets/Characters/Cultivator.png"), 48, 64, (x, y) =>
{
    int cx = 24;
    if (y >= 16 && y <= 24 && (x - cx) * (x - cx) / 81 + (y - 20) * (y - 20) / 49 <= 1)
        return ((byte)255, (byte)224, (byte)196, (byte)255);
    if (y >= 12 && y <= 17 && (x - cx) * (x - cx) / 64 + (y - 14) * (y - 14) / 16 <= 1)
        return ((byte)30, (byte)26, (byte)30, (byte)255);
    if (Math.Abs(x - cx) <= 2 && y >= 8 && y <= 14)
        return ((byte)30, (byte)26, (byte)30, (byte)255);
    if (y >= 24 && y <= 52 && (x - cx) * (x - cx) / 144 + (y - 38) * (y - 38) / 256 <= 1)
        return ((byte)70, (byte)110, (byte)(180 + (x * y) % 30), (byte)255);
    if (y >= 52 && y <= 60 && Math.Abs(x - cx) <= 9 && (y - 56) % 6 < 3)
        return ((byte)50, (byte)40, (byte)36, (byte)255);
    return ((byte)0, (byte)0, (byte)0, (byte)0);
});

Console.WriteLine("sprites ok");
return 0;

static void Png(string path, int w, int h, Func<int, int, (byte, byte, byte, byte)> px)
{
    var rows = new List<byte>();
    for (var y = 0; y < h; y++)
    {
        rows.Add(0); // filter none
        for (var x = 0; x < w; x++)
        {
            var (r, g, b, a) = px(x, y);
            rows.AddRange(new byte[] { r, g, b, a });
        }
    }
    var raw = rows.ToArray();
    using var fs = new FileStream(path, FileMode.Create);
    fs.Write(new byte[] { 0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a });
    fs.Write(Chunk("IHDR", Ihdr(w, h)));
    fs.Write(Chunk("IDAT", Deflate(raw)));
    fs.Write(Chunk("IEND", Array.Empty<byte>()));
}

static byte[] Ihdr(int w, int h)
{
    var b = new byte[13];
    b[0] = (byte)(w >> 24); b[1] = (byte)(w >> 16); b[2] = (byte)(w >> 8); b[3] = (byte)w;
    b[4] = (byte)(h >> 24); b[5] = (byte)(h >> 16); b[6] = (byte)(h >> 8); b[7] = (byte)h;
    b[8] = 8; b[9] = 6; // RGBA 8-bit
    return b;
}

static byte[] Chunk(string tag, byte[] data)
{
    var len = new byte[4];
    len[0] = (byte)(data.Length >> 24); len[1] = (byte)(data.Length >> 16); len[2] = (byte)(data.Length >> 8); len[3] = (byte)data.Length;
    var body = new List<byte>();
    body.AddRange(System.Text.Encoding.ASCII.GetBytes(tag));
    body.AddRange(data);
    var crc = new byte[4];
    var c = Crc32(body.ToArray());
    crc[0] = (byte)(c >> 24); crc[1] = (byte)(c >> 16); crc[2] = (byte)(c >> 8); crc[3] = (byte)c;
    return Concat(len, body.ToArray(), crc);
}

static byte[] Deflate(byte[] raw)
{
    // zlib 容器（RFC1950）+ deflate 数据
    var ms = new MemoryStream();
    ms.WriteByte(0x78); ms.WriteByte(0x01);
    var body = new MemoryStream();
    using (var ds = new System.IO.Compression.DeflateStream(body, System.IO.Compression.CompressionLevel.Optimal, true))
        ds.Write(raw, 0, raw.Length);
    ms.Write(body.ToArray());
    var adler = Adler32(raw);
    ms.WriteByte((byte)(adler >> 24)); ms.WriteByte((byte)(adler >> 16)); ms.WriteByte((byte)(adler >> 8)); ms.WriteByte((byte)adler);
    return ms.ToArray();
}

static byte[] Concat(params byte[][] arrs)
{
    var total = 0;
    foreach (var a in arrs) total += a.Length;
    var buf = new byte[total];
    var off = 0;
    foreach (var a in arrs) { Array.Copy(a, 0, buf, off, a.Length); off += a.Length; }
    return buf;
}

static uint Adler32(byte[] data)
{
    uint a = 1, b = 0;
    foreach (var x in data) { a = (a + x) % 65521; b = (b + a) % 65521; }
    return (b << 16) | a;
}

// CRC32（无表实现——素材生成不需要性能）
static uint Crc32(byte[] data)
{
    uint crc = 0xffffffff;
    foreach (var x in data)
    {
        crc ^= x;
        for (var k = 0; k < 8; k++) crc = (crc & 1) != 0 ? 0xedb88320 ^ (crc >> 1) : crc >> 1;
    }
    return crc ^ 0xffffffff;
}
