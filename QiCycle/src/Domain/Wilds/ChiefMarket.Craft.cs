namespace QiCycle.Domain.Wilds;

using QiCycle.Content;
using QiCycle.Domain.Common;
using QiCycle.Domain.Mortals;
using QiCycle.Domain.Rules;

/// <summary>
/// 坊市 · 工坊卷（partial）——丹坊/器坊/阵坊/绘符四路合炼（合炼一律 ConsumeMaterialsAndCraft：
/// 集料→手艺门→成品上架（挂价含料款与工费）→买家成交时全款按分配表付清；阵从成品架取件、丹器从粮仓取料）
/// 与成品定价/买丹。坊市只是交易场所：不垫付工费、不持有灵晶。
/// </summary>
public sealed partial class ChiefMarket
{
    /// <summary>某丹方的材料是否齐备（按品种单位计，不扣料）。</summary>
    public bool HasIngredientsFor(string pillName, AlchemyRules? rules = null)
    {
        var r = rules ?? AlchemyRules.Standard;
        var recipe = r.IngredientsOf(pillName);
        return recipe.Count > 0 && HasGranaryMaterials(recipe);
    }

    /// <summary>某一品工方（灵符/仙剑/法器）的材料是否齐备（按品种单位计，不扣料）。</summary>
    public bool HasCraftIngredientsFor(string productName)
    {
        var recipe = CraftCatalog.Of(productName);
        return recipe != null && recipe.Ingredients.Count > 0 && HasGranaryMaterials(recipe.Ingredients);
    }

    /// <summary>
    /// 炼制【丹房 · 丹谱】（2026-12-24 二拍入册层段丹线；三拍九转金丹；四拍筑基期培元丹）：
    ///   • 纳气丹（凡品·0 阶）＝灵米 1 束（100）＋灵鱼肉 1 份（100）＝200 缕守恒——公开方（口粮丹不设门）；
    ///   • 凝元丹（一阶）＝碧穗参 1 株（100）——**需凝元丹方在手**（无方不炼），练气 4-6 层层进之丹；
    ///   • 固元丹（二阶）＝垂柳芝 1 朵（150）＋碧穗参 1 株（100）＝250——公开方，练气 7-9 层层进之丹；
    ///   • 筑基丹（三阶·门丹）＝寒泉莲 1 朵（200）＋垂柳芝 1 朵（150）＋碧穗参 1 株（100）＝450——公开方，冲筑基门；
    ///   • 培元丹（三阶·筑基期丹）＝寒泉莲 1 朵（200）＋赤阳果 1 枚（300）＋垂柳芝 1 朵（150）＝650——公开方，筑基期小层层进之丹；
    ///   • 九转金丹（四阶·门丹）＝赤阳果 1 枚（300）＋紫髓芝 1 株（450）＋玉髓莲 1 朵（600）＝1350——**需九转金丹方在手**（无方不炼），冲金丹门。
    /// 合炼守恒：丹蕴灵＝各味之和（按各品种单位含灵气计），加工不增一分；缺味不成丹。丹上成品架。
    /// </summary>
    public Pill? CraftPill(Cultivator? crafter, string pillName, AlchemyRules? rules = null)
    {
        var r = rules ?? AlchemyRules.Standard;
        // 配方表在内容包（content/recipes.yaml·pills）——**配方全公开（九拍：凝元丹方/九转金丹方
        // 「无方不炼」废止，涌·一撤下两条丹方诀——七诀变五诀）；掌握靠单人烧料试错**（手艺门在 CraftByRecipe）。
        var recipe = r.IngredientsOf(pillName);
        if (recipe.Count == 0) return null; // 包无此方——不炼
        return CraftByRecipe(r, crafter, pillName, GoodCatalog.Of(pillName).Grade);
    }

