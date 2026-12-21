using QiCycle.Application.Rng;
using QiCycle.Domain.Common;
using Xunit;

namespace QiCycle.Tests;

public class QiValueTests
{
    [Fact]
    public void 值相等_按缕数()
    {
        Assert.Equal(Qi.Of(100), Qi.Of(100));
        Assert.NotEqual(Qi.Of(100), Qi.Of(101));
    }

    [Fact]
    public void 加减_就是缕数的加减()
    {
        Assert.Equal(Qi.Of(30), Qi.Of(10) + Qi.Of(20));
        Assert.Equal(Qi.Of(10), Qi.Of(30) - Qi.Of(20));
    }

    [Fact]
    public void 取小_用于封顶()
    {
        Assert.Equal(Qi.Of(5), Qi.Min(Qi.Of(5), Qi.Of(9)));
        Assert.Equal(Qi.Zero, Qi.Min(Qi.Zero, Qi.Of(9)));
    }

    [Fact]
    public void 中文缩写()
    {
        Assert.Equal("9999", Qi.Of(9999).ToString());
        Assert.Equal("1.20万", Qi.Of(12000).ToString());
        Assert.Equal("10.5万", Qi.Of(105000).ToString());
    }
}

public class SeededRngTests
{
    [Fact]
    public void 同种子同流_完全可复现()
    {
        var a = new SeededRng(42);
        var b = new SeededRng(42);
        for (var i = 0; i < 1000; i++)
            Assert.Equal(a.NextDouble(), b.NextDouble());
    }

    [Fact]
    public void 异种子异流()
    {
        var a = new SeededRng(1);
        var b = new SeededRng(2);
        var differs = false;
        for (var i = 0; i < 100 && !differs; i++)
            differs = a.NextDouble() != b.NextDouble();
        Assert.True(differs);
    }

    [Fact]
    public void 闭区间整数_不出界()
    {
        var rng = new SeededRng(7);
        for (var i = 0; i < 10_000; i++)
            Assert.InRange(rng.NextLong(400, 800), 400, 800);
    }
}
