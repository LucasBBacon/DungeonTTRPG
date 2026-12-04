using System.Collections.Immutable;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Content;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.AbilityFixtures;

namespace Dungeon.Core.Tests;

// The classes share their names with their namespaces, so name them explicitly inside this namespace.
using Conditions = Dungeon.Core.Conditions.Conditions;
using Effects = Dungeon.Core.Effects.Effects;

/// <summary>
/// M1-14a Task 3 (plan calls 3 and 4): the skill contest on the shared pipeline (<see cref="Resolution.SkillSetup"/>, the
/// d20 drawn with no reaction window, <see cref="SkillContested"/>), its harm, its preview odds, the size rule and the
/// trained-only gate, and the out-of-combat guard on every contest draw (<see cref="CombatDraw"/>).
/// </summary>
public class SkillContestTests
{
    private static readonly UnitId P1 = new(1);
    private static readonly UnitId P2 = new(2);
    private static readonly UnitId E3 = new(3);

    /// <summary>A shove: single, range 1, the attack cost, Athletics against 10 + Fortitude, the size rule; a flat 1 and <see cref="Pinned"/>.</summary>
    private const string Shove = "test.sc.shove";

    /// <summary>A menace: single, range 6, Intimidation against 10 + Will, trained only; <see cref="Pinned"/>.</summary>
    private const string Menace = "test.sc.menace";

    /// <summary>As <see cref="Shove"/>, trained only as well (Athletics), for the order of the two refusals.</summary>
    private const string Heave = "test.sc.heave";

    /// <summary>A harmful minor condition, <c>turns:3</c>, with no modifiers: what a won contest lands.</summary>
    private const string Pinned = "test.sc.pinned";

    /// <summary>Fortitude +50: every Athletics contest against it fails.</summary>
    private const string Stout = "test.sc.stout";

    /// <summary>Fortitude −50: every Athletics contest against it succeeds.</summary>
    private const string Frail = "test.sc.frail";

    private static readonly TargetSpec Reach = new(TargetShape.Single, 1, 1, 0, false);

    private static readonly RulesContext R = DenialFixtures.Create(
        [ContestKit.Def(Stout, "condition", ContestKit.Add("fortitude", 50)), ContestKit.Def(Frail, "condition", ContestKit.Add("fortitude", -50))],
        [
            $$"""{"id": "{{Conditions.HiddenId}}", "polarity": "beneficial"}""",
            $$"""{"id": "{{Pinned}}", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 3}]}""",
        ],
        Reaction(AskWard, ReactionTrigger.AttackRoll, null),
        new AbilityDefinition(
            AbilityFixtures.File, Shove, AbilityKind.AtWill, new AbilityCost(CostKind.Attack), null, Reach,
            new SkillResolve(Skill.Athletics, Defence.Fortitude, SkillScope.Target, false, true),
            [new DamagePart(DamageType.Bludgeoning, 0, 0, 1)], [new AbilityEffect(Pinned)], null),
        new AbilityDefinition(
            AbilityFixtures.File, Heave, AbilityKind.AtWill, new AbilityCost(CostKind.Attack), null, Reach,
            new SkillResolve(Skill.Athletics, Defence.Fortitude, SkillScope.Target, true, true),
            [], [new AbilityEffect(Pinned)], null),
        new AbilityDefinition(
            AbilityFixtures.File, Menace, AbilityKind.AtWill, new AbilityCost(CostKind.Action), null,
            new TargetSpec(TargetShape.Single, 6, 1, 0, false, TargetWho.Foe),
            new SkillResolve(Skill.Intimidation, Defence.Will, SkillScope.Target, true, false),
            [], [new AbilityEffect(Pinned)], null));

    private static readonly ImmutableArray<string> Held =
        [.. AllIds.Concat([AskWard, SaveWard, Shove, Heave, Menace]).OrderBy(id => id, StringComparer.Ordinal)];

