using System.Collections.Immutable;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// The scenes of the Technique tests (M1-20d): the created Vanguard (unit 1, Strength 3, at (1,1)) holding the Techniques a
/// test names and no other, on the shipped content and pools with the fixture effects of <see cref="EffectRecords"/> and the
/// ladder traits <c>t.&lt;flag&gt;</c>, against a tough foe (unit 2, at (2,1), exposed).
/// </summary>
internal static class TechniqueKit
{
    public const string Hew = "ability.vanguard.hew";
    public const string Press = "ability.vanguard.press";
    public const string Empower = "ability.vanguard.empower";
    public const string Pool = "pool.techniques";

    public const string Longsword = "item.weapon.longsword";
    public const string Greataxe = "item.weapon.greataxe";

    public static readonly UnitId H = new(1);
    public static readonly UnitId F = new(2);
    public static readonly UnitId X = new(3);

    /// <summary>A charge of 3 fire damage and nothing else, one Technique.</summary>
    public static readonly AbilityDefinition FireCharge = OnHitFixture with
    {
        Id = "test.onhit.fire", Pool = new PoolUse(Pool, 1), Effects = [], Damage = [new DamagePart(DamageType.Fire, 0, 0, 3)],
    };

    /// <summary><see cref="FireCharge"/> after a part of the weapon's type: 1d4 of it, then the fire.</summary>
    public static readonly AbilityDefinition MixedCharge = FireCharge with
    {
        Id = "test.onhit.mixed", Damage = [new DamagePart(default, 1, 4, 0, FromWeapon: true), new DamagePart(DamageType.Fire, 0, 0, 3)],
    };

    /// <summary>Press's push without the Technique's mark, as gear has it, one Technique.</summary>
    public static readonly AbilityDefinition PushCharge = FireCharge with
    {
        Id = "test.onhit.push", Damage = [], ForcedMovement = [new ForcedPart(ForcedKind.Push, 1, false)],
    };

    /// <summary><see cref="FireCharge"/> that pushes 1 as well.</summary>
    public static readonly AbilityDefinition FirePush = FireCharge with
    {
        Id = "test.onhit.firepush", ForcedMovement = [new ForcedPart(ForcedKind.Push, 1, false)],
    };

    /// <summary>A charge that applies a condition (<see cref="AbilityFixtures.Clumsy"/>) and deals nothing, one Technique.</summary>
    public static readonly AbilityDefinition ClumsyCharge = OnHitFixture with { Id = "test.onhit.clumsy", Pool = new PoolUse(Pool, 1) };

    /// <summary>An effect that takes 50 off its holder's maximum HP.</summary>
    public const string Withered = "test.withered";

    /// <summary><c>act.attack</c> with damage, a push of 3 and a condition of its own, none of which a Cleave has.</summary>
    public static readonly AbilityDefinition Sweep =
        ItemFixtures.Repository().All<AbilityDefinition>().Single(a => a.Id == "act.attack") with
        {
            Id = "test.sweep", Damage = [new DamagePart(DamageType.Fire, 0, 0, 1)],
            ForcedMovement = [new ForcedPart(ForcedKind.Push, 3, false)], Effects = [new AbilityEffect(AbilityFixtures.Clumsy)],
        };

    /// <summary><c>act.attack</c> with a push of 1 of its own that no verb makes.</summary>
    public static readonly AbilityDefinition Shoving =
        ItemFixtures.Repository().All<AbilityDefinition>().Single(a => a.Id == "act.attack") with
        {
            Id = "test.shoving", ForcedMovement = [new ForcedPart(ForcedKind.Push, 1, false)],
        };

    public static readonly RulesContext R = RulesContext.Create(
        ItemFixtures.Repository([.. EffectRecords([ContestKit.Def(Withered, "trait", ContestKit.Add("maxHp", -50)), .. DamageIds.LadderFlags.Select(Trait)])]),
        abilities: [FireCharge, MixedCharge, PushCharge, FirePush, ClumsyCharge, Sweep, Shoving, AbilityFixtures.Opportunity()],
        items: ItemFixtures.All);

