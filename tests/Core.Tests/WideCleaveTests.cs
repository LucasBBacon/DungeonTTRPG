using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

// The class shares its name with its namespace, so name it explicitly inside this namespace.
using Conditions = Dungeon.Core.Conditions.Conditions;
using ConditionInsert = Dungeon.Core.Conditions.ConditionInsert;

/// <summary>
/// M1-16e-2 Task 4, Wide Cleave b1 (W 18.4; lead's calls 11 and 21; owner answers 3 and 4): while Cleave is on, a
/// Wolfcleaver's second target is the first candidate around the anchor in row-major order, then the first around the
/// wielder in row-major order, with the same filters (another faction, not Hidden, seen, in reach, a participant). The
/// hero (1, Strength 1, so the heavy greataxe is not Strained) at (1,1) with Wolfcleaver; the primary (2) at (2,1), an
/// exposed tough foe unless named; the candidate (3) an exposed tough foe at (0,1), next to the hero only, unless named.
/// In a fight on the hero's turn, every unit in the order unless named.
/// </summary>
public class WideCleaveTests
{
    private static readonly UnitId H = new(1);
    private static readonly UnitId F = new(2);
    private static readonly UnitId X = new(3);
    private static readonly UnitId Y = new(4);

    private const string Wolfcleaver = "item.weapon.wolfcleaver";
    private const string Greataxe = "item.weapon.greataxe";

    private static readonly RulesContext R = RulesWith([AbilityFixtures.Opportunity()]);

    private static readonly GridMap Open = GridMap.Parse(
        "........",
        "........",
        "........",
        "........");

    /// <summary>Walls at (1,0) and (0,1): the hero at (1,1) cannot see (0,0) through the diagonal crack.</summary>
    private static readonly GridMap Cracked = GridMap.Parse(
        ".#......",
        "#.......",
        "........",
        "........");

    // The hero (Strength `str`) armed with `weapon`, F (or `primary`) and the candidates `others`, every foe exposed. In a
    // fight on the hero's turn, every unit in the order but `outOfOrder`.
    private static GameState Scene(
        ulong seed, Unit[] others, string weapon = Wolfcleaver, int str = 1, Unit? primary = null, GridMap? map = null,
        UnitId? outOfOrder = null)
    {
        Unit[] units = [Hero(1, 1, 1, str: str), primary ?? ToughFoe(2, 2, 1), .. others];
        var s = GameState.Create(map ?? Open, units, seed);
        s = Arm(R, s, H, weapon);
        if (weapon == Wolfcleaver)
        {
            // M1-16e-3: Forestroke spent so the row isolates Wide Cleave.
            s = SpendForestroke(s);
        }

        foreach (var unit in units.Where(u => u.Faction == Faction.Enemy))
        {
            s = Give(s, unit.Id, AbilityFixtures.Exposed);
        }

        return InFight(s, [.. units.Select(u => u.Id).Where(id => id != outOfOrder)]);
    }

    // The hero's main-hand Forestroke pool spent (the fixture fight, ItemFixtures.Fight, runs no refill).
    private static GameState SpendForestroke(GameState s) =>
        ChargeFixtures.Spend(s, H, Inventory.At(s, new WeaponSetSlot(H, WeaponSetId.A, Hand.Main))!.Id, PropertyRules.ForestrokeId);

    private static Unit[] AtWest => [ToughFoe(3, 0, 1)];

    private static StepResult Strike(GameState s, RulesContext? rules = null, bool decline = false) =>
        Engine.Apply(s, new UseAbilityCommand(H, Attack, new UnitsTarget([F]), null, decline), rules ?? R);

    private static AttackResult? RollOn(StepResult r, UnitId target) =>
        r.Events.OfType<AttackRolled>().FirstOrDefault(a => a.Target == target)?.Result;

    private static bool PrimaryHit(StepResult r) => r.Ok && RollOn(r, F) is { Hit: true };

    private static UnitId? CleaveTarget(StepResult r) =>
        r.Events.OfType<AttackDeclared>().SingleOrDefault(d => d.Role == AttackRole.Cleave)?.Target;

    // The hero's act.attack plan on F, on `s`.
    private static AttackPlan PlanOn(GameState s, RulesContext? rules = null, bool decline = false) =>
        WeaponAttack.Plan(rules ?? R, s, H, (rules ?? R).Ability(Attack), AttackMode.Melee, F, declineVerb: decline);

    // CleaveCandidate around F's square (2,1), with the plan's item and verb, as resolution reads it.
    private static UnitId? Candidate(GameState s, RulesContext? rules = null, bool decline = false)
    {
        var plan = PlanOn(s, rules, decline);
        return WeaponAttack.CleaveCandidate(rules ?? R, s, H, (rules ?? R).Ability(Attack), F, new GridPos(2, 1), plan.Source.Item, plan.Verb);
    }