    private static readonly GridMap Open = GridMap.Parse(".........", ".........", ".........", ".........", ".........");

    // P1 (party) at (2,2), P2 (party) at (3,2), E3 (enemy) at (2,3); round 1 of a fight, `first` holding the turn.
    private static GameState Fight(ulong seed = 7, int first = 1)
    {
        var s = GameState.Create(
            Open,
            [
                Party(1, 2, 2) with { Abilities = Held },
                Party(2, 3, 2) with { Abilities = Held },
                AbilityFixtures.Foe(3, 2, 3) with { Abilities = Held },
            ],
            seed,
            hero: P1);
        var order = ImmutableArray.Create(P1, P2, E3);
        return s with { Combat = new CombatState(order, order.IndexOf(new UnitId(first)), 1) };
    }

    private static GameState Edit(GameState s, UnitId id, Func<Unit, Unit> change)
    {
        var unit = s.FindUnit(id)!;
        return s with { Units = s.Units.SetItem(s.Units.IndexOf(unit), change(unit)) };
    }

    private static GameState On(GameState s, UnitId unit, string effect) =>
        Effects.Apply(s, effect, unit, new EffectSource(unit));

    private static GameState Hide(GameState s, UnitId unit) =>
        Conditions.Insert(R, s, Conditions.HiddenId, unit, new EffectSource(unit), ConditionInsert.None).Next;

    private static bool IsHidden(GameState s, UnitId unit) => s.Effects.Any(e => e.EffectId == Conditions.HiddenId && e.Holder == unit);

    private static int Peek(GameState s) => Dice.D20(s.Rng.Combat, RollMode.Normal).Roll.Kept;

    // The first seed whose next combat d20 satisfies the predicate.
    private static ulong SeedWhere(Func<ulong, GameState> make, Func<int, bool> wanted)
    {
        for (ulong seed = 1; seed < 2000; seed++)
        {
            if (wanted(Peek(make(seed))))
            {
                return seed;
            }
        }

        throw new InvalidOperationException("No seed gives the wanted roll.");
    }

    private static StepResult Apply(GameState s, Command c) => Engine.Apply(s, c, R);

    private static StepResult Ok(GameState s, Command c)
    {
        var r = Apply(s, c);
        Assert.True(r.Ok, r.Error.ToString());
        return r;
    }

    private static void AssertRefused(GameState s, Command c, CommandError e)
    {
        var r = Apply(s, c);
        Assert.Equal(e, r.Error);
        Assert.Same(s, r.State);
        Assert.Empty(r.Events);
    }

    private static UseAbilityCommand Use(UnitId user, string ability, params UnitId[] targets) => new(user, ability, new UnitsTarget([.. targets]));

    [Fact]
    public void A_skill_contest_success_lands_its_effects_and_a_failure_lands_nothing()
    {
        // The hero's Athletics is 0 (untrained, Strength 0); the foe's Fortitude is 2 (trained, level 1): the target is 12.
        var seed = SeedWhere(x => Fight(x), k => k == 12);
        var s = Fight(seed);
        Assert.Equal(0, Effects.Number(R, s, P1, StatIds.Number(Skill.Athletics)));
        Assert.Equal(2, Effects.Number(R, s, E3, StatIds.Number(Save.Fortitude)));

        var won = Ok(s, Use(P1, Shove, E3));
        var contest = Assert.Single(won.Events.OfType<SkillContested>());
        Assert.Equal(new SkillContested(P1, E3, SkillScope.Target, Skill.Athletics, Defence.Fortitude, 12, 12, 12, RollMode.Normal, true), contest);
        Assert.Equal(s.Rng.Combat.Counter + 1, won.State.Rng.Combat.Counter);
        // Landed, as a hit: the damage, then the effect, after the contest; no attack roll or save.
        int at = won.Events.IndexOf(contest);
        Assert.IsType<DamageRolled>(won.Events[at + 1]);
        Assert.Contains(won.Events.Skip(at), e => e is ConditionApplied { ConditionId: Pinned } c && c.Holder == E3);
        Assert.DoesNotContain(won.Events, e => e is AttackRolled or SaveRolled);
        Assert.Equal(1, won.State.FindUnit(P1)!.Budget.ActionsUsed);

        // The same face against Fortitude 52: a failure, and nothing lands.
        var lost = Ok(On(s, E3, Stout), Use(P1, Shove, E3));
        Assert.Equal(
            new SkillContested(P1, E3, SkillScope.Target, Skill.Athletics, Defence.Fortitude, 12, 12, 62, RollMode.Normal, false),
            Assert.Single(lost.Events.OfType<SkillContested>()));
        Assert.DoesNotContain(lost.Events, e => e is DamageRolled or DamageDealt or ConditionApplied or ConditionResisted);
        Assert.Equal(12, lost.State.FindUnit(E3)!.Hp);
        Assert.IsType<AbilityResolved>(lost.Events[^1]);
    }

