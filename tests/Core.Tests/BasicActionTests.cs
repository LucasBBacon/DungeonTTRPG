using System.Collections.Immutable;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Content;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Dungeon.Core.Stats;
using Dungeon.Sim.Tools;
using Xunit;

namespace Dungeon.Core.Tests;

// The classes share their names with their namespaces, so name them explicitly inside this namespace.
using Conditions = Dungeon.Core.Conditions.Conditions;
using Effects = Dungeon.Core.Effects.Effects;

/// <summary>
/// M1-14a Task 4 (plan call 5): the action records of <c>content/abilities/abilities.json</c> (ten, and M1-16b-2's
/// <c>act.attack</c>), read from the repository's content; the Dash hook (D-18, RR10 6.3), Dodge, dropping prone
/// (<see cref="CommandError.AlreadyProne"/>) and the <c>attack</c> cost paid as the action.
/// </summary>
public class BasicActionTests
{
    private static readonly UnitId P1 = new(1);
    private static readonly UnitId P2 = new(2);
    private static readonly UnitId E3 = new(3);

    private const string Attack = "act.attack";
    private const string Dash = "act.dash";
    private const string Dodge = "act.dodge";
    private const string DropProne = "act.drop_prone";
    private const string Shove = "act.shove";
    private const string ShoveProne = "act.shove_prone";
    private const string Grapple = "act.grapple";
    private const string Hide = "act.hide";
    private const string Search = "act.search";
    private const string Frighten = "act.frighten";
    private const string Rally = "act.rally";
    private const string OffHand = "act.offhand";

    /// <summary>The plan's fixture for the <c>attack</c> cost: single, range 1, a flat 1 bludgeoning, no roll.</summary>
    private const string Strike = "test.attack_cost_strike";

    /// <summary>A speed modifier of +2.</summary>
    private const string Quick = "test.ba.quick";

    /// <summary>A speed modifier of −5.</summary>
    private const string Slowed = "test.ba.slowed";

    private static readonly ImmutableArray<string> Actions =
        [Attack, Dash, Dodge, DropProne, Frighten, Grapple, Hide, OffHand, Rally, Search, Shove, ShoveProne];

    /// <summary>The repository's content, its effects file replaced by the two speed modifiers (it holds none).</summary>
    private static readonly ContentSet Content = ContentLoader.Load(
        ContentDirectory.Read(Path.Combine(RepoRoot.Find(), "content")).Select(f => f.Name == "effects/effects.json"
            ? new ContentFile(f.Name, "{\"effects\": [" + ContestKit.Def(Quick, "condition", ContestKit.Add("speed", 2)) + ", "
                + ContestKit.Def(Slowed, "condition", ContestKit.Add("speed", -5)) + "]}")
            : f));

    private static readonly RulesContext R = RulesContext.Create(
        Content,
        abilities:
        [
            new AbilityDefinition(
                AbilityFixtures.File, Strike, AbilityKind.AtWill, new AbilityCost(CostKind.Attack), null,
                new TargetSpec(TargetShape.Single, 1, 1, 0, false), null, [new DamagePart(DamageType.Bludgeoning, 0, 0, 1)], [], null),
        ]);

    private static readonly ImmutableArray<string> Held = [.. Actions.Append(Strike).OrderBy(id => id, StringComparer.Ordinal)];

    private static readonly GridMap Open = GridMap.Parse(".........", ".........", ".........", ".........", ".........");

    // P1 (party) at (2,2), P2 (party) at (3,2), E3 (enemy) at (2,3), every unit holding every action; out of combat.
    private static GameState Calm(ulong seed = 7) =>
        GameState.Create(
            Open,
            [
                Fixtures.U(1, 2, 2) with { Abilities = Held },
                Fixtures.U(2, 3, 2) with { Abilities = Held },
                new Unit(E3, new GridPos(2, 3), Faction.Enemy, [], Fixtures.EnemyStats, 12) { Abilities = Held },
            ],
            seed,
            hero: P1);

    // As Calm, in round 1 of a fight in the order P1, P2, E3, P1 holding the turn.
    private static GameState Fight(ulong seed = 7) => AbilityFixtures.InCombat(Calm(seed), 1, 2, 3);

    private static StepResult Apply(GameState s, Command c) => Engine.Apply(s, c, R);

    private static GameState Ok(GameState s, Command c)
    {
        var r = Apply(s, c);
        Assert.True(r.Ok, r.Error.ToString());
        return r.State;
    }

    private static void AssertRefused(GameState s, Command c, CommandError e)
    {
        var r = Apply(s, c);
        Assert.Equal(e, r.Error);
        Assert.Same(s, r.State);
        Assert.Empty(r.Events);
    }

