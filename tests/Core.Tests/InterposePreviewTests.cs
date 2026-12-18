using System.Collections.Immutable;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Content;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

using Effects = Dungeon.Core.Effects.Effects;

/// <summary>
/// M1-17e Task 5 (lead's calls 6, 7, 12, 14 and 16; Review Focus 3 and 4): the weapon preview folds Parry and tier-2
/// Interpose (<see cref="AbilityUse.Fold"/>). The scene is <see cref="InterposeTests"/>'s: H (1) with a longsword at
/// (0,1), F (2) at (1,1) at AC 15, and the enemy Interposer I (3) at (2,0), beside F, on H's turn.
/// </summary>
public class InterposePreviewTests
{
    private static readonly UnitId H = new(1);
    private static readonly UnitId F = new(2);
    private static readonly UnitId I = new(3);

    private const string Interpose = InterposeTests.Interpose;
    private const string Longsword = "item.weapon.longsword";
    private const string Flail = "item.weapon.flail";
    private const string Handaxe = "item.weapon.handaxe";
    private const string Greataxe = "item.weapon.greataxe";
    private const string Bonebreaker = "item.weapon.bonebreaker_mace";

    private static readonly RulesContext R = InterposeTests.R;

    // `unit`'s armour class set to `ac` with InterposeTests' add effects.
    private static GameState WithAc(GameState s, UnitId unit, int ac)
    {
        long delta = ac - Effects.Number(R, s, unit, "armourClass");
        return delta == 0 ? s : Give(s, unit, InterposeTests.AcId((int)delta));
    }

    // `unit` with `id` set to `mode`, through Reactions.With (Global Constraints: settings stay ordinal and distinct).
    private static GameState Set(GameState s, UnitId unit, string id, ReactionMode mode)
    {
        var u = s.FindUnit(unit)!;
        return s with { Units = s.Units.SetItem(s.Units.IndexOf(u), u with { Reactions = Reactions.With(u.Reactions, id, mode) }) };
    }

    // The scene: I on `interposer` when given (else absent); F armed with a longsword whose Parry is `parry` when given;
    // H with `weapon` at Strength `str`; F in `armour` when given (M1-17f-2: seeded before the AC setter).
    private static GameState Scene(
        ReactionMode? interposer, ReactionMode? parry = null, string weapon = Longsword, int str = 0, string? armour = null)
    {
        Unit[] others = interposer is { } m ? [InterposeTests.Interposer(3, 2, 0, m)] : [];
        var s = InterposeTests.Attacking(1, weapon, str, others);
        if (parry is { } p)
        {
            s = Set(Arm(R, s, F, Longsword), F, VerbIds.Parry, p);
        }

        s = armour is null ? s : ItemFixtures.Seed(R, s, (armour, new ArmourSlot(F), 1)).State;
        return WithAc(s, F, 15);
    }

    private static TargetPreview Preview(GameState s, RulesContext? rules = null)
    {
        var p = AbilityUse.Preview(rules ?? R, s, H, Attack, new UnitsTarget([F]));
        Assert.Equal(CommandError.None, p.Error);
        return Assert.Single(p.Targets);
    }

    private static AttackPlan PlanOf(GameState s, AttackRole role = AttackRole.Primary) =>
        WeaponAttack.Plan(R, s, H, R.Ability(Attack), AttackMode.Melee, F, role: role);

    // Every d20 face (the scenes roll normally).
    private static IEnumerable<D20Roll> Faces() => Enumerable.Range(1, 20).Select(f => new D20Roll(RollMode.Normal, f, null));

    private static bool Hits(ContestSetup setup, D20Roll roll) => Contests.ResolveAttack(setup, roll).Hit;

    private static ContestSetup Warded(ContestSetup plain) => plain with { Target = plain.Target + WeaponAttack.ParryBonus };

    private static VerbPreview[] WindowLines(TargetPreview t) =>
        [.. t.Attack!.Verbs.Where(v => v.Verb == VerbIds.Parry || v.Reactor is not null)];

