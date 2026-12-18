using System.Collections.Immutable;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Content;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Dungeon.Sim.Tools;
using Xunit;

namespace Dungeon.Core.Tests;

// The classes share their names with their namespaces, so name them explicitly inside this namespace.
using Conditions = Dungeon.Core.Conditions.Conditions;
using Effects = Dungeon.Core.Effects.Effects;

/// <summary>
/// M1-14a Task 7 (plan calls 4 and 5; owner ruling 7; AB 7.2): Hide and Search, read from the repository's content.
/// Hide is one Stealth roll against the highest passive Perception among living units of another faction, refused
/// <see cref="CommandError.SeenByEnemy"/> while one can see the user and <see cref="CommandError.AlreadyHidden"/> while it
/// holds Hidden. Search rolls Perception once per hidden enemy in sight, in unit-id order, each success ending that unit's
/// Hidden; it is never refused for having nothing to find.
/// </summary>
public class HideSearchTests
{
    private static readonly UnitId P1 = new(1);
    private static readonly UnitId P2 = new(2);
    private static readonly UnitId E3 = new(3);
    private static readonly UnitId E4 = new(4);
    private static readonly UnitId E5 = new(5);

    private const string Hide = "act.hide";
    private const string Search = "act.search";

    private static readonly ContentSet Content = ContentLoader.Load(ContentDirectory.Read(Path.Combine(RepoRoot.Find(), "content")));

    private static readonly RulesContext R = RulesContext.Create(Content);

    private static readonly ImmutableArray<string> Held = [Hide, Search];

    private static readonly GridMap Open = GridMap.Parse(".......", ".......", ".......", ".......", ".......");

    // A wall down column 2: nothing on x 0..1 sees anything on x 3..6.
    private static readonly GridMap Walled = GridMap.Parse("..#....", "..#....", "..#....", "..#....", "..#....");

    private static GridPos P(int x, int y) => new(x, y);

    private static Unit Party(UnitId id, GridPos at, int wisdom = 0) =>
        new(id, at, Faction.Party, [], Fixtures.Stats with { Abilities = new Abilities(0, 0, 0, 0, wisdom, 0) }, Fixtures.FullHp) { Abilities = Held };

    private static Unit Enemy(UnitId id, GridPos at, int dexterity = 0, int wisdom = 0, int hp = 12) =>
        new(id, at, Faction.Enemy, [], Fixtures.EnemyStats with { Abilities = new Abilities(0, dexterity, 0, 0, wisdom, 0) }, hp) { Abilities = Held };

    // P1's turn of round 1, the order being the living units in id order.
    private static GameState Fight(ulong seed, GridMap map, params Unit[] units) =>
        AbilityFixtures.InCombat(
            GameState.Create(map, units, seed, hero: P1),
            [.. units.Where(u => u.Hp > 0).Select(u => u.Id.Value).Order()]);

    private static GameState Hidden(GameState s, UnitId unit) =>
        Conditions.Insert(R, s, Conditions.HiddenId, unit, new EffectSource(unit), ConditionInsert.None).Next;

    private static StepResult Apply(GameState s, Command c) => Engine.Apply(s, c, R);

    private static UseAbilityCommand Self(UnitId user, string ability) => new(user, ability, new SelfTarget());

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

    private static bool HoldsHidden(GameState s, UnitId unit) =>
        s.Effects.Any(e => e.EffectId == Conditions.HiddenId && e.Holder == unit);

    // --- Hide ---

    // P1 behind the wall at (0,2) with ally P2 (Wisdom 5) at (1,1); enemies E3 (Wisdom 2: passive Perception 12) and
    // E4 (Wisdom 4: 14) past the wall, and E5 (Wisdom 5: 15) down at 0 HP, which does not count.
    private static GameState Shelter(ulong seed) =>
        Fight(
            seed,
            Walled,
            Party(P1, P(0, 2)),
            Party(P2, P(1, 1), wisdom: 5),
            Enemy(E3, P(5, 1), wisdom: 2),
            Enemy(E4, P(5, 3), wisdom: 4),
            Enemy(E5, P(6, 4), wisdom: 5, hp: 0));

