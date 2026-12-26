using System.Reflection;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.ClassModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

// The class shares its name with its namespace, so name it explicitly inside this namespace.
using Effects = Dungeon.Core.Effects.Effects;

/// <summary>
/// M1-19b Task 6: the default created Vanguard (<see cref="ClassFixtures.Created"/>) in play, on the shipped content. It
/// holds no item: the hero with its kit is <see cref="ClassFixtures.Started"/>. Unit 1 is the hero, unit 2 a foe on its east
/// side.
/// </summary>
public class CreatedHeroTests
{
    private static readonly UnitId H = new(1);
    private static readonly UnitId F = new(2);
    private static readonly RulesContext R = ClassFixtures.Rules;

    private static GameState Scene(Unit? hero = null, Unit? foe = null) =>
        GameState.Create(
            ClassFixtures.Field, [hero ?? ClassFixtures.Created(1, 1, 1), foe ?? ToughFoe(2, 2, 1)], ClassFixtures.FieldSeed, hero: H);

    private static long Number(GameState s, string id) => Effects.Number(R, s, H, id);

    [Fact]
    public void A_created_Vanguard_has_HP_21_Recovery_8_and_difficulty_13()
    {
        var s = Scene();
        Assert.Equal((21, 21L), (s.FindUnit(H)!.Hp, HitPoints.Max(R, s, H)));
        Assert.Equal((8, 13, 2), (Number(s, "recovery"), Number(s, "abilityDifficulty"), Number(s, "proficiency")));
        Assert.Equal((5, 0, 1), (Number(s, "fortitude"), Number(s, "reflex"), Number(s, "will")));
        Assert.Equal((9, 6), (Number(s, "armourClass"), Number(s, "speed")));
        Assert.Equal(5, WeaponAttack.Plan(R, s, H, R.Ability(Attack), AttackMode.Unarmed, F).Setup.Bonus);
        Assert.Equal((2L, 1L, 1L), (Pools.Current(R, s, H, "pool.techniques"), Pools.Current(R, s, H, "pool.surge"), Pools.Current(R, s, H, "pool.second_wind")));
    }

    [Fact]
    public void A_created_Vanguard_in_chain_mail_has_speed_five()
    {
        var s = ItemFixtures.Seed(R, Scene(), (ItemFixtures.ChainMail, new ArmourSlot(H), 1)).State;
        Assert.Equal((5, 16), (Number(s, "speed"), Number(s, "armourClass")));
        Assert.False(Armour.IsStrained(R, s, H));
        Assert.Equal(CommandError.None, Armour.CanWear(R, Scene(), H, R.FindItem(ItemFixtures.ChainMail)!));
    }

