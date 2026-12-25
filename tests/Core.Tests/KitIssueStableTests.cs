using Dungeon.Core.AbilityModel;
using Dungeon.Core.ClassModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Content;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Dungeon.Core.Validation;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary>
/// V21t <c>KitIssueStable</c> (SK 9.2; M1-19c Task 5): for any legal inputs, seed, map and square, the run start issues the
/// class's kit as one event list, in SK 4.1's creation order, and equal inputs give equal bytes. The bytes survive a save and
/// load, a content reload, and a replay of a command script from the started state. That the events alone rebuild the state, so
/// issue draws nothing and moves no clock, is pinned by <see cref="RunStartTests.The_events_alone_rebuild_the_started_state"/>.
/// A replay from a header that holds the inputs is M1-27's and M1-33's.
/// </summary>
public class KitIssueStableTests
{
    private static readonly UnitId H = RunStart.HeroId;
    private static readonly UnitId F = new(2);
    private static readonly UnitId G = new(3);
    private static readonly RulesContext R = ClassFixtures.Rules;
    private static readonly HeroInputs Defaults = HeroCreation.Defaults(R, ClassFixtures.VanguardId);

    private static (GameState State, List<string> Events) Begin(
        RulesContext? rules = null, HeroInputs? hero = null, ulong seed = 7, string[]? map = null, GridPos? at = null)
    {
        var (state, events) = RunStart.Begin(rules ?? R, GridMap.Parse(map ?? [".."]), at ?? new GridPos(0, 0), seed, hero ?? Defaults);
        return (state, HeroReplayTests.Canon(events));
    }

    [Fact]
    public void The_check_is_registered_as_a_pr_build_check()
    {
        var row = Catalogue.Content.Find<CheckRow>("V21.KitIssueStable");
        Assert.NotNull(row);
        Assert.Equal((Phase.T, "build", "pr", "M1", "starting kits"), (row.Phase, row.Class, row.CiTier, row.Wave, row.Owner));
    }

    /// <summary>
    /// The opening in SK 4.1's order, the ids it leaves and the empty pack (V21 (c)). The events are those of
    /// <see cref="RunStartTests.A_run_starts_with_the_kit_then_the_supply"/>, here as text; a new field with a default value fails neither.
    /// </summary>
    [Fact]
    public void The_kit_is_issued_in_the_creation_order_of_SK_4_1()
    {
        var (s, events) = Begin();
        Assert.Equal(HeroReplayTests.Canon([.. KitIssueTests.VanguardEvents(H), new SupplyChanged(2, SupplySource.Start)]), events);
        Assert.Equal([1, 2, 3, 4, 5], s.Items.Select(i => i.Id));
        Assert.Equal(7, s.NextItemId);
        Assert.DoesNotContain(s.Items, i => i.Location is PackSlot); // V21 (c) KitPackEmpty
    }

    [Fact]
    public void Equal_inputs_give_equal_events_and_equal_bytes()
    {
        var (one, two) = (Begin(), Begin());
        Assert.Equal(one.Events, two.Events);
        Assert.Equal(Snapshot.Save(one.State), Snapshot.Save(two.State));
        Assert.Equal(StateDigest.Bytes(one.State), StateDigest.Bytes(two.State));
    }

    /// <summary>Id 6 was merged away: the gap is kept on load, so the next item is 7 in a loaded run too.</summary>
    [Fact]
    public void The_started_state_survives_a_save_and_load()
    {
        var started = Begin().State;
        var loaded = Snapshot.Load(Snapshot.Save(started));
        Assert.Equal(Snapshot.Save(started), Snapshot.Save(loaded));
        Assert.Equal(StateDigest.Bytes(started), StateDigest.Bytes(loaded));
        Assert.Equal(7, loaded.NextItemId);
    }

    [Fact]
    public void A_reloaded_content_issues_the_same_kit()
    {
        var files = ItemFixtures.EditedRepository().Reverse().Select(f => f with { Text = f.Text.ReplaceLineEndings("\r\n") });
        var again = Begin(RulesContext.Create(ContentLoader.Load(files)));
        Assert.Equal(Begin().Events, again.Events);
        Assert.Equal(Snapshot.Save(Begin().State), Snapshot.Save(again.State));
    }

    [Fact]
    public void The_issue_is_blind_to_the_seed_the_map_and_the_square()
    {
        var expected = Begin();
        foreach (ulong seed in new ulong[] { 0, 1, 7, (1UL << 60) - 1 })
        {
            var other = Begin(seed: seed, map: ["...", ".#.", "..."], at: new GridPos(2, 2));
            Assert.Equal(expected.Events, other.Events);
            Assert.Equal(expected.State.Items.ToArray(), other.State.Items.ToArray());
        }
    }