    /// <summary>向后兼容：无丹师口径的合炼（测试造丹用——口粮丹为公开方，无需诀）。</summary>
    public Pill? CraftPill(string pillName, AlchemyRules? rules = null)
        => CraftPill(null, pillName, rules);

    private Pill? CraftByRecipe(AlchemyRules r, Cultivator? crafter, string name, int grade)
    {
        // 按各丹方的品种单位取料（各材料有自己的单位与单位含灵气）。
        var recipe = r.IngredientsOf(name);
        if (recipe.Count == 0) return null;
        if (!HasGranaryMaterials(recipe)) return null; // 缺味——不成丹
        return ConsumeMaterialsAndCraft(recipe, crafter, name, grade, fromShelf: false, isPill: true);
    }

    /// <summary>粮仓是否备齐一份配方（按品种单位计——「有才许开工」的统一检料）。</summary>
    private bool HasGranaryMaterials(IReadOnlyList<PillIngredient> recipe)
        => recipe.All(i => GranaryUnitsIn(i.Crop) >= i.Units);

    private long GranaryUnitsIn(string crop)
        => GoodCatalog.UnitsIn(crop, _granary.TryGetValue(crop, out var v) ? v : 0);

    /// <summary>
    /// 合炼的公共后半段（2026-12-27 纯交易场所口径——丹/器/阵三路共律）：扣料（记料主应收）→
    /// 手艺门（未掌握必败：料废挂学费池、记一败、料主应收由匠人记欠自担）→
    /// 成品上架（名·蕴灵·品阶·挂价＝料款＋工费）→ **不即时付款**：买家成交时付的挂价按货款分配表
    /// 全数分给料主与匠人（无主料款归天）。丹/器从粮仓按味取料，阵从成品架按件取阵材
    /// （<paramref name="fromShelf"/> 分流取料口），阵材挂价由阵买家一并付清、工费另加在挂价之上。
    /// </summary>
    private Pill? ConsumeMaterialsAndCraft(IReadOnlyList<PillIngredient> recipe, Cultivator? crafter,
        string name, int grade, bool fromShelf, bool isPill = false)
    {
        // 【势满溢出·2026-12-27 用户拍板「每个节点都有门槛·会满·满了就溢出——像水流」】：
        // 同一品种年内成品数达 <see cref="CraftOverflowHeat"/>（20 件）＝该节点蓄满——新炉整笔不成
        // （市场消化不了·再炼只是压价），匠人势能自然转向次高路径；岁首热度半衰后重新流通。
        // **口粮丹豁免**——饭是水流的主河道（83 人年耗 23 粒起），口粮永不满（满了＝断粮）。
        if (name != AlchemyRules.Standard.RationPillName &&
            _craftHeatByName.GetValueOrDefault(name) >= CraftOverflowHeat) return null;
        // 先集料（不扣）：阵从成品架按件取、丹/器从粮仓按味取——两条取料口，账同一笔。
        long totalQi = 0;
        List<ShelfListing>? shelfPicks = null; // 阵材实体引用（先选后扣——避免集料与扣料之间架上变动）
        var granaryPicks = new List<(string Crop, int Units, long Qi)>(); // 阵方生料（妖筋等）自粮仓取
        if (fromShelf)
        {
            shelfPicks = new List<ShelfListing>();
            foreach (var group in recipe.GroupBy(i => i.Crop))
            {
                var need = (int)group.Sum(i => i.Units);
                var available = _pillShelf.Where(l => l.Good.Name == group.Key).ToList();
                var picks = available.Take(need).ToList();
                shelfPicks.AddRange(picks);
                totalQi += picks.Sum(p => p.Good.Qi.Strands);
                var remain = need - picks.Count;
                if (remain > 0)
                {
                    if (GranaryUnitsIn(group.Key) < remain) return null; // 缺阵材/生料——不成阵
                    var qi = GoodCatalog.QiFor(group.Key, remain);
                    granaryPicks.Add((group.Key, remain, qi));
                    totalQi += qi;
                }
            }
        }
        else
        {
            foreach (var ing in recipe)
                totalQi += GoodCatalog.QiFor(ing.Crop, ing.Units);
        }
        // 手艺门（九拍「配方所有人都有，只不过要失败多少次才能最终成功」）：未掌握必败——
        // 料入炉全废（挂市废料池、聚合根归天＝学费），记一败；失败满实际所需
        // （方之 mastery − 同门已掌握种类数，floor 0）即掌握，此后每炉必成。单人账不可传。
        var mastery = CraftMasteryRules.RequiredFailsFor(crafter, name);
        if (crafter is not null && !crafter.IsCraftMastered(name, mastery))
        {
            long wasted = 0;
            var failClaims = new List<DueClaim>();
            if (fromShelf)
            {
                foreach (var material in shelfPicks!)
                {
                    failClaims.AddRange(material.CopyClaims());
                    _pillShelf.Remove(material);
                    wasted += material.Good.Qi.Strands;
                }
                foreach (var (crop, _, qi) in granaryPicks)
                {
                    failClaims.AddRange(TakeConsignmentClaims(crop, qi));
                    _granary[crop] -= qi;
                    wasted += qi;
                }
            }
            else
            {
                foreach (var ing in recipe)
                {
                    var qi = GoodCatalog.QiFor(ing.Crop, ing.Units);
                    failClaims.AddRange(TakeConsignmentClaims(ing.Crop, qi));
                    _granary[ing.Crop] -= qi;
                    wasted += qi;
                }
            }
            if (wasted > 0) _craftWaste += wasted; // 废料挂账——DrainCraftWaste 归天（学费散佚）
            ChargeFailureDebts(crafter, failClaims); // 料主应收由匠人承担（记欠账，日后收入扣还）
            crafter.RegisterCraftFail(name);
            return null; // 废品——手艺未成（学习过程的第 N 败）
        }
        // 炉制分流（2026-12-28 拍板「一份材料可以不止一颗丹药啊，正常不是10颗吗。加一个成丹率……
        // 丹会便宜一些，当然，药力也会低一些」）：一炉料出多颗——先落凡人档（血气丹样板），
        // 机制通用（配方 batch/yield 字段·默认 1/100＝一料一丹——不改包行为分毫不变）。
        var (batch, yieldRate) = isPill ? AlchemyRules.BatchOf(name) : (1, 100);
        if (isPill && !fromShelf && batch > 1)
            return ConsumeMaterialsBatch(recipe, crafter, name, grade, totalQi, batch, yieldRate);
        // 扣料并归集货款分配表：原料寄售人的应收（阵材则继承整件挂价分配表）
        var claims = new List<DueClaim>();
        if (fromShelf)
        {
            foreach (var material in shelfPicks!)
            {
                claims.AddRange(material.CopyClaims());
                _pillShelf.Remove(material);
            }
            foreach (var (crop, _, qi) in granaryPicks)
            {
                var matClaims = TakeConsignmentClaims(crop, qi);
                claims.AddRange(matClaims);
                var unownedMat = Math.Max(0, (int)qi - matClaims.Sum(c => c.Stones));
                if (unownedMat > 0) claims.Add(new DueClaim { Seller = null, Stones = unownedMat });
                _granary[crop] -= qi;
            }
        }
        else
        {
            foreach (var ing in recipe)
            {
                var qi = GoodCatalog.QiFor(ing.Crop, ing.Units);
                claims.AddRange(TakeConsignmentClaims(ing.Crop, qi));
                _granary[ing.Crop] -= qi;
            }
        }
        var recipeRecord = CraftCatalog.Of(name);
        var standardPrice = recipeRecord is { } rec
            ? CraftCatalog.PriceOf(rec, totalQi)
            : PillPrice(AlchemyRules.Standard, new Pill(name, Qi.Of(totalQi), grade));
        var rawParity = (int)(totalQi / AlchemyRules.Standard.StoneSealedQi);
        // 工费＝成品价−原料平价（全额归匠人——工费就是匠人该赚的钱，不再按热度打折、不欠不截）
        var fee = Math.Max(0, standardPrice - rawParity);
        if (!fromShelf)
        {
            // 粮仓原料是寄售上架：料主应收 = claims 之和；捐入/无主料没有料主——其平价仍计入挂价
            // （成品价 = 原料平价 + 工费），成交后该部分归天（归天地钱包）。
            var claimsTotal = claims.Sum(c => c.Stones);
            var unowned = Math.Max(0, rawParity - claimsTotal);
            if (unowned > 0) claims.Add(new DueClaim { Seller = null, Stones = unowned });
        }
        if (fee > 0) claims.Add(new DueClaim { Seller = crafter, Stones = fee });
        var askPrice = claims.Sum(c => c.Stones);
        var good = new Pill(name, Qi.Of(totalQi), grade) { AskPrice = askPrice };
        _pillShelf.Add(new ShelfListing { Good = good, Seller = crafter, Claims = claims });
        PillsCraftedTotal++;
        if (isPill) _pillsCraftedByName[name] = _pillsCraftedByName.GetValueOrDefault(name) + 1;
        else { GoodsCraftedTotal++; _goodsCraftedByName[name] = _goodsCraftedByName.GetValueOrDefault(name) + 1; }
        if (crafter != null)
        {
            crafter.RegisterCraftSuccess(name); // 炼成即掌握本种——同门后续方少败一次
            BumpHeat(name); // 等势热度＋1（势满溢出容量计——年内同品种 20 件即蓄满）
        }
        return good;
    }

