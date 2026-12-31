#nullable enable
using System;
using Godot;
using Gams.CsGame.Content;
using Gams.CsGame.World;

namespace Gams.CsGame.UI;

/// <summary>
/// 道途页（v13·只读参考书——HUD「道途」进）：从凡体到金丹的九道门阶梯，
/// UNLOCKS 阶梯的游戏内镜像——content 正本（realms/goods）现场读＋你的位置实时算
/// （WorldHost.DaoPosition）。**不立任务不设脚本**（设计原则：靠涌现不靠预设）——
/// 只把已有的解锁梯度照给玩家看：你卡在哪道门、三路怎么走、门后是什么。
/// </summary>
public partial class DaoPanel : Control
{
    private readonly WorldHost _host;

    public DaoPanel(WorldHost host) => _host = host;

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
        var head = new Label { Text = "道途 · 从凡体到金丹（九道门）" };
        head.AddThemeFontSizeOverride("font_size", 20);
        box.AddChild(head);
        box.AddChild(new Label
        {
            Text = "（点右上角「✕ 关闭」）——阶梯只照给你看，路由你自己走（不立任务不设脚本）：每道门＝门槛→门丹→门后；对口＝层进的吃食（生食半损 70%·丹食全额）",
            Modulate = new Color(0.7f, 0.7f, 0.7f),
        });
        var scroll = new ScrollContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        box.AddChild(scroll);
        var list = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        scroll.AddChild(list);

        // ── 你的位置（实时算）──
        AddSection(list, "你的位置", new Color(0.95f, 0.88f, 0.6f));
        foreach (var line in _host.DaoPosition().Split('\n'))
        {
            var lbl = new Label { Text = line };
            lbl.AddThemeFontSizeOverride("font_size", 14);
            lbl.Modulate = new Color(0.95f, 0.93f, 0.85f);
            list.AddChild(lbl);
        }
        list.AddChild(new HSeparator());

        // ── 门前两阶（旷野·开脉——凡人段，静态蒸馏自 UNLOCKS 第 0/1 层）──
        AddSection(list, "第 0 层 · 旷野（零门槛·开局即有）", new Color(0.7f, 0.8f, 0.7f));
        AddNote(list, "五路任走：野采（幼草自留/成株寄售·一岁一采）· 猎兽（先兽情再动手）· 挖矿（自掘矿洞·一年一采）· 钓鱼（鱼泽七季一汛）· 烧料学艺（工坊学费照烧）。");
        AddNote(list, "门后能做的：攒气、攒第一笔灵晶、毙饿兽、买铁剑武装。不能做的：修炼（未开脉）、种田（无种本）、挖矿（无工本）、炼丹（无方无料）。");
        AddSection(list, "第 1 层 · 开脉（第一道真门槛）", new Color(0.7f, 0.8f, 0.7f));
        AddNote(list, "门：引气丹一粒（野粟×4 公开方·价 6 灵晶·学费 3 败）——文明之火从野草烧起。三路：A 坊市买服（灵晶走矿/寄售）· B 丹房自炼 · C 等待期血气丹淬体过渡（3 灵晶/颗：血气 5→10 活过兽袭）。");
        list.AddChild(new HSeparator());

        // ── 境界阶梯（content 正本现场读）──
        var realms = GameContent.Realms;
        for (var i = 0; i < realms.Count; i++)
        {
            var r = realms[i];
            var mark = i < _host.Player.RealmIndex ? "〔已过〕"
                : i == _host.Player.RealmIndex && _host.Player.HasStartedCultivation ? "〔当前〕"
                : "〔未至〕";
            AddSection(list, $"{r.Name}（{r.Layers} 层·需求基数 {r.Base} 缕·寿 {r.LifespanYears} 岁）{mark}",
                i == _host.Player.RealmIndex ? new Color(0.93f, 0.84f, 0.5f) : new Color(0.72f, 0.76f, 0.84f));
            foreach (var s in r.StageList ?? Array.Empty<GameContent.StageRow>())
            {
                var sub = s.SubGatePill.Length > 0 ? $"；{s.ToEnter} 层末子门：{s.SubGatePill}" : "";
                AddNote(list, $"　入 {s.FromEnter}~{s.ToEnter} 层对口：{string.Join("/", s.Sources)}{sub}");
            }
            if (r.GatePill.Length > 0)
                AddNote(list, $"　末层门：{r.GatePill}{_host.PillLiveText(r.GatePill)}——窗 {r.GateWindow![0]}~{r.GateWindow[1]} 岁·成数 {r.GateChance:P0}·限 {r.GateAttempts} 次·败散 {r.GateFailDissipate:P0}·冷却 {r.GateCooldownYears} 年");
            else
                AddNote(list, "　末层无门——圆满即人间至境");
        }

        // ── 未来境界（已定名待放出）──
        AddSection(list, "未来境界（放出时按同模板续写第十门）", new Color(0.6f, 0.62f, 0.66f));
        foreach (var f in GameContent.FutureRealms)
            AddNote(list, $"　{f.Name}（寿 {f.LifespanYears} 岁·门丹 {f.GatePill}）——{f.Note}");

        list.AddChild(new HSeparator());
        AddNote(list, "供养金字塔：高段所需的资源由低段劳动供给（一田一人·一人一矿）——你升到哪一段，就吃哪一段的劳动。组织（三社/坊市/义仓）是强者吸收资源的管道——护底层是为了管道不断流。");
    }

    private static void AddSection(VBoxContainer l, string title, Color color)
    {
        var label = new Label { Text = title, Modulate = color };
        label.AddThemeFontSizeOverride("font_size", 15);
        l.AddChild(label);
    }

    private static void AddNote(VBoxContainer l, string text)
    {
        var label = new Label
        {
            Text = text,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        };
        label.AddThemeFontSizeOverride("font_size", 13);
        label.Modulate = new Color(0.85f, 0.87f, 0.9f);
        l.AddChild(label);
    }
}
