namespace QiCycle.Content;

using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

// ═══════════════════════════════════════════════════════════════════
// 内容包加载器（2026-12-25 架构拍板）：content/ 目录＝货品/配方/物种的**唯一内容正本**
// ——三份手工镜像（DESIGN.md 附录A / C# 硬编码目录 / wiki data/*.ts）并此一份。
// 加一味＝content/*.yaml 加一条＋跑测试（守恒/对账测试即护栏）。
//
// 依赖方向：本层只定义数据形状（DTO），不引用 Domain；Domain 目录类向下引用本层。
// YAML 键为小写驼峰（CamelCaseNamingConvention），未声明的展示字段（origin/note/
// target/alias/habitat/role/status——wiki 侧消费）由 IgnoreUnmatchedProperties 跳过。
// DTO 用可 set 的类（YamlDotNet 默认对象工厂走无参构造＋属性赋值，不用 record 主构造）。
// ═══════════════════════════════════════════════════════════════════

/// <summary>货品条目（content/goods.yaml·goods 列表——C# 读子集，展示字段 wiki 消费）。</summary>
public sealed class PackGood
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Unit { get; set; } = "";
    public long Qi { get; set; }
    public int Grade { get; set; }
    public string Kind { get; set; } = "raw";
    public string Family { get; set; } = "";
    public string? Source { get; set; }
    public string? Craft { get; set; }
    /// <summary>段位（2026-12-26 拍板——万物对齐修士段：T0 凡人前·T1 练气初·T2 练气中·T3 练气后·T4 筑基·T5 金丹；配方对齐律的校验键）。</summary>
    public int Tier { get; set; }
    /// <summary>丹药角色：gate＝门丹 · stage＝层丹 · ration＝口粮丹 · ignition＝开脉丹 · supplement＝补气丹（wiki 展示字段）。</summary>
    public string? PillRole { get; set; }
    public string? Origin { get; set; }
    public string? Note { get; set; }
}

/// <summary>配方一味料：品种（中文名·须在 goods.yaml）× 几单位。</summary>
public sealed class PackIngredient
{
    public string Crop { get; set; } = "";
    public long Units { get; set; }
}

/// <summary>丹房一方（content/recipes.yaml·pills——按 product 绑定层段角色）。</summary>
public sealed class PackPill
{
    public string Product { get; set; } = "";
    public int Grade { get; set; }
    public List<PackIngredient> Ingredients { get; set; } = new();
    /// <summary>掌握所需失败次数（九拍·烧废 N 炉方成手艺——单人不可传；0＝免检）。</summary>
    public int Mastery { get; set; }
    /// <summary>一炉满成颗数（炉制·2026-12-28 拍板「一份材料可以不止一颗丹药啊，正常不是10颗吗」——默认 1＝一料一丹）。</summary>
    public int Batch { get; set; } = 1;
    /// <summary>成丹率（%·炉制掷骰——每颗独立掷，出几颗算几颗；损耗份额归天。默认 100＝必成）。</summary>
    public int Yield { get; set; } = 100;
    public string? Target { get; set; }
    public string? Note { get; set; }
}

/// <summary>百工一方（content/recipes.yaml·crafts——kind: talisman＝绘符引灵，craft＝合炼守恒）。</summary>
public sealed class PackCraft
{
    public string Product { get; set; } = "";
    public int Grade { get; set; }
    public string Kind { get; set; } = "craft";
    public List<PackIngredient> Ingredients { get; set; } = new();
    /// <summary>基础掌握所需失败次数（九拍——丹/器/阵方同律；四艺规模效应折扣见 CraftMasteryRules）。</summary>
    public int Mastery { get; set; }
    public string? Note { get; set; }
}

/// <summary>一条分解掉落：材料 × 数量（chance＝概率位，不计入蕴灵合计）。</summary>
public sealed class PackDrop
{
    public string Crop { get; set; } = "";
    public int Units { get; set; }
    public bool Chance { get; set; }
}

/// <summary>物种条目（content/ecology.yaml——C# 只读 fauna 中带 drops 的具名妖兽）。</summary>
public sealed class PackSpecies
{
    public string? Id { get; set; }
    public string? Name { get; set; }
    public string? Alias { get; set; }
    public string? Grade { get; set; }
    public string? Qi { get; set; }
    public string? Habitat { get; set; }
    public string? Role { get; set; }
    public string? Status { get; set; }
    public List<PackDrop>? Drops { get; set; }
}

/// <summary>货品包（goods 列表＋显式规则组——edible＝生食/市仓扫描，fish_pond＝鱼泽所出）。</summary>
public sealed class PackGoods
{
    public List<PackGood> Goods { get; set; } = new();
    public Dictionary<string, List<string>>? Groups { get; set; }
}

/// <summary>配方包（丹六方＋百工八方）。</summary>
public sealed class PackRecipes
{
    public List<PackPill> Pills { get; set; } = new();
    public List<PackCraft> Crafts { get; set; } = new();
}

