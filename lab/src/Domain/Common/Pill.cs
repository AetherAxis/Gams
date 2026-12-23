namespace QiCycle.Domain.Common;

/// <summary>
/// 一粒丹（缕载体＋粒数账——DESIGN 天地法则「灵气守恒」）：
/// 蕴灵在合炼时由三味灵药整笔转入，**加工不增一缕**——丹是包装，附加值在形态不在灵气：
/// 生药吃下只转化一半，丹吃下全额可得（破境的钥匙）。
/// </summary>
public sealed record Pill(string Name, Qi Qi);
