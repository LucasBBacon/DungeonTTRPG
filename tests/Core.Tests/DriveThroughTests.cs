using Dungeon.Core.AbilityModel;
using Dungeon.Core.ClassModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.DriveKit;
using static Dungeon.Core.Tests.MomentumKit;
using static Dungeon.Core.Tests.TechniqueKit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// Drive Through (M1-21d Task 4; VG 7.6): once per round a hit of the hero's own turn that pushes with Press or with Empower on Push may
/// Shove the target as well, before the push, for Prone or for one square more. The hero is unit 1 at (1,1), the foe unit 2, at (2,1)
/// unless a test says otherwise. A Cleave's hit is in <see cref="DriveThroughCleaveTests"/>.
/// </summary>
public class DriveThroughTests
{
    private const string Pike = "item.weapon.pike";
    private const string Handaxe = "item.weapon.handaxe";
    private const string Mace = "item.weapon.mace";
    private const string Gatebreaker = "item.weapon.gatebreaker"; // Heavy Push: pushes 2
    private const string Hide = "item.armour.hide"; // Sure-Footed
    private const string BoarHide = "item.armour.boar_hide_coat"; // Low Stance
    private const string Kneeguard = "item.armour.kneeguard_mail"; // Unbowed

    private static GridPos FoeAt(StepResult r) => r.State.FindUnit(F)!.Pos;

    private static GameState WithFoe(GameState s, Func<Unit, Unit> change) =>
        s with { Units = s.Units.Replace(s.FindUnit(F)!, change(s.FindUnit(F)!)) };

    [Fact]
    public void Press_is_paid_and_then_asks_about_the_Shove()
    {
        var hit = Strike(Make(SeedWhere(seed => Make(seed), Strike, PlainHit)));
        var r = Answer(D, hit.State, Resolution.Take);

        Assert.Equal([typeof(DecisionResolved), typeof(AbilityCostPaid), typeof(DecisionRequested)], Types(r));
        var frame = r.State.Resolution!;
        Assert.Equal((Drive, Press, ChargePayer.Paid), (frame.Candidate, frame.Taken, frame.Payer!.Value));
        Assert.Equal((DecisionKind.OnHitTalent, H, new GridPos(1, 1)), (r.State.Pending!.Kind, r.State.Pending.Unit, r.State.Pending.Source));
        Assert.Equal([0, 1, 2], Options(r));

        // The Technique is paid for; the allowance is not until the Shove is made.
        Assert.Equal((1, 1), (Left(r.State), Allowance(r.State)));
    }

    /// <summary>Won for Prone: the damage, the Shove, Prone, and only then the push, which goes as far as it would.</summary>
    [Fact]
    public void A_won_Shove_for_Prone_fells_the_target_before_the_push()
    {
        var (asked, r) = Shoved(seed => Make(seed), FreeShove.Prone);

        Assert.Equal(
            [typeof(DecisionResolved), typeof(DamageRolled), typeof(DamageDealt), typeof(TurnAllowanceSpent), typeof(SkillContested), typeof(ConditionApplied), typeof(UnitMoved), typeof(ForcedMoved), typeof(MomentumGained), typeof(AbilityResolved)],
            Types(r));
        Assert.Equal(new DecisionResolved(asked.Pending!.Id, H, FreeShove.Prone), r.Events[0]);
        Assert.Equal(new TurnAllowanceSpent(H, DrivePool), r.Events[3]);
        var fell = Assert.Single(r.Events.OfType<ConditionApplied>());
        Assert.Equal((Catalogue.Prone, F, new EffectSource(H)), (fell.ConditionId, fell.Holder, fell.Source));
        Assert.Equal(new ForcedMoved(H, F, ForcedKind.Push, new GridPos(2, 1), new GridPos(3, 1), 1, ForcedStop.Full, null), Moved(r));
        Assert.True(Prone(r.State, F) && GameState.RoundMarked(r.State, F, RoundKeys.Topple));
        Assert.Equal((0, 1, new Momentum(F, Momentum.Fresh)), (Allowance(r.State), Left(r.State), Held(r.State)));

        // The Prone keeps the difficulty it was made with, which is saved.
        var prone = Assert.Single(r.State.Effects, e => e.EffectId == Catalogue.Prone && e.Holder == F);
        Assert.Equal((long?)Dungeon.Core.Effects.Effects.Number(D, r.State, H, "abilityDifficulty"), prone.Condition!.RecordedDifficulty);
    }