    [Fact]
    public void Hide_rolls_against_the_highest_enemy_passive_Perception()
    {
        Assert.Equal(14, Effects.Number(R, Shelter(7), E4, "passivePerception"));
        Assert.Equal(0, Effects.Number(R, Shelter(7), P1, StatIds.Number(Skill.Stealth)));

        // A success: one contest, against no unit, at the maximum; Hidden on the user, from itself.
        var (before, won) = Seeded(Shelter, Self(P1, Hide), r => r.Events.OfType<SkillContested>().Single().Success);
        var contest = Assert.Single(won.Events.OfType<SkillContested>());
        Assert.Equal(
            new SkillContested(P1, null, SkillScope.Hide, Skill.Stealth, Defence.PassivePerception, contest.Natural, contest.Natural, 14, RollMode.Normal, true),
            contest);
        Assert.Equal(before.Rng.Combat.Counter + 1, won.State.Rng.Combat.Counter);
        Assert.Equal(1, won.State.FindUnit(P1)!.Budget.ActionsUsed);
        var applied = Assert.Single(won.Events.OfType<ConditionApplied>());
        Assert.Equal((Conditions.HiddenId, P1, P1), (applied.ConditionId, applied.Holder, applied.Source.Unit));
        Assert.True(won.Events.IndexOf(contest) < won.Events.IndexOf(applied));
        // Hide is never harmful: the Hidden it gave survives the use.
        Assert.True(HoldsHidden(won.State, P1));
        Assert.DoesNotContain(won.Events, e => e is ConditionEnded);

        // A failure: the contest, and nothing applied.
        var (_, lost) = Seeded(Shelter, Self(P1, Hide), r => !r.Events.OfType<SkillContested>().Single().Success);
        var missed = Assert.Single(lost.Events.OfType<SkillContested>());
        Assert.Equal((null, 14L, false), (missed.Against, missed.Target, missed.Success));
        Assert.DoesNotContain(lost.Events, e => e is ConditionApplied);
        Assert.False(HoldsHidden(lost.State, P1));
        Assert.Equal(1, lost.State.FindUnit(P1)!.Budget.ActionsUsed);

        // The preview: the user alone, a skill contest at the same setup, P(success) = faces 14..20 of 20.
        var preview = AbilityUse.Preview(R, Shelter(7), P1, Hide, new SelfTarget());
        Assert.Equal(CommandError.None, preview.Error);
        var odds = Assert.Single(preview.Targets);
        Assert.Equal((P1, ContestKind.Skill), (odds.Target, odds.Kind));
        Assert.Equal(new ContestSetup(0, 14, RollMode.Normal), odds.Setup);
        Assert.Equal(Rational.Of(7, 20), odds.Chance);

        // No living enemy (unreachable in a fight, which ends when a side is gone): the target is 0, and nothing throws.
        var alone = Fight(7, Walled, Party(P1, P(0, 2)), Enemy(E5, P(6, 4), wisdom: 5, hp: 0));
        Assert.Equal(new ContestSetup(0, 0, RollMode.Normal), Assert.Single(AbilityUse.Preview(R, alone, P1, Hide, new SelfTarget()).Targets).Setup);
        var unseen = Apply(alone, Self(P1, Hide));
        Assert.True(unseen.Ok, unseen.Error.ToString());
        var free = Assert.Single(unseen.Events.OfType<SkillContested>());
        Assert.Equal(((UnitId?)null, 0L, true), (free.Against, free.Target, free.Success));
    }