    /// <summary>
    /// 炉制合炼（2026-12-28 拍板「一份材料可以不止一颗丹药啊，正常不是10颗吗。加一个成丹率，
    /// 也有几颗……丹会便宜一些，当然，药力也会低一些」）：
    ///   • 一炉料（整炉 totalQi 缕）出多颗——**每颗蕴灵＝floor(整炉 × 成丹率 ÷ 满成颗数)**（药力摊薄·单颗便宜）；
    ///   • **成丹率掷骰**：每颗独立掷 yield%——出几颗算几颗（无掷骰源〔直造市〕视作满成）；
    ///   • 守恒走账：入丹 made×每颗蕴灵、**炉内损耗（未成颗＋摊薄余）归天**（挂废料池同学习失败）；
    ///   • 料款两分：入丹份额的料主应收照常结清，**炉损份额料主按寄售批次 FIFO 自担**
    ///     （天灾非手艺——与学习失败「匠人记欠」不同律；野粟自生零成本由无限供给吸收）；
    ///   • 挂价仍＝料款＋工费（与一料一丹同构）；热度按件计（一炉 n 颗＝n 件）；n=0 全灭整炉归天（不记败）。
    /// </summary>
    private Pill? ConsumeMaterialsBatch(IReadOnlyList<PillIngredient> recipe, Cultivator? crafter,
        string name, int grade, long totalQi, int batch, int yieldRate)
    {
        var perPillQi = (int)(totalQi * yieldRate / 100 / batch);
        if (perPillQi < 1) return null; // 料薄不足以分颗（配置错误——目录测试锁定每颗 ≥1 缕）
        var made = _rng is null
            ? batch
            : Enumerable.Range(0, batch).Count(_ => _rng.NextLong(0, 100) < yieldRate);
        var keptQi = (long)made * perPillQi;
        var claims = new List<DueClaim>();
        foreach (var ing in recipe)
        {
            var qi = GoodCatalog.QiFor(ing.Crop, ing.Units);
            var keptShare = keptQi * qi / totalQi; // 入丹份额按各味占比摊——只结这部分料主应收
            claims.AddRange(TakeConsignmentSplit(ing.Crop, qi, keptShare));
            _granary[ing.Crop] -= qi;
        }
        var waste = totalQi - keptQi;
        if (waste > 0) _craftWaste += waste; // 炉损＋摊薄余归天（同学习失败散佚口径）
        if (made == 0) return null;          // 全灭——无成品（已掌握者不记败·炉火天灾）
        // 每颗挂价＝颗料款＋工费（与一料一丹同构）：料款按颗平价（灵晶/缕＝1）计——捐入/无主料
        // 的对价差额补 null claim（成交归天）；寄售溢价的取整碎账压最后一颗（溢价归料主）。
        var perPillMat = perPillQi;
        var keptStones = claims.Sum(c => c.Stones);
        var shortfall = (long)perPillMat * made - keptStones;
        if (shortfall > 0) claims.Add(new DueClaim { Seller = null, Stones = (int)shortfall });
        var perPillPrice = PillPrice(AlchemyRules.Standard, new Pill(name, Qi.Of(perPillQi), grade));
        var perPillFee = Math.Max(0, perPillPrice - perPillQi); // 工费＝颗价−颗料平价
        var pillClaims = SplitClaimsAcrossPills(claims, made, perPillMat);
        Pill? first = null;
        for (var i = 0; i < made; i++)
        {
            var list = pillClaims[i];
            if (perPillFee > 0) list.Add(new DueClaim { Seller = crafter, Stones = perPillFee });
            var good = new Pill(name, Qi.Of(perPillQi), grade) { AskPrice = list.Sum(c => c.Stones) };
            _pillShelf.Add(new ShelfListing { Good = good, Seller = crafter, Claims = list });
            first ??= good;
        }
        PillsCraftedTotal += made;
        _pillsCraftedByName[name] = _pillsCraftedByName.GetValueOrDefault(name) + made;
        if (crafter != null)
        {
            crafter.RegisterCraftSuccess(name); // 炼成即掌握本种（一炉记一次）
            BumpHeat(name, made);               // 等势热度按件计——一炉 n 颗＝n 件
        }
        return first;
    }

