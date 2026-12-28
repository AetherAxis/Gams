namespace QiCycle.Application.Sim;

using QiCycle.Domain.Mortals;
using QiCycle.Domain.Wilds;

/// <summary>
/// 荒野世界局 · 社会卷（partial）——岁首夺田（田·六）、附庸投靠（TrySwearVassals）、
/// 三社义仓（Faction+ProcessFactions：会费/济贫/悬赏/守盟）。
/// </summary>
public static partial class WildsSteadySim
{
    /// <summary>田·六 岁首夺田（岁首行一次）：同地散修若比田主强两成，可夺其田——
    /// 强者入农席、旧主转散修（席位对调，人口与产业不空）；连株带苗随田走，同田冷却由 LandRules 管。
    /// 两成门槛与夺成判定走领域 <see cref="WildsWorld.SeizeLandIfOutmatches"/>（一条一测）。</summary>
    private static long TrySeizePlots(WildsWorld world, List<RoleSlot> slots)
    {
        long seized = 0;
        foreach (var farmerSlot in slots.Where(s => s.Role == Endeavor.Farmer && s.Plot != null))
        {
            var plot = farmerSlot.Plot!;
            var holder = farmerSlot.Holder;
            if (holder == null || !world.Cultivators.Contains(holder)) continue;
            var challengerSlot = slots
                .Where(s => s.Role == Endeavor.Forager && s.Site == plot.Location
                    && s.Holder != null && world.Cultivators.Contains(s.Holder)
                    && s.Holder!.Id != plot.Holder)
                .OrderByDescending(s => world.StrengthOf(s.Holder!))
                .ThenBy(s => s.Holder!.Id.Serial)
                .FirstOrDefault();
            if (challengerSlot == null) continue;
            var challenger = challengerSlot.Holder!;
            if (!world.SeizeLandIfOutmatches(plot, challenger, marginPercent: 20)) continue;
            farmerSlot.Holder = challenger;   // 强者入农席得田
            challengerSlot.Holder = holder;   // 旧主转散修
            seized++;
        }
        return seized;
    }

    /// <summary>社·附庸（岁首）：寒门散修（&lt;300 灵晶、未投靠）自愿投同地最强产业主
    /// （农/矿/猎/丹/器——劫修是邪途不可投）；一人一主，主可多附庸。投靠零对价。
    /// 2026-12-27 据点保护律：炼气1层修士（不论贫富·未开脉或一层）可投靠同地境界最高修士
    /// （炼气3层+方为据点主——高境界修士建据点庇护底层·底层上贡岁贡一成换人祸互保）。
    /// 据点主的聚落互保已增强（60%——同地强者出力护底层免遭兽噬），附庸再加三成人祸互保。</summary>
    private static long TrySwearVassals(WildsWorld world, List<RoleSlot> slots)
    {
        long sworn = 0;
        // 据点主：同地境界最高者（炼气3层+方有资格开据点——能打才能护人）
        var strongholdMasters = slots
            .Where(s => s.Holder != null && world.Cultivators.Contains(s.Holder!))
            .Select(s => s.Holder!)
            .Distinct()
            .Where(m => m.RealmIndex == 0 && m.Layer >= 2) // 炼气3层+（Layer 是 0-based: 2=三层）
            .OrderByDescending(m => m.RealmIndex * 1000 + m.Layer)
            .ThenByDescending(m => world.StrengthOf(m))
            .ToList();
        foreach (var foragerSlot in slots.Where(s => s.Role == Endeavor.Forager && s.Holder != null))
        {
            var forager = foragerSlot.Holder!;
            if (!world.Cultivators.Contains(forager)) continue;
            if (world.LiegeOf(forager) != null) continue; // 一人一主
            // 据点保护律：炼气1层（未开脉或一层）修士投同地据点主（不论贫富——底层皆需庇护）
            var isLowLayer = !forager.HasStartedCultivation || (forager.RealmIndex == 0 && forager.Layer == 0);
            Cultivator? liege = null;
            if (isLowLayer && strongholdMasters.Count > 0)
            {
                liege = strongholdMasters.FirstOrDefault(m => m.Id != forager.Id
                    && slots.Any(s => s.Holder == m && s.Site == foragerSlot.Site));
            }
            if (liege == null && forager.LiquidStones >= 300) continue;    // 寒门才投靠（有钱的散修自立——灵石折入支付力）
            if (liege == null)
            {
                liege = slots
                    .Where(s => s.Site == foragerSlot.Site
                        && s.Role is not (Endeavor.Robber or Endeavor.Forager)
                        && s.Holder != null && world.Cultivators.Contains(s.Holder!)
                        && s.Holder!.Id != forager.Id)
                    .Select(s => s.Holder!)
                    .Distinct()
                    .OrderByDescending(h => world.StrengthOf(h))
                    .FirstOrDefault();
            }
            if (liege == null) continue;
            if (world.SwearVassal(forager, liege)) sworn++;
        }
        return sworn;
    }

    private static bool BelongsTo(string key, RoleSlot slot)
        => key == "农社"
            ? slot.Role == Endeavor.Farmer || (slot.Role == Endeavor.Forager && slot.ForageKind is "农" or "渔")
            : key == "猎队"
                // 猎妖队副业（散修收入线）：猎户＋猎林散修＋矿/百工散修——凡可能遇兽的席位皆可记功领悬赏
                ? slot.Role == Endeavor.Hunter || (slot.Role == Endeavor.Forager && slot.ForageKind is "猎" or "矿" or "百工")
                : slot.Role is Endeavor.Miner or Endeavor.Alchemist or Endeavor.Artisan
                        or Endeavor.TalismanMaster or Endeavor.ArrayMaster
                    || (slot.Role == Endeavor.Forager && slot.ForageKind is "矿" or "百工");

