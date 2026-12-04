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
/// M1-14a Task 8 (plan calls 1, 3, 4 and 5; owner ruling 2, D-16; CO 18.1; AB 7.2): Frighten, "Intimidation against
/// 10 + Will; range 6, line of sight", on a foe, with its repeat rule (after a Frightened from a source ends, that
/// source's later Frighten attempts roll with disadvantage for the fight, folded once by D-15); and Rally, a bonus action
/// with no roll and no training that applies the <c>rally</c> cure to the user or an ally, once per unit per fight
/// (<see cref="CommandError.AlreadyRallied"/>), refused <see cref="CommandError.NothingToCure"/> with nothing to cure.
/// </summary>
public class FrightenRallyTests
{
    private static readonly UnitId P1 = new(1);
    private static readonly UnitId P2 = new(2);
    private static readonly UnitId E3 = new(3);

    private const string Frighten = "act.frighten";
    private const string Rally = "act.rally";
    private const string Frightened = "cond.frightened";

    /// <summary>An advantage on every skill check.</summary>
    private const string Bold = "test.fr.bold";

    /// <summary>A disadvantage on every skill check.</summary>
    private const string Shaken = "test.fr.shaken";

    /// <summary>The repository's content, its effects file replaced by the two roll-mode modifiers (it holds none).</summary>
    private static readonly ContentSet Content = ContentLoader.Load(
        ContentDirectory.Read(Path.Combine(RepoRoot.Find(), "content")).Select(f => f.Name == "effects/effects.json"
            ? new ContentFile(f.Name, "{\"effects\": [" + ContestKit.Def(Bold, "condition", ContestKit.Roll("skillCheck", "advantage")) + ", "
                + ContestKit.Def(Shaken, "condition", ContestKit.Roll("skillCheck", "disadvantage")) + "]}")
            : f));

    private static readonly RulesContext R = RulesContext.Create(Content);

    private static readonly ImmutableArray<string> Held = [Frighten, Rally];

    private static readonly GridMap Open = GridMap.Parse("..........", "..........", "..........", "..........", "..........");

    // A wall down column 3: nothing on x 0..2 sees anything on x 4..9.
    private static readonly GridMap Walled = GridMap.Parse("...#......", "...#......", "...#......", "...#......", "...#......");

    private static GridPos P(int x, int y) => new(x, y);

    // P1's turn of round 1 in the order P1, P2, E3. P1 (party) at (0,2), P2 (party) at `p2`, E3 (enemy) at `e3`.
    private static GameState Fight(ulong seed = 7, GridPos? p2 = null, GridPos? e3 = null, GridMap? map = null) =>
        AbilityFixtures.InCombat(
            GameState.Create(
                map ?? Open,
                [
                    Fixtures.U(1, 0, 2) with { Abilities = Held },
                    new Unit(P2, p2 ?? P(1, 2), Faction.Party, [], Fixtures.Stats, Fixtures.FullHp) { Abilities = Held },
                    new Unit(E3, e3 ?? P(4, 2), Faction.Enemy, [], Fixtures.EnemyStats, 12) { Abilities = Held },
                ],
                seed,
                hero: P1),
            1, 2, 3);

    private static StepResult Apply(GameState s, Command c) => Engine.Apply(s, c, R);

    private static GameState Ok(GameState s, Command c)
    {
        var r = Apply(s, c);
        Assert.True(r.Ok, r.Error.ToString());
        return r.State;
    }

    private static UseAbilityCommand On(UnitId user, string ability, UnitId target) => new(user, ability, new UnitsTarget([target]));

    private static void AssertRefused(GameState s, UseAbilityCommand c, CommandError e)
    {
        var r = Apply(s, c);
        Assert.Equal(e, r.Error);
        Assert.Same(s, r.State);
        Assert.Empty(r.Events);
        Assert.Equal(e, AbilityUse.CheckTarget(R, s, c.User, c.AbilityId, c.Target));
        Assert.Equal(e, AbilityUse.Preview(R, s, c.User, c.AbilityId, c.Target).Error);
    }

    // The first seed (from `make`) whose command `c` is accepted and whose outcome meets `wanted`.
    private static (GameState Before, StepResult After) Seeded(Func<ulong, GameState> make, Command c, Func<StepResult, bool> wanted)
    {
        for (ulong seed = 1; seed < 2000; seed++)
        {
            var s = make(seed);
            var r = Apply(s, c);
            Assert.True(r.Ok, r.Error.ToString());
            if (wanted(r))
            {
                return (s, r);
            }
        }

        throw new InvalidOperationException("No seed gives the wanted outcome.");
    }