    /// <summary>把整炉入丹应付清单按颗切分（每颗 perPillStones 灵晶·贪心逐颗填——seller 跨颗拆分；
    /// 取整碎账余数压最后一颗，仍归原 seller——料主的钱一分不少）。</summary>
    private static List<List<DueClaim>> SplitClaimsAcrossPills(List<DueClaim> claims, int made, int perPillStones)
    {
        var pills = Enumerable.Range(0, made).Select(_ => new List<DueClaim>()).ToList();
        var queue = claims.Select(c => (Seller: c.Seller, Left: c.Stones)).ToList();
        var idx = 0;
        for (var p = 0; p < made && idx < queue.Count; p++)
        {
            var need = perPillStones;
            while (need > 0 && idx < queue.Count)
            {
                var take = Math.Min(need, queue[idx].Left);
                if (take > 0) pills[p].Add(new DueClaim { Seller = queue[idx].Seller, Stones = take });
                need -= take;
                queue[idx] = (queue[idx].Seller, queue[idx].Left - take);
                if (queue[idx].Left <= 0) idx++;
            }
        }
        for (var j = idx; j < queue.Count; j++) // 碎账余数（总额≠made×perPillStones 时）压最后一颗
            if (queue[j].Left > 0) pills[^1].Add(new DueClaim { Seller = queue[j].Seller, Stones = queue[j].Left });
        return pills;
    }