    /// <summary>Won for distance: one square more, nobody falls, and Topple's count is untouched.</summary>
    [Fact]
    public void A_won_Shove_for_distance_adds_a_square()
    {
        var r = Shoved(seed => Make(seed), FreeShove.Farther).Result;

        Assert.Equal(
            [typeof(DecisionResolved), typeof(DamageRolled), typeof(DamageDealt), typeof(TurnAllowanceSpent), typeof(SkillContested), typeof(UnitMoved), typeof(UnitMoved), typeof(ForcedMoved), typeof(MomentumGained), typeof(AbilityResolved)],
            Types(r));
        Assert.Equal((2, new GridPos(4, 1)), (Moved(r).Squares, FoeAt(r)));
        Assert.False(Prone(r.State, F) || GameState.RoundMarked(r.State, F, RoundKeys.Topple));
        Assert.Equal(0, Allowance(r.State));
    }

    /// <summary>A lost Shove spends the allowance and leaves the push as it was; Topple's count is spent by a Shove that is won.</summary>
    [Theory]
    [InlineData(FreeShove.Prone)]
    [InlineData(FreeShove.Farther)]
    public void A_lost_Shove_leaves_the_push(int option)
    {
        var r = Shoved(seed => Make(seed), option, won: false).Result;
        Assert.Equal((1, new GridPos(3, 1), 0), (Moved(r).Squares, FoeAt(r), Allowance(r.State)));
        Assert.False(Prone(r.State, F) || GameState.RoundMarked(r.State, F, RoundKeys.Topple));
        Assert.Empty(r.Events.OfType<ConditionResisted>());
    }

    /// <summary>
    /// The contest is the universal Shove's: Athletics (Strength 3 and proficiency 2) against 10 and the foe's Fortitude of 2, and the hide
    /// that gives a Shove disadvantage (Sure-Footed) gives it to this one.
    /// It is the one draw the hit makes more than its declined twin, and the combat stream goes on after it.
    /// </summary>
    [Theory]
    [InlineData(null, RollMode.Normal)]
    [InlineData(Hide, RollMode.Disadvantage)]
    public void The_contest_is_the_universal_Shoves(string? armour, RollMode mode)
    {
        GameState Scened(ulong seed) => armour is null ? Make(seed) : Wearing(Make(seed), armour);
        var (asked, r) = Shoved(Scened, FreeShove.Prone);
        var shoving = Resolution.SkillSetup(D, asked, H, F, (SkillResolve)D.Ability("act.shove").Resolve!, D.Ability("act.shove"));
        var c = Contest(r);
        Assert.Equal((H, F, SkillScope.Target, Skill.Athletics, Defence.Fortitude), (c.User, c.Against!.Value, c.Scope, c.Skill, c.Defence));
        Assert.Equal((mode, c.Natural + 5, 12L), (c.Mode, c.Total, c.Target));
        Assert.Equal((shoving.Mode, shoving.Bonus, shoving.Target), (c.Mode, c.Total - c.Natural, c.Target));

        var (roll, next) = Dice.D20(Answer(D, asked, FreeShove.None).State.Rng.Combat, mode);
        Assert.Equal((roll.Kept, next), (c.Natural, r.State.Rng.Combat));
    }

    /// <summary>Without the Shove the hit is that of a hero without the talent, to the byte, but for the question itself.</summary>
    [Theory]
    [InlineData(Longsword)]
    [InlineData(Warhammer)]
    [InlineData(Mace)]
    public void Declined_the_hit_is_the_one_without_the_talent(string weapon)
    {
        ulong seed = SeedWhere(x => Make(x, weapon), Strike, PlainHit);
        var asked = Taken(D, Strike(Make(seed, weapon)));
        var declined = Answer(D, asked.State, FreeShove.None);
        var plain = Taken(D, Strike(Scene(seed, PivotKit.Hero(null, Press), weapon)));

        Assert.Null(plain.State.Pending);
        Assert.Equal(
            HeroReplayTests.Canon([.. plain.Events]),
            HeroReplayTests.Canon([.. asked.Events.SkipLast(1), .. declined.Events.Skip(1)]));
        var hero = declined.State.FindUnit(H)!;
        var bare = declined.State with
        {
            NextDecisionId = plain.State.NextDecisionId,
            Units = declined.State.Units.Replace(hero, hero with { Class = plain.State.FindUnit(H)!.Class }),
        };
        Assert.Equal(Snapshot.Save(plain.State), Snapshot.Save(bare));
        Assert.Equal(1, Allowance(declined.State));
    }