    [Fact]
    public void An_Interposer_folds_into_the_setup_and_shows_its_line()
    {
        var s = Scene(ReactionMode.IfItChangesOutcome);
        var plain = PlanOf(s).Setup;
        Assert.Equal(15, plain.Target);
        var t = Preview(s);

        Assert.Equal(Warded(plain), t.Setup);
        var line = Assert.Single(WindowLines(t));
        Assert.Equal((Interpose, (UnitId?)I, (ContestSetup?)plain), (line.Verb, line.Reactor, line.Setup));
        Assert.Null(line.Second);
        Assert.Empty(line.Parts);
        Assert.Equal(Rational.Of(0, 1), line.ExpectedDamage);
        long changed = Faces().LongCount(roll => Hits(plain, roll) && !Hits(Warded(plain), roll));
        Assert.True(changed > 0);
        Assert.Equal(PreviewKit.Ratio(changed, 20), line.Chance);
        Assert.DoesNotContain(t.Attack!.Verbs, v => v.Verb == VerbIds.Parry);
    }

    [Fact]
    public void An_always_Parry_shows_Interpose_at_chance_0()
    {
        // Lead's call 12 (AR:1142-1144): an always Parry closes the window first on every face.
        var t = Preview(Scene(ReactionMode.IfItChangesOutcome, ReactionMode.Always));
        var lines = WindowLines(t);
        Assert.Equal(new[] { VerbIds.Parry, Interpose }, lines.Select(l => l.Verb).ToArray());
        Assert.Equal(new UnitId?[] { null, I }, lines.Select(l => l.Reactor).ToArray());
        Assert.Equal(new[] { Rational.Of(1, 1), Rational.Of(0, 1) }, lines.Select(l => l.Chance).ToArray());
    }

    [Fact]
    public void An_ifItChanges_Parry_takes_the_changeable_faces_first()
    {
        var s = Scene(ReactionMode.Always, ReactionMode.IfItChangesOutcome);
        var plain = PlanOf(s).Setup;
        var t = Preview(s);
        var lines = WindowLines(t);
        Assert.Equal(new[] { VerbIds.Parry, Interpose }, lines.Select(l => l.Verb).ToArray());
        long changed = Faces().LongCount(roll => Hits(plain, roll) && !Hits(Warded(plain), roll));
        Assert.True(changed > 0);
        Assert.Equal(PreviewKit.Ratio(changed, 20), lines[0].Chance);
        Assert.Equal(PreviewKit.Ratio(20 - changed, 20), lines[1].Chance);
        Assert.Equal(Warded(plain), t.Setup);
    }

    public static TheoryData<string> NoLineRows => ["a never Interposer", "a Pry attack", "a reaction role"];

    [Theory]
    [MemberData(nameof(NoLineRows))]
    public void No_line_for_a_never_Interposer_a_Pry_attack_or_a_reaction_role(string row)
    {
        switch (row)
        {
            case "a never Interposer":
            {
                var s = Scene(ReactionMode.Never);
                var t = Preview(s);
                Assert.Empty(WindowLines(t));
                Assert.Equal(PlanOf(s).Setup, t.Setup);
                break;
            }

            case "a Pry attack":
            {
                // Lead's call 4: Pry skips tier 2; owner answer OQ1 (a): the Pry line shows, as I is stood against.
                var s = Scene(ReactionMode.Always, weapon: Flail, str: 2);
                var plan = PlanOf(s);
                Assert.True(plan.Ac.Pry);
                var t = Preview(s);
                Assert.Contains(t.Attack!.Verbs, v => v.Verb == VerbIds.Pry);
                Assert.Empty(WindowLines(t));
                Assert.Equal(plan.Setup, t.Setup);
                break;
            }

            case "a reaction role":
            {
                var s = Scene(ReactionMode.Always);
                var fold = AbilityUse.Fold(R, s, H, F, PlanOf(s, AttackRole.Opportunity));
                Assert.Empty(fold.Candidates);
                Assert.Empty(fold.Lines);
                Assert.Equal(fold.Plain, fold.Setup);
                break;
            }

            default:
                throw new ArgumentException(row);
        }
    }