/// <summary>培育作物条（content/ecology.yaml·crops——灵田所植；plots＝世界局开田数，0/缺省＝不开）。</summary>
public sealed class PackCrop
{
    public string Name { get; set; } = "";
    public int Plots { get; set; }
    public string? Alias { get; set; }
    public string? Grade { get; set; }
    public string? Qi { get; set; }
    public string? Habitat { get; set; }
    public string? Role { get; set; }
    public string? Status { get; set; }
}

/// <summary>生态包（Fauna 掉落表与 Crops 开田配比供逻辑方消费；flora/livestock 与展示字段供游戏内百科/wiki 渲染）。</summary>
public sealed class PackEcology
{
    public List<PackSpecies> Flora { get; set; } = new();
    public List<PackSpecies> Fauna { get; set; } = new();
    public List<PackCrop> Crops { get; set; } = new();
    public List<PackSpecies> Livestock { get; set; } = new();
}

/// <summary>涌·一诀条目（content/manuals.yaml——机制键 id 留逻辑，诀名与叙事是皮）。</summary>
public sealed class PackManual
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Pain { get; set; }
    public string? Discoverer { get; set; }
    public string? Effect { get; set; }
}

/// <summary>诀包（涌·一七诀）。</summary>
public sealed class PackManuals
{
    public List<PackManual> Manuals { get; set; } = new();
}

/// <summary>层段对口（进层来源）：fromEnter/toEnter＝进入的层号（1 起），sources＝对口物品名。</summary>
public sealed class PackStage
{
    public int FromEnter { get; set; }
    public int ToEnter { get; set; }
    public List<string> Sources { get; set; } = new();
    /// <summary>子门丹（2026-12-28 拍板「练气三段套娃·中后期之间加门丹」）：
    /// 此阶段末层→下一阶段首层之间的门——一粒开门、掷骰破门；null＝无子门（直接层进）。</summary>
    public PackGate? SubGate { get; set; }
}

/// <summary>本境末层冲下一境之门（门丹/黄金窗口/限次/冷却/败散/衰减 τ）。</summary>
public sealed class PackGate
{
    public string? Pill { get; set; }
    public List<int>? WindowYears { get; set; }
    public double Chance { get; set; }
    public int Attempts { get; set; }
    public int CooldownYears { get; set; }
    public double FailDissipate { get; set; }
    public double TauYears { get; set; }
}

/// <summary>一境（content/realms.yaml——境界名/层表/需求/对口段/门，全是皮；层进公式留逻辑）。</summary>
public sealed class PackRealm
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public List<string> LayerNames { get; set; } = new();
    public long Base { get; set; }
    public long HarvestRate { get; set; }
    public double BreakChance { get; set; }
    public long BonusLifeYears { get; set; }
    public double GongfaMult { get; set; }
    public int LifespanYears { get; set; }
    public List<PackStage> Stages { get; set; } = new();
    public PackGate? Gate { get; set; }
}

/// <summary>未来放出境界（未入局——寿元预置）。</summary>
public sealed class PackFutureRealm
{
    public string Name { get; set; } = "";
    public int LifespanYears { get; set; }
    /// <summary>未来境的门丹名（2026-12-27 拍板：破婴丹/化神丹/破虚丹——放出时入 goods 同名一味）。</summary>
    public string? GatePill { get; set; }
    public string? Note { get; set; }
}

/// <summary>灵根档（掷骰而定·资质只决定快慢）。</summary>
public sealed class PackSpiritRoot
{
    public string Name { get; set; } = "";
    public double Mult { get; set; }
    public int Weight { get; set; }
}

/// <summary>三品总表（wiki 展示数据——品阶的账上实义＝载体吸灵上限）。</summary>
public sealed class PackGradeCap
{
    public string Grade { get; set; } = "";
    public string Mult { get; set; } = "";
    public long Plant { get; set; }
    public long Rice { get; set; }
    public long Fish { get; set; }
}

/// <summary>天梯参数（growth＝同境逐层需求倍率）。</summary>
public sealed class PackLadder
{
    public double Growth { get; set; } = 1.35;
}

/// <summary>境界包（三境＋未来境＋灵根谱＋三品总表）。</summary>
public sealed class PackRealms
{
    public PackLadder Ladder { get; set; } = new();
    public List<PackRealm> Realms { get; set; } = new();
    public List<PackFutureRealm> FutureRealms { get; set; } = new();
    public List<PackSpiritRoot> SpiritRoots { get; set; } = new();
    public List<PackGradeCap>? GradeCaps { get; set; }
}