    /// <summary>
    /// The sums of VG 6.4 rule 6, on a field long enough. Press 1 and the Shove 1 go 2; the weapon's push joins them, and what is
    /// over 3 comes off the weapon's part; Empower's line of 2 and the Shove make 3. A target that a verb has moved this round
    /// takes the parts that are no verb's.
    /// </summary>
    [Theory]
    [InlineData(Longsword, Press, false, 1, 2, false)]
    [InlineData(Warhammer, Press, false, 2, 3, true)]
    [InlineData(Gatebreaker, Press, false, 3, 3, true)]
    [InlineData(Warhammer, Empower, false, 2, 3, true)]
    [InlineData(Warhammer, Press, true, 1, 2, false)]
    public void The_parts_sum_to_three_squares(string weapon, string charge, bool verbMoved, int plain, int farther, bool fires)
    {
        GameState Long(ulong seed)
        {
            var s = Scene(seed, Driver(charge), weapon);
            return verbMoved ? GameState.MarkRound(s, F, RoundKeys.VerbMoved) : s;
        }

        Assert.Equal(plain, Moved(Answer(D, Asked(Long, charge).State, FreeShove.None)).Squares);
        if (plain == farther)
        {
            Assert.Equal([0, 1], Options(Asked(Long, charge)));
            return;
        }

        var r = Shoved(Long, FreeShove.Farther, charge: charge).Result;
        Assert.Equal(farther, Moved(r).Squares);
        Assert.Equal(fires, r.Events.Any(e => e is VerbFired { Verb: VerbIds.Push, Result: VerbResult.Applied }));
    }

    /// <summary>
    /// The Shove's square is no verb's, so with it an Empowered push that is stopped collides (VG 7.6, "so the move can collide"),
    /// which the push alone does not.
    /// </summary>
    [Fact]
    public void An_Empowered_push_collides_with_the_extra_square()
    {
        // The foe at (3,1), a third unit at (6,1): the push of 2 is free, the third square is taken.
        GameState Row(ulong seed) => Scene(
            seed, Driver(Empower) with { Pos = new GridPos(2, 1) }, Warhammer, ToughFoe(2, 3, 1), ToughFoe(3, 6, 1));
        var asked = Asked(Row, Empower);
        Assert.Equal([0, 1, 2], Options(asked));
        Assert.Empty(Answer(D, asked.State, FreeShove.None).Events.OfType<Collided>());

        var r = Shoved(Row, FreeShove.Farther, charge: Empower).Result;
        Assert.Equal((2, ForcedStop.Unit), (Moved(r).Squares, Moved(r).Stop));
        Assert.Equal(new Collided(H, F, X, new GridPos(5, 1), 2), Assert.Single(r.Events.OfType<Collided>()));
    }

    /// <summary>A target that falls is pushed into what stands behind it: it takes the collision and stays Prone where it was.</summary>
    [Fact]
    public void A_blocked_push_still_lets_the_Shove_fell_the_target()
    {
        GameState Blocked(ulong seed) => Make(seed, third: ToughFoe(3, 3, 1));
        Assert.Equal([0, 1], Options(Asked(Blocked)));
        var r = Shoved(Blocked, FreeShove.Prone).Result;
        Assert.Equal((0, ForcedStop.Unit, new GridPos(2, 1)), (Moved(r).Squares, Moved(r).Stop, FoeAt(r)));
        Assert.Single(r.Events.OfType<Collided>());
        Assert.True(Prone(r.State, F));
    }

    /// <summary>
    /// Only a push of Press or of Empower's Push line opens the Shove: not a charge declined, not Hew, not the Empower line of another
    /// verb, not gear's push, and not the push of a hero with another talent or with none. The weapon here pushes by itself but for
    /// the mace's row.
    /// </summary>
    [Theory]
    [InlineData(Drive, Warhammer, null)]
    [InlineData(Drive, Warhammer, Hew)]
    [InlineData(Drive, Mace, Empower)]
    [InlineData(Drive, Warhammer, "test.onhit.push")]
    [InlineData("talent.vanguard.grim_resolve", Warhammer, Press)]
    [InlineData(null, Warhammer, Press)]
    public void Nothing_else_asks(string? talent, string weapon, string? taken)
    {
        GameState Armed(ulong seed) => Scene(seed, PivotKit.Hero(talent, taken is null ? [Press] : [taken]), weapon);
        var r = Landed(D, Strike(Armed(SeedWhere(Armed, Strike, PlainHit))), taken is null ? [] : [taken]);
        Assert.Null(r.State.Pending);
        Assert.Equal(taken is null ? 2 : 1, Left(r.State));
        Assert.DoesNotContain(r.Events, e => e is SkillContested or TurnAllowanceSpent);
        Assert.All(r.Events.OfType<DecisionRequested>(), d => Assert.Equal(DecisionKind.OnHit, d.Decision.Kind));
    }