    [Fact]
    public void A_skill_contest_opens_no_reaction_window()
    {
        // P2 holds an attack-roll ward set to "ask me" and an own-save ward on its automatic default (always).
        var s = Edit(Fight(first: 3), P2, u => u with { Reactions = [new ReactionSetting(AskWard, ReactionMode.AskMe)] });

        // The foe's shove on P2: no window, so no question, no reaction and no frame.
        var r = Ok(s, Use(E3, Shove, P2));
        Assert.Single(r.Events.OfType<SkillContested>());
        Assert.DoesNotContain(r.Events, e => e is DecisionRequested or ReactionTaken);
        Assert.Null(r.State.Pending);
        Assert.Null(r.State.Resolution);
        Assert.IsType<AbilityResolved>(r.Events[^1]);
        Assert.Equal(s.Rng.Combat.Counter + 1, r.State.Rng.Combat.Counter);

        // The control: the foe's strike on P2 does ask.
        var asked = Ok(s, Use(E3, Strike, P2));
        Assert.IsType<DecisionRequested>(asked.Events[^1]);
        Assert.NotNull(asked.State.Resolution);
    }

    [Fact]
    public void A_Hidden_users_failed_contest_on_a_foe_ends_its_Hidden()
    {
        var s = Hide(On(Fight(), E3, Stout), P1);
        var r = Ok(s, Use(P1, Shove, E3));
        Assert.False(Assert.Single(r.Events.OfType<SkillContested>()).Success);

        int resolved = r.Events.IndexOf(r.Events.OfType<AbilityResolved>().Single());
        var ended = Assert.IsType<ConditionEnded>(r.Events[resolved + 1]);
        Assert.Equal((Conditions.HiddenId, P1, ConditionEndReason.Ended), (ended.ConditionId, ended.Holder, ended.Reason));
        Assert.False(IsHidden(r.State, P1));

        // Harm is read from the contest itself, success or failure, against another faction only.
        var before = Fight();
        Assert.True(Resolution.IsHarmful(R, before, P1, [new SkillContested(P1, E3, SkillScope.Target, Skill.Athletics, Defence.Fortitude, 1, 1, 30, RollMode.Normal, false)]));
        Assert.True(Resolution.IsHarmful(R, before, P1, [new SkillContested(P1, E3, SkillScope.Target, Skill.Athletics, Defence.Fortitude, 20, 20, 3, RollMode.Normal, true)]));
        Assert.False(Resolution.IsHarmful(R, before, P1, [new SkillContested(P1, P2, SkillScope.Target, Skill.Athletics, Defence.Fortitude, 1, 1, 30, RollMode.Normal, false)]));
        // Another user's contest, and the Hide and Search scopes, are never the user's harm.
        Assert.False(Resolution.IsHarmful(R, before, P1, [new SkillContested(P2, E3, SkillScope.Target, Skill.Athletics, Defence.Fortitude, 1, 1, 30, RollMode.Normal, false)]));
        Assert.False(Resolution.IsHarmful(R, before, P1, [new SkillContested(P1, null, SkillScope.Hide, Skill.Stealth, Defence.PassivePerception, 1, 1, 30, RollMode.Normal, false)]));
        Assert.False(Resolution.IsHarmful(R, before, P1, [new SkillContested(P1, E3, SkillScope.Search, Skill.Perception, Defence.PassiveStealth, 1, 1, 30, RollMode.Normal, false)]));
    }

