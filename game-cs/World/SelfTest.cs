#nullable enable
using System;
using System.Linq;
using Godot;
using QiCycle.Domain.Wilds;

namespace Gams.CsGame.World;

/// <summary>
/// 无头自检（v8 验证补位）：`godot-mono --headless --path game-cs -- --selftest`
/// 自动跑一遍核心流程——新开局（预推 220 息）→ 采草/兽情/宿营 → 买丹/合炼/服药
/// → 灵田/议事 → 矿（自留攒工本/掘井/投工/年满采掘）→ 存档（独立自检档，不动玩家档）
/// → 读档重放逐项比对 → 续玩一息。
/// 每项打印 PASS/FAIL，最终 ALL PASS 退出码 0，否则退出码 1。
/// </summary>
public static class SelfTest
{
    private static int _pass, _fail;

    private static void Check(string name, bool ok, string detail = "")
    {
        if (ok) _pass++; else _fail++;
        GD.Print($"[SELFTEST] {(ok ? "PASS" : "FAIL")} {name}{(detail.Length > 0 ? " — " + detail : "")}");
    }

    public static bool Run()
    {
        GD.Print("[SELFTEST] 开始：game-cs 无头自检（新开局→采/宿/买/坊/田/社→存档读档）");
        try
        {
            var h = new WorldHost();
            while (!h.PreRunDone) h.PreRunStep();
            var targetYear = h.PreRunTargetYear;
            var targetTicks = h.PreRunTargetTicks;
            Check($"新开局：预推 {targetTicks} 息（第 {h.Year} 年）",
                h.Tick == targetTicks && h.Year == targetYear, $"tick={h.Tick} year={h.Year}");
            Check("新开局：荒野可见野草与妖兽",
                h.World.HerbsAt("聚居地").Count > 0 && h.World.BeastsAt("聚居地").Count > 0,
                $"herbs={h.World.HerbsAt("聚居地").Count} beasts={h.World.BeastsAt("聚居地").Count}");
            Check("新开局：玩家降生且在世", h.IsPlayerAlive && h.Player.LedgerName == "玩家·远来客", h.Player.LedgerName);
            Check("新开局：坊市已开张", h.Market != null);
            Check("新开局：灵田已开", h.Plots.Count >= 30, $"plots={h.Plots.Count}");
            Check("新开局：同地修士可用", h.Neighbors.Count > 0, $"neighbors={h.Neighbors.Count}");
            var audit0 = h.AuditLine();
            Check("新开局：核账恒等误差 0", audit0.Contains("恒等误差 0"), audit0);

            // 采草（远征一息）
            var t0 = h.Tick;
            var herb = h.World.HerbsAt("聚居地").FirstOrDefault(x => x.Stored.Strands >= 100)
                       ?? h.World.HerbsAt("聚居地").FirstOrDefault();
            if (herb != null) h.GatherHerb(herb);
            Check("远征：采草推进一息", herb != null && h.Tick == t0 + 1, $"tick {t0}->{h.Tick}");

            // 一岁一采（v10）：冷却内再采被拒（不耗息——前置闸在远征之外）
            var anyHerb = h.World.HerbsAt("聚居地").FirstOrDefault();
            var cdMsg = anyHerb != null ? h.GatherHerb(anyHerb) : "";
            Check("野采：一岁一采冷却内被拒不耗息", anyHerb != null && h.Tick == t0 + 1 && cdMsg.Contains("草息未定"), cdMsg);

            // 兽情（远征一息）
            t0 = h.Tick;
            h.BeastReport();
            Check("远征：兽情推进一息", h.Tick == t0 + 1, $"tick {t0}->{h.Tick}");

            // 渔（v11 渔路：鱼泽在册→下竿走鱼汛窗→捞大留小宰一尾——与 NPC 渔户同一套领域 API）
            // 放在宿营前：潭未被本季渔户动过（4 尾·224 缕——第 18 年实测态），捞大留小可断言
            Check("渔：鱼泽在册（潭中有鱼）",
                h.Pond != null && h.Pond!.FishCount > 1 && h.Pond.FishStored.Strands >= 220,
                h.PondSummary());
            t0 = h.Tick;
            var castMsg = h.CastRod();
            Check("渔：下竿走规则（鱼汛窗/潭满皆有结论·远征一息）", castMsg.Length > 0 && h.Tick == t0 + 1,
                $"{castMsg} · tick {t0}->{h.Tick}");
            var qiBeforeFish = h.Player.Qi.Strands;
            var fishMsg = h.SlaughterFish();
            Check("渔：捞大留小宰一尾（220 缕入体·留种不断）",
                h.Player.Qi.Strands == qiBeforeFish + 220, fishMsg);

            // 宿营一夜（12 息）
            t0 = h.Tick;
            var camp = h.Camp();
            Check("宿营：推进 12 息且有播报", h.Tick == t0 + 12 && camp.Length > 0, $"tick {t0}->{h.Tick}");

            // 传闻 ticker（领域事件只读出口）
            var rumors = h.DrainRumors(10);
            Check("传闻：事件出口可调用（空队列不报错）", rumors != null, $"本次取到 {rumors?.Count ?? 0} 条");

            // 坊市买丹 / 工坊合炼 / 服药——无钱无料时应被规则拒绝，不得崩溃
            var buyMsg = h.BuyPill("纳气丹");
            Check("坊市：买丹走规则（无钱则拒绝）", buyMsg.Length > 0, buyMsg);

            // 道途页（v13·只读位置读数）：凡体未开脉→下一道门指向引气丹（含架上实况）
            var dao = h.DaoPosition();
            Check("道途：位置读数（凡体未开脉·下一道门引气丹·架上实况）",
                dao.Contains("凡体未开脉") && dao.Contains("引气丹") && dao.Contains("架上"), dao);
            var craftMsg = h.Craft("pill", "纳气丹");
            Check("工坊：合炼走规则（无料/未掌握则拒绝）", craftMsg.Length > 0, craftMsg);
            var eatMsg = h.EatPillFromBag("纳气丹");
            Check("服药：背包无丹返回提示不崩溃", eatMsg.Length > 0, eatMsg);

            // 灵田（下种/收成/夺田——规则裁决，不保证成功但必须给结论）
            var plot = h.Plots[0];
            var summary = h.PlotSummary(plot);
            var plantMsg = h.Plant(plot);
            var harvestMsg = h.Harvest(plot);
            var seizeMsg = h.SeizePlot(plot);
            Check("灵田：田况/下种/收成/夺田走规则",
                summary.Length > 0 && plantMsg.Length > 0 && harvestMsg.Length > 0 && seizeMsg.Length > 0, summary);

            // 社（投靠/请辞）
            var weak = h.Neighbors.OrderBy(m => h.World.StrengthOf(m)).First();
            var swearMsg = h.SwearTo(weak);
            Check("社：投靠成契", h.World.LiegeOf(h.Player) != null, swearMsg);
            var leaveMsg = h.LeaveLiege();
            Check("社：请辞零残留", h.World.LiegeOf(h.Player) == null, leaveMsg);

            // 矿（v9 矿路：幼草自留攒工本 → 掘井 → 徒手投工 → 宿营一年 → 年满采掘——与 NPC 矿工同一套领域 API）
            for (var g = 0; g < 4 && h.Player.Qi.Strands < 10; g++)
            {
                var y = h.World.HerbsAt("聚居地").FirstOrDefault(x => x.Stored.Strands is >= 10 and < 100);
                if (y == null) break;
                h.GatherHerbSelf(y);
            }
            t0 = h.Tick;
            var digMsg = h.DigMine();
            Check("矿：掘井成洞（远征一息）", h.PlayerMines.Count == 1 && h.Tick == t0 + 1, digMsg);
            var ownMine = h.PlayerMines[0];
            var investMsg = h.InvestMineLabour(ownMine);
            Check("矿：徒手投工下井（浅挖 10 缕工本）", ownMine.Shaft.Count == 1, investMsg);
            h.Camp();   // 年满 12 息（宿营推进待熟）
            var stonesBefore = h.Player.LiquidStones;
            var mineHarvestMsg = h.HarvestMine(ownMine);
            Check("矿：年满采掘入袋（增益自钱包）", h.Player.LiquidStones > stonesBefore, mineHarvestMsg);

            // 坊市玩家侧卖（v12：随身灵气折货品寄售——与 NPC 卖货同一条路·平价·FIFO）
            var riceBefore = h.Market!.GranaryUnitsOf(GoodCatalog.Rice.Crop);
            var qiBeforeSell = h.Player.Qi.Strands;
            var sellMsg = h.SellGoodsAtMarket(GoodCatalog.Rice.Crop, 1);
            Check("坊市：寄售 1 束灵米（出灵 100 缕入仓·在途 1 束）",
                h.Player.Qi.Strands == qiBeforeSell - 100
                && h.Market!.GranaryUnitsOf(GoodCatalog.Rice.Crop) == riceBefore + 1
                && h.Market!.ConsignedStrandsOf(h.Player, GoodCatalog.Rice.Crop) >= 100,
                sellMsg);

            // 注意：核账走 AuditLine（内部 World.Audit 会结算作坊挂账废料——记入行动日志可重放）
            var audit1 = h.AuditLine();
            Check("行动后：核账恒等误差 0", audit1.Contains("恒等误差 0"), audit1);

            // 存档→读档重放→逐项比对（独立自检档，不碰玩家存档 user://savegame.json）
            var testPath = ProjectSettings.GlobalizePath("user://selftest_save.json");
            var data = h.BuildSave();
            var wrote = SaveSystem.Write(data, testPath);
            var loaded = SaveSystem.Load(testPath);
            Check("存档：写盘并可读回", wrote && loaded != null && loaded.Commands.Count == data.Commands.Count,
                $"cmds={data.Commands.Count}");
            var restored = new WorldHost(loaded!);
            while (!restored.PreRunDone) restored.PreRunStep();
            var note = restored.ReplayPending();
            Check("读档：重放行动回到同一年", restored.Tick == h.Tick && restored.Year == h.Year,
                $"tick {h.Tick}/{restored.Tick} · {note}");
            var same = restored.Player.LedgerName == h.Player.LedgerName
                && restored.Player.LiquidStones == h.Player.LiquidStones
                && restored.Player.Qi.Strands == h.Player.Qi.Strands
                && restored.Player.BloodPower == h.Player.BloodPower
                && restored.World.Cultivators.Count == h.World.Cultivators.Count
                && restored.World.Herbs.Count == h.World.Herbs.Count
                && restored.World.Beasts.Count == h.World.Beasts.Count
                && restored.World.WalletBalance.Strands == h.World.WalletBalance.Strands
                && restored.PlayerMines.Count == h.PlayerMines.Count
                && restored.Mines.Count == h.Mines.Count
                && restored.Mines.Sum(m => m.ShaftHoldings) == h.Mines.Sum(m => m.ShaftHoldings)
                && restored.Commands.Count == h.Commands.Count;
            Check("读档：世界账逐项一致", same,
                $"cultivators {h.World.Cultivators.Count}/{restored.World.Cultivators.Count} · herbs {h.World.Herbs.Count}/{restored.World.Herbs.Count} · beasts {h.World.Beasts.Count}/{restored.World.Beasts.Count} · wallet {h.World.WalletBalance.Strands}/{restored.World.WalletBalance.Strands}");
            var auditRestored = restored.AuditLine();
            Check("读档：核账恒等误差 0", auditRestored.Contains("恒等误差 0"), auditRestored);
            SaveSystem.Delete(testPath);

            // 读档世界可继续推进
            var tr = restored.Tick;
            restored.Camp();
            Check("读档后续玩：宿营推进 12 息且核账平",
                restored.Tick == tr + 12 && auditRestored.Contains("恒等误差 0")
                && restored.World.AuditRaw().IdentityError == 0, $"tick {tr}->{restored.Tick}");
        }
        catch (Exception ex)
        {
            _fail++;
            GD.Print("[SELFTEST] FAIL 未捕获异常：" + ex);
        }
        GD.Print($"[SELFTEST] 结果：{_pass} 通过 · {_fail} 失败 → {(_fail == 0 ? "ALL PASS" : "FAILED")}");
        return _fail == 0;
    }
}