    /// <summary>
    /// The talent is the hitting hero's own: an ally's opens nothing. This hero has the allowance, from another talent, so that it is
    /// not the lack of one that keeps the hit from asking.
    /// </summary>
    [Fact]
    public void An_allys_talent_is_not_the_heros()
    {
        const string Grim = "\"modifies\": \"feature.vanguard.patch_up\"";
        var rules = RulesOn((TalentsKind.File, text => text.Replace(Grim, $"\"pool\": \"{DrivePool}\", {Grim}", StringComparison.Ordinal)));
        var ally = Driver() with { Id = X, Pos = new GridPos(1, 2) };
        var r = Asked(seed => Scene(seed, PivotKit.Hero("talent.vanguard.grim_resolve", Press), Longsword, null, ally), rules: rules);
        Assert.Equal(1, Pools.Current(rules, r.State, H, DrivePool));
        Assert.Null(r.State.Pending);
    }

    /// <summary>Empower's push line asks as Press does.</summary>
    [Fact]
    public void Empower_on_Push_asks()
    {
        var asked = Asked(seed => Scene(seed, Driver(Empower), Warhammer), Empower);
        Assert.Equal([0, 1, 2], Options(asked));
        Assert.Equal(Empower, asked.State.Resolution!.Taken);
        Assert.Single(Answer(D, asked.State, FreeShove.Prone).Events.OfType<EmpowerApplied>());
    }

    /// <summary>
    /// The Shove needs what the universal one does: the target next to the hero, though a pike's hit pushes from 2 squares, and no
    /// more than one size larger. No charge that pushes is offered on a Huge target. A thrown weapon follows the same limits.
    /// </summary>
    [Fact]
    public void The_Shove_has_its_own_reach_and_size()
    {
        var far = Asked(seed => Make(seed, Pike, ToughFoe(2, 3, 1)));
        Assert.Null(far.State.Pending);
        Assert.Equal((new GridPos(4, 1), 1), (FoeAt(far), Allowance(far.State)));

        static StepResult Throw(GameState s) => Use(D, s, H, F, AttackMode.Throw);
        Assert.Equal([0, 1, 2], Options(Asked(seed => Make(seed, Handaxe), act: Throw)));
        var thrown = Asked(seed => Make(seed, Handaxe, ToughFoe(2, 4, 1)), act: Throw);
        Assert.Null(thrown.State.Pending);
        Assert.Equal((new GridPos(5, 1), 1), (FoeAt(thrown), Allowance(thrown.State)));

        Assert.Equal([0, 1, 2], Options(Asked(seed => WithFoe(Make(seed), f => f with { Size = UnitSize.Large }))));
        Assert.Equal([0, 1, 2], Options(Asked(seed => WithFoe(Make(seed), f => f with { Size = UnitSize.Tiny }))));
        Assert.Null(Strike(WithFoe(Make(SeedWhere(x => WithFoe(Make(x), f => f with { Size = UnitSize.Huge }), Strike, PlainHit)), f => f with { Size = UnitSize.Huge })).State.Pending);

        // Nor is Empower, though the weapon's push moves any size. The Shove's own limit holds were it taken.
        int[] Of(UnitSize size)
        {
            var s = WithFoe(Scene(1, Driver(Empower), Warhammer), f => f with { Size = size });
            var plan = WeaponAttack.Plan(D, s, H, D.Ability("act.attack"), AttackMode.Melee, F);
            return [.. FreeShove.Options(D, s, H, F, D.Ability("act.attack"), plan, D.Ability(Empower), D.FindTalent(Drive)!)];
        }

        Assert.Equal([0, 1, 2], Of(UnitSize.Large));
        Assert.Equal([0], Of(UnitSize.Huge));
    }

    /// <summary>
    /// Prone is not offered on a target that has it, that cannot take it, or whose count of Topple is spent this round, nor beside a
    /// Topple of the same hit; one square more is. Armour that stops one Prone (Unbowed) is no bar.
    /// </summary>
    [Fact]
    public void Prone_is_offered_where_it_would_land()
    {
        int[] Offer(Func<GameState, GameState> change, string weapon = Longsword) => Options(Asked(seed => change(Make(seed, weapon))));

        Assert.Equal([0, 1, 2], Offer(s => s));
        Assert.Equal([0, 2], Offer(s => Holds(s, Catalogue.Prone, F)));
        Assert.Equal([0, 2], Offer(s => Holds(s, Rooted, F)));
        Assert.Equal([0, 2], Offer(s => GameState.MarkRound(s, F, RoundKeys.Topple)));
        Assert.Equal([0, 2], Offer(s => s, Mace));
        Assert.Equal([0, 1, 2], Offer(s => Wearing(s, Kneeguard)));

        // The mark of an earlier round, and another unit's, are no bar; the mace's Topple declined leaves the count to the Shove.
        Assert.Equal([0, 1, 2], Offer(s => GameState.MarkRound(s, F, RoundKeys.Topple) with { Combat = s.Combat! with { Round = 2 } }));
        Assert.Equal([0, 1, 2], Offer(s => GameState.MarkRound(s, H, RoundKeys.Topple)));
        static StepResult Declining(GameState s) => Engine.Apply(s, Command(H, F) with { DeclineVerb = true }, D);
        Assert.Equal([0, 1, 2], Options(Asked(seed => Make(seed, Mace), act: Declining)));
    }