/// <summary>
/// 内容包入口——懒加载缓存；从程序集输出目录逐级向上定位 content/（仓库根）。
/// 加载失败抛 <see cref="InvalidOperationException"/>（带定位路径，便于诊断）。
/// </summary>
public static class ContentPack
{
    private static readonly Lazy<PackGoods> GoodsPack = new(() => Load<PackGoods>("goods.yaml"));
    private static readonly Lazy<PackRecipes> RecipesPack = new(() => Load<PackRecipes>("recipes.yaml"));
    private static readonly Lazy<PackEcology> EcologyPack = new(() => Load<PackEcology>("ecology.yaml"));
    private static readonly Lazy<PackManuals> ManualsPack = new(() => Load<PackManuals>("manuals.yaml"));
    private static readonly Lazy<PackRealms> RealmsPack = new(() => Load<PackRealms>("realms.yaml"));

    public static PackGoods Goods => GoodsPack.Value;
    public static PackRecipes Recipes => RecipesPack.Value;
    public static PackEcology Ecology => EcologyPack.Value;
    public static PackManuals Manuals => ManualsPack.Value;
    public static PackRealms Realms => RealmsPack.Value;

    private static readonly Lazy<Dictionary<string, PackManual>> ManualById =
        new(() => Manuals.Manuals.ToDictionary(m => m.Id));
    private static readonly Lazy<Dictionary<string, PackRealm>> RealmById =
        new(() => Realms.Realms.ToDictionary(r => r.Id));

    /// <summary>按机制键取诀名（content/manuals.yaml——id 稳定，name 是皮）。</summary>
    public static PackManual Manual(string id)
        => ManualById.Value.TryGetValue(id, out var m)
            ? m
            : throw new InvalidOperationException($"content/manuals.yaml 缺少 id={id} 的诀");

    /// <summary>按机制键取一境（content/realms.yaml）。</summary>
    public static PackRealm Realm(string id)
        => RealmById.Value.TryGetValue(id, out var r)
            ? r
            : throw new InvalidOperationException($"content/realms.yaml 缺少 id={id} 的境界");

    /// <summary>12 息＝1 岁（年↔息转换——与 CultivationRules.TicksPerYear 同源，一致性由 StageWikiSyncTests 校验）。</summary>
    public const int TicksPerYear = 12;

    /// <summary>按稳定 ID 取货品（不存在＝内容包缺味，直接抛——宁响勿静默）。</summary>
    public static PackGood Good(string id)
        => Goods.Goods.FirstOrDefault(g => g.Id == id)
           ?? throw new InvalidOperationException($"content/goods.yaml 缺少 id={id} 的条目");

    /// <summary>显式规则组成员（id 列表——edible/fish_pond；缺组返回空表）。</summary>
    public static IReadOnlyList<string> Group(string name)
        => Goods.Groups is not null && Goods.Groups.TryGetValue(name, out var members)
            ? members
            : Array.Empty<string>();

    /// <summary>某方基础掌握所需失败次数（丹/器/阵方合查——九拍·单人失败积累；未知方或绘符返回 0＝免检）。
    /// 四艺规模效应折扣后的实际所需见 CraftMasteryRules.RequiredFailsFor。</summary>
    public static int MasteryOf(string product)
        => Recipes.Pills.FirstOrDefault(p => p.Product == product)?.Mastery
           ?? Recipes.Crafts.FirstOrDefault(c => c.Product == product)?.Mastery
           ?? 0;

    /// <summary>按 ID 取具名妖兽物种（无此 id 返回 null——如灵鱼/灵牛捕而不杀，无分解表）。</summary>
    public static PackSpecies? Beast(string id)
        => Ecology.Fauna.FirstOrDefault(f => f.Id == id);

    /// <summary>
    /// 移动端/导出版覆盖目录：宿主先把 content/*.yaml 释放到可读目录（如 Godot 的 user://content），
    /// 再在首次访问内容包前调用本方法指定；null＝按输出目录向上定位（桌面开发默认）。
    /// </summary>
    public static string? OverrideDirectory { get; set; }

    /// <summary>从输出目录逐级向上找 content/goods.yaml（最多 10 级——测试与 SimRunner 的 bin 布局都覆盖）。</summary>
    private static string Locate()
    {
        if (!string.IsNullOrEmpty(OverrideDirectory)
            && File.Exists(Path.Combine(OverrideDirectory, "goods.yaml")))
            return OverrideDirectory;

        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (var i = 0; i < 10 && dir is not null; i++, dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "content", "goods.yaml")))
                return Path.Combine(dir.FullName, "content");
        }
        throw new InvalidOperationException(
            $"找不到内容包：自 {AppContext.BaseDirectory} 向上 10 级无 content/goods.yaml（仓库根须含 content/）");
    }

    private static T Load<T>(string file)
    {
        var text = File.ReadAllText(Path.Combine(Locate(), file));
        var d = new DeserializerBuilder()
            .WithNamingConvention(CamelCaseNamingConvention.Instance)
            .IgnoreUnmatchedProperties()
            .Build();
        return d.Deserialize<T>(text)
               ?? throw new InvalidOperationException($"content/{file} 反序列化为空");
    }
}