    [Fact]
    public void Hide_in_sight_of_a_living_enemy_is_SeenByEnemy()
    {
        // E4 sees P1 across the open floor, from any distance.
        AssertRefused(Fight(7, Open, Party(P1, P(0, 0)), Enemy(E4, P(6, 4))), Self(P1, Hide), CommandError.SeenByEnemy);

        // An ally in sight, or an enemy at 0 HP, does not count.
        var s = Fight(7, Walled, Party(P1, P(0, 2)), Party(P2, P(1, 2)), Enemy(E4, P(5, 2)), Enemy(E5, P(1, 0), hp: 0));
        Assert.Equal(CommandError.None, AbilityUse.CheckTarget(R, s, P1, Hide, new SelfTarget()));
        Assert.True(Apply(s, Self(P1, Hide)).Ok);

        // SeenByEnemy comes before AlreadyHidden.
        AssertRefused(Hidden(Fight(7, Open, Party(P1, P(0, 0)), Enemy(E4, P(6, 4))), P1), Self(P1, Hide), CommandError.SeenByEnemy);

        // NotInCombat comes first.
        var calm = GameState.Create(Open, [Party(P1, P(0, 0)), Enemy(E4, P(6, 4))], 7, hero: P1);
        AssertRefused(calm, Self(P1, Hide), CommandError.NotInCombat);
    }

    [Fact]
    public void Hide_while_Hidden_is_AlreadyHidden()
    {
        AssertRefused(Hidden(Shelter(7), P1), Self(P1, Hide), CommandError.AlreadyHidden);

        // An ally's Hidden is no bar.
        Assert.Equal(CommandError.None, AbilityUse.CheckTarget(R, Hidden(Shelter(7), P2), P1, Hide, new SelfTarget()));
    }

    // M1-17c Task 4 (Clatter, AR 7.3, lead's call 9): P1 in chain mail Hides at HeavyStealthPenalty less, in the preview and
    // the check alike. Chain mail is heavy, so P1 counts as heavy; at Str 0 it is also Strained, which Hide does not read.
    private static GameState Armoured(GameState s, UnitId unit) =>
        ItemFixtures.Seed(R, s, (ItemFixtures.ChainMail, new ArmourSlot(unit), 1)).State;

    [Fact]
    public void Clatter_lowers_the_Hide_preview_and_check()
    {
        var s = Armoured(Shelter(7), P1);
        Assert.Equal(-5, Effects.Number(R, s, P1, StatIds.Number(Skill.Stealth)));

        // The preview: Stealth -5 against 14, so faces 19..20 of 20.
        var preview = AbilityUse.Preview(R, s, P1, Hide, new SelfTarget());
        Assert.Equal(CommandError.None, preview.Error);
        var odds = Assert.Single(preview.Targets);
        Assert.Equal(new ContestSetup(-5, 14, RollMode.Normal), odds.Setup);
        Assert.Equal(Rational.Of(1, 10), odds.Chance);

        // The check rolls at the same setup the preview shows.
        var r = Apply(s, Self(P1, Hide));
        Assert.True(r.Ok, r.Error.ToString());
        var contest = Assert.Single(r.Events.OfType<SkillContested>());
        Assert.Equal((contest.Natural - 5L, 14L, RollMode.Normal), (contest.Total, contest.Target, contest.Mode));
    }