    /// <summary>
    /// One square more is not offered where it changes nothing: behind a unit, where Press collides already, before a square that a
    /// forced move stops short of, or beyond the 3 squares of a hit; nor against Low Stance, which no Shove pushes (AR 14.4).
    /// </summary>
    [Fact]
    public void One_square_more_is_offered_where_it_acts()
    {
        Assert.Equal([0, 1], Options(Asked(seed => Make(seed, third: ToughFoe(3, 3, 1)))));
        Assert.Equal([0, 1, 2], Options(Asked(seed => Make(seed, third: ToughFoe(3, 4, 1))))); // it collides there, Press alone does not
        Assert.Equal([0, 1], Options(Asked(seed => Wearing(Make(seed), BoarHide))));
        Assert.Equal([0, 1], Options(Asked(seed => Make(seed), rules: D.WithStopShortSquares([new GridPos(4, 1)]))));
        Assert.Equal([0, 1, 2], Options(Asked(seed => Make(seed), rules: D.WithStopShortSquares([new GridPos(5, 1)]))));

        GameState Sweeping(ulong seed) => Scene(seed, Driver(Press, Sweep.Id));
        static StepResult Act(GameState s) => Engine.Apply(s, new UseAbilityCommand(H, Sweep.Id, new UnitsTarget([F]), null), D);

        // The record's own push of 3 leaves Press no square: it is not asked about, and with it there would be no Shove.
        var r = Act(Sweeping(SeedWhere(Sweeping, Act, PlainHit)));
        Assert.NotEqual(Press, r.State.Resolution?.Candidate);
        int[] Of(AbilityDefinition ability)
        {
            var s = Sweeping(1);
            var plan = WeaponAttack.Plan(D, s, H, ability, AttackMode.Melee, F);
            return [.. FreeShove.Options(D, s, H, F, ability, plan, D.Ability(Press), D.FindTalent(Drive)!)];
        }

        Assert.Equal([0], Of(Sweep));
        Assert.Equal([0, 1, 2], Of(D.Ability("act.attack")));
    }

    /// <summary>With neither Shove to make the hit asks nothing, and the allowance stays.</summary>
    [Fact]
    public void With_no_Shove_to_make_the_push_lands_unasked()
    {
        var r = Asked(seed => Holds(Make(seed, third: ToughFoe(3, 3, 1)), Catalogue.Prone, F));
        Assert.Null(r.State.Pending);
        Assert.Equal((1, 0), (Allowance(r.State), Moved(r).Squares));
        Assert.Single(r.Events.OfType<DecisionRequested>());
    }

    /// <summary>A target that falls to the damage is not Shoved: nothing is rolled and the allowance stays. The Technique is spent.</summary>
    [Theory]
    [InlineData(FreeShove.Prone)]
    [InlineData(FreeShove.Farther)]
    public void A_killing_hit_makes_no_Shove(int option)
    {
        var asked = Asked(seed => WithFoe(Make(seed), f => f with { Hp = 1 }));
        var r = Answer(D, asked.State, option);
        Assert.Null(r.State.FindUnit(F));
        Assert.DoesNotContain(r.Events, e => e is SkillContested or TurnAllowanceSpent or ForcedMoved);
        Assert.Equal((1, 1), (Allowance(r.State), Left(r.State)));
    }

    /// <summary>Unbowed armour stops the Prone of a won Shove for its charge. The count is spent, and the push goes on.</summary>
    [Fact]
    public void Unbowed_stops_the_Prone()
    {
        var r = Shoved(seed => Wearing(Make(seed), Kneeguard), FreeShove.Prone).Result;
        Assert.Equal(PropertyRules.UnbowedId, Assert.Single(r.Events.OfType<ItemChargeSpent>()).Pool);
        Assert.Equal(ConditionResistReason.ArmourVerb, Assert.Single(r.Events.OfType<ConditionResisted>()).Reason);
        Assert.False(Prone(r.State, F));
        Assert.True(GameState.RoundMarked(r.State, F, RoundKeys.Topple));
        Assert.Equal(1, Moved(r).Squares);
    }

