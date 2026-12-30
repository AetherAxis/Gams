#nullable enable
using System;
using Godot;
using QiCycle.Domain.Wilds;
using Gams.CsGame.World;

namespace Gams.CsGame.UI;

/// <summary>
/// 切片一面板（2026-12-30·垂直切片：一条完整经济链走通 GUI）——
/// 「进猎林采一株野粟（整株易主·满份寄售）→ 宿营几夜（世界推 12 息/夜·你的寄售被 NPC 买走）
/// → 看灵晶入账与一夜播报」。占位 UI（无美术）——HD-2D 场景化在后续切片；
/// 玩法链路即验收：每一步调的都是 QiCycle 公共 API，账目随时可验（恒等误差 0）。
/// </summary>
public partial class SliceOnePanel : Control
{
    private readonly WorldHost _host = new();
    private RichTextLabel? _log;
    private Label? _status;

    public override void _Ready()
    {
        var root = new VBoxContainer();
        AddChild(root);
        root.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterTop);
        root.OffsetTop = 24;
        root.OffsetBottom = -24;
        root.OffsetLeft = 24;
        root.OffsetRight = -24;
        root.AddThemeConstantOverride("separation", 8);

        var title = new Label { Text = "修仙录 · 切片一：野采—寄售—宿营（玩家—世界对接）" };
        title.AddThemeFontSizeOverride("font_size", 20);
        root.AddChild(title);

        _status = new Label { Text = "" };
        root.AddChild(_status);

        var buttons = new HBoxContainer();
        buttons.AddThemeConstantOverride("separation", 8);
        root.AddChild(buttons);

        buttons.AddChild(MakeButton("进猎林 · 采一株野粟（寄售上架）", OnGather));
        buttons.AddChild(MakeButton("宿营一夜（世界推 12 息）", OnCamp));
        buttons.AddChild(MakeButton("核账（恒等式）", OnAudit));
        buttons.AddChild(MakeButton("游戏内百科", OnGuide));

        _log = new RichTextLabel { SizeFlagsVertical = SizeFlags.ExpandFill, ScrollFollowing = true };
        root.AddChild(_log);

        Append(_host.OpeningLog());
        Append(_host.AuditLine());
        RefreshStatus();
    }

    private void OnGather()
    {
        Append("▸ " + _host.GatherAndConsignYeSu());
        RefreshStatus();
    }

    private void OnCamp()
    {
        Append(_host.Camp());
        RefreshStatus();
    }

    private void OnAudit()
    {
        Append("▸ " + _host.AuditLine());
    }

    private void OnGuide()
    {
        var guide = new GuideBrowser();
        GetParent().AddChild(guide);
        guide.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var back = new Button { Text = "← 返回切片" };
        guide.AddChild(back);
        back.SetAnchorsAndOffsetsPreset(LayoutPreset.TopRight);
        back.Pressed += () => { guide.QueueFree(); Show(); };
        Hide(); // 百科全屏阅读·「返回切片」回到玩法面板
    }

    private void RefreshStatus()
        => _status!.Text = $"第 {_host.Year} 年 · 玩家：{_host.Player.LiquidStones} 灵晶 · 随身灵气 {_host.Player.Qi.Strands} 缕"
           + $" · 野粟仓 {_host.Market?.GranaryUnitsOf(ChiefMarket.YeSuCrop) ?? 0} 份"
           + $" · 世界人口 {_host.World.Cultivators.Count}";

    private void Append(string text)
    {
        if (text.Length == 0) return;
        _log!.AppendText(text + "\n");
        GD.Print(text);
    }

    private static Button MakeButton(string text, Action onClick)
    {
        var b = new Button { Text = text };
        b.Pressed += onClick;
        return b;
    }
}
