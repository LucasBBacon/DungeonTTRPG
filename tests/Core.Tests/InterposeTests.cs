using System.Collections.Immutable;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Xunit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// M1-17e Tasks 3-4 (AR 10.3 Interpose, AR 10.4 tier 2; lead's calls 1 to 3, 8; owner answer OQ2): the soldier's role
/// Interpose, <c>react.interpose</c>, an <see cref="ReactionTrigger.AllyAttackRoll"/> reaction (+2 AC to an adjacent
/// ally, <c>ifItChangesOutcome</c>, pool-free). Task 3 covers the record, its settings and its own-walk exclusion; Task 4
/// adds the window. Base scene: the party hero (1) at (0,0), unarmed, and the enemy (2) at (1,0), holding
/// <c>act.attack</c>, on a 6x3 map.
/// </summary>
public class InterposeTests
{
    internal const string Interpose = "react.interpose";

    private static readonly UnitId H = new(1);
    private static readonly UnitId F = new(2);

    private const string NoReactId = "test.interpose.no_reaction";

    private static string AcId(int delta) => $"test.interpose.ac.{delta}";

    private static readonly string[] AcEffects =
        [.. Enumerable.Range(-30, 61).Where(n => n != 0).Select(n => ContestKit.Def(AcId(n), "gear", ContestKit.Add("armourClass", n)))];

    private static readonly string NoReact = ContestKit.Def(NoReactId, "trait", """{"target": "unit", "flag": "noReaction"}""");

    private static readonly RulesContext R = RulesWith(
        [AbilityFixtures.Opportunity()],
        ItemFixtures.Repository([.. EffectRecords([.. AcEffects, NoReact])]));

    private static readonly GridMap Open = GridMap.Parse(
        "......",
        "......",
        "......");

    // H holds Interpose (kept ordinal-sorted); F strikes on F's turn.
    private static GameState Scene(ulong seed)
    {
        var hero = Hero(1, 0, 1);
        hero = hero with { Abilities = [.. hero.Abilities.Append(Interpose).Order(StringComparer.Ordinal)] };
        var s = GameState.Create(Open, [hero, ToughFoe(2, 1, 1) with { Abilities = [Attack] }], seed);
        return InFight(s, F, H);
    }

    [Fact]
    public void The_record_is_the_soldiers_role_Interpose()
    {
        var a = R.Ability(Interpose);
        Assert.Equal(AbilityKind.Reaction, a.Kind);
        Assert.Equal(CostKind.Reaction, a.Cost.Kind);
        Assert.Null(a.Pool);
        Assert.Equal(new ReactionSpec(ReactionTrigger.AllyAttackRoll, 2, ReactionMode.IfItChangesOutcome), a.Reaction);
    }

    // pin: passes once it compiles (Window's trigger filter keeps AllyAttackRoll off the holder's own walk);
    // positive control: Task 4's tier-2 rows, where an adjacent ally's Interpose does fire.
    [Fact]
    public void An_Interposer_never_wards_itself()
    {
        for (ulong seed = 0; seed < 8; seed++)
        {
            var r = Engine.Apply(
                Scene(seed), new UseAbilityCommand(F, Attack, new UnitsTarget([H]), AttackMode.Unarmed), R);
            Assert.True(r.Ok, r.Error.ToString());
            Assert.DoesNotContain(r.Events.OfType<ReactionTaken>(), t => t.AbilityId == Interpose);
            Assert.False(r.State.FindUnit(H)!.Budget.ReactionUsed);
        }
    }

    // Owner answer OQ2: a party ally's "ask me" Interpose is accepted; it is decided as ifItChangesOutcome until M2's prompt.
    [Fact]
    public void A_party_unit_may_set_Interpose_to_ask_me()
    {
        var s = Scene(1);
        var r = Engine.Apply(s, new SetReactionPolicyCommand(H, Interpose, ReactionMode.AskMe), R);
        Assert.True(r.Ok, r.Error.ToString());
        Assert.Equal(ReactionMode.AskMe, Reactions.Mode(R, r.State, H, Interpose));
    }

    [Fact]
    public void Interpose_cannot_be_set_to_whilePoolAtLeastHalf()
    {
        var s = Scene(1);
        var r = Engine.Apply(s, new SetReactionPolicyCommand(H, Interpose, ReactionMode.WhilePoolAtLeastHalf), R);
        Assert.Equal(CommandError.PolicyNeedsPool, r.Error);
    }
}