    /// <summary>
    /// AB 15.4: every granted action is usable, or refused by one named reason. In a fight on the hero's turn, the foe adjacent, no
    /// item held; the target-free check, then the command. Every accepted action ends in <see cref="AbilityResolved"/>.
    /// </summary>
    [Theory]
    [InlineData("ability.vanguard.empower", CommandError.OnHitOnly, CommandError.OnHitOnly)]
    [InlineData("ability.vanguard.hew", CommandError.OnHitOnly, CommandError.OnHitOnly)]
    [InlineData("ability.vanguard.onslaught", CommandError.None, CommandError.None)]
    [InlineData("ability.vanguard.patch_up", CommandError.FullHealth, CommandError.FullHealth)]
    [InlineData("ability.vanguard.press", CommandError.OnHitOnly, CommandError.OnHitOnly)]
    [InlineData("act.attack", CommandError.None, CommandError.NoWeapon)]
    [InlineData("act.dash", CommandError.None, CommandError.None)]
    [InlineData("act.disengage", CommandError.None, CommandError.None)]
    [InlineData("act.dodge", CommandError.None, CommandError.None, "cond.dodging")]
    [InlineData("act.drop_prone", CommandError.None, CommandError.None, "cond.prone")]
    [InlineData("act.frighten", CommandError.None, CommandError.None, "cond.frightened")]
    [InlineData("act.grapple", CommandError.None, CommandError.None, "cond.grappled")]
    [InlineData("act.hide", CommandError.None, CommandError.SeenByEnemy)]
    [InlineData("act.offhand", CommandError.NoWeapon, CommandError.NoWeapon)]
    [InlineData("act.rally", CommandError.None, CommandError.NothingToCure)]
    [InlineData("act.search", CommandError.None, CommandError.None)]
    [InlineData("act.shove", CommandError.None, CommandError.None)]
    [InlineData("act.shove_prone", CommandError.None, CommandError.None, "cond.prone")]
    [InlineData("react.opportunity", CommandError.ReactionOnly, CommandError.ReactionOnly)]
    public void Every_granted_action_is_usable_or_greyed_by_name(string id, CommandError usable, CommandError applied, string? condition = null)
    {
        var s = InFight(Scene(), H, F);
        Assert.Contains(id, s.FindUnit(H)!.Abilities);
        Assert.Equal(usable, AbilityUse.CheckUsable(R, s, H, id));

        var target = TargetOf(id);
        Assert.Equal(applied, AbilityUse.CheckTarget(R, s, H, id, target));
        var r = Engine.Apply(s, new UseAbilityCommand(H, id, target), R);
        Assert.Equal(applied, r.Error);
        if (applied != CommandError.None)
        {
            Assert.Empty(r.Events);
            return;
        }

        Assert.Equal(new AbilityUsed(H, id), r.Events[0]);
        Assert.Equal(new AbilityResolved(H, id), r.Events[^1]);
        Assert.Equal(condition, r.Events.OfType<ConditionApplied>().FirstOrDefault()?.ConditionId);
        Assert.Equal(id == "act.shove" ? new GridPos(3, 1) : new GridPos(2, 1), r.State.FindUnit(F)!.Pos);
        var budget = r.State.FindUnit(H)!.Budget;
        Assert.Equal(
            (id == "act.dash" ? 6 : 0, id == "act.disengage", id is "act.drop_prone" or "ability.vanguard.onslaught" ? 0 : 1,
                id == "ability.vanguard.onslaught" ? 1 : 0),
            (budget.MovementGranted, budget.Disengaged, budget.ActionsUsed, budget.ExtraActions));
    }

    /// <summary>The two theories have a row for each granted ability, in the class's order.</summary>
    [Theory]
    [InlineData(nameof(Every_granted_action_is_usable_or_greyed_by_name))]
    [InlineData(nameof(Every_granted_action_out_of_combat))]
    public void Every_granted_action_has_its_row(string theory) =>
        Assert.Equal(
            Scene().FindUnit(H)!.Abilities.ToArray(),
            typeof(CreatedHeroTests).GetMethod(theory)!.GetCustomAttributesData()
                .Where(a => a.AttributeType == typeof(InlineDataAttribute))
                .Select(a => (string)((IReadOnlyCollection<CustomAttributeTypedArgument>)a.ConstructorArguments[0].Value!).First().Value!));

