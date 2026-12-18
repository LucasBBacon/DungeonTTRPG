using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// M1-17d-2 (AR 14.5 Spiked Boss, AR-50): the bash's type and Push signatures. Every outcome row is seeded to a plain
/// hit; the positive control is the plain shield's row. Each row is an outcome-change test against 17d-1, where the same
/// shields made no bash. The hero H (1, Strength 2 unless given) at (2,2) holds <c>(null, shield)</c>; the exposed tough
/// foe F (2) stands east at (3,2); in a fight on H's turn unless calm.
/// </summary>
public class ShieldBashPropertyTests
{
    private static readonly UnitId H = new(1);
    private static readonly UnitId F = new(2);

    private const string DrivingShield = "item.shield.test_driving_shield";
    private const string Wicket = "item.shield.wicket_shield";
    private const string Hailstruck = "item.shield.hailstruck_shield";
    private const string Plain = ItemFixtures.Shield;

    private static readonly (string File, Func<string, string> Edit)[] Edits =
    [
        EffectsEdit([]),
        .. PropertyFixtures.Notable(DrivingShield, ItemFixtures.Shield, "common", "prop.driving"),
    ];

    private static readonly RulesContext R =
        RulesWith([AbilityFixtures.Opportunity()], ItemFixtures.RepositoryWith(Edits));

    // The shield family overlaid to strengthClass heavy, so a Strength 0 hero is Strained by any shield.
    private static readonly RulesContext HeavyR =
        RulesWith([AbilityFixtures.Opportunity()], ItemFixtures.RepositoryWith([.. Edits, ArmourFixtures.HeavyShieldEdit]));

    private static readonly GridMap Open = GridMap.Parse(
        ".......",
        ".......",
        ".......",
        ".......",
        ".......");

    private static readonly GridPos Start = new(2, 2);
    private static readonly GridPos FAt = new(3, 2);

    private static GameState Scene(
        ulong seed, string shield, RulesContext? rules = null, int str = 2, bool calm = false, params Unit[] others)
    {
        var rs = rules ?? R;
        var s = GameState.Create(Open, [Hero(1, Start.X, Start.Y, str: str), ToughFoe(2, FAt.X, FAt.Y), .. others], seed);
        s = Give(Arm(rs, s, H, null, shield), F, AbilityFixtures.Exposed);
        return calm ? s : InFight(s, [H, F, .. others.Select(o => o.Id)]);
    }

    private static (GameState State, StepResult Step) Hitting(Func<ulong, GameState> make, Func<GameState, StepResult> act)
    {
        var s = make(SeedWhere(make, act, PlainHit));
        var r = act(s);
        Assert.True(PlainHit(r));
        return (s, r);
    }

    private static StepResult Bash(RulesContext rules, GameState s, bool decline = false) =>
        Engine.Apply(s, Command(H, F, AttackMode.Bash) with { DeclineVerb = decline }, rules);

    private static AttackPlan PlanOf(RulesContext rules, GameState s) =>
        WeaponAttack.Plan(rules, s, H, rules.Ability(Attack), AttackMode.Bash, F);

    private static GridPos At(GameState s, UnitId unit) => s.FindUnit(unit)!.Pos;

    [Theory]
    [InlineData(Plain, DamageType.Bludgeoning, 1, false)]
    [InlineData(Wicket, DamageType.Bludgeoning, 2, false)]
    [InlineData(Hailstruck, DamageType.Piercing, 1, false)]
    [InlineData(DrivingShield, DamageType.Bludgeoning, 1, true)]
    public void The_shield_properties_read_through_the_bash(string shield, DamageType type, int squares, bool driving)
    {
        var s = Scene(1, shield);
        var plan = PlanOf(R, s);
        var item = R.FindItem(shield)!;
        var push = R.FindVerb(VerbIds.Push);

        Assert.Equal(AttackKind.Bash, plan.Source.Kind);
        Assert.Equal(type, plan.Source.Type);
        Assert.Equal(squares, WeaponAttack.PushSquaresFor(R, item, push));
        Assert.Equal(driving, WeaponAttack.DrivingFor(R, item, push));
        Assert.Equal(VerbIds.Push, plan.Verb?.Id);
    }

