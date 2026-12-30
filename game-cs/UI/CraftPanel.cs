#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using QiCycle.Content;
using QiCycle.Domain.Common;
using QiCycle.Domain.Mortals;
using QiCycle.Domain.Wilds;
using Gams.CsGame.World;

namespace Gams.CsGame.UI;

/// <summary>
/// 工坊面板（v5·实操合成切片）：TAB 配方表的正主——丹房/器坊/阵坊各自的合炼面板。
/// 按地点（E 交互）打开：丹台→丹房·器台→器坊·阵台→阵坊。
/// 每方一行：品名/品阶 · 料表（料名×数·仓存实时） · 手艺进度（已烧废 X/N 或已掌握）
/// · 〔炼一炉〕按钮 → CraftPill/CraftGood/CraftArray（领域规则——缺味不成·未掌握必败·学费照烧）。
/// </summary>
public partial class CraftPanel : Control
{
    private readonly WorldHost _host;
    private readonly Action<string> _log;
    private readonly Action _refreshHud;
    private readonly string _craftKind;   // "pill" | "good" | "array"
    private VBoxContainer? _list;

    public CraftPanel(WorldHost host, Action<string> log, Action refreshHud, string craftKind)
    {
        _host = host;
        _log = log;
        _refreshHud = refreshHud;
        _craftKind = craftKind;
    }

    public override void _Ready()
    {
        var title = _craftKind switch
        {
            "pill" => "丹房 · 合炼丹药",
            "good" => "器坊 · 铸器",
            "array" => "阵坊 · 布阵",
            _ => "工坊",
        };
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Modulate = new Color(0.08f, 0.08f, 0.1f, 0.97f);
        var box = new VBoxContainer();
        AddChild(box);
        box.SetAnchorsAndOffsetsPreset(LayoutPreset.Center);
        box.OffsetTop = -340; box.OffsetBottom = 340; box.OffsetLeft = -480; box.OffsetRight = 480;
        box.AddThemeConstantOverride("separation", 2);
        var head = new Label { Text = title };
        head.AddThemeFontSizeOverride("font_size", 20);
        box.AddChild(head);
        box.AddChild(new Label
        {
            Text = "（Esc 关闭）——缺味不成·未掌握必败（学费照烧）·势满封炉（20 件/年）",
            Modulate = new Color(0.7f, 0.7f, 0.7f)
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
        var market = _host.Market;
        var player = _host.Player;
        if (market == null) { l.AddChild(new Label { Text = "（坊市未开张——无处开工）" }); return; }
        if (!_host.IsPlayerAlive) { l.AddChild(new Label { Text = "（已身死——转世后再来）" }); return; }

        IEnumerable<(string Product, int Grade, int Mastery, List<PackIngredient> Ingredients)> recipes;
        if (_craftKind == "pill")
            recipes = ContentPack.Recipes.Pills.Select(p => (p.Product, p.Grade, p.Mastery, p.Ingredients));
        else if (_craftKind == "good")
            recipes = ContentPack.Recipes.Crafts.Where(c => !CraftCatalog.IsTalisman(c.Product) && !ArrayRules.IsArray(c.Product))
                .Select(c => (c.Product, c.Grade, c.Mastery, c.Ingredients));
        else
            recipes = ContentPack.Recipes.Crafts.Where(c => ArrayRules.IsArray(c.Product))
                .Select(c => (c.Product, c.Grade, c.Mastery, c.Ingredients));

        foreach (var r in recipes)
        {
            var ings = string.Join("＋", r.Ingredients.Select(i =>
                $"{i.Crop}×{i.Units}（{market.GranaryUnitsOf(i.Crop)}）"));
            var hasAll = r.Ingredients.All(i => market.GranaryUnitsOf(i.Crop) >= i.Units);
            var masteryText = player.IsCraftMastered(r.Product, r.Mastery) ? "✓已掌握"
                : player.CraftFailsOf(r.Product) > 0 ? $"烧废 {player.CraftFailsOf(r.Product)}/{r.Mastery}"
                : r.Mastery > 0 ? $"未试（需{r.Mastery}败）" : "免检";

            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 8);
            l.AddChild(row);
            var info = new Label
            {
                Text = $"{r.Product}（{r.Grade}阶）· {ings} · {masteryText}{(hasAll ? "" : " · 缺味")}",
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                CustomMinimumSize = new Vector2(700, 0),
            };
            info.AddThemeFontSizeOverride("font_size", 14);
            info.Modulate = hasAll ? new Color(1, 1, 1) : new Color(0.7f, 0.5f, 0.5f);
            row.AddChild(info);
            var btn = new Button { Text = "炼一炉", Disabled = !hasAll };
            var productName = r.Product;
            btn.Pressed += () => Craft(productName);
            row.AddChild(btn);
            l.AddChild(new HSeparator());
        }
    }

    private void Craft(string productName)
    {
        var market = _host.Market!;
        var player = _host.Player;
        Pill? result = _craftKind switch
        {
            "pill" => market.CraftPill(player, productName),
            "good" => market.CraftGood(player, productName),
            "array" => market.CraftArray(player, productName),
            _ => null,
        };
        if (result != null)
            _log($"▸ 炼成 {result.Name}（{result.Qi.Strands} 缕·{result.Grade}阶）——已上架（买家成交时工费全归你）");
        else
            _log($"▸ {productName} 未成（缺味或未掌握——学费照烧：料废归天）");
        _refreshHud();
        RebuildList();
    }
}
