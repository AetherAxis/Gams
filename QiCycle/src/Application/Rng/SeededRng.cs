using QiCycle.Domain.Common;

namespace QiCycle.Application.Rng;

/// <summary>
/// 天机骰的确定性实现（splitmix64）：同种子同局，可复现、可回放。
/// 领域只见 <see cref="IRng"/> 抽象——换骰子不动领域一行。
/// </summary>
public sealed class SeededRng : IRng
{
    private ulong _state;

    public SeededRng(ulong seed)
    {
        _state = seed;
        NextUInt64(); // 先走两步，让相近的种子不出现相近的开局
        NextUInt64();
    }

    private ulong NextUInt64()
    {
        _state += 0x9E37_79B9_7F4A_7C15UL;
        var z = _state;
        z = (z ^ (z >> 30)) * 0xBF58_476D_1CE4_E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D0_49BB_1331_11EBUL;
        return z ^ (z >> 31);
    }

    public double NextDouble() => (NextUInt64() >> 11) * (1.0 / (1UL << 53));

    public double NextRange(double min, double max) => min + (max - min) * NextDouble();

    public long NextLong(long min, long max)
    {
        var span = (ulong)(max - min + 1);
        return min + (long)(NextUInt64() % span);
    }
}
