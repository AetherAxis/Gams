using QiCycle.Domain.Industry;

namespace QiCycle.Domain.Rules;

/// <summary>玩家技艺三门（DESIGN.md 2.12）：灵农 / 炼丹 / 画符。</summary>
public enum SkillKind
{
    SpiritFarming = 0,
    Alchemy = 1,
    Talisman = 2,
}

/// <summary>
/// v14「技艺与分工」规则（DESIGN.md 2.12）：
/// 技艺熟练度是修士的经验与知识，不入灵气账、不占任何载体；
/// 它只改变劳作/加工的速率与档位——灵农仅提速药圃（仍受品阶上限与环境余额钳制），
/// 炼丹/画符仅提高成品上限、最低投入与坊市售价（加工守恒与灵石枚数守恒均不变）。
/// </summary>
public static class SkillRules
{
    public const int MaxLevel = 3;

    public static readonly string[] Names = { "灵农", "炼丹", "画符" };
    public static readonly string[] RankNames = { "未入门", "入门", "熟练", "宗师" };

    /// <summary>累计经验阈值：0 未入门 / 5000 入门 / 20000 熟练 / 60000 宗师。</summary>
    public static readonly long[] LevelXp = { 0, 5_000, 20_000, 60_000 };

    /// <summary>灵农各级药圃吸灵提速百分比（与种田好手/灵农雇工加成相加）。</summary>
    public static readonly int[] FarmRateBonusPercent = { 0, 25, 50, 75 };

    /// <summary>炼制档位表：行 = 配方（0 回气丹 / 1 聚灵符），列 = 技艺等级 L0–L3。</summary>
    public static readonly long[][] CraftOutputQi =
    {
        new long[] { 400, 600, 800, 1_000 },
        new long[] { 900, 1_200, 1_600, 2_000 },
    };

    public static readonly long[][] CraftMinInputQi =
    {
        new long[] { 500, 700, 900, 1_100 },
        new long[] { 1_000, 1_300, 1_700, 2_200 },
    };

    public static readonly int[][] CraftStonePrice =
    {
        new int[] { 8, 12, 16, 20 },
        new int[] { 18, 24, 32, 40 },
    };

    public static long MaxXp => LevelXp[^1];

    public static int ClampLevel(int level) => Math.Clamp(level, 0, MaxLevel);

    public static int LevelForXp(long xp)
    {
        var level = 0;
        for (var i = 0; i < LevelXp.Length; i++)
        {
            if (xp >= LevelXp[i]) level = i;
        }
        return level;
    }

    /// <summary>下一等级所需累计经验；已满级返回当前上限。</summary>
    public static long NextLevelXp(int level)
        => LevelXp[Math.Min(ClampLevel(level) + 1, MaxLevel)];

    public static int FarmBonusPercent(int farmLevel) => FarmRateBonusPercent[ClampLevel(farmLevel)];

    /// <summary>配方在技艺等级下的档位：成品上限 / 最低投入 / 坊市售价（灵石）。</summary>
    public static CraftTier TierFor(Recipe recipe, int skillLevel)
    {
        var row = recipe.Kind == CraftKind.Alchemy ? 0 : 1;
        var col = ClampLevel(skillLevel);
        return new CraftTier(
            CraftOutputQi[row][col],
            CraftMinInputQi[row][col],
            CraftStonePrice[row][col]);
    }

    /// <summary>把技艺档位套用到配方上：名称/种类/知识/品阶不变，只换产出上限、投入门槛与标价。</summary>
    public static Recipe EffectiveRecipe(Recipe recipe, int skillLevel)
    {
        var tier = TierFor(recipe, skillLevel);
        return recipe with
        {
            OutputQi = tier.OutputQi,
            MinInputQi = tier.MinInputQi,
            StonePrice = tier.StonePrice,
        };
    }
}

/// <summary>某门技艺在某一等级下的加工档位。</summary>
public sealed record CraftTier(long OutputQi, long MinInputQi, int StonePrice);

/// <summary>
/// 某位修士的三门技艺熟练度（知识经验，不入灵气账）。
/// AddXp 返回本次提升的等级数（0 表示未升级）；经验封顶 60000（宗师）。
/// </summary>
public sealed class SkillSet
{
    private readonly long[] _xp = new long[3];

    public long Xp(SkillKind kind) => _xp[(int)kind];

    public int Level(SkillKind kind) => SkillRules.LevelForXp(_xp[(int)kind]);

    public int FarmLevel => Level(SkillKind.SpiritFarming);
    public int AlchemyLevel => Level(SkillKind.Alchemy);
    public int TalismanLevel => Level(SkillKind.Talisman);

    /// <summary>增加技艺经验（负数忽略）；返回升级数。</summary>
    public int AddXp(SkillKind kind, long amount)
    {
        if (amount <= 0) return 0;
        var idx = (int)kind;
        var before = SkillRules.LevelForXp(_xp[idx]);
        _xp[idx] = Math.Min(SkillRules.MaxXp, _xp[idx] + amount);
        var after = SkillRules.LevelForXp(_xp[idx]);
        return after - before;
    }

    public int LevelOfRecipe(int recipeIndex)
        => recipeIndex == 0 ? AlchemyLevel : TalismanLevel;
}
