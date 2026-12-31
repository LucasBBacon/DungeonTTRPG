using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// M1-16b-2 Task 16 (ruling 4; owner answer 2; the owner's 2026-12-09 answer on plan call 19; plan call 17): a
/// <see cref="DecisionKind.OnHit"/> decision holds a frame with no reaction window, the post-window setup and roll that
/// hit, and the user's <c>onHit</c> ability as its candidate; the load checks it apart from a reaction's. Nothing raises
/// one until Task 17, so the state is built by hand (<see cref="OnHitPending"/>).
/// </summary>
public class OnHitFrameTests
{
    private static readonly UnitId H = new(1);
    private static readonly UnitId F = new(2);

    private const string Dagger = "item.weapon.dagger";

    private static readonly RulesContext R = RulesWith([OnHitFixture]);

    // The opener's charge: the action its attack closed, no turn pools.
    private static readonly OpenerCharge Charge = new(new TurnBudget(0, 1, false, false, false, false), []);

    /// <summary>
    /// A valid OnHit state: the hero (1, at (0,1)) holds <c>act.attack</c>, a dagger and <see cref="OnHitId"/>, and holds
    /// the turn; the foe (2, at (1,1)) is exposed. The decision asks the hero, on its square, with options
    /// <c>[0, 1]</c>; the frame has no window, a setup and roll that hit, the candidate <see cref="OnHitId"/>, mode
    /// <see cref="AttackMode.Melee"/>, the dagger's instance and Strength. With <paramref name="beforeRound1"/>, the fight
    /// is held before round 1 with the foe first in the order and the hero marked as the opener. With
    /// <paramref name="foe"/>, the user is an enemy, unarmed (enemies hold no items).
    /// </summary>
    internal static GameState OnHitPending(bool beforeRound1 = false, bool foe = false)
    {
        var plain = Hero(1, 0, 1, str: 2);
        var hero = (foe ? ToughFoe(1, 0, 1) : plain) with
        {
            Abilities = [.. plain.Abilities.Append(OnHitId).Order(StringComparer.Ordinal)],
            Budget = Charge.Charged,
        };
        var s = GameState.Create(GridMap.Parse("....", "....", "...."), [hero, ToughFoe(2, 1, 1)], 7);
        s = Give(foe ? s : Arm(R, s, H, Dagger), F, AbilityFixtures.Exposed);
        s = beforeRound1
            ? s with { Combat = new CombatState([F, H], 0, 1, BeforeRound1: true), FightCount = s.FightCount + 1 }
            : InFight(s, H, F);
        if (beforeRound1)
        {
            s = s with { Units = s.Units.SetItem(0, s.Units[0] with { Opener = Charge }) };
        }

        int? weapon = foe ? null : Inventory.At(s, new WeaponSetSlot(H, WeaponSetId.A, Hand.Main))!.Id;
        var frame = new AbilityFrame(
            H, Attack, new UnitsTarget([F]), [F], 0, null, new ContestSetup(5, 10, RollMode.Normal),
            new D20Roll(RollMode.Normal, 12, null), OnHitId, null, [], true,
            foe ? AttackMode.Unarmed : AttackMode.Melee, weapon, Ability.Strength);
        return s with
        {
            Pending = new PendingDecision(new DecisionId(s.NextDecisionId), H, DecisionKind.OnHit, [0, 1], hero.Pos),
            NextDecisionId = s.NextDecisionId + 1,
            Resolution = frame,
        };
    }

    private static void AssertRoundTrips(GameState s)
    {
        string json = Snapshot.Save(s);
        Assert.Contains("\"kind\":\"OnHit\"", json);
        Assert.Contains("\"window\":null", json);
        var loaded = Snapshot.Load(json);
        Assert.Equal(json, Snapshot.Save(loaded));
        Assert.Equal(StateDigest.Of(s), StateDigest.Of(loaded));
    }

    [Fact]
    public void A_hand_built_OnHit_state_loads_and_round_trips()
    {
        var s = OnHitPending();
        Assert.NotNull(R.Ability(OnHitId));
        Assert.Equal(DecisionKind.OnHit, s.Pending!.Kind);
        Assert.Null(s.Resolution!.Window);
        AssertRoundTrips(s);
    }

