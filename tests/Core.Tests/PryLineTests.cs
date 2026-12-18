using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Content;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// M1-17b Task 7 (lead's calls 12 and 13; Review Focus 4): Pry's preview line and its <see cref="VerbFired"/>. The line
/// (<c>verb.pry</c>) shows only when the plan dropped a shield part (<see cref="AttackPlan.Pried"/> &gt; 0): chance 1, no
/// parts, an expected damage of 0, and its <see cref="VerbPreview.Setup"/> the unpried setup, whose target is the visible
/// AC; it comes after Aim's or Lunge's and before Parry's. The event is <c>VerbFired(verb.pry, Applied)</c> on the target,
/// through <c>Resolution.Qualified</c>, on a hit and on a miss. The fixture is <see cref="PryTests"/>': H (1) is a party
/// hero at L1, Strength 2, at (0,0), with <c>item.weapon.flail</c> in set A's main hand; F (2) is a tough enemy at L1,
/// Dex 0, at (1,0), seeded through <see cref="ItemFixtures.Seed"/> with chain mail and the shield in set A's off hand, so
/// <c>VisibleAC(F) == 18</c> and <c>ShieldPart(F) == 2</c>. In a fight on H's turn.
/// </summary>
public class PryLineTests
{
    private static readonly UnitId H = new(1);
    private static readonly UnitId F = new(2);

    private const string Flail = "item.weapon.flail";
    private const string Longsword = "item.weapon.longsword";

    private static readonly RulesContext R = RulesWith(
        [AbilityFixtures.Definitions.Single(a => a.Id == AbilityFixtures.Strike), AbilityFixtures.Opportunity()],
        ItemFixtures.Repository());

    private static readonly GridMap Open = GridMap.Parse(
        "......",
        "......",
        "......");

    // F: a tough enemy at L1 at (1,0), Dex 0, holding act.attack, with `reactions`.
    private static Unit Target(params ReactionSetting[] reactions) =>
        ToughFoe(2, 1, 0) with
        {
            Stats = Fixtures.EnemyStats with { TableHp = 60, Abilities = Fixtures.Stats.Abilities.With(Ability.Dexterity, 0) },
            Abilities = [Attack],
            Reactions = [.. reactions],
        };

    // F's gear: chain mail, and the shield in `shieldSet`'s off hand (none when null); `main` in set A's main hand.
    private static GameState Gear(RulesContext rules, GameState s, WeaponSetId? shieldSet, string? main = null)
    {
        var items = new List<(string, ItemLocation, int)> { (ItemFixtures.ChainMail, new ArmourSlot(F), 1) };
        if (main is not null)
        {
            items.Add((main, new WeaponSetSlot(F, WeaponSetId.A, Hand.Main), 1));
        }

        if (shieldSet is { } set)
        {
            items.Add((ItemFixtures.Shield, new WeaponSetSlot(F, set, Hand.Off), 1));
        }

        return ItemFixtures.Seed(rules, s, [.. items]).State;
    }

    // H with the flail against F (its shield in `shieldSet`), `extra` after them (M1-17e Task 4), in a fight on H's turn.
    private static GameState Scene(
        RulesContext rules, WeaponSetId? shieldSet = WeaponSetId.A, ulong seed = 7, string? fMain = null, Unit? extra = null,
        params ReactionSetting[] reactions)
    {
        Unit[] units = extra is null ? [Hero(1, 0, 0, str: 2), Target(reactions)] : [Hero(1, 0, 0, str: 2), Target(reactions), extra];
        var s = GameState.Create(Open, units, seed);
        s = Arm(rules, s, H, Flail);
        s = Gear(rules, s, shieldSet, fMain);
        return extra is null ? InFight(s, H, F) : InFight(s, H, F, extra.Id);
    }

    private static TargetPreview PreviewOf(RulesContext rules, GameState s)
    {
        var preview = AbilityUse.Preview(rules, s, H, Attack, new UnitsTarget([F]), AttackMode.Melee);
        Assert.Equal(CommandError.None, preview.Error);
        return Assert.Single(preview.Targets);
    }

    private static VerbFired PryFired(StepResult r)
    {
        var v = Assert.Single(r.Events.OfType<VerbFired>(), e => e.Verb == VerbIds.Pry);
        Assert.Equal((H, VerbResult.Applied), (v.Source, v.Result));
        Assert.Equal(new[] { F }, v.Targets.ToArray());
        return v;
    }

    [Fact]
    public void The_line_shows_the_visible_AC()
    {
        var s = Scene(R);
        var t = PreviewOf(R, s);
        var attack = t.Attack!;
        Assert.NotNull(attack);
        var line = Assert.Single(attack.Verbs, v => v.Verb == VerbIds.Pry);
        Assert.Same(line, attack.Verbs[0]);
        Assert.Equal(Rational.Of(1, 1), line.Chance);
        Assert.Empty(line.Parts);
        Assert.Equal(Rational.Of(0, 1), line.ExpectedDamage);
        Assert.Null(line.Second);
        Assert.Null(line.Landing);
        Assert.Null(line.Drive);

        var visible = Assert.NotNull(line.Setup);
        Assert.Equal(Armour.VisibleAC(R, s, F), visible.Target);
        Assert.Equal(visible with { Target = visible.Target - 2 }, t.Setup!.Value);
    }

