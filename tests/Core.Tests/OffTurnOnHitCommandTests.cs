using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Xunit;
using static Dungeon.Core.Tests.Fixtures;

namespace Dungeon.Core.Tests;

// The class shares its name with its namespace, so name it explicitly inside this namespace.
using Damage = Dungeon.Core.Damage.Damage;

/// <summary>
/// M1-16d-2 Task 2 (owner answer 13; lead's calls 16, 17 and 18): <see cref="SetOnHitPolicyCommand"/>, its refusals, its
/// lack of any tick or event, and the policy lasting for the run.
/// </summary>
public class OffTurnOnHitCommandTests
{
    private static readonly UnitId Foe = new(2);
    private static readonly RulesContext Rules = ContestKit.Rules;

    // The hero (1, party) at (1,1) and a foe (2, enemy) at (3,1), out of combat, seed 7.
    private static GameState Out() =>
        GameState.Create(
            GridMap.Parse(".....", ".....", "....."),
            [
                new Unit(Hero, new GridPos(1, 1), Faction.Party, [], Fixtures.Stats, FullHp),
                new Unit(Foe, new GridPos(3, 1), Faction.Enemy, [], EnemyStats, 12),
            ],
            7,
            hero: Hero);

    private static StepResult Ok(GameState s, Command c)
    {
        var r = Engine.Apply(s, c, Rules);
        Assert.Equal(CommandError.None, r.Error);
        return r;
    }

    private static readonly DamageRoll Lethal =
        new([new PartRoll(new DamagePart(DamageType.Slashing, 0, 0, 30), [], 30)], false);

    [Fact]
    public void SetOnHitPolicy_refusals()
    {
        var s = Out();

        AssertRefused(s, new SetOnHitPolicyCommand(new UnitId(9), OnHitPolicy.Never), CommandError.UnknownUnit);
        AssertRefused(s, new SetOnHitPolicyCommand(Foe, OnHitPolicy.Always), CommandError.OnHitPolicyIsPartyOnly);
        AssertRefused(s, new SetOnHitPolicyCommand(Foe, OnHitPolicy.IfKills), CommandError.OnHitPolicyIsPartyOnly);
        Assert.Equal(OnHitPolicy.IfKills, Ok(s, new SetOnHitPolicyCommand(Hero, OnHitPolicy.IfKills)).State.FindUnit(Hero)!.OffTurnOnHit);

        // A foe may be set to never.
        Assert.Equal(OnHitPolicy.Never, Ok(s, new SetOnHitPolicyCommand(Foe, OnHitPolicy.Never)).State.FindUnit(Foe)!.OffTurnOnHit);

        // A pending decision refuses it first.
        var pending = Engine.Apply(ShrineState(), new MoveCommand(Hero, Direction.E)).State;
        Assert.NotNull(pending.Pending);
        AssertRefused(pending, new SetOnHitPolicyCommand(Hero, OnHitPolicy.Always), CommandError.DecisionPending);

        // An undefined policy is a programming error.
        Assert.Throws<ArgumentOutOfRangeException>(() => Engine.Apply(s, new SetOnHitPolicyCommand(Hero, (OnHitPolicy)7), Rules));
        Assert.Throws<ArgumentOutOfRangeException>(() => Engine.Apply(s, new SetOnHitPolicyCommand(new UnitId(9), (OnHitPolicy)7), Rules));
    }

    private static void AssertRefused(GameState s, Command c, CommandError e)
    {
        var r = Engine.Apply(s, c, Rules);
        Assert.Equal(e, r.Error);
        Assert.Empty(r.Events);
        Assert.Same(s, r.State);
    }

    [Fact]
    public void SetOnHitPolicy_takes_no_tick_and_raises_no_event()
    {
        // Out of combat.
        var calm = Out();
        var r = Ok(calm, new SetOnHitPolicyCommand(Hero, OnHitPolicy.Always));
        Assert.Empty(r.Events);
        Assert.Equal(calm.Tick, r.State.Tick);
        Assert.Equal(OnHitPolicy.Always, r.State.FindUnit(Hero)!.OffTurnOnHit);

        // In combat, on the foe's turn.
        var fight = calm with { Combat = new CombatState([Hero, Foe], 1, 2) };
        var inFight = Ok(fight, new SetOnHitPolicyCommand(Hero, OnHitPolicy.Always));
        Assert.Empty(inFight.Events);
        Assert.Equal(fight.Tick, inFight.State.Tick);
        Assert.Equal(fight.Combat, inFight.State.Combat);
        Assert.Equal(OnHitPolicy.Always, inFight.State.FindUnit(Hero)!.OffTurnOnHit);

        // And back to never.
        Assert.Equal(OnHitPolicy.Never, Ok(inFight.State, new SetOnHitPolicyCommand(Hero, OnHitPolicy.Never)).State.FindUnit(Hero)!.OffTurnOnHit);
    }

    [Fact]
    public void The_policy_survives_combat_start_and_end()
    {
        var set = Ok(Out(), new SetOnHitPolicyCommand(Hero, OnHitPolicy.Always)).State;

        var fight = Turns.StartCombat(Rules, set).Next;
        Assert.NotNull(fight.Combat);
        Assert.Equal(OnHitPolicy.Always, fight.FindUnit(Hero)!.OffTurnOnHit);

        var (_, killed) = Harm.Deal(Rules, fight, Foe, Lethal);
        var (_, won) = CombatEnd.EndIfWon(Rules, killed);
        Assert.Null(won.Combat);
        Assert.Equal(OnHitPolicy.Always, won.FindUnit(Hero)!.OffTurnOnHit);
    }
}