    /// <summary>Every list of options that the first question may have loads as it was saved (M1-21e: 3 joins them).</summary>
    [Theory]
    [InlineData(0, 1)]
    [InlineData(0, 2)]
    [InlineData(0, 3)]
    [InlineData(0, 1, 2)]
    [InlineData(0, 1, 3)]
    [InlineData(0, 2, 3)]
    [InlineData(0, 1, 2, 3)]
    public void Each_list_of_options_loads(params int[] options)
    {
        var s = OnHitPending();
        var hero = s.FindUnit(H)! with { Class = new UnitClass("class.vanguard"), Momentum = new Momentum(F, Momentum.Fresh) };
        s = s with { Units = s.Units.SetItem(0, hero), Pending = s.Pending! with { Options = [.. options] } };
        AssertRoundTrips(s);
        Assert.Equal(options, Snapshot.Load(Snapshot.Save(s)).Pending!.Options);
    }

    [Fact]
    public void A_marker_with_an_OnHit_decision_loads()
    {
        var s = OnHitPending(beforeRound1: true);
        Assert.True(s.Combat!.BeforeRound1);
        Assert.NotNull(s.FindUnit(H)!.Opener);
        AssertRoundTrips(s);
    }

    // M1-16e-3 lead's call 20: the load holds no rules, so a candidate the user does not hold may be a grant of the
    // frame's weapon while that weapon is in a hand of the user's active set (the runtime re-checks the grant, Task 6b).
    [Fact]
    public void A_candidate_the_user_does_not_hold_loads_when_its_weapon_is_in_hand()
    {
        var s = OnHitPending();
        Assert.DoesNotContain("test.other", s.FindUnit(H)!.Abilities);
        Assert.Equal(WeaponSetId.A, s.FindUnit(H)!.ActiveSet);
        Assert.Equal(new WeaponSetSlot(H, WeaponSetId.A, Hand.Main), Inventory.Find(s, s.Resolution!.Weapon!.Value)!.Location);
        AssertRoundTrips(s with { Resolution = s.Resolution with { Candidate = "test.other" } });
    }

    [Fact]
    public void A_candidate_the_user_does_not_hold_is_refused_when_its_weapon_is_in_the_pack()
    {
        var s = OnHitPending();
        string json = Snapshot.Save(s with { Resolution = s.Resolution! with { Candidate = "test.other" } });
        const string Hand = "\"location\":{\"kind\":\"weaponSet\",\"unit\":1,\"set\":\"A\",\"hand\":\"Main\"}";
        Assert.Contains(Hand, json);
        string broken = json.Replace(Hand, "\"location\":{\"kind\":\"pack\",\"unit\":1,\"index\":0}", StringComparison.Ordinal);

        var ex = Assert.Throws<SnapshotFormatException>(() => Snapshot.Load(broken));
        Assert.Contains("does not hold 'test.other'", ex.Message, StringComparison.Ordinal);
        Assert.Contains("is not in a hand of its active set", ex.Message, StringComparison.Ordinal);
    }

    // Before round 1 (no unit holds the turn), the hero without its opener mark, the fight's order `order`.
    private static GameState NotOpener(GameState s, UnitId[] order) => s with
    {
        Units = s.Units.SetItem(0, s.Units[0] with { Opener = null }),
        Combat = s.Combat! with { Order = [.. order] },
    };

    // Each breach and a fragment of the refusal it must give, so a row cannot pass on another check.
    public static TheoryData<string, string> BadRows => new()
    {
        { "no frame", "on-hit decision is pending with no suspended ability use" },
        { "a window", "no reaction window and no save difficulty" },
        { "a save difficulty", "no reaction window and no save difficulty" },
        { "no attack mode", "holds an attack mode" },
        { "a miss", "setup and roll must hit" },
        { "a decision for another unit", "must name the user 1" },
        { "a source off the user's square", "must name the user 1" },
        { "a user without the candidate", "does not hold 'test.other', and its frame names no weapon" },
        { "a user with neither the turn nor the opener", "neither holds the turn nor is the opener" },
        { "a foe user", "only the party is asked" },
        { "three options", "holds no momentum on the unit it hit" },
        { "options out of order", "on-hit decision's options are 0 (decline) and one or more of" },
        { "an option twice", "on-hit decision's options are 0 (decline) and one or more of" },
        { "a decline alone", "on-hit decision's options are 0 (decline) and one or more of" },
        { "an unknown option", "on-hit decision's options are 0 (decline) and one or more of" },
        { "a take without a decline", "on-hit decision's options are 0 (decline) and one or more of" },
        { "Practised Hand without a class", "offers Practised Hand, but the user 1 has no class" },
        { "a Moving frame", "a step is suspended with no reaction decision pending" },
        { "before round 1, a user who is not the opener", "neither holds the turn nor is the opener" },
        { "before round 1, a user first in the order who is not the opener", "neither holds the turn nor is the opener" },
        { "a Reaction decision on a frame with no window", "unknown reaction window" },
    };