    [Fact]
    public void A_failed_contest_on_an_ally_does_not()
    {
        var s = Hide(On(Fight(), P2, Stout), P1);
        var r = Ok(s, Use(P1, Shove, P2));
        Assert.False(Assert.Single(r.Events.OfType<SkillContested>()).Success);
        Assert.DoesNotContain(r.Events, e => e is ConditionEnded);
        Assert.True(IsHidden(r.State, P1));
    }

    [Fact]
    public void The_preview_chance_is_the_success_chance()
    {
        // Strength 3 gives Athletics +3; the foe's Constitution 1 and trained Fortitude give 3, so 10 + 3 = 13.
        var s = Edit(Fight(), P1, u => u with { Stats = u.Stats with { Abilities = u.Stats.Abilities.With(Ability.Strength, 3) } });
        s = Edit(s, E3, u => u with { Stats = u.Stats with { Abilities = u.Stats.Abilities.With(Ability.Constitution, 1) } });

        var preview = AbilityUse.Preview(R, s, P1, Shove, new UnitsTarget([E3]));
        Assert.Equal(CommandError.None, preview.Error);
        var target = Assert.Single(preview.Targets);
        Assert.Equal(ContestKind.Skill, target.Kind);
        Assert.Equal(new ContestSetup(3, 13, RollMode.Normal), target.Setup);
        // Faces 10 to 20 meet 13: 11 of 20. The flat 1 lands on those faces alone.
        Assert.Equal(Rational.Of(11, 20), target.Chance);
        Assert.Equal(Rational.Of(11, 20), target.ExpectedDamage);
        Assert.Equal(Resolution.SkillSetup(R, s, P1, E3, (SkillResolve)R.Ability(Shove).Resolve!, R.Ability(Shove)), target.Setup);

        // The resolve builds the same setup.
        var contest = Assert.Single(Ok(s, Use(P1, Shove, E3)).Events.OfType<SkillContested>());
        Assert.Equal((3L, 13L, RollMode.Normal), (contest.Total - contest.Natural, contest.Target, contest.Mode));
    }

    [Fact]
    public void Size_rule()
    {
        var s = Fight();
        GameState Sized(UnitSize user, UnitSize target) =>
            Edit(Edit(s, P1, u => u with { Size = user }), E3, u => u with { Size = target });
        CommandError Check(GameState x, string ability = Shove) => AbilityUse.CheckTarget(R, x, P1, ability, new UnitsTarget([E3]));

        Assert.Equal(CommandError.None, Check(Sized(UnitSize.Medium, UnitSize.Large)));
        Assert.Equal(CommandError.TargetTooLarge, Check(Sized(UnitSize.Medium, UnitSize.Huge)));
        Assert.Equal(CommandError.TargetTooLarge, Check(Sized(UnitSize.Small, UnitSize.Large)));
        Assert.Equal(CommandError.None, Check(Sized(UnitSize.Huge, UnitSize.Gargantuan)));
        // Smaller targets are always allowed.
        Assert.Equal(CommandError.None, Check(Sized(UnitSize.Medium, UnitSize.Tiny)));

        // Refused at no cost, and the preview says the same; a contest without the size rule ignores sizes.
        var huge = Sized(UnitSize.Medium, UnitSize.Huge);
        AssertRefused(huge, Use(P1, Shove, E3), CommandError.TargetTooLarge);
        Assert.Equal(CommandError.TargetTooLarge, AbilityUse.Preview(R, huge, P1, Shove, new UnitsTarget([E3])).Error);
        var trained = Edit(huge, P1, u => u with { Stats = u.Stats with { TrainedSkills = [Skill.Intimidation] } });
        Assert.Equal(CommandError.None, Check(trained, Menace));

        // The target checks come first.
        var far = Edit(Sized(UnitSize.Tiny, UnitSize.Gargantuan), E3, u => u with { Pos = new GridPos(6, 4) });
        Assert.Equal(CommandError.OutOfRange, Check(far));
    }