    private static bool Succeeded(StepResult r) => r.Events.OfType<SkillContested>().Single().Success;

    // `s` with `unit`'s turn budget fresh, so a second use in the same turn is not refused for its cost.
    private static GameState Fresh(GameState s, UnitId unit)
    {
        var u = s.FindUnit(unit)!;
        return s with { Units = s.Units.SetItem(s.Units.IndexOf(u), u with { Budget = default }) };
    }

    // `s` with P2 holding the turn (the order is P1, P2, E3).
    private static GameState P2Turn(GameState s) => s with { Combat = s.Combat! with { Current = 1 } };

    // Frightened on `holder` from `source`, inserted directly.
    private static GameState Scared(GameState s, UnitId holder, UnitId source) =>
        Conditions.Insert(R, s, Frightened, holder, new EffectSource(source), ConditionInsert.None).Next;

    private static GameState With(GameState s, UnitId unit, string effect) => Effects.Apply(s, effect, unit, new EffectSource(unit));

    private static long FrightenedSeq(GameState s, UnitId holder) =>
        s.Effects.Single(e => e.EffectId == Frightened && e.Holder == holder).Seq;

    private static bool HoldsFrightened(GameState s, UnitId holder) =>
        s.Effects.Any(e => e.EffectId == Frightened && e.Holder == holder);

    private static RollMode PreviewMode(GameState s, UnitId user, UnitId target) =>
        Assert.Single(AbilityUse.Preview(R, s, user, Frighten, new UnitsTarget([target])).Targets).Setup!.Value.Mode;

    // --- Frighten ---

    [Fact]
    public void Frighten_success_applies_Frightened_with_the_user_as_source()
    {
        var (before, won) = Seeded(s => Fight(s), On(P1, Frighten, E3), Succeeded);
        var contest = Assert.Single(won.Events.OfType<SkillContested>());
        Assert.Equal((P1, E3, SkillScope.Target, Skill.Intimidation, Defence.Will), (contest.User, contest.Against, contest.Scope, contest.Skill, contest.Defence));
        Assert.Equal(Contests.DefenceTarget(R, before, E3, Defence.Will), contest.Target);
        Assert.Equal(RollMode.Normal, contest.Mode);
        var applied = Assert.Single(won.Events.OfType<ConditionApplied>());
        Assert.Equal((Frightened, E3, P1), (applied.ConditionId, applied.Holder, applied.Source.Unit));
        Assert.True(won.Events.IndexOf(contest) < won.Events.IndexOf(applied));
        Assert.Equal(1, won.State.FindUnit(P1)!.Budget.ActionsUsed);
        Assert.Equal(before.Rng.Combat.Counter + 1, won.State.Rng.Combat.Counter);

        // A failure applies nothing, and the action is spent.
        var (_, lost) = Seeded(s => Fight(s), On(P1, Frighten, E3), r => !Succeeded(r));
        Assert.DoesNotContain(lost.Events, e => e is ConditionApplied);
        Assert.False(HoldsFrightened(lost.State, E3));
        Assert.Equal(1, lost.State.FindUnit(P1)!.Budget.ActionsUsed);
    }

    [Fact]
    public void Frighten_at_range_7_is_OutOfRange()
    {
        Assert.True(Apply(Fight(e3: P(6, 2)), On(P1, Frighten, E3)).Ok);
        AssertRefused(Fight(e3: P(7, 2)), On(P1, Frighten, E3), CommandError.OutOfRange);

        // AB 7.2: line of sight.
        AssertRefused(Fight(e3: P(5, 2), map: Walled), On(P1, Frighten, E3), CommandError.NoLineOfSight);
    }

    [Fact]
    public void Frighten_an_ally_is_InvalidTarget()
    {
        AssertRefused(Fight(), On(P1, Frighten, P2), CommandError.InvalidTarget);
        AssertRefused(Fight(), On(P1, Frighten, P1), CommandError.InvalidTarget);
    }

