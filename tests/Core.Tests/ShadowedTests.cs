using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Xunit;

namespace Dungeon.Core.Tests;

// The classes share their names with their namespaces, so name them explicitly inside this namespace.
using Conditions = Dungeon.Core.Conditions.Conditions;
using Effects = Dungeon.Core.Effects.Effects;

/// <summary>
/// Shadowed (M1-17f-1 Task 4; AR 14.2; lead's call 14): the Duskleather Jerkin's <c>prop.shadowed</c> grants
/// <see cref="Shadowed"/>, a copy of <c>act.hide</c> at bonus cost, paid from the worn armour's <c>fight</c> pool of 1. It is
/// the first armour-source gear grant through the pay path. Hide's refusals key on the resolve's scope, so they apply
/// unchanged; a property survives the verb's switch-off, so an untrained wearer may use it. Repository content. The scene,
/// as <see cref="HideSearchTests"/>: a wall down column 2; P1 a party hero at (0,2) holding <c>act.hide</c> and wearing
/// <see cref="Jerkin"/>; E3 an enemy at (5,2) past the wall, so no enemy sees P1; in a fight on P1's turn.
/// </summary>
public class ShadowedTests
{
    internal const string Shadowed = "ability.item.shadowed";
    private const string ShadowedProperty = "prop.shadowed";
    private const string Jerkin = "item.armour.duskleather_jerkin";
    private const string Hide = "act.hide";

    private static readonly RulesContext R = RulesContext.Create(Catalogue.Content);

    private static readonly UnitId P1 = new(1);
    private static readonly UnitId E3 = new(3);
    private static readonly UnitId E4 = new(4);

    private static readonly GridMap Open = GridMap.Parse(".......", ".......", ".......", ".......", ".......");

    // A wall down column 2: nothing on x 0..1 sees anything on x 3..6.
    private static readonly GridMap Walled = GridMap.Parse("..#....", "..#....", "..#....", "..#....", "..#....");

    private static Unit Party(UnitId id, GridPos at) =>
        new(id, at, Faction.Party, [], Fixtures.Stats, Fixtures.FullHp) { Abilities = [Hide] };

    private static Unit Enemy(UnitId id, GridPos at) =>
        new(id, at, Faction.Enemy, [], Fixtures.EnemyStats, 12) { Abilities = [Hide] };

    // Out of combat: P1 in the jerkin. The seeded jerkin has no spend, so its pool starts full.
    private static GameState Calm(ulong seed = 7, GridMap? map = null)
    {
        var s = GameState.Create(map ?? Walled, [Party(P1, new GridPos(0, 2)), Enemy(E3, new GridPos(5, 2))], seed, hero: P1);
        return ItemFixtures.Seed(R, s, (Jerkin, new ArmourSlot(P1), 1)).State;
    }

    private static GameState Scene(ulong seed = 7, GridMap? map = null) => WeaponFixtures.InFight(Calm(seed, map), P1, E3);

    private static UseAbilityCommand Use => new(P1, Shadowed, new SelfTarget());

    private static int JerkinId(GameState s) => s.Items.Single(i => i.Record == Jerkin).Id;

    private static int? Current(GameState s) => ItemPools.Current(R, s, Inventory.Find(s, JerkinId(s))!, ShadowedProperty);

    private static bool HoldsHidden(GameState s) =>
        s.Effects.Any(e => e.EffectId == Conditions.HiddenId && e.Holder == P1);

    private static GameState Ok(RulesContext rules, GameState s, Command c)
    {
        var r = Engine.Apply(s, c, rules);
        Assert.True(r.Ok, r.Error.ToString());
        return r.State;
    }

    private static GameState Ok(GameState s, Command c) => Ok(R, s, c);

    // Refused at no cost: the same state and no events.
    private static void AssertRefused(GameState s, Command c, CommandError e)
    {
        var digest = StateDigest.Of(s);
        var r = Engine.Apply(s, c, R);
        Assert.Equal(e, r.Error);
        Assert.Same(s, r.State);
        Assert.Empty(r.Events);
        Assert.Equal(digest, StateDigest.Of(r.State));
    }

    // The first seed whose Shadowed on the scene is accepted and whose contest succeeds as `success`.
    private static (ulong Seed, StepResult Result) Seeded(RulesContext rules, bool success)
    {
        for (ulong seed = 1; seed < 2000; seed++)
        {
            var r = Engine.Apply(Scene(seed), Use, rules);
            Assert.True(r.Ok, r.Error.ToString());
            if (r.Events.OfType<SkillContested>().Single().Success == success)
            {
                return (seed, r);
            }
        }

        return (0UL, default!);
    }

    [Fact]
    public void Shadowed_hides_as_a_bonus_action()
    {
        var (seed, r) = Seeded(R, success: true);
        Assert.NotEqual(0UL, seed);

        Assert.True(HoldsHidden(r.State));
        var paid = Assert.Single(r.Events.OfType<AbilityCostPaid>());
        Assert.True(paid.Charged.BonusUsed);
        Assert.Equal(0, paid.Charged.ActionsUsed);
        Assert.Equal(0, r.State.FindUnit(P1)!.Budget.ActionsUsed);
        Assert.Equal(
            new ItemChargeSpent(P1, JerkinId(r.State), ShadowedProperty), Assert.Single(r.Events.OfType<ItemChargeSpent>()));
        Assert.Equal(0, Current(r.State));
    }