    [Fact]
    public void Trained_only()
    {
        var s = Fight();
        Assert.False(s.FindUnit(P1)!.Stats.IsTrained(Skill.Intimidation));
        AssertRefused(s, Use(P1, Menace, E3), CommandError.Untrained);
        Assert.Equal(CommandError.Untrained, AbilityUse.Preview(R, s, P1, Menace, new UnitsTarget([E3])).Error);

        var trained = Edit(s, P1, u => u with { Stats = u.Stats with { TrainedSkills = [Skill.Intimidation] } });
        var r = Ok(trained, Use(P1, Menace, E3));
        var contest = Assert.Single(r.Events.OfType<SkillContested>());
        Assert.Equal((P1, (UnitId?)E3, Skill.Intimidation, Defence.Will), (contest.User, contest.Against, contest.Skill, contest.Defence));
        Assert.Equal(s.Rng.Combat.Counter + 1, r.State.Rng.Combat.Counter);

        // The size rule is checked before training.
        var both = Edit(s, E3, u => u with { Size = UnitSize.Huge });
        Assert.Equal(CommandError.TargetTooLarge, AbilityUse.CheckTarget(R, both, P1, Heave, new UnitsTarget([E3])));
        Assert.Equal(CommandError.Untrained, AbilityUse.CheckTarget(R, s, P1, Heave, new UnitsTarget([E3])));

        // Out of combat, a non-opener is refused NotInCombat before either.
        var calm = s with { Combat = null };
        Assert.Equal(CommandError.NotInCombat, AbilityUse.CheckTarget(R, Edit(calm, P2, u => u with { Size = UnitSize.Huge }), P1, Heave, new UnitsTarget([P2])));
    }

    [Fact]
    public void Every_combat_draw_throws_out_of_combat()
    {
        var calm = ContestKit.CalmOf(ContestKit.Block(ContestKit.Zero), ContestKit.Block(ContestKit.Zero));
        var rules = ContestKit.Rules;
        var foe = ContestKit.Foe;
        Assert.Null(calm.Combat);

        Assert.Throws<InvalidOperationException>(() => CombatDraw.D20(calm, RollMode.Normal));
        Assert.Throws<InvalidOperationException>(() => Contests.Attack(rules, calm, Fixtures.Hero, foe, new AttackSpec(Ability.Strength, false)));
        Assert.Throws<InvalidOperationException>(() => Contests.SaveRoll(rules, calm, foe, Save.Will, 10));
        Assert.Throws<InvalidOperationException>(() => Contests.SkillCheck(rules, calm, Fixtures.Hero, Skill.Athletics, 10));
        Assert.Throws<InvalidOperationException>(() => Contests.SkillVsUnit(rules, calm, Fixtures.Hero, Skill.Athletics, foe, Defence.Reflex));

        // In a fight the same draw advances the combat stream by the dice it rolls, and nothing else.
        var fight = AbilityFixtures.InCombat(calm, 1, 2);
        var (roll, next) = CombatDraw.D20(fight, RollMode.Advantage);
        var (expected, stream) = Dice.D20(fight.Rng.Combat, RollMode.Advantage);
        Assert.Equal(expected, roll);
        Assert.Equal(stream, next.Rng.Combat);
        Assert.Equal(fight with { Rng = fight.Rng with { Combat = stream } }, next);
    }
}
