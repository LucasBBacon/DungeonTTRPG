using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Xunit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// The <c>Replan</c> ruling for Raise (M1-17f-1 Task 5; lead's call 15; closes the RM 17e carry "the <c>Replan</c> guard
/// trips by design on Raise"). A suspended weapon attack's resume must meet the target its frame recorded; Raise moves
/// the target's AC, but it cannot change during a suspension, because every command but the answer is refused
/// <see cref="CommandError.DecisionPending"/>. So a raised target suspends and resumes (live and across a save), and only
/// a hand edit of the bit trips the guard (the positive control). The <see cref="WeaponFrameTests"/> scene: the hero H
/// attacks its ally A, who holds the shield ward on ask me, is exposed and holds <see cref="RaiseTests.TollTakers"/> in
/// set A's off hand (shield-trained by default, no armour), its budget raised after the fight starts; a tough foe F
/// stands far off. Pin: passes once it compiles; control: <see cref="A_hand_cleared_Raise_mid_suspension_throws"/>.
/// </summary>
public class RaiseReplanTests
{
    private static readonly UnitId H = new(1);
    private static readonly UnitId A = new(2);
    private static readonly UnitId F = new(3);

    private const string Longsword = "item.weapon.longsword";

    private static readonly RulesContext R = RulesWith([AbilityFixtures.Reaction(AbilityFixtures.ShieldWard, ReactionTrigger.AttackRoll, null)]);

    private static readonly GridMap Open = GridMap.Parse(
        "........",
        "........",
        "........");

    // A's budget with Raised set to `raised`.
    private static GameState WithRaised(GameState s, bool raised) =>
        s with { Units = [.. s.Units.Select(u => u.Id == A ? u with { Budget = u.Budget with { Raised = raised } } : u)] };

    // The hero at (0,0) with a longsword, the ally at (1,0) holding the asking shield ward and the Toll-Taker's Shield,
    // exposed, the foe at (7,2); in a fight on the hero's turn, the ally raised when `raised` (set after the fight starts:
    // FightReady writes fresh budgets).
    private static GameState Scene(bool raised = true)
    {
        var plain = Hero(2, 1, 0);
        var ally = plain with
        {
            Abilities = [.. plain.Abilities.Append(AbilityFixtures.ShieldWard).Order(StringComparer.Ordinal)],
            Reactions = [new ReactionSetting(AbilityFixtures.ShieldWard, ReactionMode.AskMe)],
        };
        var s = GameState.Create(Open, [Hero(1, 0, 0, str: 2), ally, ToughFoe(3, 7, 2)], 7);
        s = Arm(R, s, H, Longsword);
        s = Arm(R, s, A, null, RaiseTests.TollTakers);
        s = Give(s, A, AbilityFixtures.Exposed);
        s = InFight(s, H, A, F);
        return raised ? WithRaised(s, true) : s;
    }

    private static StepResult Ok(GameState s, Command command)
    {
        var r = Engine.Apply(s, command, R);
        Assert.True(r.Ok, r.Error.ToString());
        return r;
    }

    private static AnswerDecisionCommand Answer(GameState s, bool take) =>
        new(s.Pending!.Id, take ? Resolution.Take : Resolution.Decline);

    // The hero's attack on the ally, suspended on the ward ask.
    private static StepResult Asked(GameState s)
    {
        var r = Ok(s, Command(H, A));
        Assert.NotNull(r.State.Resolution);
        Assert.NotNull(r.State.Pending);
        return r;
    }

    // An event as text, a damage roll's parts written out (the record compares its arrays by reference).
    private static string Describe(GameEvent e) => e is DamageRolled d
        ? $"DamageRolled {d.Target} {d.Roll.Crit} " + string.Join("; ", d.Roll.Parts.Select(p => $"{p.Part} [{string.Join(",", p.Faces)}] {p.Raw}"))
        : e.ToString();