    [Fact]
    public void After_a_Frightened_from_a_source_ends_that_source_rolls_Frighten_with_disadvantage_for_the_fight()
    {
        // CO 18.1: "after it ends, further Frighten attempts by the same source have disadvantage for the fight".
        var (_, won) = Seeded(s => Fight(s), On(P1, Frighten, E3), Succeeded);
        var s = won.State;
        Assert.Empty(s.FindUnit(E3)!.FrightenedBy);

        // A combat-end end is not recorded (the fight is over; plan call 1).
        var (_, unrecorded) = Conditions.End(R, s, FrightenedSeq(s, E3), ConditionEndReason.CombatEnd);
        Assert.Empty(unrecorded.FindUnit(E3)!.FrightenedBy);

        // It expires: the source joins the holder's repeat set.
        var (ended, next) = Conditions.End(R, s, FrightenedSeq(s, E3), ConditionEndReason.Expired);
        Assert.Contains(ended, e => e is ConditionEnded { Holder.Value: 3 });
        s = Fresh(next, P1);
        Assert.True(new[] { P1 }.SequenceEqual(s.FindUnit(E3)!.FrightenedBy));

        // P1's next Frighten on E3 rolls with disadvantage; the preview shows the same mode.
        Assert.Equal(RollMode.Disadvantage, PreviewMode(s, P1, E3));
        var again = Apply(s, On(P1, Frighten, E3));
        Assert.True(again.Ok, again.Error.ToString());
        Assert.Equal(RollMode.Disadvantage, Assert.Single(again.Events.OfType<SkillContested>()).Mode);

        // Another source is not in the set: P2 rolls Normal.
        Assert.Equal(RollMode.Normal, PreviewMode(P2Turn(s), P2, E3));

        // An advantage source cancels the repeat disadvantage: Normal (D-15).
        var bold = With(s, P1, Bold);
        Assert.Equal(RollMode.Advantage, PreviewMode(With(Fight(), P1, Bold), P1, E3));
        Assert.Equal(RollMode.Normal, PreviewMode(bold, P1, E3));
        Assert.Equal(RollMode.Normal, Assert.Single(Apply(bold, On(P1, Frighten, E3)).Events.OfType<SkillContested>()).Mode);

        // An advantage and a disadvantage already present: the repeat is one more disadvantage, folded once, so Normal.
        var both = With(bold, P1, Shaken);
        Assert.Equal(RollMode.Normal, PreviewMode(both, P1, E3));
        Assert.Equal(RollMode.Normal, Assert.Single(Apply(both, On(P1, Frighten, E3)).Events.OfType<SkillContested>()).Mode);

        // A second end from the same source keeps the set without duplicates.
        var twice = Scared(s, E3, P1);
        var (_, recorded) = Conditions.End(R, twice, FrightenedSeq(twice, E3), ConditionEndReason.Expired);
        Assert.True(new[] { P1 }.SequenceEqual(recorded.FindUnit(E3)!.FrightenedBy));
    }

    [Fact]
    public void A_fight_won_while_a_unit_is_Frightened_leaves_both_sets_empty_and_the_state_saves_and_loads()
    {
        // P1 is Frightened by E3 and Rallies itself (its repeat set and its Rally record fill); P2 is Frightened by E3.
        var s = Scared(Scared(Fight(), P1, E3), P2, E3);
        s = Ok(s, On(P1, Rally, P1));
        Assert.True(new[] { E3 }.SequenceEqual(s.FindUnit(P1)!.FrightenedBy));
        Assert.True(new[] { P1 }.SequenceEqual(s.FindUnit(P1)!.Rallied));
        Assert.True(HoldsFrightened(s, P2));

        // The last enemy dies, and the fight is won.
        var (_, killed) = Harm.Deal(R, s, E3, new DamageRoll([new PartRoll(new DamagePart(DamageType.Slashing, 0, 0, 40), [], 40)], false));
        var (events, won) = CombatEnd.EndIfWon(R, killed);
        Assert.Contains(events, e => e is CombatEnded);
        Assert.Null(won.Combat);
        Assert.DoesNotContain(won.Effects, e => e.EffectId == Frightened);
        Assert.All(won.Units, u => Assert.Empty(u.FrightenedBy));
        Assert.All(won.Units, u => Assert.Empty(u.Rallied));

        // The won state saves and loads.
        var loaded = Snapshot.Load(Snapshot.Save(won));
        Assert.Equal(StateDigest.Of(won), StateDigest.Of(loaded));
        Assert.All(loaded.Units, u => Assert.Empty(u.FrightenedBy));
    }

    // --- Rally ---

