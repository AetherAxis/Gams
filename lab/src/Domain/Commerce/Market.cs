using QiCycle.Domain.Common;

namespace QiCycle.Domain.Commerce;

/// <summary>
/// 坊市（③ 修士·库房——只持有、从不吸收，专职中转站）。
///
/// 两格库房：灵石库存（枚——商队从矿上运来的「钱」）与粮仓（收购的药材灵气，缕）。
/// 皆计入③修士持有（DESIGN.md 2.2：坊市本质是修士）。演化开张：开局无坊市，
/// 村中修士渐多（另有 2 名）集市自然成形，货架空空从零攒起。
/// 自己一两灵气不炼——粮仓只在田荒时放存药回流，库存只在收药时付款。
/// 灵石库存计入市面灵石数（矿凝的第三钳——软目标由此真正起作用）。
/// </summary>
public sealed class Market
{
    /// <summary>开张了吗（演化节点：一区修士渐多，集市成形）。</summary>
    public bool IsOpen { get; private set; }

    /// <summary>灵石库存（枚）——商队运来、收药付出。</summary>
    public int StoneStock { get; private set; }

    /// <summary>粮仓（缕）——收购的药材灵气，田荒时存药回流村民。</summary>
    public Qi Granary { get; private set; }

    /// <summary>开张（聚合根在演化节点召集）。</summary>
    internal void Open() => IsOpen = true;

    /// <summary>商队运石入库存（枚）。</summary>
    internal void ReceiveStones(int count) => StoneStock += count;

    /// <summary>收药付款：库存支付 stones 枚（调用方已验库存足额——不足整笔拒收）。</summary>
    internal void PayStones(int stones) => StoneStock -= stones;

    /// <summary>收药入仓（药材灵气，缕）。</summary>
    internal void ReceiveGranary(Qi amount) => Granary += amount;

    /// <summary>田荒存药回流：放粮至多 cap 缕（实取 = min(cap, 粮仓)），返回实放。</summary>
    internal Qi GiveRelief(long cap)
    {
        var give = Qi.Min(Qi.Of(cap), Granary);
        Granary -= give;
        return give;
    }

    /// <summary>放粮（v18 消费者层级口粮）：机制同存药回流——粮仓出 cap 缕，
    /// 账的故事不同（「你卖的药养活全村」是荒年回流；「商路与保护费养活全镇」是日常放粮）。</summary>
    internal Qi GiveGrain(long cap) => GiveRelief(cap);
}