    /// <summary>本行业年内已出的成品数（等势热度计——岁首半衰）。</summary>
    private readonly Dictionary<string, int> _craftHeatByCategory = new();

    /// <summary>各品种年内已出的成品数（势满溢出计——按品种封顶·岁首半衰）。</summary>
    private readonly Dictionary<string, int> _craftHeatByName = new();

    /// <summary>势满溢出线（件/年·**按品种计**）：同一品种年内成品达此数＝该节点蓄满——新炉整笔不成
    /// （市场消化不了·再炼只是压价），匠人势能自然转向次高路径；岁首半衰后重开。
    /// 品种口径（非行业）——中间料（阵旗/阵盘）与成品各算各的节点，水在网络里分段蓄满。</summary>
    private const int CraftOverflowHeat = 20;

    private int HeatOf(string name) => _craftHeatByCategory.GetValueOrDefault(CraftMasteryRules.CategoryOf(name));

    private void BumpHeat(string name, int count = 1)
    {
        var category = CraftMasteryRules.CategoryOf(name);
        _craftHeatByCategory[category] = _craftHeatByCategory.GetValueOrDefault(category) + count;
        _craftHeatByName[name] = _craftHeatByName.GetValueOrDefault(name) + count;
    }

    /// <summary>
    /// 百工合造【工坊 · 器谱】（2026-12-24）：仙剑/法器/符笔按方取料——矿石、符材、兽材经此成器。
    /// 合炼守恒同丹：器蕴灵＝各料「单位数×单位含灵气」之和；缺料不成器；挂价＝成品价（原料平价＋工费），
    /// 买家成交时付款全数分给料主与匠人（工费归匠人）。成品上成品架（Pill 载体——名、蕴灵、品阶）。
    /// **灵符不走此路**——符是储能消耗品，由 <see cref="DrawTalisman"/>（绘符引灵）造，不归合炼守恒管。
    /// </summary>
    public Pill? CraftGood(Cultivator? crafter, string productName)
    {
        var recipe = CraftCatalog.Of(productName);
        if (recipe == null || recipe.Ingredients.Count == 0 || CraftCatalog.IsTalisman(productName)) return null;
        if (!HasGranaryMaterials(recipe.Ingredients)) return null; // 缺料——不成器
        return ConsumeMaterialsAndCraft(recipe.Ingredients, crafter, productName, recipe.Grade, fromShelf: false);
    }