    private static UseAbilityCommand Self(UnitId user, string ability) => new(user, ability, new SelfTarget());

    private static UseAbilityCommand On(UnitId user, string ability, UnitId target) => new(user, ability, new UnitsTarget([target]));

    private static GameState With(GameState s, UnitId unit, string effect) => Effects.Apply(s, effect, unit, new EffectSource(unit));

    private static bool Holds(GameState s, UnitId unit, string condition) =>
        s.Effects.Any(e => e.EffectId == condition && e.Holder == unit);

    private static long Left(GameState s, UnitId unit) => Turns.MovementLeft(R, s, unit);

    private static TurnBudget Budget(GameState s, UnitId unit) => s.FindUnit(unit)!.Budget;

    // --- Dash ---

    [Fact]
    public void Dash_adds_the_current_speed_at_the_Dash_and_a_later_speed_change_does_not_alter_it()
    {
        // RR10 6.3: "Dash adds the current speed at the Dash; a later speed change does not alter it."
        var s = Fight();
        Assert.Equal(6, Left(s, P1));

        s = Ok(s, Self(P1, Dash));
        Assert.Equal(12, Left(s, P1));
        Assert.Equal(6, Budget(s, P1).MovementGranted);
        Assert.Equal(1, Budget(s, P1).ActionsUsed);

        // A +2 speed modifier lands: the grant stays 6, not 8.
        s = With(s, P1, Quick);
        Assert.Equal(14, Left(s, P1));
        Assert.Equal(6, Budget(s, P1).MovementGranted);

        // Move 2, then a modifier takes the speed down to 3: 3 + 6 − 2.
        s = Ok(s, new MoveCommand(P1, Direction.W));
        s = Ok(s, new MoveCommand(P1, Direction.W));
        Assert.Equal(2, Budget(s, P1).MovementUsed);
        s = With(s, P1, Slowed);
        Assert.Equal(3, Effects.Number(R, s, P1, "speed"));
        Assert.Equal(7, Left(s, P1));
    }

    [Fact]
    public void Dash_twice_needs_two_actions()
    {
        // One action a turn in M1: the second Dash is refused at no cost, and the grant stays one speed.
        var s = Ok(Fight(), Self(P1, Dash));
        AssertRefused(s, Self(P1, Dash), CommandError.NoActionLeft);
        Assert.Equal(CommandError.NoActionLeft, AbilityUse.CheckTarget(R, s, P1, Dash, new SelfTarget()));
        Assert.Equal(6, Budget(s, P1).MovementGranted);
        Assert.Equal(12, Left(s, P1));
    }

    [Fact]
    public void Dash_while_Grappled_is_legal_and_moves_nothing()
    {
        // RR10 2.1 item 3: Grappled zeroes the speed, so the Dash grants 0 and spends the action.
        var s = Conditions.Insert(R, Fight(), Conditions.GrappledId, P1, new EffectSource(E3), ConditionInsert.None).Next;
        Assert.Equal(0, Left(s, P1));

        var r = Apply(s, Self(P1, Dash));
        Assert.True(r.Ok, r.Error.ToString());
        Assert.Equal(0, Budget(r.State, P1).MovementGranted);
        Assert.Equal(1, Budget(r.State, P1).ActionsUsed);
        Assert.Equal(0, Left(r.State, P1));
        Assert.Contains(r.Events, e => e is AbilityResolved { User: var u, AbilityId: Dash } && u == P1);

        // The Escape half (the grant counts again once the speed returns) is Task 6's.
    }

    // --- Dodge ---

    [Fact]
    public void Dodge_applies_Dodging_until_the_users_next_turn_start()
    {
        var spec = new AttackSpec(Ability.Strength, false);
        var s = Fight();
        Assert.Equal(RollMode.Normal, Contests.PrepareAttack(R, s, E3, P1, spec).Mode);

        s = Ok(s, Self(P1, Dodge));
        Assert.Equal(1, Budget(s, P1).ActionsUsed);
        var dodging = Assert.Single(s.Effects, e => e.EffectId == Conditions.DodgingId);
        Assert.Equal(P1, dodging.Holder);
        Assert.Equal(P1, dodging.Source.Unit);
        Assert.Equal(RollMode.Disadvantage, Contests.PrepareAttack(R, s, E3, P1, spec).Mode);

        // It lasts through the other turns of the round...
        s = Ok(s, new EndTurnCommand(P1));
        s = Ok(s, new EndTurnCommand(P2));
        Assert.True(Holds(s, P1, Conditions.DodgingId));
        Assert.Equal(RollMode.Disadvantage, Contests.PrepareAttack(R, s, E3, P1, spec).Mode);

        // ...and ends when the user's next turn starts.
        s = Ok(s, new EndTurnCommand(E3));
        Assert.True(s.Combat!.HoldsTurn(P1));
        Assert.False(Holds(s, P1, Conditions.DodgingId));
        Assert.Equal(RollMode.Normal, Contests.PrepareAttack(R, s, E3, P1, spec).Mode);
    }

