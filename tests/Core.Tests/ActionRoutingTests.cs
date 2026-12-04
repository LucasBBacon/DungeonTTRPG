using System.Collections.Immutable;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Content;
using Dungeon.Core.Stats;
using Dungeon.Core.Effects;
using Dungeon.Sim.Tools;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary>
/// M1-14a Task 9 (plan call 4; RR11 2.4 / 6.3, D-23; Review Focus 1): the out-of-combat guarantee. Out of combat, each
/// M1-14 contest or check that does not start a fight is refused <see cref="CommandError.NotInCombat"/> at no cost, and
/// one that does (Shove, grapple or Frighten on a foe) opens the fight and draws only after
/// <see cref="CombatStarted"/>.
/// </summary>
public class ActionRoutingTests
{
    private static readonly UnitId P1 = new(1);
    private static readonly UnitId P2 = new(2);
    private static readonly UnitId E3 = new(3);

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

    private static readonly ImmutableArray<string> Held =
        [Dash, Dodge, DropProne, Frighten, Grapple, Hide, Rally, Search, Shove, ShoveProne];

    private static readonly ContentSet Content =
        ContentLoader.Load(ContentDirectory.Read(Path.Combine(RepoRoot.Find(), "content")));

    private static readonly RulesContext R = RulesContext.Create(Content);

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

    private static StepResult Apply(GameState s, Command c) => Engine.Apply(s, c, R);

    private static UseAbilityCommand Self(UnitId user, string ability) => new(user, ability, new SelfTarget());

    private static UseAbilityCommand On(UnitId user, string ability, UnitId target) => new(user, ability, new UnitsTarget([target]));

    // Every M1-14 use that starts no fight out of combat, with the refusal it gets.
    private static IEnumerable<(Command Command, CommandError Error)> Refused()
    {
        foreach (var id in new[] { Dash, Dodge, DropProne, Hide, Search })
            yield return (Self(P1, id), CommandError.NotInCombat);
        yield return (On(P1, Rally, P1), CommandError.NotInCombat);
        yield return (On(P1, Rally, P2), CommandError.NotInCombat);
        yield return (On(P1, Shove, P2), CommandError.NotInCombat);
        yield return (On(P1, ShoveProne, P2), CommandError.NotInCombat);
        yield return (On(P1, Grapple, P2), CommandError.NotInCombat);
        yield return (On(P1, Frighten, P2), CommandError.InvalidTarget);
        yield return (new EscapeCommand(P1, Skill.Athletics), CommandError.NotInCombat);
        yield return (new EscapeCommand(P1, Skill.Acrobatics), CommandError.NotInCombat);
        yield return (new ReleaseCommand(P1), CommandError.NotInCombat);
    }

    [Fact]
    public void Out_of_combat_each_M1_14_contest_or_check_that_does_not_start_a_fight_leaves_the_combat_counter_unchanged()
    {
        // RR11 6.3 verbatim, over every action plus Escape and Release: refused at no cost.
        var s = Calm();
        var digest = StateDigest.Bytes(s);
        foreach (var (command, error) in Refused())
        {
            var r = Apply(s, command);
            Assert.Equal(error, r.Error);
            Assert.Same(s, r.State);
            Assert.Empty(r.Events);
            Assert.Equal(digest, StateDigest.Bytes(r.State));
            Assert.Equal(s.Rng.Combat.Counter, r.State.Rng.Combat.Counter);
            Assert.Equal(s.Tick, r.State.Tick);
            Assert.Null(r.State.Combat);
        }
    }

    [Fact]
    public void A_Shove_grapple_or_Frighten_on_a_foe_out_of_combat_opens_and_draws_after_CombatStarted()
    {
        var s = Calm();
        var begun = Turns.BeginCombat(R, s).Next;
        foreach (var id in new[] { Shove, ShoveProne, Grapple, Frighten })
        {
            var r = Apply(s, On(P1, id, E3));
            Assert.True(r.Ok, id + ": " + r.Error);
            Assert.IsType<CombatStarted>(r.Events[0]);
            int started = 0;
            int contested = r.Events.IndexOf(r.Events.OfType<SkillContested>().Single());
            Assert.True(started < contested, id);
            Assert.NotNull(r.State.Combat);
            Assert.True(r.State.Rng.Combat.Counter > begun.Rng.Combat.Counter, id);
        }
    }

    [Fact]
    public void No_M1_14_command_out_of_combat_leaves_a_combatOnly_instance()
    {
        // Each refused use leaves the state as it was: no Dodging or other fight-only instance appears out of combat.
        var s = Calm();
        foreach (var (command, _) in Refused())
            Assert.Empty(Apply(s, command).State.Effects);
    }
}