    // The trait `t.<flag>`, setting one ladder flag on its holder.
    private static string Trait(string flag) =>
        ContestKit.Def("t." + flag, "trait", $$"""{"target": "unit", "flag": "{{flag}}"}""");

    /// <summary>The created Vanguard holding <paramref name="charges"/> and no other Technique, whatever its class grants.</summary>
    public static Unit Vanguard(params string[] charges)
    {
        var made = ClassFixtures.Created(1, 1, 1);
        return made with
        {
            Abilities = [.. made.Abilities.Except([Hew, Press, Empower]).Concat(charges).Order(StringComparer.Ordinal)],
        };
    }

    /// <summary>
    /// <paramref name="hero"/>, armed with <paramref name="weapon"/> when given, the foe with <paramref name="effects"/>, and
    /// <paramref name="third"/> (unit 3, exposed) when given, in a fight on the hero's turn.
    /// </summary>
    public static GameState Scene(
        ulong seed, Unit hero, string? weapon = Longsword, Unit? foe = null, Unit? third = null, params string[] effects)
    {
        Unit[] units = [hero, foe ?? ToughFoe(2, 2, 1), .. third is null ? Array.Empty<Unit>() : [third]];
        var s = GameState.Create(ClassFixtures.Field, [.. units], seed, hero: H);
        s = weapon is null ? s : Arm(R, s, H, weapon);
        foreach (string effect in effects.Append(AbilityFixtures.Exposed))
        {
            s = Give(s, F, effect);
        }

        s = third is null ? s : Give(s, X, AbilityFixtures.Exposed);
        return InFight(s, [.. units.Select(u => u.Id)]);
    }

    /// <summary>The hero's attack on the foe: with the held weapon, or unarmed when the hand is empty.</summary>
    public static StepResult Attack(GameState s) =>
        Use(R, s, H, F, Weapons.Held(R, s, H, Hand.Main) is null ? AttackMode.Unarmed : null);

    /// <summary>The first state <paramref name="make"/> builds from a seed on which the hero's attack is a plain hit.</summary>
    public static GameState Hitting(Func<ulong, GameState> make, Func<StepResult, bool>? wanted = null) =>
        make(SeedWhere(make, Attack, wanted ?? PlainHit));

    /// <summary>
    /// <paramref name="r"/> with every step-7 question it ends on answered: a candidate in <paramref name="take"/> is taken and
    /// paid for (never free, so the question must offer that), any other declined. The events are the whole use's, the answers' included.
    /// </summary>
    public static StepResult Landed(RulesContext rules, StepResult r, params string[] take)
    {
        Assert.True(r.Ok, r.Error.ToString());
        while (r.State.Pending is { Kind: DecisionKind.OnHit } pending)
        {
            var next = Engine.Apply(
                r.State,
                new AnswerDecisionCommand(
                    pending.Id, pending.Options.IndexOf(take.Contains(r.State.Resolution!.Candidate) ? Resolution.Take : Resolution.Decline)),
                rules);
            Assert.True(next.Ok, next.Error.ToString());
            r = new StepResult(next.State, [.. r.Events, .. next.Events], CommandError.None);
        }

        return r;
    }

    /// <summary>
    /// The charge that the plain hit <paramref name="r"/> asks about first, or null when it asks about none.
    /// </summary>
    public static string? Offered(StepResult r)
    {
        Assert.True(PlainHit(r), "The attack must be a plain hit.");
        return r.State.Pending is { Kind: DecisionKind.OnHit } ? r.State.Resolution!.Candidate : null;
    }

    /// <summary>The one damage roll on <paramref name="target"/> (the foe by default).</summary>
    public static DamageRoll RollOn(StepResult r, UnitId? target = null) =>
        r.Events.OfType<DamageRolled>().Single(d => d.Target == (target ?? F)).Roll;

    public static long Left(GameState s) => Pools.Current(R, s, H, Pool);

    /// <summary>The ids of the abilities paid for in <paramref name="r"/>, the Attack included.</summary>
    public static string[] Paid(StepResult r) => [.. r.Events.OfType<AbilityCostPaid>().Select(p => p.AbilityId)];
}
