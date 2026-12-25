using QiCycle.Domain.Common;
using QiCycle.Domain.Legacy;
using QiCycle.Domain.Rules;

namespace QiCycle.Domain.Events;

/// <summary>妖兽出没：林中现一头新兽（不死之身，无人猎则冻成死期存款）。</summary>
public sealed record BeastSpawned(long Tick, BeastId Beast) : IDomainEvent;

/// <summary>妖兽被猎：整头精气易主予游方修士（妖兽销名，无归还）。</summary>
public sealed record BeastHunted(long Tick, BeastId Beast, string Hunter, Qi Qi) : IDomainEvent;

/// <summary>挥镐得石：矿藏 → 修士持石（封灵整枚易主）。</summary>
public sealed record StonesDug(long Tick, string Digger, int Count) : IDomainEvent;

/// <summary>碎石取灵：修士捏碎灵石引出封灵（枚数账的「炼」——灵石消亡，灵气入体）。</summary>
public sealed record StonesCrushed(long Tick, string Crusher, int Count, Qi Qi) : IDomainEvent;

/// <summary>游方修士转世：修为归还天地、灵根重掷、灵石随身传承（DESIGN.md 2.7 遗产存续）。</summary>
public sealed record WandererReborn(long Tick, Qi ReturnedQi, Qi InheritedStonesQi, SpiritRoot NewRoot) : IDomainEvent;