    // --- Dropping prone ---

    [Fact]
    public void Drop_prone_costs_nothing_and_applies_Prone()
    {
        // CO 18.4: "dropping prone deliberately is free".
        var s = Fight();
        var before = Budget(s, P1);
        var r = Apply(s, Self(P1, DropProne));
        Assert.True(r.Ok, r.Error.ToString());
        Assert.Equal(before, Budget(r.State, P1));
        Assert.Equal(default, Assert.Single(r.Events.OfType<AbilityCostPaid>()).Charged);
        var prone = Assert.Single(r.State.Effects, e => e.EffectId == Conditions.ProneId);
        Assert.Equal(P1, prone.Holder);
        Assert.Equal(P1, prone.Source.Unit);

        // The action is still there to spend.
        Assert.True(Apply(r.State, Self(P1, Dodge)).Ok);
    }

    [Fact]
    public void Drop_prone_while_Prone_is_AlreadyProne()
    {
        var s = Ok(Fight(), Self(P1, DropProne));
        AssertRefused(s, Self(P1, DropProne), CommandError.AlreadyProne);
        Assert.Equal(CommandError.AlreadyProne, AbilityUse.CheckTarget(R, s, P1, DropProne, new SelfTarget()));
        Assert.Equal(CommandError.AlreadyProne, AbilityUse.Preview(R, s, P1, DropProne, new SelfTarget()).Error);

        // A Prone unit may still Shove another unit prone: AlreadyProne is the self use's alone.
        Assert.NotEqual(CommandError.AlreadyProne, AbilityUse.CheckTarget(R, s, P1, ShoveProne, new UnitsTarget([E3])));
    }

    // --- The records ---

    [Fact]
    public void Every_action_record_loads_and_has_a_name_string()
    {
        foreach (var id in Actions)
        {
            var ability = R.FindAbility(id);
            Assert.NotNull(ability);
            Assert.Equal(AbilityKind.AtWill, ability.Kind);
            Assert.True(ability.CombatOnly, id);
            var name = Content.Find<StringEntry>($"ability.{id}.name");
            Assert.NotNull(name);
            Assert.Equal(StringField.Name, name.Field);
            Assert.NotEmpty(name.Text);
        }

        // Plan call 5, the table's shape.
        Assert.Equal(ActionHook.Dash, R.Ability(Dash).Hook);
        Assert.Equal(ActionHook.Rally, R.Ability(Rally).Hook);
        Assert.Equal(CostKind.None, R.Ability(DropProne).Cost.Kind);
        Assert.Equal(CostKind.Bonus, R.Ability(Rally).Cost.Kind);
        foreach (var id in new[] { Shove, ShoveProne, Grapple })
        {
            Assert.Equal(CostKind.Attack, R.Ability(id).Cost.Kind);
            Assert.Equal(new TargetSpec(TargetShape.Single, 1, 1, 0, false), R.Ability(id).Target);
            Assert.Equal(new SkillResolve(Skill.Athletics, Defence.Fortitude, SkillScope.Target, false, true), R.Ability(id).Resolve);
        }

        Assert.Equal(new SkillResolve(Skill.Stealth, Defence.PassivePerception, SkillScope.Hide, false, false), R.Ability(Hide).Resolve);
        Assert.Equal(new SkillResolve(Skill.Perception, Defence.PassiveStealth, SkillScope.Search, false, false), R.Ability(Search).Resolve);
        Assert.Equal(new SkillResolve(Skill.Intimidation, Defence.Will, SkillScope.Target, false, false), R.Ability(Frighten).Resolve);
        Assert.Equal(new TargetSpec(TargetShape.Single, 6, 1, 0, false, TargetWho.Foe), R.Ability(Frighten).Target);
        Assert.Equal(new TargetSpec(TargetShape.Single, 6, 1, 0, false, TargetWho.AllyOrSelf), R.Ability(Rally).Target);
        // The derived attack (M1-16b-2 Task 7): any unit, allies included (owner answer 5), its range the weapon's.
        var attack = R.Ability(Attack);
        Assert.Equal(new TargetSpec(TargetShape.Single, 0, 1, 0, false), attack.Target);
        Assert.Equal(TargetWho.Any, attack.Target!.Who);
        Assert.Equal(CostKind.Attack, attack.Cost.Kind);
        Assert.True(attack.WeaponAttack);
        Assert.Null(attack.Resolve);
        Assert.True(attack.Damage.IsEmpty);
        Assert.True(attack.CombatOnly);
        Assert.Null(attack.DeclaredAbility);

        // The off-hand attack (M1-16c-2 Task 12; W 11.3, lead's call 10): act.attack's shape at the bonus cost.
        var offHand = R.Ability(OffHand);
        Assert.Equal(new TargetSpec(TargetShape.Single, 0, 1, 0, false), offHand.Target);
        Assert.Equal(TargetWho.Any, offHand.Target!.Who);
        Assert.Equal(CostKind.Bonus, offHand.Cost.Kind);
        Assert.True(offHand.WeaponAttack);
        Assert.Null(offHand.Resolve);
        Assert.True(offHand.Damage.IsEmpty);
        Assert.True(offHand.CombatOnly);
        Assert.Null(offHand.DeclaredAbility);

        var push = Assert.Single(R.Ability(Shove).ForcedMovement);
        Assert.Equal(1, push.Squares);
        Assert.False(push.VerbSourced);
    }