    [Fact]
    public void The_same_natural_hides_unarmoured_and_fails_in_chain_mail()
    {
        // Outcome change: a seed whose unarmoured Hide succeeds on a natural 14..18; chain mail on P1 (seeding folds only
        // ItemCreated, so the combat stream is untouched) rolls the same natural, totals 5 less and fails.
        var (before, won) = Seeded(
            Shelter,
            Self(P1, Hide),
            r => r.Events.OfType<SkillContested>().Single() is { Success: true, Natural: >= 14 and <= 18 });
        Assert.Equal(9UL, before.RunSeed); // the first such seed, natural 16 (recorded at M1-17c Task 4)
        var natural = won.Events.OfType<SkillContested>().Single().Natural;
        Assert.Equal(16, natural);
        Assert.Single(won.Events.OfType<ConditionApplied>());

        var armoured = Armoured(before, P1);
        Assert.Equal(before.Rng.Combat, armoured.Rng.Combat);
        var lost = Apply(armoured, Self(P1, Hide));
        Assert.True(lost.Ok, lost.Error.ToString());
        var contest = Assert.Single(lost.Events.OfType<SkillContested>());
        Assert.Equal((natural, natural - 5L, false), (contest.Natural, contest.Total, contest.Success));
        Assert.DoesNotContain(lost.Events, e => e is ConditionApplied);
        Assert.False(HoldsHidden(lost.State, P1));
    }

    // M1-17d-1 Task 6 (Muffled, AR 7.3, AR 14.3): the Muffled Hauberk (chain mail, so heavy) seeded into the armour slot.
    private static GameState Muffled(GameState s, UnitId unit) =>
        ItemFixtures.Seed(R, s, ("item.armour.muffled_hauberk", new ArmourSlot(unit), 1)).State;

    [Fact]
    public void The_same_natural_hides_in_a_muffled_hauberk()
    {
        // Outcome change: the seed of The_same_natural_hides_unarmoured_and_fails_in_chain_mail; in the Muffled Hauberk
        // P1 rolls the same natural at no Clatter and hides, where plain chain mail (the 17c half, the control) fails.
        var (before, won) = Seeded(
            Shelter,
            Self(P1, Hide),
            r => r.Events.OfType<SkillContested>().Single() is { Success: true, Natural: >= 14 and <= 18 });
        Assert.Equal(9UL, before.RunSeed); // As built (M1-17d-1 Task 6): the search finds seed 9, natural 16, as at 17c
        var natural = won.Events.OfType<SkillContested>().Single().Natural;
        Assert.Equal(16, natural);

        var muffled = Muffled(before, P1);
        Assert.Equal(before.Rng.Combat, muffled.Rng.Combat);
        var hid = Apply(muffled, Self(P1, Hide));
        Assert.True(hid.Ok, hid.Error.ToString());
        var contest = Assert.Single(hid.Events.OfType<SkillContested>());
        Assert.Equal((natural, (long)natural, true), (contest.Natural, contest.Total, contest.Success));
        Assert.Single(hid.Events.OfType<ConditionApplied>());
        Assert.True(HoldsHidden(hid.State, P1));

        var lost = Apply(Armoured(before, P1), Self(P1, Hide));
        Assert.True(lost.Ok, lost.Error.ToString());
        var plain = Assert.Single(lost.Events.OfType<SkillContested>());
        Assert.Equal((natural, natural - 5L, false), (plain.Natural, plain.Total, plain.Success));
        Assert.DoesNotContain(lost.Events, e => e is ConditionApplied);
    }

    // --- Search ---

    // P1 at (2,2) on the open floor, ally P2 at (1,1); enemies E3 (Dexterity 1: passive Stealth 11) at (4,2) and E4
    // (Dexterity 3: 13) at (2,4), both hidden, and P2 hidden too, which an ally's Search ignores.
    private static GameState Lurking(ulong seed) =>
        Hidden(
            Hidden(
                Hidden(
                    Fight(seed, Open, Party(P1, P(2, 2)), Party(P2, P(1, 1)), Enemy(E4, P(2, 4), dexterity: 3), Enemy(E3, P(4, 2), dexterity: 1)),
                    E4),
                P2),
            E3);