    /// <summary>Out of combat: what needs a fight says so, and what targets the foe starts one.</summary>
    [Theory]
    [InlineData("ability.vanguard.empower", CommandError.OnHitOnly)]
    [InlineData("ability.vanguard.hew", CommandError.OnHitOnly)]
    [InlineData("ability.vanguard.onslaught", CommandError.NotInCombat)]
    [InlineData("ability.vanguard.patch_up", CommandError.FullHealth)]
    [InlineData("ability.vanguard.press", CommandError.OnHitOnly)]
    [InlineData("act.attack", CommandError.NoWeapon)]
    [InlineData("act.dash", CommandError.NotInCombat)]
    [InlineData("act.disengage", CommandError.NotInCombat)]
    [InlineData("act.dodge", CommandError.NotInCombat)]
    [InlineData("act.drop_prone", CommandError.NotInCombat)]
    [InlineData("act.frighten", CommandError.None)]
    [InlineData("act.grapple", CommandError.None)]
    [InlineData("act.hide", CommandError.NotInCombat)]
    [InlineData("act.offhand", CommandError.NoWeapon)]
    [InlineData("act.rally", CommandError.NotInCombat)]
    [InlineData("act.search", CommandError.NotInCombat)]
    [InlineData("act.shove", CommandError.None)]
    [InlineData("act.shove_prone", CommandError.None)]
    [InlineData("react.opportunity", CommandError.ReactionOnly)]
    public void Every_granted_action_out_of_combat(string id, CommandError applied)
    {
        var r = Engine.Apply(Scene(), new UseAbilityCommand(H, id, TargetOf(id)), R);
        Assert.Equal(applied, r.Error);
        Assert.Equal(applied == CommandError.None, r.Events.OfType<CombatStarted>().Any());
    }

    /// <summary>With nothing in hand the Attack action is the unarmed strike, by its own input.</summary>
    [Fact]
    public void A_bare_created_Vanguard_attacks_unarmed()
    {
        var r = Use(R, InFight(Scene(), H, F), H, F, AttackMode.Unarmed);
        Assert.Equal(CommandError.None, r.Error);
        Assert.Equal(5, Rolled(r).Total - Rolled(r).Roll.First);
    }

    [Fact]
    public void A_foe_leaving_a_created_Vanguards_reach_draws_an_opportunity_attack()
    {
        var r = Step(R, InFight(Scene(), F, H), F, Direction.E);
        Assert.Equal(new OpportunityAttacked(H, F, "react.opportunity"), Assert.Single(r.Events.OfType<OpportunityAttacked>()));
        Assert.Equal(H, r.Events.OfType<AttackRolled>().Single().Attacker);

        // It hits, so Bar the Way stops the foe on its square (M1-20c; BarTheWayTests).
        Assert.True(Rolled(r).Hit);
        Assert.Equal(new GridPos(2, 1), r.State.FindUnit(F)!.Pos);
    }

    [Fact]
    public void A_foe_that_Disengaged_draws_none()
    {
        var s = InFight(Scene(foe: ToughFoe(2, 2, 1) with { Abilities = ["act.disengage"] }), F, H);
        var away = Engine.Apply(s, new UseAbilityCommand(F, "act.disengage", new SelfTarget()), R);
        Assert.Equal(CommandError.None, away.Error);
        Assert.Empty(Step(R, away.State, F, Direction.E).Events.OfType<OpportunityAttacked>());
    }

    /// <summary>The hero's own Disengage: a foe that holds the opportunity attack makes one without it and none with it.</summary>
    [Fact]
    public void A_created_Vanguard_that_Disengaged_leaves_a_foe_unhurt()
    {
        var s = InFight(Scene(foe: ToughFoe(2, 2, 1) with { Abilities = ["react.opportunity"] }), H, F);
        Assert.Single(Step(R, s, H, Direction.W).Events.OfType<OpportunityAttacked>());

        var away = Engine.Apply(s, new UseAbilityCommand(H, "act.disengage", new SelfTarget()), R);
        Assert.Equal(CommandError.None, away.Error);
        Assert.Empty(Step(R, away.State, H, Direction.W).Events.OfType<OpportunityAttacked>());
    }