    [Fact]
    public void Spiked_Boss_bashes_piercing()
    {
        var (_, spiked) = Hitting(x => Scene(x, Hailstruck), x => Bash(R, x));
        var rolled = spiked.Events.OfType<DamageRolled>().ToArray();
        Assert.NotEmpty(rolled);
        Assert.All(rolled, d => Assert.All(d.Roll.Parts, p => Assert.Equal(DamageType.Piercing, p.Part.Type)));

        // The control: the plain shield bashes bludgeoning.
        var (_, plain) = Hitting(x => Scene(x, Plain), x => Bash(R, x));
        var control = plain.Events.OfType<DamageRolled>().ToArray();
        Assert.NotEmpty(control);
        Assert.All(control, d => Assert.All(d.Roll.Parts, p => Assert.Equal(DamageType.Bludgeoning, p.Part.Type)));
    }

    [Fact]
    public void A_Wicket_bash_pushes_2()
    {
        var (_, r) = Hitting(x => Scene(x, Wicket), x => Bash(R, x));
        Assert.Equal(
            new ForcedMoved(H, F, ForcedKind.Push, FAt, new GridPos(5, 2), 2, ForcedStop.Full, null),
            Assert.Single(r.Events.OfType<ForcedMoved>()));

        // The control: the plain shield pushes 1, to (4,2).
        var (_, plain) = Hitting(x => Scene(x, Plain), x => Bash(R, x));
        Assert.Equal(
            new ForcedMoved(H, F, ForcedKind.Push, FAt, new GridPos(4, 2), 1, ForcedStop.Full, null),
            Assert.Single(plain.Events.OfType<ForcedMoved>()));
    }

    // H stepped from Start into FAt: its one UnitMoved after F's ForcedMoved, before Push's VerbFired.
    private static void AssertStepped(StepResult r)
    {
        var step = Assert.Single(r.Events.OfType<UnitMoved>(), m => m.Unit == H);
        Assert.Equal(new UnitMoved(H, Start, FAt), step);
        Assert.Equal(FAt, At(r.State, H));
        int forced = r.Events.IndexOf(r.Events.OfType<ForcedMoved>().Single(m => m.Moved == F));
        int pushed = r.Events.IndexOf(r.Events.OfType<VerbFired>().Single(v => v.Verb == VerbIds.Push));
        Assert.True(forced < r.Events.IndexOf(step));
        Assert.True(r.Events.IndexOf(step) < pushed);
    }

    [Fact]
    public void A_Driving_bash_steps_into_the_vacated_square()
    {
        var (s, r) = Hitting(x => Scene(x, DrivingShield), x => Bash(R, x));
        AssertStepped(r);
        var before = s.FindUnit(H)!.Budget;
        var after = r.State.FindUnit(H)!.Budget;
        Assert.Equal(before.SquaresMoved + 1, after.SquaresMoved);
        Assert.Equal(before.MovementUsed, after.MovementUsed);
        Assert.Equal(new GridPos(4, 2), At(r.State, F));

        // The control: the plain shield pushes and does not step.
        var (_, plain) = Hitting(x => Scene(x, Plain), x => Bash(R, x));
        Assert.DoesNotContain(plain.Events, e => e is UnitMoved m && m.Unit == H);
        Assert.Equal(Start, At(plain.State, H));
    }

    public static TheoryData<string, bool> LostRows
    {
        get
        {
            var rows = new TheoryData<string, bool>();
            foreach (string shield in new[] { Wicket, DrivingShield, Hailstruck })
            {
                rows.Add(shield, true);
                rows.Add(shield, false);
            }

            return rows;
        }
    }

    [Theory]
    [MemberData(nameof(LostRows))]
    public void An_untrained_or_Strained_bash_loses_its_signatures_but_keeps_Spiked_Boss(string shield, bool untrained)
    {
        // Untrained: the shield seam says no (Strength 2). Strained: the heavy shield family at Strength 0.
        var rules = untrained
            ? R.WithArmourTraining([new UnitArmourTraining(H, ArmourTraining.Heavy, false)])
            : HeavyR;
        int str = untrained ? 2 : 0;
        GameState Make(ulong seed) => Scene(seed, shield, rules, str);

        var plan = PlanOf(rules, Make(1));
        Assert.Null(plan.Verb);
        if (untrained)
        {
            Assert.False(plan.Spec.Trained);
        }
        else
        {
            Assert.True(plan.Spec.Trained);
            Assert.Equal(RollMode.Normal, plan.Setup.Mode);
            Assert.False(plan.Strained);
        }

        var (_, r) = Hitting(Make, x => Bash(rules, x));
        Assert.DoesNotContain(r.Events, e => e is ForcedMoved);
        Assert.DoesNotContain(r.Events, e => e is UnitMoved m && m.Unit == H);
        Assert.Equal(Start, At(r.State, H));

        if (shield == Hailstruck)
        {
            Assert.All(plan.Parts, p => Assert.Equal(DamageType.Piercing, p.Type));
        }
    }

