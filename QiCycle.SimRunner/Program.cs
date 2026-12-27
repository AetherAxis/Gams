using QiCycle.Application.Sim;

namespace QiCycle.SimRunner;

/// <summary>
/// 灵气循环 · 经济实验室入口（2026-12-26 裁定：旧阶梯世界撤出，只留荒野世界局）。
///   无参                  —— 荒野世界局（种子 7 · 12000 息）
///   --stage wilds         —— 荒野世界局（唯一 stage，保留参数位以兼容脚本）
///   --from-zero           —— 从零起步（0 人开野、席位逐年补员）
///   --seed N / --ticks N  —— 种子与息数
/// 退出码：0 = 全过（账平），1 = 有失败。
/// </summary>
internal static class Program
{
    private static int Main(string[] args)
    {
        ulong seed = 7;
        long ticks = 36_000;
        var fromZero = false;
        var roster = false;
        var stage = "wilds";

        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--seed": seed = (ulong)ParseInt(args, ref i, 7); break;
                case "--ticks": ticks = ParseInt(args, ref i, 12_000); break;
                case "--from-zero": fromZero = true; break;
                case "--roster": roster = true; break;
                case "--stage": stage = ParseString(args, ref i, "wilds"); break;
                default: break;
            }
        }

        if (stage != "wilds")
        {
            Console.WriteLine($"未知 stage「{stage}」——本入口只跑荒野世界局（--stage wilds）。");
            return 1;
        }

        Console.WriteLine($"════════ 荒野世界局 · 种子 {seed} · {ticks} 息{(fromZero ? " · 从零起步" : "")} ════════");
        return WildsSteadySim.Run(seed, ticks, fromZero, roster);
    }

    private static int ParseInt(string[] args, ref int i, int fallback)
    {
        i++;
        return i < args.Length && int.TryParse(args[i], out var v) ? v : fallback;
    }

    private static string ParseString(string[] args, ref int i, string fallback)
    {
        i++;
        return i < args.Length ? args[i] : fallback;
    }
}