    [Fact]
    public void Rally_cures_Frightened_on_self_once_per_fight()
    {
        // Owner ruling 2 (D-16): a party unit may Rally itself, once per fight.
        var s = Scared(Fight(), P1, E3);
        var r = Apply(s, On(P1, Rally, P1));
        Assert.True(r.Ok, r.Error.ToString());
        var cured = Assert.Single(r.Events.OfType<ConditionEnded>(), e => e.Holder == P1 && e.ConditionId == Frightened);
        Assert.Equal(ConditionEndReason.Cured, cured.Reason);
        Assert.False(HoldsFrightened(r.State, P1));
        Assert.True(new[] { P1 }.SequenceEqual(r.State.FindUnit(P1)!.Rallied));
        Assert.True(r.State.FindUnit(P1)!.Budget.BonusUsed);
        Assert.Equal(0, r.State.FindUnit(P1)!.Budget.ActionsUsed);
        // The cure is a recorded end: E3 joins P1's repeat set.
        Assert.True(new[] { E3 }.SequenceEqual(r.State.FindUnit(P1)!.FrightenedBy));

        // Frightened again, and a fresh bonus action: a second Rally of itself is AlreadyRallied.
        var again = Fresh(Scared(r.State, P1, E3), P1);
        AssertRefused(again, On(P1, Rally, P1), CommandError.AlreadyRallied);

        // P1 may still Rally another unit, and P2 may still Rally P1.
        var p2 = Scared(again, P2, E3);
        Assert.True(Apply(p2, On(P1, Rally, P2)).Ok);
        Assert.True(Apply(P2Turn(again), On(P2, Rally, P1)).Ok);
    }

    [Fact]
    public void Rally_an_ally_at_range_6_in_sight_cures_it()
    {
        var s = Scared(Fight(p2: P(6, 2), e3: P(4, 4)), P2, E3);
        var r = Apply(s, On(P1, Rally, P2));
        Assert.True(r.Ok, r.Error.ToString());
        Assert.Equal(ConditionEndReason.Cured, Assert.Single(r.Events.OfType<ConditionEnded>(), e => e.Holder == P2).Reason);
        Assert.False(HoldsFrightened(r.State, P2));
        Assert.True(new[] { P2 }.SequenceEqual(r.State.FindUnit(P1)!.Rallied));
        Assert.Empty(r.State.FindUnit(P2)!.Rallied);

        // Range 7 is OutOfRange; behind a wall, NoLineOfSight; a foe is InvalidTarget.
        AssertRefused(Scared(Fight(p2: P(7, 2), e3: P(4, 4)), P2, E3), On(P1, Rally, P2), CommandError.OutOfRange);
        AssertRefused(Scared(Fight(p2: P(5, 2), e3: P(1, 0), map: Walled), P2, E3), On(P1, Rally, P2), CommandError.NoLineOfSight);
        AssertRefused(Scared(Fight(), E3, P1), On(P1, Rally, E3), CommandError.InvalidTarget);
    }

    [Fact]
    public void Rally_with_nothing_to_cure_is_NothingToCure()
    {
        var s = Fight();
        AssertRefused(s, On(P1, Rally, P1), CommandError.NothingToCure);
        AssertRefused(s, On(P1, Rally, P2), CommandError.NothingToCure);

        // AlreadyRallied is checked first.
        var rallied = Fresh(Ok(Scared(s, P2, E3), On(P1, Rally, P2)), P1);
        AssertRefused(rallied, On(P1, Rally, P2), CommandError.AlreadyRallied);

        // Out of combat, NotInCombat comes first (plan call 4).
        AssertRefused(s with { Combat = null }, On(P1, Rally, P1), CommandError.NotInCombat);
    }

    [Fact]
    public void Rally_rolls_nothing_and_needs_no_training()
    {
        // D-16: no roll, no training.
        Assert.Null(R.Ability(Rally).Resolve);
        var s = Scared(Fight(), P2, E3);
        foreach (var skill in Enum.GetValues<Skill>())
        {
            Assert.False(s.FindUnit(P1)!.Stats.IsTrained(skill));
        }

        var r = Apply(s, On(P1, Rally, P2));
        Assert.True(r.Ok, r.Error.ToString());
        Assert.Equal(s.Rng.Combat.Counter, r.State.Rng.Combat.Counter);
        Assert.DoesNotContain(r.Events, e => e is SkillContested or AttackRolled or SaveRolled);

        var preview = AbilityUse.Preview(R, s, P1, Rally, new UnitsTarget([P2]));
        Assert.Equal(CommandError.None, preview.Error);
        Assert.Equal(ContestKind.Automatic, Assert.Single(preview.Targets).Kind);
    }
}