    /// <summary>
    /// 势力自治：三大生产群落（青禾农社＝灵农＋农地散修；百工行会＝矿/丹/器＋工坊散修；
    /// 猎妖队＝猎户＋猎林散修）条件成熟即立社；每年义仓周转——殷实者按身家纳会费
    /// （农社/百工：≥3000 灵晶纳 100＋(身家−3000)/5 封顶 1000、留 3000 灵晶底；猎队赏金行会口径：
    /// ≥200 灵晶纳 20＋(身家−200)/5 封顶 200、留 200 灵晶底）；
    /// 猎妖队先兑除妖悬赏（每毙一头 100 灵晶、每人每年至多 3 头、未兑跨年累计）；
    /// 余灵晶按贫富次序以 100 灵晶一手逐灵晶周济（点对点移灵晶，无账外库、不增不减）。
    /// </summary>
    private static void ProcessFactions(List<Faction> factions, List<RoleSlot> slots, WildsWorld world,
        long tick, Dictionary<Cultivator, long> huntKills)
    {
        foreach (var f in factions)
        {
            var memberSlots = slots.Where(s => BelongsTo(f.Key, s)).ToList();
            var members = memberSlots.Select(s => s.Holder)
                .Where(h => h != null && world.Cultivators.Contains(h!))
                .Cast<Cultivator>().Distinct().ToList();
            f.LiveMembers = members.Count;
            if (f.FoundedYear == 0)
            {
                if (members.Count >= f.MinMembers
                    && members.Sum(m => (long)m.LiquidStones) >= 800)
                {
                    f.FoundedYear = (int)(tick / 12);
                    Console.WriteLine($"  势力涌现：{f.Name}（第 {f.FoundedYear} 年 · {f.Creed} · 成员 {members.Count}）");
                }
                continue;
            }
            if (tick % 12 != 0 || members.Count == 0) continue;

            // 会费【流通律·2026-12-27 用户拍板「不想让任何一个节点聚集东西·让它流通起来」】：
            // 富余者纳「流水基线＋身家一成」——**不设封顶**（旧 1000 灵晶帽曾让巨富年入数万只纳千·
            // 财富单向聚集）；但留底子（农/百工 3000·猎队 200）不夺活命本钱。灵晶必须流起来：
            // 会费 pot 全额当年回流（悬赏→周济→补缺），义仓不留隔年陈账。
            // 猎妖队是赏金行会：成员薄有积蓄（≥200 灵晶）即纳 20＋(身家−200)/10，留 200 灵晶底。
            long pot = 0;
            var dueFloor = f.Key == "猎队" ? 200 : 3000;
            var dueBase = f.Key == "猎队" ? 20 : 100;
            var dueRate = f.Key == "猎队" ? 10 : 10;   // 流水基线＋身家一成（比例抽成·无帽）
            foreach (var m in members)
            {
                if (m.LiquidStones < dueFloor) continue;
                var due = dueBase + (m.LiquidStones - dueFloor) * dueRate / 100;
                due = Math.Min(due, m.LiquidStones - dueFloor);
                if (due <= 0) continue;
                m.SpendStones(due);
                pot += due;
                f.DuesIn += due;
            }
            if (pot <= 0) continue;

            // 猎妖除患悬赏（先于周济发——猎户拿命换的赏钱不能被人头周济挤没）：
            // 本年每毙一头妖 100 灵晶（多杀多得、每人每年至多 3 头，出自会费；点对点，无账外库）
            if (f.Key == "猎队" && pot > 0)
            {
                foreach (var hunter in members.OrderByDescending(x => huntKills.GetValueOrDefault(x))
                    .ThenBy(x => x.Id.Serial))
                {
                    if (pot <= 0) break;
                    var kills = huntKills.GetValueOrDefault(hunter);
                    if (kills <= 0) continue;
                    var heads = (int)Math.Min(Math.Min(pot / 100, kills), 3);
                    var bounty = heads * 100;
                    if (bounty <= 0) continue;
                    hunter.ReceiveStones(bounty);
                    pot -= bounty;
                    f.BountyOut += bounty;
                    f.BountyCount += heads;
                    huntKills[hunter] = kills - heads; // 余功留待来年（欠账不清零——赏钱总会发到）
                }
            }

            // 周济：会费余灵晶以 100 灵晶为一手给最寒者（按最贫次序轮济——钱必须流起来）
            var guard = 0;
            while (pot > 0 && members.Count > 0 && guard++ < 2000)
            {
                var recipient = members
                    .OrderBy(x => x.LiquidStones).ThenBy(x => x.Id.Serial) // 最贫次序按支付力（灵石折算）
                    .First();
                var give = (int)Math.Min(100, pot);
                recipient.ReceiveStones(give);
                pot -= give;
                f.AidOut += give;
                f.AidCount++;
            }
            if (pot > 0) // 极端兜底：仍守恒（全额给最贫者）
            {
                var recipient = members.OrderBy(x => x.LiquidStones).First();
                recipient.ReceiveStones((int)pot);
                f.AidOut += pot;
                f.AidCount++;
            }
        }
        if (tick % 12 == 0)
        {
            // 猎户殁后旧账清掉；在册猎户的未兑猎功跨年累计（今年无会费，来年一并兑）
            foreach (var dead in huntKills.Keys.Where(k => !world.Cultivators.Contains(k)).ToList())
                huntKills.Remove(dead);
        }
}
}