    [Fact]
    public void An_opportunity_Cleave_line_does_not_fold_Interpose()
    {
        // Review Focus 3 (AB 7.3): CleaveTests.An_opportunity_attack_cleaves_with_a_Parry_only_window's scene. The enemy M
        // (1; Strength 2, a greataxe, the OA) at (1,1); the party mover P (2) at (1,2) steps S, out of M's zone; the party
        // Z (3) at (2,2), unarmed, the Cleave candidate. The party Interposer Q (4) at (3,2), on ifItChangesOutcome, is
        // beside Z and at distance 2 from P. Red without Fold's reactionAttack: the line would read AC(Z) + 2.
        var rules = RulesWith([AbilityFixtures.Opportunity()]);
        var m = new UnitId(1);
        var p = new UnitId(2);
        var z = new UnitId(3);
        var q = new UnitId(4);
        GameState Make(ulong seed)
        {
            var foe = Reacting(Foe(1, 1, 1) with
            {
                Stats = Fixtures.EnemyStats with { Abilities = new Abilities(2, 0, 0, 0, 0, 0) },
                Abilities = [Attack],
            });
            var ally = Hero(4, 3, 2);
            ally = ally with
            {
                Abilities = [.. ally.Abilities.Append(Interpose).Order(StringComparer.Ordinal)],
                Reactions = Reactions.With(ally.Reactions, Interpose, ReactionMode.IfItChangesOutcome),
            };
            var s = GameState.Create(GridMap.Parse("........", "........", "........", "........"), [foe, Hero(2, 1, 2), Hero(3, 2, 2), ally], seed, hero: z);
            return InFight(Arm(rules, s, m, Greataxe), p, m, z, q);
        }

        var made = Make(1);
        var preview = AbilityUse.PreviewReaction(rules, made, m, p, AttackRole.Opportunity);
        Assert.Equal(CommandError.None, preview.Error);
        var cleave = Assert.Single(Assert.Single(preview.Targets).Attack!.Verbs, v => v.Verb == TurnKeys.Cleave);
        Assert.Equal(z, cleave.Second);
        Assert.Equal(Effects.Number(rules, made, z, "armourClass"), cleave.Setup!.Value.Target);

        StepResult Away(GameState x) => Engine.Apply(x, new MoveCommand(p, Direction.S), rules);
        bool Cleaved(StepResult r) => r.Ok && r.Events.OfType<AttackDeclared>().Any(d => d.Role == AttackRole.Cleave && d.Target == z);
        var resolved = Away(Make(SeedWhere(Make, Away, Cleaved)));
        Assert.True(Cleaved(resolved));
        Assert.Equal(AttackRole.Opportunity, Opportunity(resolved, m).Role);
        Assert.DoesNotContain(resolved.Events.OfType<ReactionTaken>(), t => t.Reactor == q);
        Assert.False(resolved.State.FindUnit(q)!.Budget.ReactionUsed);
    }

    public static TheoryData<string> NearMissRows => ["I always", "I ifItChanges"];

    [Theory]
    [MemberData(nameof(NearMissRows))]
    public void NearMissFaces_reads_the_fold(string row)
    {
        // Owner answer 36: a face the fold wards never floors. Bonebreaker's toppleMissBy is 2.
        var s = Scene(row == "I always" ? ReactionMode.Always : ReactionMode.IfItChangesOutcome, weapon: Bonebreaker, str: 2);
        var plan = PlanOf(s);
        var plain = plan.Setup;
        long near = AbilityUse.NearMissFaces(AbilityUse.Fold(R, s, H, F, plan), 2);
        if (row == "I always")
        {
            Assert.Equal(0, near);
            return;
        }

        long expected = Faces().LongCount(roll =>
            Contests.ResolveAttack(plain, roll) is { Hit: false } a && a.Roll.Kept != 1 && a.Target - a.Total <= 2);
        Assert.True(expected > 0);
        Assert.Equal(expected, near);
    }

    public static TheoryData<string> CleaveRows =>
        ["I always", "I ifItChanges", "F holds Interpose, F Parry always", "F holds Interpose, F Parry ifItChanges"];