    // The bonus is the cost: after a Shadowed that fails its contest, Hide with the action is still allowed.
    [Fact]
    public void Shadowed_and_Hide_in_one_turn()
    {
        var (seed, r) = Seeded(R, success: false);
        Assert.NotEqual(0UL, seed);
        Assert.False(HoldsHidden(r.State));
        Assert.True(r.State.FindUnit(P1)!.Budget.BonusUsed);

        var hid = Engine.Apply(r.State, new UseAbilityCommand(P1, Hide, new SelfTarget()), R);

        Assert.True(hid.Ok, hid.Error.ToString());
        Assert.Equal(1, hid.State.FindUnit(P1)!.Budget.ActionsUsed);
    }

    // Critique grants-raise/F5, spec-exec/F7: the fight pool refills only at a fight's start (Turns.FightReady), so the
    // second fight starts through Turns.BeginCombat, never ItemFixtures.Fight, which refills nothing.
    [Fact]
    public void A_spent_Shadowed_is_refused_NoUsesLeft_until_the_next_fight()
    {
        // On seed 7 the first Shadowed may win or lose its contest; either way it rolls once, pays the bonus and spends
        // the jerkin's one charge, and P1 is hidden exactly when it won.
        var first = Engine.Apply(Scene(), Use, R);
        Assert.True(first.Ok, first.Error.ToString());
        Assert.Equal(HoldsHidden(first.State), Assert.Single(first.Events.OfType<SkillContested>()).Success);
        Assert.Single(first.Events.OfType<ItemChargeSpent>());
        var s = Ok(Ok(first.State, new EndTurnCommand(P1)), new EndTurnCommand(E3));
        Assert.True(s.Combat!.HoldsTurn(P1));
        Assert.False(s.FindUnit(P1)!.Budget.BonusUsed);
        Assert.Equal(0, Current(s));

        AssertRefused(s, Use, CommandError.NoUsesLeft);

        // The fight ends: E3 falls and the fight is won; the pool stays spent.
        var (_, killed) = Harm.Deal(
            R, s, E3, new DamageRoll([new PartRoll(new DamagePart(DamageType.Slashing, 0, 0, 40), [], 40)], false));
        var (_, won) = CombatEnd.EndIfWon(R, killed);
        Assert.Null(won.Combat);
        Assert.Equal(0, Current(won));

        // Harm.Deal removed the fallen E3 from the state. A second fight against a fresh enemy E4 past the wall: its start
        // refills the pool.
        Assert.Null(won.FindUnit(E3));
        won = won with { Units = [.. won.Units, Enemy(E4, new GridPos(5, 2))] };
        var next = Turns.BeginCombat(R, won).Next;
        Assert.NotNull(next.FindUnit(E4));
        Assert.Contains(E4, next.Combat!.Order);
        Assert.Equal(1, Current(next));
        next = Turns.BeginRound1(R, next).Next;
        while (!next.Combat!.HoldsTurn(P1))
        {
            next = Ok(next, new EndTurnCommand(next.Combat.CurrentUnit));
        }

        // Shadowed is usable again: it rolls Hide against E4's passive Perception, hides P1 exactly when it wins, and spends
        // the refilled charge.
        var again = Engine.Apply(next, Use, R);
        Assert.True(again.Ok, again.Error.ToString());
        var contest = Assert.Single(again.Events.OfType<SkillContested>());
        Assert.Equal(SkillScope.Hide, contest.Scope);
        Assert.Equal(Effects.Number(R, next, E4, "passivePerception"), contest.Target);
        Assert.Equal(contest.Success, HoldsHidden(again.State));
        Assert.Equal(
            new ItemChargeSpent(P1, JerkinId(next), ShadowedProperty), Assert.Single(again.Events.OfType<ItemChargeSpent>()));
        Assert.Equal(0, Current(again.State));
    }

    [Fact]
    public void Shadowed_keeps_Hides_refusals()
    {
        AssertRefused(Scene(map: Open), Use, CommandError.SeenByEnemy);

        var hidden = Conditions.Insert(R, Scene(), Conditions.HiddenId, P1, new EffectSource(P1), ConditionInsert.None).Next;
        AssertRefused(hidden, Use, CommandError.AlreadyHidden);
    }

    // Lead's call 14: a property survives the verb's switch-off, so an untrained wearer still hides.
    [Fact]
    public void Shadowed_works_untrained()
    {
        // The control: trained, the jerkin's verb is on; untrained, it is off.
        Assert.NotNull(Armour.VerbOf(R, Scene(), P1));
        var rules = R.WithArmourTraining([new UnitArmourTraining(P1, ArmourTraining.None, false)]);
        Assert.Null(Armour.VerbOf(rules, Scene(), P1));

        var (seed, r) = Seeded(rules, success: true);
        Assert.NotEqual(0UL, seed);

        Assert.True(HoldsHidden(r.State));
        Assert.Single(r.Events.OfType<ItemChargeSpent>());
    }

    [Fact]
    public void Shadowed_out_of_combat_is_refused_NotInCombat() =>
        AssertRefused(Calm(), Use, CommandError.NotInCombat);
}