    [Fact]
    public void Search_rolls_once_per_hidden_enemy_in_sight_in_unit_id_order_and_ends_each_success()
    {
        Assert.Equal(11, Effects.Number(R, Lurking(7), E3, "passiveStealth"));
        Assert.Equal(13, Effects.Number(R, Lurking(7), E4, "passiveStealth"));
        var use = Self(P1, Search);

        // Both found: E3 first, its Hidden ended straight after its contest, then E4.
        var (before, both) = Seeded(Lurking, use, r => r.Events.OfType<SkillContested>().All(c => c.Success));
        var contests = both.Events.OfType<SkillContested>().ToArray();
        Assert.Equal(2, contests.Length);
        Assert.Equal(
            new SkillContested(P1, E3, SkillScope.Search, Skill.Perception, Defence.PassiveStealth, contests[0].Natural, contests[0].Natural, 11, RollMode.Normal, true),
            contests[0]);
        Assert.Equal(
            new SkillContested(P1, E4, SkillScope.Search, Skill.Perception, Defence.PassiveStealth, contests[1].Natural, contests[1].Natural, 13, RollMode.Normal, true),
            contests[1]);
        int first = both.Events.IndexOf(contests[0]);
        int second = both.Events.IndexOf(contests[1]);
        Assert.Equal(new ConditionEnded(Seq(before, E3), Conditions.HiddenId, E3, ConditionEndReason.Ended), both.Events[first + 1]);
        Assert.Equal(first + 2, second);
        Assert.Equal(new ConditionEnded(Seq(before, E4), Conditions.HiddenId, E4, ConditionEndReason.Ended), both.Events[second + 1]);
        Assert.False(HoldsHidden(both.State, E3));
        Assert.False(HoldsHidden(both.State, E4));
        Assert.True(HoldsHidden(both.State, P2));
        Assert.Equal(before.Rng.Combat.Counter + 2, both.State.Rng.Combat.Counter);
        Assert.Equal(1, both.State.FindUnit(P1)!.Budget.ActionsUsed);

        // The replay of the use ends where the live run does.
        Assert.Equal(Snapshot.Save(both.State), Snapshot.Save(Replay.Run(before, [use], R)));
        var again = Apply(before, use);
        Assert.Equal(contests, again.Events.OfType<SkillContested>());
        Assert.Equal(both.Events.OfType<ConditionEnded>(), again.Events.OfType<ConditionEnded>());

        // A miss leaves that unit Hidden; the other is still rolled against.
        var (_, mixed) = Seeded(Lurking, use, r => r.Events.OfType<SkillContested>().Select(c => c.Success).SequenceEqual([false, true]));
        Assert.True(HoldsHidden(mixed.State, E3));
        Assert.False(HoldsHidden(mixed.State, E4));
        Assert.Equal(E4, Assert.Single(mixed.Events.OfType<ConditionEnded>()).Holder);

        // The preview shows no chance: a chance would leak the hidden units.
        var preview = AbilityUse.Preview(R, Lurking(7), P1, Search, new SelfTarget());
        Assert.Equal(CommandError.None, preview.Error);
        Assert.Equal(P1, Assert.Single(preview.Affected));
        Assert.Empty(preview.Targets);
    }

    [Fact]
    public void Search_ignores_a_hidden_enemy_out_of_sight_and_never_greys()
    {
        // P1 at (0,2); E4 hidden at (1,0), in sight; E3 hidden past the wall at (4,2).
        GameState Make(ulong seed) =>
            Hidden(Hidden(Fight(seed, Walled, Party(P1, P(0, 2)), Enemy(E3, P(4, 2)), Enemy(E4, P(1, 0))), E3), E4);

        var s = Make(7);
        Assert.Equal(CommandError.None, AbilityUse.CheckUsable(R, s, P1, Search));
        Assert.Equal(CommandError.None, AbilityUse.CheckTarget(R, s, P1, Search, new SelfTarget()));
        var r = Apply(s, Self(P1, Search));
        Assert.True(r.Ok, r.Error.ToString());
        Assert.Equal(E4, Assert.Single(r.Events.OfType<SkillContested>()).Against);
        Assert.True(HoldsHidden(r.State, E3));

        // With every hidden enemy out of sight, nothing is rolled, and it is still not greyed.
        var far = Hidden(Fight(7, Walled, Party(P1, P(0, 2)), Enemy(E3, P(4, 2))), E3);
        Assert.Equal(CommandError.None, AbilityUse.CheckTarget(R, far, P1, Search, new SelfTarget()));
        var none = Apply(far, Self(P1, Search));
        Assert.True(none.Ok, none.Error.ToString());
        Assert.DoesNotContain(none.Events, e => e is SkillContested);
        Assert.Equal(far.Rng.Combat.Counter, none.State.Rng.Combat.Counter);
    }

