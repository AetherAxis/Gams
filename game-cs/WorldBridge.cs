using Godot;

namespace Gams.CsGame;

/// <summary>
/// 空壳占位节点：验证「游戏程序集 → QiCycle」引用链已通。
/// 激活方式：用 Godot .NET 版编辑器打开 game-cs，把本节点挂到任一场景运行。
/// </summary>
public partial class WorldBridge : Node
{
    public override void _Ready()
    {
        GD.Print($"game-cs 空壳就绪，已引用规则核心程序集：{typeof(QiCycle.Domain.Wilds.WildsWorld).Assembly.GetName().Name}");
    }
}