    /// <summary>阵法师合阵的材料是否齐备（阵旗/阵盘为器坊成品，挂在成品架上按件取用；
    /// 妖筋等生料在粮仓按品种单位取用——2026-12-28 迷雾阵「阵旗×1＋妖筋×1」；不扣料）。</summary>
    public bool HasArrayMaterialsFor(string arrayName)
    {
        var recipe = CraftCatalog.Of(arrayName);
        if (recipe == null || !ArrayRules.IsArray(arrayName) || recipe.Ingredients.Count == 0) return false;
        return recipe.Ingredients.GroupBy(i => i.Crop)
            .All(g =>
            {
                var need = g.Sum(i => i.Units);
                var onShelf = _pillShelf.Count(p => p.Good.Name == g.Key);
                return onShelf >= need || onShelf + GranaryUnitsIn(g.Key) >= need;
            });
    }

    /// <summary>
    /// 阵法师合阵【阵坊 · 阵谱】（2026-12-25 拍板修正「阵法你理解成跟炼器一样呗」）：
    /// 与 <see cref="CraftGood"/> 同律——阵旗/阵盘自成品架按件取用（器坊成品料），
    /// 未掌握此阵（每人每阵各自失败账，满 mastery 次方成）必败：料废挂池归天（学费）、记一败、
    /// 阵材挂价由阵法师记欠自担；满数必成：阵成上成品架、挂价＝阵材挂价合计＋成阵工费
    /// （成阵工费＝阵价−阵材平价），买家成交时全款分给料主/器坊与阵法师（无主项归天）。
    /// 缺料不成阵、不记败。
    /// </summary>
    public Pill? CraftArray(Cultivator? crafter, string productName)
    {
        var recipe = CraftCatalog.Of(productName);
        if (recipe == null || !ArrayRules.IsArray(productName) || recipe.Ingredients.Count == 0) return null;
        if (!HasArrayMaterialsFor(productName)) return null; // 缺阵材——不成阵
        return ConsumeMaterialsAndCraft(recipe.Ingredients, crafter, productName, recipe.Grade, fromShelf: true);
    }

