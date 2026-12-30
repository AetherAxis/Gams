#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Godot;

namespace Gams.CsGame.World;

/// <summary>存档里的一条玩家行动（重放用的确定性日志：操作码＋数值/文本参数）。</summary>
public sealed class SaveCommand
{
    public string Op { get; set; } = "";
    public long A { get; set; }
    public string S { get; set; } = "";
}

/// <summary>
/// 存档数据（v7 第一版·确定性重放存档）：世界由种子完全确定，玩家行动按顺序重放即可
/// 还原到存档时刻的全部世界账——不序列化 WildsWorld 内部状态（QiCycle 领域核心不动）。
/// 版本号：模拟规则变更会让旧档重放漂移——改规则时同步 bump Version。
/// </summary>
public sealed class SaveData
{
    public int Version { get; set; } = SaveSystem.CurrentVersion;
    public ulong Seed { get; set; } = 7;
    public long Year { get; set; }
    public long Tick { get; set; }
    public List<SaveCommand> Commands { get; set; } = new();
}

/// <summary>存档读写（user://savegame.json）。</summary>
public static class SaveSystem
{
    public const int CurrentVersion = 3;
    public static string SavePath => ProjectSettings.GlobalizePath("user://savegame.json");
    public static bool Exists => File.Exists(SavePath);

    public static SaveData? Load(string? path = null)
    {
        try
        {
            var p = path ?? SavePath;
            if (!File.Exists(p)) return null;
            var data = JsonSerializer.Deserialize<SaveData>(File.ReadAllText(p));
            if (data == null || data.Version != CurrentVersion) return null;
            data.Commands ??= new();
            return data;
        }
        catch { return null; }
    }

    public static bool Write(SaveData data, string? path = null)
    {
        try
        {
            var p = path ?? SavePath;
            var dir = Path.GetDirectoryName(p);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(p, JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = true }));
            return true;
        }
        catch { return false; }
    }

    public static void Delete(string? path = null)
    {
        try
        {
            var p = path ?? SavePath;
            if (File.Exists(p)) File.Delete(p);
        }
        catch { /* 忽略 */ }
    }
}