    [Theory]
    [MemberData(nameof(BadRows))]
    public void Bad_OnHit_frames_are_format_errors(string bad, string message)
    {
        var s = OnHitPending();
        string json = Snapshot.Save(s);
        string Edit(string find, string replace)
        {
            Assert.Contains(find, json);
            return json.Replace(find, replace, StringComparison.Ordinal);
        }

        var frame = s.Resolution!;
        string broken = bad switch
        {
            "no frame" => Snapshot.Save(s with { Resolution = null }),
            "a window" => Edit("\"window\":null", "\"window\":\"AttackRoll\""),
            "a save difficulty" => Edit("\"saveDifficulty\":null", "\"saveDifficulty\":12"),
            "no attack mode" => Snapshot.Save(s with { Resolution = frame with { Mode = null, Weapon = null, AttackAbility = null } }),
            "a miss" => Edit("\"roll\":{\"mode\":\"Normal\",\"first\":12,", "\"roll\":{\"mode\":\"Normal\",\"first\":4,"),
            "a decision for another unit" => Edit("\"pending\":{\"id\":1,\"unit\":1,", "\"pending\":{\"id\":1,\"unit\":2,"),
            "a source off the user's square" => Edit("\"options\":[0,1],\"x\":0,\"y\":1}", "\"options\":[0,1],\"x\":0,\"y\":2}"),
            // M1-16e-3 lead's call 20: a weapon in a hand of the active set would make the candidate a possible grant, so
            // the weapon is cleared.
            "a user without the candidate" => Snapshot.Save(s with { Resolution = frame with { Candidate = "test.other", Weapon = null } }),
            "a user with neither the turn nor the opener" => Edit("\"current\":0,", "\"current\":1,"),
            "a foe user" => Snapshot.Save(OnHitPending(foe: true)),
            "three options" => Edit("\"options\":[0,1],", "\"options\":[0,1,2],"),
            "options out of order" => Edit("\"options\":[0,1],", "\"options\":[0,2,1],"),
            "an option twice" => Edit("\"options\":[0,1],", "\"options\":[0,1,1],"),
            "a decline alone" => Edit("\"options\":[0,1],", "\"options\":[0],"),
            "an unknown option" => Edit("\"options\":[0,1],", "\"options\":[0,4],"),
            "Practised Hand without a class" => Edit("\"options\":[0,1],", "\"options\":[0,3],"),
            "a take without a decline" => Edit("\"options\":[0,1],", "\"options\":[1,2],"),
            "before round 1, a user who is not the opener" => Snapshot.Save(NotOpener(OnHitPending(beforeRound1: true), [F, H])),
            "before round 1, a user first in the order who is not the opener" =>
                Snapshot.Save(NotOpener(OnHitPending(beforeRound1: true), [H, F])),
            "a Reaction decision on a frame with no window" => Edit("\"kind\":\"OnHit\"", "\"kind\":\"Reaction\""),
            "a Moving frame" => Snapshot.Save(s with
            {
                Resolution = null,
                Moving = new MoveFrame(H, Direction.E, false, F, OnHitId, []),
            }),
            _ => throw new ArgumentException(bad),
        };

        // The unbroken state loads, so each failure is the breach's own.
        Snapshot.Load(json);
        var ex = Assert.Throws<SnapshotFormatException>(() => Snapshot.Load(broken));
        Assert.Contains(message, ex.Message, StringComparison.Ordinal);
    }
}