    /// <summary>
    /// SK 4.6: a warning never changes the kit. Every one of the 360 arrangements, and each of the 10 pairs of the class's skills,
    /// in both orders, gives the same events.
    /// </summary>
    [Fact]
    public void The_issue_is_blind_to_the_array_and_the_skills()
    {
        var expected = Begin().Events;
        var held = R.FindClass(ClassFixtures.VanguardId)!;
        foreach (var array in HeroCreation.Arrangements(held))
        {
            Assert.Equal(expected, Begin(hero: Defaults with { Array = array }).Events);
        }

        int pairs = 0;
        foreach (var (a, b) in held.SkillList.SelectMany(a => held.SkillList.Where(b => b != a).Select(b => (a, b))))
        {
            Assert.Equal(expected, Begin(hero: Defaults with { Skills = [a, b] }).Events);
            pairs++;
        }

        Assert.Equal(20, pairs);
    }

    // --- The script ---

    private static UseAbilityCommand Attack(UnitId user, UnitId target, AttackMode? mode = null) =>
        new(user, "act.attack", new UnitsTarget([target]), mode);

    private static AnswerDecisionCommand Answer(int decision, bool take) =>
        new(new DecisionId(decision), take ? Resolution.Take : Resolution.Decline);

    /// <summary>
    /// A wall hides the hero from two foes that stand together, so it can rest; it walks round the wall and its attack starts the
    /// fight. The foes hold <c>act.attack</c>. The rolls depend on seed 2: the opener and the last attack hit, and so does the foe's.
    /// The hero declines both Techniques on the opener's hit, takes Hew on its Cleave's hit and Hew again on the last attack.
    /// </summary>
    private static GameState Scene()
    {
        Unit Foe(int id, int x, int y) => WeaponFixtures.ToughFoe(id, x, y) with { Abilities = ["act.attack"] };
        return RunStart.Begin(
            R, GridMap.Parse(".#...", ".#...", ".#...", "....."), new GridPos(0, 0), 2, Defaults, others: [Foe(2, 3, 2), Foe(3, 3, 3)]).State;
    }

    private static readonly Command[] Script =
    [
        new SwapWeaponSetsCommand(H), // the greataxe
        new ShortRestCommand(),
        new MoveCommand(H, Direction.S),
        new MoveCommand(H, Direction.S),
        new MoveCommand(H, Direction.S),
        new MoveCommand(H, Direction.E),
        new MoveCommand(H, Direction.E),
        Attack(H, F), // starts the fight; Cleave
        Answer(1, take: false),
        Answer(2, take: false),
        Answer(3, take: true),
        new EndTurnCommand(H),
        Attack(F, H, AttackMode.Unarmed),
        new EndTurnCommand(F),
        new EndTurnCommand(G),
        new DrinkCommand(H, 5),
        new EndTurnCommand(H),
        new EndTurnCommand(F),
        new EndTurnCommand(G),
        new SwapWeaponSetsCommand(H), // the warhammer and the shield
        Attack(H, F), // Push
        Answer(4, take: true),
        new EndTurnCommand(H),
    ];

    private static (GameState Final, List<GameEvent> Events) Play(GameState s, int cut = -1)
    {
        var events = new List<GameEvent>();
        for (int i = 0; i < Script.Length; i++)
        {
            s = i == cut ? Snapshot.Load(Snapshot.Save(s)) : s;
            var r = Engine.Apply(s, Script[i], R);
            Assert.True(r.Ok, $"cut {cut}, command {i}: {r.Error}");
            events.AddRange(r.Events);
            s = r.State;
        }

        return (s, events);
    }

    [Fact]
    public void A_script_from_the_started_state_replays_identically()
    {
        var start = Scene();
        var (final, events) = Play(start);

        // The script did what it says, with the kit's own pieces.
        Assert.Equal([("verb.cleave", H), ("verb.push", H)], events.OfType<VerbFired>().Select(v => (v.Verb, v.Source)));
        Assert.Equal(
            ["item.weapon.greataxe", null, "item.weapon.warhammer"],
            events.OfType<AttackDeclared>().Where(a => a.Role == AttackRole.Primary).Select(a => a.Weapon));
        Assert.Equal(["ability.vanguard.hew", "ability.vanguard.hew"], events.OfType<AbilityCostPaid>().Select(p => p.AbilityId).Where(id => id != "act.attack"));
        Assert.Single(events.OfType<RestCompleted>());
        Assert.Single(events.OfType<CombatStarted>());
        Assert.Equal((5, H), Assert.Single(events.OfType<ItemUsed>().Select(u => (u.Item, u.Unit))));
        Assert.Equal((2, 1, 15), (final.Items[4].Spent, final.Supply, final.Coin));

        var log = CommandLog.Load(new CommandLog(2, [.. Script]).Save());
        var replayed = Replay.Run(Snapshot.Load(Snapshot.Save(start)), log.Commands, R);
        Assert.Equal(Snapshot.Save(final), Snapshot.Save(replayed));

        for (int cut = 0; cut < Script.Length; cut++)
        {
            var again = Play(start, cut);
            Assert.Equal(HeroReplayTests.Canon(events), HeroReplayTests.Canon(again.Events));
            Assert.Equal(Snapshot.Save(final), Snapshot.Save(again.Final));
        }
    }

    /// <summary>The replay a header will make (M1-33): the start again from equal inputs, then the log.</summary>
    [Fact]
    public void Two_starts_play_the_same_script_to_the_same_bytes() =>
        Assert.Equal(StateDigest.Bytes(Play(Scene()).Final), StateDigest.Bytes(Play(Scene()).Final));
}