    /// <summary>
    /// 绘符上架【绘符 · 引灵封存】（2026-12-24 拍板「灵符是储能装置、消耗品」；2026-12-25 改为
    /// 从绘符人自身随身灵气引灵）：**符不是合成物，是充了灵气的容器**——
    ///   • 符身（纸/皮一单位）自粮仓取料，载体自带灵气并入符；
    ///   • 差额（符含灵气−符身）为**引灵**，由 WildsWorld 自绘符人自身随身灵气引出（自己引灵——2026-12-25 拍板）；
    ///   • 符含灵气＝符身＋引灵（两源相加，一缕不多）；缺符身/引灵数额不恰则不成；
    ///   • 挂价＝符价（符身料价＋绘符工费）；买家成交时付清：符身料主拿料款、绘符人拿工费
    ///     （自身引灵按平价偿还＋附加值＝符价−总蕴灵）。
    /// 绘符的代价（锁灵；符笔一支终身可用，不磨）与失败扣料在 WildsWorld.CraftTalisman 结算，市这边只管料与货。
    /// </summary>
    public Pill? DrawTalisman(Cultivator? drawer, string product, Qi drawnQi)
    {
        var recipe = CraftCatalog.Of(product);
        if (recipe == null || !CraftCatalog.IsTalisman(product)) return null;
        var total = GoodCatalog.QiFor(product, 1);
        var carrierQi = recipe.Ingredients.Sum(i => GoodCatalog.QiFor(i.Crop, i.Units));
        if (drawnQi.Strands != total - carrierQi) return null; // 引灵数额须恰补差额（封存守恒）
        foreach (var ing in recipe.Ingredients)
            if (GranaryUnitsIn(ing.Crop) < ing.Units) return null; // 缺符身——不成符
        var claims = new List<DueClaim>();
        foreach (var ing in recipe.Ingredients)
        {
            var qi = GoodCatalog.QiFor(ing.Crop, ing.Units);
            claims.AddRange(TakeConsignmentClaims(ing.Crop, qi)); // 寄售符身——料主应收
            _granary[ing.Crop] -= qi;
        }
        var price = CraftCatalog.PriceOf(recipe, total);
        var claimsTotal = claims.Sum(c => c.Stones);
        var unowned = Math.Max(0, (int)carrierQi - claimsTotal);
        if (unowned > 0) claims.Add(new DueClaim { Seller = null, Stones = unowned });
        // 工费＝符价−符身料平价（自身引灵是绘符人自带的料，按平价偿还＋附加值）
        var fee = Math.Max(0, price - (int)carrierQi);
        if (fee > 0) claims.Add(new DueClaim { Seller = drawer, Stones = fee });
        var ask = claims.Sum(c => c.Stones);
        var good = new Pill(product, Qi.Of(total), recipe.Grade) { AskPrice = ask };
        _pillShelf.Add(new ShelfListing { Good = good, Seller = drawer, Claims = claims });
        PillsCraftedTotal++;
        return good;
    }

    /// <summary>成品价：丹药按丹价（统一 50% 溢价），百工成品按阶差溢价（70/90/120/160%——高阶器符越贵）。
    /// 架上成品以挂价 <see cref="Pill.AskPrice"/> 为准（阵法挂价＝阵材挂价＋阵工费）。</summary>
    public static int PriceOfPill(AlchemyRules r, Pill pill)
        => pill.AskPrice > 0 ? pill.AskPrice
            : CraftCatalog.Of(pill.Name) is { } recipe
                ? CraftCatalog.PriceOf(recipe, pill.Qi.Strands)
                : PillPrice(r, pill);