    /// <summary>
    /// The count goes both ways (VG 6.4 rule 6): a target the Shove felled this round is not Toppled even once it has stood up, and
    /// next round it is. A mace's Topple comes first and spends it, whatever the save, and one square more is still there.
    /// </summary>
    [Fact]
    public void The_Prone_shares_Topples_count()
    {
        // The foe's Prone taken off and the hero given a mace for the next attack.
        var felled = Shoved(seed => Make(seed), FreeShove.Prone).Result.State;
        var plan = WeaponAttack.Plan(D, Make(1, Mace), H, D.Ability("act.attack"), AttackMode.Melee, F);
        var stood = felled with { Effects = felled.Effects.RemoveAll(e => e.EffectId == Catalogue.Prone) };
        Assert.False(Prone(stood, F));
        Assert.Null(WeaponAttack.ToppleSave(D, stood, H, F, plan));
        Assert.NotNull(WeaponAttack.ToppleSave(D, stood with { Combat = stood.Combat! with { Round = 2 } }, H, F, plan));

        var r = Shoved(seed => Make(seed, Mace), FreeShove.Farther).Result;
        var types = Types(r).ToList();
        Assert.InRange(types.IndexOf(typeof(SaveRolled)), 0, types.IndexOf(typeof(TurnAllowanceSpent)));
        Assert.Equal(2, Moved(r).Squares);
    }

    /// <summary>
    /// The count is the record's to share: with <c>sharesToppleCount</c> false a spent count is no bar and the Shove spends none, but a
    /// Topple of the same hit still comes first.
    /// </summary>
    [Fact]
    public void A_record_that_does_not_share_the_count_neither_reads_nor_spends_it()
    {
        var rules = RulesOn((TalentsKind.File, text => text.Replace("\"sharesToppleCount\": true", "\"sharesToppleCount\": false", StringComparison.Ordinal)));
        Assert.False(rules.FindTalent(Drive)!.SharesToppleCount);
        Assert.Equal([0, 1, 2], Options(Asked(seed => GameState.MarkRound(Make(seed), F, RoundKeys.Topple), rules: rules)));
        Assert.Equal([0, 2], Options(Asked(seed => Make(seed, Mace), rules: rules)));

        // The mace's own count spent, no Topple comes, and Prone is there again.
        Assert.Equal([0, 1, 2], Options(Asked(seed => GameState.MarkRound(Make(seed, Mace), F, RoundKeys.Topple), rules: rules)));
        var r = Shoved(seed => Make(seed), FreeShove.Prone, rules: rules).Result;
        Assert.True(Prone(r.State, F));
        Assert.False(GameState.RoundMarked(r.State, F, RoundKeys.Topple));
    }

    /// <summary>A charge with a save of its own takes the hit's save slot (W 7.2), so the mace has no Topple to come and Prone is offered.</summary>
    [Fact]
    public void A_charge_with_a_save_leaves_the_Prone_to_the_Shove()
    {
        var charge = PushCharge with
        {
            Id = "test.onhit.savepush",
            ForcedMovement = [new ForcedPart(ForcedKind.Push, 1, false, TechniquePush: true)],
            Resolve = new SaveResolve(Save.Fortitude),
        };
        var rules = RulesContext.Create(ItemFixtures.RepositoryWith([EffectsEdit([])]), abilities: [charge], items: ItemFixtures.All);
        Assert.Equal([0, 1, 2], Options(Asked(seed => Scene(seed, Driver(charge.Id), Mace), charge.Id, rules: rules)));
    }