    [Fact]
    public void A_declined_Wicket_bash_pushes_nothing()
    {
        var (_, r) = Hitting(x => Scene(x, Wicket), x => Bash(R, x, decline: true));
        Assert.DoesNotContain(r.Events, e => e is ForcedMoved);
        Assert.DoesNotContain(r.Events, e => e is VerbFired { Verb: VerbIds.Push });

        // The control: not declined, the same shield pushes.
        var (_, control) = Hitting(x => Scene(x, Wicket), x => Bash(R, x));
        Assert.Contains(control.Events, e => e is VerbFired { Verb: VerbIds.Push });
    }

    [Fact]
    public void A_Driving_opener_bash_steps()
    {
        // Lead's call 16: as DrivingTests.The_opener_steps_counts_0_and_loads. An ally (3) far off may take slot 0, so the
        // opener's own budget is seen before any turn start resets it.
        GameState Make(ulong seed) => Scene(seed, DrivingShield, calm: true, others: [Hero(3, 6, 0)]);
        StepResult Opener(GameState x) => Bash(R, x);
        var s = Make(SeedWhere(Make, Opener, r => PlainHit(r) && r.State.Combat is { } c && c.Order[0] != H));
        var r = Opener(s);

        Assert.False(r.State.Combat!.HoldsTurn(H));
        AssertStepped(r);
        Assert.Equal(0, r.State.FindUnit(H)!.Budget.SquaresMoved);
        Assert.Equal(0, r.State.FindUnit(H)!.Budget.MovementUsed);
    }

    [Fact]
    public void A_Wicket_bash_OA_pushes_2()
    {
        // A local twin of PushTests.An_OA_with_Gatebreaker_pushes_2_and_ends_the_segment: H at (0,0) bashes as its OA
        // (owner answer Q6 (b)); F at (1,1) steps E and is pushed along (0,0) -> (1,1), 2 squares to (3,3).
        var map = GridMap.Parse("..........", "..........", "..........", "..........", "..........");
        GameState Make(ulong seed)
        {
            var s = GameState.Create(map, [Reacting(Hero(1, 0, 0, str: 2)), ToughFoe(2, 1, 1)], seed);
            s = Give(Arm(R, s, H, null, Wicket), F, AbilityFixtures.Exposed);
            return InFight(s, F, H);
        }

        StepResult Leave(GameState x) => Engine.Apply(x, new MoveCommand(F, Direction.E), R);
        var (_, r) = Hitting(Make, Leave);

        Assert.Equal((AttackKind.Bash, AttackRole.Opportunity), (Opportunity(r, H).AttackMode, Opportunity(r, H).Role));
        var forced = Assert.Single(r.Events.OfType<ForcedMoved>());
        Assert.Equal(new ForcedMoved(H, F, ForcedKind.Push, new GridPos(1, 1), new GridPos(3, 3), 2, ForcedStop.Full, null), forced);

        // F's two UnitMoveds are the push's, before its ForcedMoved; nothing moves after Push's VerbFired.
        var moved = r.Events.OfType<UnitMoved>().Where(m => m.Unit == F).ToArray();
        Assert.Equal(new[] { new UnitMoved(F, new GridPos(1, 1), new GridPos(2, 2)), new UnitMoved(F, new GridPos(2, 2), new GridPos(3, 3)) }, moved);
        Assert.True(r.Events.IndexOf(moved[^1]) < r.Events.IndexOf(forced));
        int verb = r.Events.IndexOf(r.Events.OfType<VerbFired>().Single(v => v.Verb == VerbIds.Push && v.Result == VerbResult.Applied));
        Assert.DoesNotContain(r.Events.Skip(verb + 1), e => e is UnitMoved);
    }
}