    [Theory]
    [MemberData(nameof(CleaveRows))]
    public void The_Cleave_line_folds_U_on_the_state_the_primary_window_leaves(string row)
    {
        // Lead's call 7 (critic B1): H (0,1) with a handaxe hits F (1,1); the Cleave goes to X (3) at (0,0). The Interposer
        // (4) at (1,0) is beside F and X. On a face where the primary hits, the first always candidate of the primary's
        // window was taken, so its reactor cannot answer X's window; an ifItChangesOutcome one was not.
        var x = new UnitId(3);
        bool fHolds = row.StartsWith("F holds", StringComparison.Ordinal);
        Unit[] others = fHolds
            ? [Foe(3, 0, 0)]
            : [Foe(3, 0, 0), InterposeTests.Interposer(4, 1, 0, row == "I always" ? ReactionMode.Always : ReactionMode.IfItChangesOutcome)];
        var s = InterposeTests.Attacking(1, Handaxe, 2, others);
        if (fHolds)
        {
            var f = s.FindUnit(F)!;
            s = s with { Units = s.Units.SetItem(s.Units.IndexOf(f), f with { Abilities = [Interpose] }) };
            s = Arm(R, s, F, Longsword);
            s = Set(s, F, Interpose, ReactionMode.IfItChangesOutcome);
            s = Set(s, F, VerbIds.Parry, row.EndsWith("always", StringComparison.Ordinal) ? ReactionMode.Always : ReactionMode.IfItChangesOutcome);
        }

        var t = Preview(s);
        var cleave = Assert.Single(t.Attack!.Verbs, v => v.Verb == TurnKeys.Cleave);
        Assert.Equal(x, cleave.Second);
        long ac = Effects.Number(R, s, x, "armourClass");
        bool folded = row is "I ifItChanges" or "F holds Interpose, F Parry ifItChanges";
        Assert.Equal(folded ? ac + WeaponAttack.ParryBonus : ac, cleave.Setup!.Value.Target);
    }

    [Fact]
    public void A_folded_bonus_other_than_2_throws()
    {
        // Lead's call 14: a folded candidate's bonus is WeaponAttack.ParryBonus, so the single warded setup stays exact.
        const string Three = "test.interpose.three";
        var rules = RulesWith(
            [AbilityFixtures.Opportunity(), AbilityFixtures.Reaction(Three, ReactionTrigger.AllyAttackRoll, null, ReactionMode.Always, bonus: 3)],
            ItemFixtures.Repository([.. EffectRecords()]));
        var s = InterposeTests.Attacking(1, Longsword, 0, ToughFoe(3, 2, 0) with { Abilities = [Three] });
        Assert.Throws<InvalidOperationException>(() => AbilityUse.Preview(rules, s, H, Attack, new UnitsTarget([F])));
    }

    // --- M1-17f-2 Task 5: the gear skip in the preview (owner answer OQ2 (b); critic S1) ---

    [Fact]
    public void A_gear_shut_window_folds_no_Interpose()
    {
        // The An_Interposer_folds_into_the_setup_and_shows_its_line scene with F in the Ironwood Vest in slot 1 (pending):
        // Forewarned leaves H's strike at Disadvantage, so the window is shut.
        var s = Scene(ReactionMode.IfItChangesOutcome, armour: ForewarnedTests.IronwoodVest);
        var plan = PlanOf(s);
        Assert.True(plan.WindowShut);
        Assert.Equal((15L, RollMode.Disadvantage), (plan.Setup.Target, plan.Setup.Mode));

        var t = Preview(s);
        Assert.True(t.Attack!.GearShut);
        Assert.Empty(WindowLines(t));
        Assert.Equal(plan.Setup, t.Setup);

        // Resolution, with the Interposer on always so an open window would take it: nothing is taken.
        var r = Use(R, Set(s, I, Interpose, ReactionMode.Always), H, F);
        Assert.True(r.Ok, r.Error.ToString());
        Assert.DoesNotContain(r.Events, e => e is ReactionTaken);
    }
}