    [Fact]
    public void Search_with_nothing_hidden_spends_the_action_and_rolls_nothing()
    {
        var s = Fight(7, Open, Party(P1, P(2, 2)), Enemy(E3, P(4, 2)));
        var r = Apply(s, Self(P1, Search));
        Assert.True(r.Ok, r.Error.ToString());
        Assert.Equal(
            [typeof(AbilityUsed), typeof(AbilityCostPaid), typeof(TargetsLocked), typeof(AbilityResolved)],
            r.Events.Select(e => e.GetType()));
        Assert.Equal(P1, Assert.Single(r.Events.OfType<TargetsLocked>().Single().Targets));
        Assert.Equal(1, r.State.FindUnit(P1)!.Budget.ActionsUsed);
        Assert.Equal(s.Rng.Combat.Counter, r.State.Rng.Combat.Counter);

        // The action spent, a second Search is NoActionLeft; out of combat it is NotInCombat.
        AssertRefused(r.State, Self(P1, Search), CommandError.NoActionLeft);
        var calm = GameState.Create(Open, [Party(P1, P(2, 2)), Enemy(E3, P(4, 2))], 7, hero: P1);
        AssertRefused(calm, Self(P1, Search), CommandError.NotInCombat);
    }

    [Fact]
    public void Search_meets_a_chain_mail_wearers_lower_passive_Stealth()
    {
        // M1-17c Task 4 (Clatter): Hidden E3 (Dexterity 1) in chain mail has passive Stealth 11 - 5 = 6, and P1's Search
        // rolls against 6 for it; E4, unarmoured, stays at 13.
        var s = Armoured(Lurking(7), E3);
        Assert.Equal(6, Effects.Number(R, s, E3, "passiveStealth"));
        Assert.Equal(13, Effects.Number(R, s, E4, "passiveStealth"));

        var r = Apply(s, Self(P1, Search));
        Assert.True(r.Ok, r.Error.ToString());
        var contests = r.Events.OfType<SkillContested>().ToArray();
        Assert.Equal([E3, E4], contests.Select(c => c.Against!.Value));
        Assert.Equal((6L, 13L), (contests[0].Target, contests[1].Target));
    }

    [Fact]
    public void Search_meets_a_muffled_wearers_full_passive_Stealth()
    {
        // M1-17d-1 Task 6 (Muffled): Hidden E3 (Dexterity 1) in the Muffled Hauberk keeps passive Stealth 11, and P1's
        // Search rolls against 11 for it (the twin of Search_meets_a_chain_mail_wearers_lower_passive_Stealth).
        var s = Muffled(Lurking(7), E3);
        Assert.Equal(11, Effects.Number(R, s, E3, "passiveStealth"));
        Assert.Equal(13, Effects.Number(R, s, E4, "passiveStealth"));

        var r = Apply(s, Self(P1, Search));
        Assert.True(r.Ok, r.Error.ToString());
        var contests = r.Events.OfType<SkillContested>().ToArray();
        Assert.Equal([E3, E4], contests.Select(c => c.Against!.Value));
        Assert.Equal((11L, 13L), (contests[0].Target, contests[1].Target));
    }

    private static long Seq(GameState s, UnitId holder) =>
        s.Effects.Single(e => e.EffectId == Conditions.HiddenId && e.Holder == holder).Seq;
}