    [Fact]
    public void A_created_Vanguards_opportunity_policy_is_always_and_can_be_changed()
    {
        const string Id = "react.opportunity";
        var s = InFight(Scene(), F, H);
        Assert.Equal(ReactionMode.Always, Reactions.Mode(R, s, H, Id));

        StepResult Set(ReactionMode mode) => Engine.Apply(s, new SetReactionPolicyCommand(H, Id, mode), R);
        Assert.Equal(CommandError.PolicyNeedsRoll, Set(ReactionMode.IfItChangesOutcome).Error);
        Assert.Equal(CommandError.PolicyNeedsPool, Set(ReactionMode.WhilePoolAtLeastHalf).Error);
        Assert.Empty(Step(R, Set(ReactionMode.Never).State, F, Direction.E).Events.OfType<OpportunityAttacked>());

        var asked = Step(R, Set(ReactionMode.AskMe).State, F, Direction.E);
        Assert.NotNull(asked.State.Pending);
        Assert.Empty(asked.Events.OfType<OpportunityAttacked>());
    }

    /// <summary>
    /// The stance does nothing until the hero's opportunity attack hits (M1-20c): the script, in which it misses, gives the
    /// same events with the stance and without it.
    /// </summary>
    [Fact]
    public void A_hero_with_and_without_its_stance_plays_the_same_until_its_opportunity_attack_hits()
    {
        var hero = ClassFixtures.Created(1, 1, 1);
        var with = HeroReplayTests.Play(HeroReplayTests.Start(hero));
        var without = HeroReplayTests.Play(HeroReplayTests.Start(hero with { Class = new UnitClass(ClassFixtures.VanguardId) }));

        Assert.Equal([true, false], with.Events.OfType<AttackRolled>().Select(a => a.Result.Hit));
        Assert.Equal(HeroReplayTests.Canon(with.Events), HeroReplayTests.Canon(without.Events));
        Assert.NotEqual(StateDigest.Of(with.Final), StateDigest.Of(without.Final));
        var stanced = with.Final.FindUnit(H)!;
        Assert.Equal(
            Snapshot.Save(with.Final),
            Snapshot.Save(without.Final with { Units = without.Final.Units.Replace(without.Final.FindUnit(H)!, stanced) }));

        // A hit: the same events up to the stop, then the stop in place of the foe's step.
        StepResult Leave(Unit unit) => Step(R, InFight(Scene(unit), F, H), F, Direction.E);
        var stopped = HeroReplayTests.Canon(Leave(hero).Events);
        var left = HeroReplayTests.Canon(Leave(hero with { Class = new UnitClass(ClassFixtures.VanguardId) }).Events);
        Assert.Equal(left[..^1], stopped[..^1]);
        Assert.StartsWith("UnitMoved ", left[^1], StringComparison.Ordinal);
        Assert.StartsWith("MovementStopped ", stopped[^1], StringComparison.Ordinal);
    }

    /// <summary>Only creation grants: a unit without a class holds what its maker gave it and nothing else.</summary>
    [Fact]
    public void A_classless_unit_holds_only_what_it_was_given()
    {
        var s = InFight(Scene(hero: Fixtures.U(1, 1, 1)), H, F);
        Assert.Empty(s.FindUnit(H)!.Abilities);
        Assert.Equal(CommandError.UnknownAbility, Engine.Apply(s, new UseAbilityCommand(H, "act.dash", new SelfTarget()), R).Error);
        Assert.Empty(Step(R, InFight(Scene(hero: Fixtures.U(1, 1, 1)), F, H), F, Direction.E).Events.OfType<OpportunityAttacked>());

        // Grants are stored at creation, never derived: a unit with the class and no stored abilities holds none.
        var bare = Scene(hero: ClassFixtures.Vanguard(1, 1, 1));
        Assert.Equal(CommandError.UnknownAbility, Engine.Apply(InFight(bare, H, F), new UseAbilityCommand(H, "act.dash", new SelfTarget()), R).Error);
        Assert.Empty(Step(R, InFight(bare, F, H), F, Direction.E).Events.OfType<OpportunityAttacked>());
    }

    // The action's own shape: the hero itself, or the foe; Rally names the hero, the only ally.
    private static AbilityTarget TargetOf(string id) =>
        R.Ability(id).Target?.Shape == TargetShape.Self ? new SelfTarget() : new UnitsTarget([id == "act.rally" ? H : F]);
}
