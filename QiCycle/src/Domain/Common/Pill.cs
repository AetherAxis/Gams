namespace QiCycle.Domain.Common;

/// <summary>
/// 一粒丹（缕载体＋粒数账——DESIGN 天地法则「灵气守恒」）：
/// 蕴灵在合炼时由各味灵药整笔转入，**加工不增一缕**——丹是包装，附加值在形态不在灵气：
/// 生药吃下只转化一半，丹吃下全额可得（破境的钥匙）。
/// <paramref name="Grade"/> 品阶（0 凡品 · 1 一阶 · 2 二阶 · 3 门丹）：
/// 境界每高一段，低阶药的吸收效率打对折（2026-12-23 拍板「境界每高一层，
/// 对药物的吸收效率会打折扣」）；药高于人不折——贵是经济的事，天不打折。
/// </summary>
public sealed record Pill(string Name, Qi Qi, int Grade = 0)
{
    /// <summary>坊市上架挂价（灵晶）——成品价含原料平价与匠人工费；0＝未上架/按标准价目计算。
    /// 买家付的就是这个数（坊市只是交易场所，不截留一枚）。</summary>
    public int AskPrice { get; init; }
}