    // (a) A raised target's frame records the raised AC, and both answers resume.
    [Fact]
    public void A_raised_target_suspends_and_resumes_on_both_answers()
    {
        var s = Scene();
        Assert.True(s.FindUnit(A)!.Budget.Raised);
        long raised = Armour.AC(R, s, A, AcAttack.Plain);
        Assert.Equal(checked(Armour.AC(R, WithRaised(s, false), A, AcAttack.Plain) + Armour.RaiseBonus), raised);

        var asked = Asked(s).State;
        Assert.Equal(raised, asked.Resolution!.Setup.Target);

        foreach (bool take in new[] { false, true })
        {
            var r = Ok(asked, Answer(asked, take));
            Assert.Null(r.State.Resolution);
            Assert.Single(r.Events.OfType<AttackRolled>());
        }
    }

    // (b) A save in the middle of the suspension carries the bit, and both answers resume from the loaded state as from
    // the original.
    [Fact]
    public void Save_and_load_across_a_suspension_on_a_raised_target()
    {
        var asked = Asked(Scene()).State;

        var json = Snapshot.Save(asked);
        Assert.Contains("\"raised\":true", json, StringComparison.Ordinal);
        var loaded = Snapshot.Load(json);
        Assert.Equal(json, Snapshot.Save(loaded));
        Assert.Equal(StateDigest.Of(asked), StateDigest.Of(loaded));
        Assert.True(loaded.FindUnit(A)!.Budget.Raised);

        foreach (bool take in new[] { false, true })
        {
            var answer = Answer(asked, take);
            var fromOriginal = Ok(asked, answer);
            var fromLoaded = Ok(loaded, answer);
            Assert.Equal(StateDigest.Of(fromOriginal.State), StateDigest.Of(fromLoaded.State));
            Assert.Equal(fromOriginal.Events.Select(Describe), fromLoaded.Events.Select(Describe));
        }
    }

    // (c) Lead's call 15's premise (Engine's DecisionPending gate): while the ask is open, the raised reactor cannot
    // Raise again or swap away its shield, and the attacker cannot end its turn; each is refused with the state unchanged.
    // Pin: passes at HEAD; control: the same Raise on the unsuspended scene is not DecisionPending.
    [Fact]
    public void Raise_while_a_decision_is_pending_is_refused()
    {
        var asked = Asked(Scene()).State;
        var digest = StateDigest.Of(asked);

        Command[] commands =
        [
            new UseAbilityCommand(A, RaiseTests.Raise, new SelfTarget()),
            new SwapWeaponSetsCommand(A),
            new EndTurnCommand(H),
        ];
        foreach (var command in commands)
        {
            var r = Engine.Apply(asked, command, R);
            Assert.Equal(CommandError.DecisionPending, r.Error);
            Assert.Same(asked, r.State);
            Assert.Empty(r.Events);
            Assert.Equal(digest, StateDigest.Of(r.State));
        }

        // Control: with no decision pending, the same Raise is refused for another reason (not A's turn), never
        // DecisionPending.
        Assert.NotEqual(CommandError.DecisionPending, Engine.Apply(Scene(), commands[0], R).Error);
    }

    // (d) The positive control: a hand edit of the bit alone, with the shield left in hand (the frame recorded the
    // raised AC) trips the guard on both answers, through a save and load.
    [Fact]
    public void A_hand_cleared_Raise_mid_suspension_throws()
    {
        var asked = Asked(Scene()).State;
        var loaded = Snapshot.Load(Snapshot.Save(WithRaised(asked, false)));
        Assert.False(loaded.FindUnit(A)!.Budget.Raised);

        foreach (bool take in new[] { false, true })
        {
            var e = Assert.Throws<InvalidOperationException>(() => Engine.Apply(loaded, Answer(loaded, take), R));
            Assert.Contains("its plan now meets", e.Message, StringComparison.Ordinal);
        }
    }
}