    private static void AssertUnstrained(GameState s) =>
        Assert.False(Weapons.IsStrained(R, s, H, R.FindItem(Wolfcleaver)!));

    [Fact]
    public void A_Wolfcleaver_cleaves_a_hostile_adjacent_only_to_the_wielder()
    {
        GameState Make(ulong seed) => Scene(seed, AtWest);
        ulong seed = SeedWhere(Make, x => Strike(x), PrimaryHit);
        var s = Make(seed);
        AssertUnstrained(s);
        Assert.Equal(2, GridPos.Distance(s.FindUnit(X)!.Pos, s.FindUnit(F)!.Pos));
        var plan = PlanOn(s);
        Assert.Equal(TurnKeys.Cleave, plan.Verb?.Id);
        Assert.True(WeaponAttack.WideCleaveFor(R, plan.Source.Item, plan.Verb));
        Assert.Equal(X, Candidate(s));

        var r = Strike(s);
        Assert.True(PrimaryHit(r));
        Assert.Equal(X, CleaveTarget(r));
        Assert.Single(r.Events.OfType<VerbFired>(), v => v.Verb == TurnKeys.Cleave);

        // Control: a plain greataxe on the same scene and seed declares no Cleave (X is beside the wielder only).
        var plain = Scene(seed, AtWest, Greataxe);
        var p = Strike(plain);
        Assert.True(PrimaryHit(p));
        Assert.Null(CleaveTarget(p));
        Assert.Null(Candidate(plain));
    }

    // Lead's call 11's worked example: A (0,0) is beside the wielder only, B (2,2) beside the anchor. One merged
    // row-major walk would take A; the anchor ring comes first, so B. Pin: passes at HEAD (the anchor ring alone gives
    // B); the positive control is The_wielder_ring_is_row_major.
    [Fact]
    public void The_anchor_ring_wins_over_the_wielder_ring()
    {
        GameState Make(ulong seed) => Scene(seed, [ToughFoe(3, 0, 0), ToughFoe(4, 2, 2)]);
        var s = Make(SeedWhere(Make, x => Strike(x), PrimaryHit));
        AssertUnstrained(s);
        Assert.Equal(Y, Candidate(s));

        var r = Strike(s);
        Assert.True(PrimaryHit(r));
        Assert.Equal(Y, CleaveTarget(r));
        Assert.DoesNotContain(r.Events, e => e is AttackRolled a && a.Target == X);
    }

    [Fact]
    public void The_wielder_ring_is_row_major()
    {
        // (0,2) is the lower-left of (0,0) around the wielder: (0,0) comes first, though Y's id is the larger there.
        GameState Make(ulong seed) => Scene(seed, [ToughFoe(3, 0, 2), ToughFoe(4, 0, 0)]);
        var s = Make(SeedWhere(Make, x => Strike(x), PrimaryHit));
        AssertUnstrained(s);
        Assert.Equal(Y, Candidate(s));

        var r = Strike(s);
        Assert.True(PrimaryHit(r));
        Assert.Equal(Y, CleaveTarget(r));
    }

    [Fact]
    public void A_kill_cleaves_into_the_wielder_ring()
    {
        GameState Make(ulong seed) => Scene(seed, AtWest, primary: Foe(2, 2, 1) with { Hp = 1 });
        var s = Make(SeedWhere(Make, x => Strike(x), PrimaryHit));
        AssertUnstrained(s);

        var r = Strike(s);
        Assert.True(PrimaryHit(r));
        Assert.Null(r.State.FindUnit(F));
        Assert.Contains(r.Events, e => e is UnitDied d && d.Unit == F);
        Assert.Equal(X, CleaveTarget(r));
    }

    public static TheoryData<string> Exclusions => ["ally", "hidden", "nonParticipant", "unseen"];

