using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Xunit;
using static Dungeon.Core.Tests.DriveKit;
using static Dungeon.Core.Tests.MomentumKit;
using static Dungeon.Core.Tests.TechniqueKit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>What the Practised Hand tests share (M1-21e), on the scenes of <see cref="TechniqueKit"/> and the rules of <see cref="DriveKit"/>.</summary>
internal static class HandKit
{
    public const string Master = "subclass.vanguard.weaponmaster";
    public const string HandPool = "pool.practised_hand";
    public const string Onslaught = "ability.vanguard.onslaught";
    public const string Mace = "item.weapon.mace";
    public const string Pike = "item.weapon.pike";

    /// <summary>
    /// The level-3 Vanguard (unit 1, at (1,1)) with the Weaponmaster's Practised Hand, unless <paramref name="subclass"/> is null, and
    /// <paramref name="talent"/>, holding <paramref name="charges"/> and no other Technique.
    /// </summary>
    public static Unit Weaponmaster(string[] charges, string? talent = null, string? subclass = Master)
    {
        var made = ClassFixtures.Levelled(1, 1, 1, 3, talent, subclass);
        return made with
        {
            Abilities = [.. made.Abilities.Except([Hew, Press, Empower]).Concat(charges).Order(StringComparer.Ordinal)],
        };
    }

    /// <summary>
    /// The Weaponmaster on its turn against the foe at (2,1), with Empower alone and a warhammer (Push, whose line pushes 2) unless the
    /// arguments say otherwise.
    /// </summary>
    public static GameState Ready(
        ulong seed, string weapon = Warhammer, string[]? charges = null, string? talent = null, Unit? foe = null, Unit? third = null) =>
        Scene(seed, Weaponmaster(charges ?? [Empower], talent), weapon, foe, third);

    /// <summary>What the hero has left of Practised Hand's allowance: 1 or 0.</summary>
    public static long HandLeft(GameState s) => Pools.Current(D, s, H, HandPool);

    /// <summary><paramref name="s"/> with the hero's Practised Hand spent.</summary>
    public static GameState HandSpent(GameState s) => Pools.Spend(D, s, H, HandPool, 1).Next;

    /// <summary>
    /// <paramref name="s"/> in round 2, with the hero's Momentum of the turn before against <paramref name="target"/>: one turn end is
    /// left of it, so that a fresh one shows.
    /// </summary>
    public static GameState WithMomentum(GameState s, UnitId target) =>
        Holding(s with { Combat = s.Combat! with { Round = 2 } }, new Momentum(target, 1));

    /// <summary>The hero's three payers: its Techniques, its Momentum, and Practised Hand's allowance.</summary>
    public static (long Techniques, Momentum? Momentum, long Hand) Purse(GameState s) => (Left(s), Held(s), HandLeft(s));

    /// <summary>The first plain hit of the scenes <paramref name="make"/> builds, up to its first question or its end.</summary>
    public static StepResult HitOf(Func<ulong, GameState> make) => Strike(make(SeedWhere(make, Strike, PlainHit)));

    /// <summary>What the first question of <paramref name="r"/> is about and what it offers; null and none when it asks nothing.</summary>
    public static (string? Candidate, string Options) Question(StepResult r) =>
        r.State.Pending is { Kind: DecisionKind.OnHit } pending
            ? (r.State.Resolution!.Candidate, string.Join(',', pending.Options))
            : (null, "");

    /// <summary>The events that say what paid for a charge or came of it: costs, cash-ins, allowances and Momentum.</summary>
    public static GameEvent[] Payments(StepResult r) =>
        [.. r.Events.Where(e => e is AbilityCostPaid { AbilityId: Empower or Hew or Press } or TurnAllowanceSpent or MomentumCashedIn or MomentumGained)];

    /// <summary><paramref name="r"/>, then <paramref name="option"/> of the question it ends on. The events are both commands'.</summary>
    public static StepResult Then(StepResult r, int option)
    {
        var next = Answer(D, r.State, option);
        return new StepResult(next.State, [.. r.Events, .. next.Events], next.Error);
    }
}