    /// <summary>One damage event, one transform (CO 9.2): the Shove's Prone used it, so the charge's own condition lands untransformed.</summary>
    [Fact]
    public void The_Prone_uses_the_hits_one_transform()
    {
        var charge = PushCharge with
        {
            Id = "test.onhit.chillpush",
            ForcedMovement = [new ForcedPart(ForcedKind.Push, 1, false, TechniquePush: true)],
            Effects = [new AbilityEffect("test.chill2")],
        };
        static string Record(string id, string more = "") =>
            $$"""{"id": "{{id}}", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 3}]{{more}}}""";
        static string Turns(string by, string into) =>
            $$""", "relations": [{"kind": "transform", "by": {"condition": "{{by}}"}, "into": "{{into}}", "fallback": "none"}]""";
        var rules = RulesContext.Create(
            ItemFixtures.RepositoryWith(
            [
                ClassRecordKit.Append(
                    "conditions/conditions.json", Record("test.a"), Record("test.b"), Record("test.chill2"),
                    Record("test.damp2", Turns("test.chill2", "test.a")), Record("test.slip", Turns(Catalogue.Prone, "test.b"))),
                ConditionFixtures.EquivalenceRows("test.a", "test.b", "test.chill2", "test.damp2", "test.slip"),
                EffectsEdit([]),
            ]),
            abilities: [charge],
            items: ItemFixtures.All);
        GameState Set(ulong seed)
        {
            var s = Scene(seed, Driver(charge.Id));
            foreach (string id in new[] { "test.damp2", "test.slip" })
            {
                s = Dungeon.Core.Conditions.Conditions.Insert(rules, s, id, F, new EffectSource(F), ConditionInsert.None).Next;
            }

            return s;
        }

        var r = Shoved(Set, FreeShove.Prone, charge: charge.Id, rules: rules).Result;
        Assert.Equal(["test.b", "test.chill2"], r.Events.OfType<ConditionApplied>().Select(e => e.ConditionId));
    }

    /// <summary>Once per round: a second Press of the turn does not ask, and one of the hero's next turn does.</summary>
    [Fact]
    public void The_Shove_comes_once_a_round()
    {
        var spent = Shoved(seed => Make(seed), FreeShove.Farther).Result.State;
        spent = Engine.Apply(spent, new UseAbilityCommand(H, "ability.vanguard.onslaught", new SelfTarget()), D).State;
        var beside = WithFoe(spent, f => f with { Pos = new GridPos(2, 1) });

        // Every reseeded roll that hits asks about Press alone.
        GameState Again(GameState s, ulong seed) => s with { Rng = Make(seed).Rng };
        var second = Asked(seed => Again(beside, seed));
        Assert.Null(second.State.Pending);
        Assert.Equal((0, 0), (Left(second.State), Allowance(second.State)));

        var next = Engine.Apply(Engine.Apply(beside, new EndTurnCommand(H), D).State, new EndTurnCommand(F), D).State;
        Assert.Equal(1, Allowance(next));
        Assert.Equal([0, 1, 2], Options(Asked(seed => Again(next, seed))));
    }

    /// <summary>Momentum pays for Press and the talent asks all the same: it costs no Technique and is none of the free effects of VG 6.4 rule 3.</summary>
    [Fact]
    public void Press_taken_free_asks_too()
    {
        var asked = Asked(seed => Holding(Make(seed), new Momentum(F, 1)), take: Resolution.TakeFree);
        Assert.Equal([0, 1, 2], Options(asked));
        Assert.Equal((ChargePayer.Momentum, null, 2), (asked.State.Resolution!.Payer!.Value, Held(asked.State), Left(asked.State)));
        var r = Answer(D, asked.State, FreeShove.Prone);
        Assert.Equal((null, 2, 0), (Held(r.State), Left(r.State), Allowance(r.State)));
    }

    /// <summary>
    /// The strike that opens a fight counts as the hero's own turn, so it may fell its target. The allowance is then spent for round 1 as
    /// well, and back in round 2.
    /// </summary>
    [Fact]
    public void The_openers_strike_asks_and_spends_the_first_turns_allowance()
    {
        static GameState Quiet(ulong seed) => Make(seed) with { Combat = null };
        var (asked, r) = Shoved(Quiet, FreeShove.Prone);
        Assert.True(asked.Combat!.BeforeRound1);
        Assert.Equal([0, 1, 2], asked.Pending!.Options.ToArray());
        Assert.Equal(Snapshot.Save(r.State), Snapshot.Save(Answer(D, Snapshot.Load(Snapshot.Save(asked)), FreeShove.Prone).State));

        var s = r.State;
        long[] left = [-1, -1, -1];
        while (s.Combat!.Round < 3)
        {
            if (s.Combat.HoldsTurn(H))
            {
                left[s.Combat.Round] = Allowance(s);
            }

            s = Engine.Apply(s, new EndTurnCommand(s.Combat.CurrentUnit), D).State;
        }

        Assert.Equal([-1, 0, 1], left);
    }

    /// <summary>Driving follows the push to the square next to where it ends.</summary>
    [Fact]
    public void Driving_follows_the_longer_push()
    {
        var rules = RulesOn(SignatureFixtures.Edits);
        GameState Armed(ulong seed) =>
            InFight(Arm(rules, Make(seed) with { Combat = null, Items = [] }, H, SignatureFixtures.DrivingWarhammer), H, F);
        var r = Shoved(Armed, FreeShove.Farther, rules: rules).Result;
        Assert.Equal((3, new GridPos(5, 1), new GridPos(2, 1)), (Moved(r).Squares, FoeAt(r), r.State.FindUnit(H)!.Pos));
    }

