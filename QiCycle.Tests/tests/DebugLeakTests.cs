using QiCycle.Application.Sim;
using Xunit;
using Xunit.Abstractions;

namespace QiCycle.Tests;

public class DebugLeakTests
{
    private readonly ITestOutputHelper _output;
    public DebugLeakTests(ITestOutputHelper output) => _output = output;

    [Fact]
    public void RunSeed3_T2BeastCheck()
    {
        var sw = new StringWriter();
        var originalOut = Console.Out;
        Console.SetOut(sw);
        WildsSteadySim.Run(3, 30000);
        Console.SetOut(originalOut);
        var output = sw.ToString();
        var lines = output.Split('\n').Select(l => l.TrimEnd('\r')).ToList();
        // Print D group window summaries and final status
        foreach (var line in lines)
            _output.WriteLine(line);
    }
}