    [Fact]
    public void The_line_precedes_Parry()
    {
        // F holds a longsword with the shield, Parry always.
        var s = Scene(R, fMain: Longsword, reactions: new ReactionSetting(VerbIds.Parry, ReactionMode.Always));
        var attack = PreviewOf(R, s).Attack!;
        Assert.NotNull(attack);
        Assert.Equal([VerbIds.Pry, VerbIds.Parry], attack.Verbs.Select(v => v.Verb).ToArray());

        var visible = Assert.NotNull(attack.Verbs[0].Setup);
        Assert.Equal(Armour.VisibleAC(R, s, F), visible.Target);
        Assert.Equal(visible with { Target = visible.Target - 2 }, attack.Verbs[1].Setup!.Value);
    }

    public static TheoryData<string> NoShieldPartRows => PryTests.NoShieldPartRows;

    // Review Focus 4: no shield part, no line and no event. pin: passes at HEAD (no Pry line or event existed); positive
    // controls: The_line_shows_the_visible_AC and Pry_fires_on_a_hit_and_on_a_miss.
    [Theory]
    [MemberData(nameof(NoShieldPartRows))]
    public void No_line_and_no_event_without_a_shield_part(string row)
    {
        var untrained = R.WithArmourTraining([new UnitArmourTraining(F, ArmourTraining.Heavy, false)]);
        var (rules, s) = row switch
        {
            "no shield" => (R, Scene(R, shieldSet: null)),
            "the shield in set B" => (R, Scene(R, shieldSet: WeaponSetId.B)),
            "an untrained shield" => (untrained, Scene(untrained)),
            _ => throw new ArgumentException($"No row {row}.", nameof(row)),
        };

        Assert.Equal(0, WeaponAttack.Plan(rules, s, H, rules.Ability(Attack), AttackMode.Melee, F).Pried);
        var attack = PreviewOf(rules, s).Attack!;
        Assert.NotNull(attack);
        Assert.DoesNotContain(attack.Verbs, v => v.Verb == VerbIds.Pry);

        var r = Use(rules, s, H, F);
        Assert.True(r.Ok, r.Error.ToString());
        Assert.DoesNotContain(r.Events.OfType<VerbFired>(), e => e.Verb == VerbIds.Pry);
    }

    [Fact]
    public void Pry_fires_on_a_hit_and_on_a_miss()
    {
        // The hit: Pry's VerbFired is step 15's, before ExploitApplied when there is one, then AbilityResolved.
        var hitSeed = SeedWhere(x => Scene(R, seed: x), x => Use(R, x, H, F), PlainHit);
        var hit = Use(R, Scene(R, seed: hitSeed), H, F);
        Assert.True(PlainHit(hit));
        var fired = PryFired(hit);
        var tail = Types(hit)[^1] == typeof(AbilityResolved) && hit.Events[^2] is ExploitApplied
            ? hit.Events[^3]
            : hit.Events[^2];
        Assert.Same(fired, tail);
        Assert.Equal(typeof(AbilityResolved), Types(hit)[^1]);

        // The miss: Pry's VerbFired is the miss branch's closing event, just before AbilityResolved.
        var missSeed = SeedWhere(x => Scene(R, seed: x), x => Use(R, x, H, F), Missed);
        var miss = Use(R, Scene(R, seed: missSeed), H, F);
        Assert.True(Missed(miss));
        PryFired(miss);
        Assert.Equal([typeof(VerbFired), typeof(AbilityResolved)], Types(miss)[^2..]);
    }

    [Fact]
    public void The_line_shows_against_an_Interposer_without_a_shield_part()
    {
        // M1-17e Task 4 (owner answer OQ1 (a); lead's call 17): F is shieldless, but an adjacent Interposer (3) stands
        // against the flail, so Pry denies it: the plan's PriedInterpose holds with Pried 0, the line shows at the visible
        // AC, and Use raises Pry's VerbFired on a hit and on a miss. Control: No_line_and_no_event_without_a_shield_part.
        var interposer = ToughFoe(3, 2, 0) with { Abilities = [InterposeTests.Interpose] };
        GameState Make(ulong seed) => Scene(R, shieldSet: null, seed: seed, extra: interposer);
        var s = Make(7);

        var plan = WeaponAttack.Plan(R, s, H, R.Ability(Attack), AttackMode.Melee, F);
        Assert.Equal(0, plan.Pried);
        Assert.True(plan.PriedInterpose);

        var attack = PreviewOf(R, s).Attack!;
        Assert.NotNull(attack);
        var line = attack.Verbs[0];
        Assert.Equal(VerbIds.Pry, line.Verb);
        Assert.Equal(Armour.VisibleAC(R, s, F), Assert.NotNull(line.Setup).Target);

        var hit = Use(R, Make(SeedWhere(Make, x => Use(R, x, H, F), PlainHit)), H, F);
        Assert.True(PlainHit(hit));
        PryFired(hit);

        var miss = Use(R, Make(SeedWhere(Make, x => Use(R, x, H, F), Missed)), H, F);
        Assert.True(Missed(miss));
        PryFired(miss);
    }
}