    // Pin: passes at HEAD (the wielder ring is not walked there); the positive control is
    // A_Wolfcleaver_cleaves_a_hostile_adjacent_only_to_the_wielder.
    [Theory]
    [MemberData(nameof(Exclusions))]
    public void Wielder_ring_exclusions_match_the_anchor_ring(string row)
    {
        GameState Make(ulong seed)
        {
            var s = row switch
            {
                "ally" => Scene(seed, [Hero(3, 0, 1, str: 1)]),
                "nonParticipant" => Scene(seed, AtWest, outOfOrder: X),
                "unseen" => Scene(seed, [ToughFoe(3, 0, 0)], map: Cracked),
                _ => Scene(seed, AtWest),
            };

            return row == "hidden" ? Conditions.Insert(R, s, Conditions.HiddenId, X, new EffectSource(X), ConditionInsert.None).Next : s;
        }

        var s = Make(SeedWhere(Make, x => Strike(x), PrimaryHit));
        AssertUnstrained(s);
        switch (row)
        {
            case "ally":
                Assert.Equal(s.FindUnit(H)!.Faction, s.FindUnit(X)!.Faction);
                break;
            case "hidden":
                Assert.True(Conditions.HoldsHidden(s, X));
                break;
            case "nonParticipant":
                Assert.DoesNotContain(X, s.Combat!.Order);
                break;
            default:
                Assert.False(Sight.CanSee(s.Map, new GridPos(1, 1), new GridPos(0, 0)));
                break;
        }

        Assert.True(WeaponAttack.WideCleaveFor(R, PlanOn(s).Source.Item, PlanOn(s).Verb));
        Assert.Null(Candidate(s));
        var r = Strike(s);
        Assert.True(PrimaryHit(r));
        Assert.Null(CleaveTarget(r));
    }

    // X at (3,0) is beside F, 2 squares from the wielder: out of the greataxe's reach 1. Pin: passes at HEAD.
    [Fact]
    public void A_distance_2_candidate_stays_out_of_reach()
    {
        GameState Make(ulong seed) => Scene(seed, [ToughFoe(3, 3, 0)]);
        var s = Make(SeedWhere(Make, x => Strike(x), PrimaryHit));
        AssertUnstrained(s);
        Assert.Equal(2, GridPos.Distance(s.FindUnit(X)!.Pos, s.FindUnit(H)!.Pos));
        Assert.Null(Candidate(s));

        var r = Strike(s);
        Assert.True(PrimaryHit(r));
        Assert.Null(CleaveTarget(r));
    }

    public static TheoryData<string> VerbOff => ["declined", "untrained", "strained"];

    // A signature is off when its verb is (W 18.4 :1872-1873). Pin: passes at HEAD; the positive control is
    // A_Wolfcleaver_cleaves_a_hostile_adjacent_only_to_the_wielder.
    [Theory]
    [MemberData(nameof(VerbOff))]
    public void Wide_Cleave_is_off_with_the_verb(string row)
    {
        bool decline = row == "declined";
        var rules = row == "untrained" ? R.WithUntrainedUnits([H]) : R;
        int str = row == "strained" ? 0 : 1;
        GameState Make(ulong seed) => Scene(seed, AtWest, str: str);
        var s = Make(SeedWhere(Make, x => Strike(x, rules, decline), PrimaryHit));
        Assert.Equal(row == "strained", Weapons.IsStrained(rules, s, H, rules.FindItem(Wolfcleaver)!));

        var plan = PlanOn(s, rules, decline);
        Assert.Null(plan.Verb);
        Assert.False(WeaponAttack.WideCleaveFor(rules, plan.Source.Item, plan.Verb));
        Assert.Null(Candidate(s, rules, decline));

        var r = Strike(s, rules, decline);
        Assert.True(PrimaryHit(r));
        Assert.Null(CleaveTarget(r));
    }

    // W 18.4 has no own-turn limit: the hero's OA on F leaving its zone (F steps E from (2,1)) cleaves X at (0,1),
    // beside the wielder only.
    [Fact]
    public void An_OA_Wolfcleaver_cleaves_the_wielder_ring()
    {
        GameState Make(ulong seed)
        {
            var units = new[] { Reacting(Hero(1, 1, 1, str: 1)), Foe(2, 2, 1) with { Hp = 1 }, ToughFoe(3, 0, 1) };
            var s = GameState.Create(Open, units, seed);
            s = Arm(R, s, H, Wolfcleaver);

            // M1-16e-3: Forestroke spent so the row isolates Wide Cleave.
            s = SpendForestroke(s);
            s = Give(Give(s, F, AbilityFixtures.Exposed), X, AbilityFixtures.Exposed);
            return InFight(s, F, H, X);
        }

        StepResult Away(GameState x) => Engine.Apply(x, new MoveCommand(F, Direction.E), R);
        var s = Make(SeedWhere(Make, Away, x => x.Ok && RollOn(x, F) is { Hit: true }));
        AssertUnstrained(s);
        Assert.Equal(F, s.Combat!.CurrentUnit);

        var r = Away(s);
        Assert.True(r.Ok, r.Error.ToString());
        Assert.Equal(AttackRole.Opportunity, Opportunity(r, H).Role);
        Assert.Equal(X, CleaveTarget(r));
        Assert.Single(r.Events.OfType<VerbFired>(), v => v.Verb == TurnKeys.Cleave);
    }
}