    [Fact]
    public void The_contest_actions_and_Rally_resolve_in_combat()
    {
        // Shove, Shove prone, grapple and Frighten resolve through the Task 3 skill contest; nothing reachable throws.
        foreach (var id in new[] { Shove, ShoveProne, Grapple, Frighten })
        {
            var r = Apply(Fight(), On(P1, id, E3));
            Assert.True(r.Ok, $"{id}: {r.Error}");
            Assert.Equal(E3, Assert.Single(r.Events.OfType<SkillContested>()).Against);
        }

        // Hide and Search are built since Task 7: in sight of E3, Hide is SeenByEnemy; with nothing hidden, Search
        // resolves and rolls nothing. Rally is built since Task 8 (R1 is spent): with nothing to cure it is
        // NothingToCure; on a Frightened ally it cures, rolling nothing.
        var s = Fight();
        AssertRefused(s, Self(P1, Hide), CommandError.SeenByEnemy);
        var searched = Apply(s, Self(P1, Search));
        Assert.True(searched.Ok, searched.Error.ToString());
        Assert.Empty(searched.Events.OfType<SkillContested>());
        AssertRefused(s, On(P1, Rally, P1), CommandError.NothingToCure);
        AssertRefused(s, On(P1, Rally, P2), CommandError.NothingToCure);
        var scared = Conditions.Insert(R, s, Conditions.FrightenedId, P2, new EffectSource(E3), ConditionInsert.None).Next;
        var rallied = Apply(scared, On(P1, Rally, P2));
        Assert.True(rallied.Ok, rallied.Error.ToString());
        Assert.Equal(ConditionEndReason.Cured, Assert.Single(rallied.Events.OfType<ConditionEnded>()).Reason);
        Assert.Equal(scared.Rng.Combat.Counter, rallied.State.Rng.Combat.Counter);
    }

    [Fact]
    public void Each_action_out_of_combat_is_refused_NotInCombat_at_no_cost()
    {
        // RR11 2.4 / D-23 and plan call 4: the self actions, Rally and an ally-targeted Shove or grapple open no fight.
        var s = Calm();
        foreach (var id in new[] { Dash, Dodge, DropProne, Hide, Search })
        {
            AssertRefused(s, Self(P1, id), CommandError.NotInCombat);
            Assert.Equal(CommandError.NotInCombat, AbilityUse.CheckTarget(R, s, P1, id, new SelfTarget()));
        }

        AssertRefused(s, On(P1, Rally, P1), CommandError.NotInCombat);
        AssertRefused(s, On(P1, Rally, P2), CommandError.NotInCombat);
        AssertRefused(s, On(P1, Shove, P2), CommandError.NotInCombat);
        AssertRefused(s, On(P1, ShoveProne, P2), CommandError.NotInCombat);
        AssertRefused(s, On(P1, Grapple, P2), CommandError.NotInCombat);

        // A Frighten on an ally fails its who: foe target check first.
        AssertRefused(s, On(P1, Frighten, P2), CommandError.InvalidTarget);
    }

    [Fact]
    public void The_attack_cost_fixture_strike_spends_the_action()
    {
        // AB 7.1: "Replaces one attack of the Attack action"; one attack per Attack action in M1, so paid as the action.
        var s = Fight();
        var r = Apply(s, On(P1, Strike, E3));
        Assert.True(r.Ok, r.Error.ToString());
        Assert.Equal(1, Assert.Single(r.Events.OfType<AbilityCostPaid>()).Charged.ActionsUsed);
        Assert.Equal(1, Budget(r.State, P1).ActionsUsed);

        AssertRefused(r.State, On(P1, Strike, E3), CommandError.NoActionLeft);
        AssertRefused(r.State, Self(P1, Dash), CommandError.NoActionLeft);
    }
}