    /// <summary>丹价：蕴灵平价折灵晶 ×(1＋溢价)，四舍六入五成双（1 灵晶＝1 灵气：100→150 灵晶、250→375、450→675、1350→2025）。</summary>
    public static int PillPrice(AlchemyRules r, Pill pill)
        => (int)Math.Round((double)pill.Qi.Strands * (100 + r.PillMarkupPercent)
            / (100.0 * r.StoneSealedQi), MidpointRounding.ToEven);

    /// <summary>
    /// 买丹：买家按挂价（蕴灵平价×(1＋溢价)·阵法含阵材挂价＋阵工费）付款——**付多少、全数按
    /// 货款分配表给料主与卖家/匠人，坊市不截留一枚**（无主项归天）。丹易主归修士随身
    /// （成品架下架 → 修士丹格）。架上无此丹或灵晶不足则整笔不成。
    /// </summary>
    public Pill? BuyPill(Cultivator buyer, string pillName, AlchemyRules? rules = null)
    {
        var r = rules ?? AlchemyRules.Standard;
        var index = _pillShelf.FindIndex(l => l.Good.Name == pillName);
        if (index < 0) return null;
        var listing = _pillShelf[index];
        var price = listing.AskPrice > 0 ? listing.AskPrice : PriceOfPill(r, listing.Good);
        if (price <= 0 || buyer.LiquidStones < price) return null;
        buyer.SpendStones(price);
        SettleListing(listing); // 买家付款全数归料主/匠人（无主归天）——市不留一枚
        _pillShelf.RemoveAt(index);
        var pill = listing.Good;
        buyer.ReceivePill(pill); // 丹易主——修士随身携带
        buyer.MarkTrade();
        return pill;
    }

    /// <summary>
    /// 垫笔【笔钱垫付律·2026-12-27 等势调平（纯交易场所改口径）】：符师灵晶不足时**赊账领笔**——
    /// 笔是产业基础设施（如田之于农），符线不能因启动资金断供。笔自架上移交（器坊寄售的符笔），
    /// 符师欠下笔价（记 <see cref="_brushDebts"/>：货款分配表——料主 + 器坊工费），
    /// 日后有灵晶即优先偿还给笔的货主/料主（还时灵晶点对点归他们，不经市库）。
    /// **不出灵晶不收灵晶**（垫的是货不是钱——灵晶动即破恒等式）。无笔可垫则不成。
    /// </summary>
    public Pill? AdvanceBrush(Cultivator drawer, int price)
    {
        var index = _pillShelf.FindIndex(l => l.Good.Name == TalismanRules.BrushName);
        if (index < 0) return null;
        var listing = _pillShelf[index];
        _pillShelf.RemoveAt(index);
        var debts = listing.CopyClaims();
        if (debts.Count == 0 && price > 0)
            debts.Add(new DueClaim { Seller = listing.Seller, Stones = price });
        _brushDebts[drawer.Id.Serial] = debts;
        drawer.ReceivePill(listing.Good);
        drawer.MarkTrade();
        return listing.Good;
    }

    /// <summary>垫笔欠账回收：符师有支付力（灵晶＋灵石折算）即优先还笔的货主/料主（笔钱垫付律的偿还半边；无欠账不动）。</summary>
    public void RepayBrushDebt(Cultivator drawer)
    {
        if (!_brushDebts.TryGetValue(drawer.Id.Serial, out var debts)) return;
        while (debts.Count > 0 && drawer.LiquidStones > 0)
        {
            var debt = debts[0];
            var pay = (int)Math.Min(debt.Stones, drawer.LiquidStones);
            drawer.SpendStones(pay);
            debt.Stones -= pay;
            PayRaw(debt.Seller, pay);
            if (debt.Stones <= 0) debts.RemoveAt(0);
        }
        if (debts.Count == 0) _brushDebts.Remove(drawer.Id.Serial);
    }

    public long BrushDebtOf(Cultivator drawer)
        => _brushDebts.TryGetValue(drawer.Id.Serial, out var debts) ? debts.Sum(d => (long)d.Stones) : 0;
}
