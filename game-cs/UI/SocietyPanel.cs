#nullable enable
using System;
using System.Linq;
using Godot;
using QiCycle.Domain.Mortals;
using Gams.CsGame.World;

namespace Gams.CsGame.UI;

/// <summary>
/// 议事面板（v6·田与社切片）：聚居地同地修士一览——投靠/请辞/决斗。
/// 每行：名 · 战力 · 灵晶 · 灵气 · 主（若有）＋〔投靠〕〔请辞〕〔决斗〕
/// → SwearVassal/LeaveLiege/Duel（领域规则全走：一人一主·不互投·决斗实力高者胜
/// ·败者身亡随身与名下田尽归胜者——无骰无冷却，按钮两段确认防误触）。
/// </summary>
public partial class SocietyPanel : Control
{
    private readonly WorldHost _host;
    private readonly Action<string> _log;
    private readonly Action _refreshHud;
    private VBoxContainer? _list;
    private Cultivator? _armedDuel;

    public SocietyPanel(WorldHost host, Action<string> log, Action refreshHud)
    {
        _host = host;
        _log = log;
        _refreshHud = refreshHud;
    }

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var bg = new ColorRect { Color = new Color(0.08f, 0.08f, 0.1f, 0.97f) };
        AddChild(bg);
        bg.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var box = new VBoxContainer();
        AddChild(box);
        box.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        box.OffsetLeft = 36; box.OffsetRight = -36; box.OffsetTop = 24; box.OffsetBottom = -24;
        box.AddThemeConstantOverride("separation", 2);
        var head = new Label { Text = "聚居地 · 议事（投靠 / 请辞 / 决斗）" };
        head.AddThemeFontSizeOverride("font_size", 20);
        box.AddChild(head);
        box.AddChild(new Label
        {
            Text = "（点右上角「✕ 关闭」/ Esc 关闭）——附庸：一人一主·岁首纳贡一成·主殁约自散 ｜ 决斗：实力高者胜·败者身亡·随身与名下田尽归胜者",
            Modulate = new Color(0.7f, 0.7f, 0.7f),
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        });
        var scroll = new ScrollContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        box.AddChild(scroll);
        _list = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        scroll.AddChild(_list);
        RebuildList();
    }

    private void RebuildList()
    {
        var l = _list!;
        foreach (var child in l.GetChildren()) { l.RemoveChild(child); child.QueueFree(); }
        var player = _host.Player;
        if (!_host.IsPlayerAlive) { l.AddChild(new Label { Text = "（已身死——转世后再来）" }); return; }

        var myPower = _host.World.StrengthOf(player);
        var myLiege = _host.World.LiegeOf(player);
        var myVassals = _host.World.VassalsOf(player);
        l.AddChild(new Label
        {
            Text = $"你：{player.LedgerName}（战力 {myPower} · 灵晶 {player.LiquidStones} · 灵气 {player.Qi.Strands}）"
                + $" ｜ 主：{myLiege?.LedgerName ?? "无"} ｜ 附庸 {myVassals.Count} 人",
            Modulate = new Color(0.8f, 1f, 0.8f),
        });
        l.AddChild(new HSeparator());

        foreach (var m in _host.Neighbors.OrderByDescending(x => _host.World.StrengthOf(x)))
        {
            var power = _host.World.StrengthOf(m);
            var liege = _host.World.LiegeOf(m);
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 6);
            l.AddChild(row);
            var info = new Label
            {
                Text = $"{m.LedgerName} · 战力 {power} · 灵晶 {m.LiquidStones} · 灵气 {m.Qi.Strands} · 血气 {m.BloodPower}"
                    + (liege != null ? $" · 主 {liege.LedgerName}" : ""),
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                CustomMinimumSize = new Vector2(600, 0),
            };
            info.AddThemeFontSizeOverride("font_size", 14);
            info.Modulate = myLiege != null && myLiege.Id == m.Id ? new Color(1f, 0.9f, 0.6f) : new Color(0.9f, 0.9f, 0.9f);
            row.AddChild(info);

            var swear = new Button { Text = "投靠", Disabled = myLiege != null || liege != null && liege.Id == player.Id };
            var target = m;
            swear.Pressed += () => Act(_host.SwearTo(target));
            row.AddChild(swear);

            if (myLiege != null && myLiege.Id == m.Id)
            {
                var leave = new Button { Text = "请辞" };
                leave.Pressed += () => Act(_host.LeaveLiege());
                row.AddChild(leave);
            }

            var armed = _armedDuel != null && _armedDuel.Id == m.Id;
            var duel = new Button
            {
                Text = armed ? "确认决斗？再点" : power > myPower ? "决斗（险）" : "决斗",
                Modulate = armed ? new Color(1f, 0.55f, 0.45f) : Colors.White,
            };
            if (armed)
            {
                duel.Pressed += () => { _armedDuel = null; Act(_host.DuelWith(target)); };
            }
            else
            {
                duel.Pressed += () => { _armedDuel = target; RebuildList(); };
            }
            row.AddChild(duel);
            l.AddChild(new HSeparator());
        }
    }

    private void Act(string result)
    {
        _log("▸ " + result);
        _refreshHud();
        RebuildList();
    }
}