    /// <summary>What the frame holds of the attack goes through the question: the verb declined, and the critical hit.</summary>
    [Fact]
    public void The_attack_is_the_same_after_the_question()
    {
        static StepResult Declining(GameState s) => Engine.Apply(s, Command(H, F) with { DeclineVerb = true }, D);
        var declined = Answer(D, Asked(seed => Make(seed, Warhammer), act: Declining).State, FreeShove.None);
        Assert.Equal(1, Moved(declined).Squares);
        Assert.Empty(declined.Events.OfType<VerbFired>());

        static GameState Plain(ulong seed) => Make(seed);
        var crit = Taken(D, Strike(Plain(SeedWhere(Plain, Strike, r => r.Ok && Rolled(r).Crit))));
        Assert.True(RollOn(Answer(D, crit.State, FreeShove.Prone)).Crit);
    }

    /// <summary>A save at the question goes on as without it, whatever the answer and whatever paid.</summary>
    [Theory]
    [InlineData(Longsword, Press, ChargePayer.Paid)]
    [InlineData(Warhammer, Empower, ChargePayer.Paid)]
    [InlineData(Longsword, Press, ChargePayer.Momentum)]
    public void A_save_at_the_question_goes_on_the_same(string weapon, string charge, ChargePayer payer)
    {
        bool free = payer == ChargePayer.Momentum;
        var s = Asked(
            seed => Holding(Scene(seed, Driver(charge), weapon), free ? new Momentum(F, 1) : null), charge,
            free ? Resolution.TakeFree : Resolution.Take).State;
        string json = Snapshot.Save(s);
        var loaded = Snapshot.Load(json);
        Assert.Equal(json, Snapshot.Save(loaded));
        Assert.Equal(StateDigest.Of(s), StateDigest.Of(loaded));
        foreach (int option in new[] { 0, 1, 2 })
        {
            var (kept, again) = (Answer(D, s, option), Answer(D, loaded, option));
            Assert.Equal(HeroReplayTests.Canon([.. kept.Events]), HeroReplayTests.Canon([.. again.Events]));
            Assert.Equal(Snapshot.Save(kept.State), Snapshot.Save(again.State));
            Assert.Equal(free ? 0 : 1, again.Events.OfType<MomentumGained>().Count());
        }
    }

    /// <summary>A saved question that a hand changed so that it still loads throws at the answer, whichever option is given.</summary>
    [Theory]
    [InlineData("an option less")]
    [InlineData("an option more")]
    [InlineData("another option")]
    [InlineData("the allowance spent")]
    [InlineData("a target out of reach")]
    [InlineData("another talent")]
    [InlineData("another charge")]
    public void A_forged_question_throws_at_the_answer(string forged)
    {
        var s = Asked(seed => Scene(seed, Driver(Press, PushCharge.Id))).State;
        var (frame, hero) = (s.Resolution!, s.FindUnit(H)!);
        var bad = forged switch
        {
            "an option less" => s with { Pending = s.Pending! with { Options = [0, 1] } },
            "an option more" => s with { Pending = s.Pending! with { Options = [0, 1, 2, 3] } },
            "another option" => s with { Pending = s.Pending! with { Options = [0, 1, 3] } },
            "the allowance spent" => Pools.Spend(D, s, H, DrivePool, 1).Next,
            "a target out of reach" => WithFoe(s, f => f with { Pos = new GridPos(3, 1) }),
            "another talent" => s with
            {
                Units = s.Units.Replace(hero, hero with { Class = hero.Class! with { Talents = [PivotKit.Pivot] } }),
                Resolution = frame with { Candidate = PivotKit.Pivot },
            },
            "another charge" => s with { Resolution = frame with { Taken = PushCharge.Id } },
            _ => throw new ArgumentException(forged),
        };

        Assert.True(Engine.Apply(Snapshot.Load(Snapshot.Save(s)), new AnswerDecisionCommand(s.Pending!.Id, 0), D).Ok);
        var loaded = Snapshot.Load(Snapshot.Save(bad));
        Assert.Throws<InvalidOperationException>(() => Engine.Apply(loaded, new AnswerDecisionCommand(s.Pending.Id, 0), D));
        Assert.Throws<InvalidOperationException>(() => Engine.Apply(loaded, new AnswerDecisionCommand(s.Pending.Id, 1), D));
    }
}
