using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Items;
using Dungeon.Core.Content;
using Dungeon.Core.Effects;
using Dungeon.Core.Stats;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary>
/// Adamant (M1-17g-2 Task 2; AR 8.1 rule 7, its M1 step 3; AR 14.2; lead's calls 1, 2, 7, 9, 10, 20 and 21; owner answers
/// OQ2 (a), OQ3 (b) and OQ4 (a) of M1-17g-1): at W 7.5 step 6 a critical hit against the wearer of an Adamant armour with
/// a charge left becomes a normal hit (it still hits; its dice are not doubled) and spends one per-rest charge (1 / 1 / 2
/// by band). The guard is decided in the plan (<c>Armour.CritGuardOf</c>, <c>AttackPlan.CritGuard</c>), applied at step 6
/// (<c>WeaponAttack.AtStepSix</c>) and spent at the landing, after the last Replan. An automatic policy: "ask me" is
/// decided as always with no prompt, and a minion's crit neither meets nor spends it. No verb, training, Strained,
/// minion-wearer or charged-exclusion gate.
/// <para>
/// The scene: H a party hero at Str 2 at (0,0) with a longsword; F an enemy tough foe at (1,0) in the Ironwood Vest
/// (<see cref="ForewarnedTests.IronwoodVest"/>; Adamant and Forewarned) and given <c>test.guarded</c> (+50 AC, so a hit is
/// a natural 20). <c>InFight(H, F)</c> in round 2, so F's Forewarned is closed and H rolls at Normal. F is an enemy
/// wearer, so these scenes are in memory only (an enemy armour slot fails load). One row swaps the cast:
/// <c>Adamant_policy_rows</c>' "ask me" row makes F a party hero in the vest and H a tough foe, because
/// <c>GameState.Create</c> refuses "ask me" on an enemy unit; that row is M1's real OQ2 (a) case. <see cref="R"/> is
/// <c>WeaponFixtures.RulesWith([Opportunity()])</c>, whose effect records include Guarded, Keen and Frail.
/// </para>
/// </summary>
public class AdamantTests
{
    internal const string Hide = "item.armour.hide";

    private const string Longsword = "item.weapon.longsword";
    private const string Longbow = "item.weapon.longbow";
    private const string Greataxe = "item.weapon.greataxe";
    private const string Spear = "item.weapon.spear";
    private const string Rapier = "item.weapon.rapier";
    private const string Greatclub = "item.weapon.thudding_greatclub";

    private static readonly RulesContext R = WeaponFixtures.RulesWith([AbilityFixtures.Opportunity()]);

    private static readonly UnitId H = new(1);
    private static readonly UnitId F = new(2);
    private static readonly UnitId X = new(3);

    // H (Str 2) at (0,0) with `weapon` (none when null); F a tough foe at (`fx`,0) in `armour` (none when null), Guarded
    // unless `guarded` is false; in a fight, H first (F first when `fFirst`), in round 2.
    private static GameState Scene(
        ulong seed, string? armour = ForewarnedTests.IronwoodVest, string? weapon = Longsword, Func<Unit, Unit>? h = null,
        Func<Unit, Unit>? f = null, bool guarded = true, int fx = 1, int dex = 0, bool fFirst = false)
    {
        var hero = WeaponFixtures.Hero(1, 0, 0, str: 2, dex: dex);
        var foe = WeaponFixtures.ToughFoe(2, fx, 0);
        var s = GameState.Create(GridMap.Parse("....."), [h is null ? hero : h(hero), f is null ? foe : f(foe)], seed);
        s = WeaponFixtures.Arm(R, s, H, weapon);
        if (armour is not null)
        {
            s = ItemFixtures.Seed(R, s, (armour, new ArmourSlot(F), 1)).State;
        }

        if (guarded)
        {
            s = WeaponFixtures.Give(s, F, AbilityFixtures.Guarded);
        }

        return Round2(fFirst ? WeaponFixtures.InFight(s, F, H) : WeaponFixtures.InFight(s, H, F));
    }

    private static GameState Round2(GameState s) => s with { Combat = s.Combat! with { Round = 2 } };

    private static StepResult Strike(GameState s, RulesContext? rules = null, AttackMode mode = AttackMode.Melee, UnitId? target = null) =>
        Engine.Apply(s, new UseAbilityCommand(H, WeaponFixtures.Attack, new UnitsTarget([target ?? F]), mode), rules ?? R);

    private static AttackPlan Plan(GameState s, RulesContext? rules = null, AttackMode mode = AttackMode.Melee) =>
        WeaponAttack.Plan(rules ?? R, s, H, (rules ?? R).Ability(WeaponFixtures.Attack), mode, F);

    // The first scene (through `make`) on which H's strike hits: a natural 20 under Guarded.
    private static (GameState S, StepResult R) Natural20(Func<ulong, GameState> make, RulesContext? rules = null, AttackMode mode = AttackMode.Melee)
    {
        ulong seed = WeaponFixtures.SeedWhere(make, s => Strike(s, rules, mode), r => r.Ok && WeaponFixtures.Rolled(r).Hit);
        Assert.NotEqual(0UL, seed);
        var s = make(seed);
        var r = Strike(s, rules, mode);
        Assert.Equal(20, WeaponFixtures.Rolled(r).Roll.Kept);
        return (s, r);
    }

    private static int ArmourOf(GameState s, UnitId unit) => Inventory.At(s, new ArmourSlot(unit))!.Id;

    private static int? Pool(GameState s, UnitId unit, int armour, RulesContext? rules = null) =>
        ItemPools.Current(rules ?? R, s, Inventory.Find(s, armour)!, PropertyRules.AdamantId);

    private static ItemChargeSpent[] AdamantSpends(IEnumerable<GameEvent> events) =>
        [.. events.OfType<ItemChargeSpent>().Where(e => e.Pool == PropertyRules.AdamantId)];

    private static DamageRolled DamageOn(IEnumerable<GameEvent> events, UnitId unit) =>
        events.OfType<DamageRolled>().Single(d => d.Target == unit);

    // A natural 20 on F downgraded: a hit, no crit, normal dice, and exactly one Adamant spend on F's armour.
    private static void AssertDowngraded(StepResult r, int armour)
    {
        Assert.True(r.Ok, r.Error.ToString());
        Assert.Equal(20, WeaponFixtures.Rolled(r).Roll.Kept);
        Assert.True(WeaponFixtures.Rolled(r) is { Hit: true, Crit: false });
        Assert.False(DamageOn(r.Events, F).Roll.Crit);
        Assert.Equal([new ItemChargeSpent(F, armour, PropertyRules.AdamantId)], AdamantSpends(r.Events));
    }

    // A natural 20 on F doubled: a crit, crit dice, and no Adamant spend.
    private static void AssertDoubled(StepResult r)
    {
        Assert.True(r.Ok, r.Error.ToString());
        Assert.Equal(20, WeaponFixtures.Rolled(r).Roll.Kept);
        Assert.True(WeaponFixtures.Rolled(r) is { Hit: true, Crit: true });
        Assert.True(DamageOn(r.Events, F).Roll.Crit);
        Assert.Empty(AdamantSpends(r.Events));
    }

    // --- The downgrade (AR 8.1 rule 7; lead's calls 1, 9) ---

    [Fact]
    public void A_guarded_natural_20_hits_with_normal_dice_and_spends_a_charge()
    {
        var (s, r) = Natural20(x => Scene(x));
        int vest = ArmourOf(s, F);
        var plan = Plan(s);
        Assert.Equal(new CritGuard(vest, PropertyRules.AdamantId), plan.CritGuard);

        AssertDowngraded(r, vest);
        // Lead's call 9: n dice, not 2n.
        var damage = DamageOn(r.Events, F);
        Assert.Equal(plan.Parts[0].Dice, damage.Roll.Parts[0].Faces.Length);

        // The spend comes after the roll and before the damage.
        var events = r.Events.ToList();
        int rolled = events.FindIndex(e => e is AttackRolled);
        int spent = events.IndexOf(new ItemChargeSpent(F, vest, PropertyRules.AdamantId));
        Assert.True(rolled < spent && spent < events.IndexOf(damage), $"rolled {rolled}, spent {spent}");
        Assert.Equal(0, Pool(r.State, F, vest));
    }

    [Fact]
    public void Plain_hide_doubles_the_same_natural_20()
    {
        // The same seed as the vest's fact, with F in plain hide (the same AC: neither adds to it).
        ulong seed = WeaponFixtures.SeedWhere(x => Scene(x), s => Strike(s), r => r.Ok && WeaponFixtures.Rolled(r).Hit);
        Assert.NotEqual(0UL, seed);
        var s = Scene(seed, armour: Hide);
        Assert.Null(Plan(s).CritGuard);
        var r = Strike(s);
        AssertDoubled(r);
        Assert.Empty(r.Events.OfType<ItemChargeSpent>());
    }

    // --- The policy (owner answers OQ2 (a), OQ3 (b); lead's call 20) ---

    [Theory]
    [InlineData(ReactionMode.Never, false)]
    [InlineData(ReactionMode.Always, true)]
    // OQ2 (a): "ask me" is decided as always, with no prompt. Only a party unit may hold "ask me" (GameState refuses it
    // on an enemy), so this row swaps the factions: F is a party hero wearing the vest and H a tough foe striking with the
    // longsword, M1's real case. The swapped F's settings are built on the replaced foe's `u.Reactions`, not the hero's
    // own; both fixtures start with none, so the row sets exactly one setting, Adamant's.
    [InlineData(ReactionMode.AskMe, true)]
    [InlineData(ReactionMode.WhilePoolAtLeastHalf, true)]
    public void Adamant_policy_rows(ReactionMode mode, bool downgraded)
    {
        bool swap = mode == ReactionMode.AskMe;
        var (_, r) = Natural20(x => Scene(
            x,
            h: u => swap ? WeaponFixtures.ToughFoe(1, 0, 0) with { Abilities = [WeaponFixtures.Attack] } : u,
            f: u => (swap ? WeaponFixtures.Hero(2, 1, 0) : u) with
            {
                Reactions = Reactions.With(u.Reactions, PropertyRules.AdamantId, mode),
            }));
        var vest = ArmourOf(r.State, F);
        if (downgraded)
        {
            AssertDowngraded(r, vest);
        }
        else
        {
            AssertDoubled(r);
        }

        Assert.Empty(r.Events.OfType<DecisionRequested>());
        Assert.Null(r.State.Pending);
    }

    [Fact]
    public void An_empty_pool_has_no_Adamant()
    {
        GameState Make(ulong x)
        {
            var s = Scene(x);
            return ItemPools.Spend(s, F, ArmourOf(s, F), PropertyRules.AdamantId).Next;
        }

        var (s, r) = Natural20(Make);
        Assert.Equal(0, Pool(s, F, ArmourOf(s, F)));
        Assert.Null(Plan(s).CritGuard);
        AssertDoubled(r);
    }

    // OQ3 (b): a minion's crit neither meets nor spends Adamant. Control: A_guarded_natural_20_hits_with_normal_dice_and_spends_a_charge.
    [Fact]
    public void A_minions_crit_spends_nothing()
    {
        var (s, r) = Natural20(x => Scene(x, h: u => u with { Rank = UnitRank.Minion }));
        Assert.Null(Plan(s).CritGuard);
        AssertDoubled(r);
        Assert.Equal(1, Pool(r.State, F, ArmourOf(s, F)));
    }

    // --- Second attacks (lead's calls 1 and 10) ---

    [Fact]
    public void A_Cleave_second_is_downgraded_and_spends_in_the_Cleave()
    {
        // H (Str 2) at (0,1) with a greataxe; F at (1,1) in plain hide, not Guarded; X an enemy at (1,0) in the Ironwood
        // Vest, Guarded, beside F and in H's reach (Cleave_preview_is_exact's places). Round 2, H's turn.
        GameState Make(ulong x)
        {
            var s = GameState.Create(
                GridMap.Parse(".....", "....."),
                [WeaponFixtures.Hero(1, 0, 1, str: 2), WeaponFixtures.ToughFoe(2, 1, 1), WeaponFixtures.ToughFoe(3, 1, 0)],
                x);
            s = WeaponFixtures.Arm(R, s, H, Greataxe);
            s = ItemFixtures.Seed(R, s, (Hide, new ArmourSlot(F), 1), (ForewarnedTests.IronwoodVest, new ArmourSlot(X), 1)).State;
            s = WeaponFixtures.Give(s, X, AbilityFixtures.Guarded);
            return Round2(WeaponFixtures.InFight(s, H, F, X));
        }

        static bool Wanted(StepResult r) =>
            r.Ok
            && r.Events.OfType<AttackRolled>().Any(a => a.Target == F && a.Result.Hit)
            && r.Events.OfType<AttackRolled>().Any(a => a.Target == X && a.Result.Roll.Kept == 20);

        ulong seed = WeaponFixtures.SeedWhere(Make, s => Strike(s), Wanted);
        Assert.NotEqual(0UL, seed);
        var s = Make(seed);
        int xVest = ArmourOf(s, X);
        var r = Strike(s);
        Assert.True(Wanted(r));

        var events = r.Events.ToList();
        var cleaveRoll = events.OfType<AttackRolled>().Single(a => a.Target == X);
        Assert.True(cleaveRoll.Result is { Hit: true, Crit: false });
        int declared = events.FindLastIndex(e => e is AttackDeclared);
        Assert.Equal(AttackRole.Cleave, ((AttackDeclared)events[declared]).Role);
        int rolled = events.IndexOf(cleaveRoll);
        int spent = events.IndexOf(new ItemChargeSpent(X, xVest, PropertyRules.AdamantId));
        var damage = DamageOn(events, X);
        Assert.False(damage.Roll.Crit);
        Assert.True(
            declared < rolled && rolled < spent && spent < events.IndexOf(damage),
            $"declared {declared}, rolled {rolled}, spent {spent}");
        Assert.Single(AdamantSpends(events));
        Assert.Equal(0, Pool(r.State, X, xVest));
    }

    // Lead's call 10: the Skewer second reads the face, never the crit, so a downgraded natural 20 still hits it; its
    // damage is already not doubled, and it has no guard of its own to spend.
    [Fact]
    public void A_Skewer_second_is_hit_and_spends_nothing()
    {
        // H (Str 2) at (0,1) with a spear; F at (1,1) and U at (2,1), on Skewer's line behind F, each in the Ironwood Vest
        // and Guarded. Round 2, H's turn.
        var u = X;
        GameState Make(ulong x)
        {
            var s = GameState.Create(
                GridMap.Parse(".....", "....."),
                [WeaponFixtures.Hero(1, 0, 1, str: 2), WeaponFixtures.ToughFoe(2, 1, 1), WeaponFixtures.ToughFoe(3, 2, 1)],
                x);
            s = WeaponFixtures.Arm(R, s, H, Spear);
            s = ItemFixtures.Seed(
                R, s, (ForewarnedTests.IronwoodVest, new ArmourSlot(F), 1), (ForewarnedTests.IronwoodVest, new ArmourSlot(u), 1)).State;
            s = WeaponFixtures.Give(WeaponFixtures.Give(s, F, AbilityFixtures.Guarded), u, AbilityFixtures.Guarded);
            return Round2(WeaponFixtures.InFight(s, H, F, u));
        }

        var (s, r) = Natural20(Make);
        int fVest = ArmourOf(s, F);
        int uVest = ArmourOf(s, u);
        AssertDowngraded(r, fVest);
        Assert.False(DamageOn(r.Events, u).Roll.Crit);
        Assert.Equal(1, Pool(r.State, u, uVest));
        Assert.DoesNotContain(r.Events.OfType<ItemChargeSpent>(), e => e.Unit == u);
    }

    // --- Where Adamant is off ---

    // pin: passes once it compiles; positive control in the fact (the seam unit's armour holds Adamant) and
    // A_guarded_natural_20_hits_with_normal_dice_and_spends_a_charge. A seam unit's gear has no instance, so no pool.
    [Fact]
    public void Adamant_is_off_for_a_seam_unit()
    {
        var r2 = R.WithMonsterArmour([new MonsterArmour(F, R.FindItem(ForewarnedTests.IronwoodVest), null, null)]);
        var (s, r) = Natural20(x => Scene(x, armour: null), r2);
        Assert.Contains(PropertyRules.AdamantId, Armour.WornOf(r2, s, s.FindUnit(F)!)!.Properties);
        Assert.Null(Armour.CritGuardOf(r2, s, H, F));
        Assert.True(WeaponFixtures.Rolled(r) is { Hit: true, Crit: true });
        Assert.True(DamageOn(r.Events, F).Roll.Crit);
        Assert.Empty(r.Events.OfType<ItemChargeSpent>());
    }

    // --- Several gear spends on one attack (Review Focus 5) ---

    [Fact]
    public void Hailguard_then_Adamant_both_spend_on_one_ranged_natural_20()
    {
        // H with a longbow and Keen at distance 2; F holds Hailstruck in its off hand and wears the vest. Hailguard turns
        // Advantage into Normal and spends (the band row 704 pattern), so a natural 20 is 1 in 20.
        GameState Make(ulong x)
        {
            var s = Scene(x, weapon: Longbow, fx: 2);
            s = WeaponFixtures.Arm(R, s, F, null, HailguardTests.Hailstruck);
            return WeaponFixtures.Give(s, H, WeaponFixtures.KeenId);
        }

        var (s, r) = Natural20(Make);
        int vest = ArmourOf(s, F);
        int shield = s.Items.Single(i => i.Record == HailguardTests.Hailstruck).Id;
        var plan = Plan(s);
        Assert.Equal(PropertyRules.HailguardId, plan.Gear?.Id);
        Assert.Equal(RollMode.Normal, plan.Setup.Mode);

        AssertDowngraded(r, vest);
        Assert.Equal(
            [new ItemChargeSpent(F, shield, PropertyRules.HailguardId), new ItemChargeSpent(F, vest, PropertyRules.AdamantId)],
            r.Events.OfType<ItemChargeSpent>().ToArray());
    }

    // Rule 7 has no charged exclusion: a raised wearer still downgrades.
    [Fact]
    public void A_raised_wearer_still_downgrades()
    {
        // F also holds Toll-Taker's Shield, raised: hand-set (reachable by F raising on its own turn; 17f-2 call 18).
        GameState Make(ulong x)
        {
            var s = WeaponFixtures.Arm(R, Scene(x), F, null, RaiseTests.TollTakers);
            return s with { Units = [.. s.Units.Select(u => u.Id == F ? u with { Budget = u.Budget with { Raised = true } } : u)] };
        }

        var (s, r) = Natural20(Make);
        Assert.True(s.FindUnit(F)!.Budget.Raised);
        Assert.True(Armour.ChargedBonus(R, s, F, AcAttack.Plain) > 0);
        AssertDowngraded(r, ArmourOf(s, F));
    }

    // --- Suspensions (Review Focus 2; lead's call 1) ---

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void An_on_hit_frame_downgrades_after_the_replan(bool take)
    {
        // H wields the Thudding Greatclub on its own turn (ThunderousTests' scene) against the Guarded vest F: the natural 20
        // suspends on the Thunderous ask.
        ulong seed = WeaponFixtures.SeedWhere(
            x => Scene(x, weapon: Greatclub),
            s => Strike(s),
            r => r.Ok && WeaponFixtures.Rolled(r).Hit && r.State.Pending is { Kind: DecisionKind.OnHit });
        Assert.NotEqual(0UL, seed);
        var s = Scene(seed, weapon: Greatclub);
        int vest = ArmourOf(s, F);
        var asked = Strike(s);
        Assert.Equal(20, WeaponFixtures.Rolled(asked).Roll.Kept);
        Assert.True(WeaponFixtures.Rolled(asked) is { Hit: true, Crit: false });
        Assert.Empty(AdamantSpends(asked.Events));
        Assert.Equal(1, Pool(asked.State, F, vest));

        var r = Engine.Apply(asked.State, new AnswerDecisionCommand(asked.State.Pending!.Id, take ? Resolution.Take : Resolution.Decline), R);
        Assert.True(r.Ok, r.Error.ToString());
        var events = r.Events.ToList();
        Assert.Single(AdamantSpends(events));
        int resolved = events.FindIndex(e => e is DecisionResolved);
        int spent = events.IndexOf(new ItemChargeSpent(F, vest, PropertyRules.AdamantId));
        var damage = DamageOn(events, F);
        Assert.False(damage.Roll.Crit);
        Assert.True(resolved >= 0 && resolved < spent && spent < events.IndexOf(damage), $"resolved {resolved}, spent {spent}");
        Assert.Equal(0, Pool(r.State, F, vest));
    }

    [Fact]
    public void An_opportunity_attack_is_downgraded()
    {
        // F's turn; H holds the fixture OA (Reactions.Take throws otherwise) and strikes F as F leaves.
        GameState Make(ulong x) => Scene(
            x, fFirst: true,
            h: u => u with { Abilities = [.. u.Abilities.Append(AbilityFixtures.OpportunityAttack).Order(StringComparer.Ordinal)] });

        static AttackRolled? Roll(GameState s) =>
            Resolution.Opportunity(R, s, H, AbilityFixtures.OpportunityAttack, F).Events.OfType<AttackRolled>().FirstOrDefault();

        ulong seed = 0;
        for (ulong x = 1; x < 2000 && seed == 0; x++)
        {
            if (Roll(Make(x)) is { Result.Roll.Kept: 20 })
            {
                seed = x;
            }
        }

        Assert.NotEqual(0UL, seed);
        var s = Make(seed);
        int vest = ArmourOf(s, F);
        Assert.True(s.Combat!.HoldsTurn(F));
        var (events, next) = Resolution.Opportunity(R, s, H, AbilityFixtures.OpportunityAttack, F);
        Assert.True(events.OfType<AttackRolled>().Single().Result is { Hit: true, Crit: false });
        Assert.False(DamageOn(events, F).Roll.Crit);
        Assert.Equal([new ItemChargeSpent(F, vest, PropertyRules.AdamantId)], AdamantSpends(events));
        Assert.Equal(0, Pool(next, F, vest));
    }

    // --- The band and the cap (OQ4 (a)) ---

    // The HailguardTests.Band_3_gives_two_uses precedent: the b3 band gives two uses, so two natural 20s are downgraded
    // and the third is doubled.
    [Fact]
    public void Band_3_downgrades_two_crits_then_doubles_the_third()
    {
        // F at level 9 (b3), keeping ToughFoe's table HP 60.
        var s = Scene(7, f: u => u with { Stats = u.Stats with { Level = 9 } });
        int vest = ArmourOf(s, F);
        Assert.Equal(2, Pool(s, F, vest));

        // The combat stream is hand-set before each strike: the first x whose strike on the current state is a natural 20.
        StepResult Natural(GameState state)
        {
            for (ulong x = 1; x < 2000; x++)
            {
                var r = Strike(state with { Rng = RunStreams.FromSeed(x) });
                if (r.Ok && WeaponFixtures.Rolled(r).Roll.Kept == 20)
                {
                    return r;
                }
            }

            throw new InvalidOperationException("No stream gives a natural 20.");
        }

        GameState Next(GameState state)
        {
            foreach (var unit in new[] { H, F })
            {
                var r = Engine.Apply(state, new EndTurnCommand(unit), R);
                Assert.True(r.Ok, r.Error.ToString());
                state = r.State;
            }

            Assert.True(state.Combat!.HoldsTurn(H));
            return state;
        }

        int spent = 0;
        var first = Natural(s);
        AssertDowngraded(first, vest);
        spent += AdamantSpends(first.Events).Length;

        var second = Natural(Next(first.State));
        AssertDowngraded(second, vest);
        spent += AdamantSpends(second.Events).Length;
        Assert.Equal(0, Pool(second.State, F, vest));

        var third = Natural(Next(second.State));
        AssertDoubled(third);
        spent += AdamantSpends(third.Events).Length;
        Assert.Equal(2, spent);
    }

    // --- A property, not a verb (lead's call 20's gates) ---

    public static TheoryData<string> SwitchOffRows => new() { "untrained", "strained", "minion wearer" };

    [Theory]
    [MemberData(nameof(SwitchOffRows))]
    public void Adamant_survives_the_verb_switch_off(string row)
    {
        var rules = row == "untrained" ? R.WithArmourTraining([new UnitArmourTraining(F, ArmourTraining.None, false)]) : R;
        GameState Make(ulong x) => row switch
        {
            // Chain mail's threshold is Str 1.
            "strained" => Scene(
                x, armour: ForewarnedTests.HoundCollarMail,
                f: u => u with { Stats = u.Stats with { Abilities = u.Stats.Abilities.With(Ability.Strength, 0) } }),
            "minion wearer" => Scene(x, f: u => u with { Rank = UnitRank.Minion }),
            _ => Scene(x),
        };

        var (s, r) = Natural20(Make, rules);
        string verb = row == "strained" ? ArmourVerbIds.Ringed : ArmourVerbIds.SureFooted;
        Assert.False(Armour.VerbOn(rules, s, F, verb));
        AssertDowngraded(r, ArmourOf(s, F));
    }

    // Lead's call 21: rule 7 has no outcome test, so a natural 20 with nothing to double still spends.
    [Fact]
    public void A_natural_20_with_nothing_to_double_still_spends()
    {
        var (s, r) = Natural20(x => Scene(x, weapon: null), mode: AttackMode.Unarmed);
        AssertDowngraded(r, ArmourOf(s, F));
    }

    // M1-17g-2 Task 3 (lead's call 8; Review Focus 4): the preview against F in the vest (no Guarded). The Adamant line's
    // chance is P(natural 20): 1/20 at Normal and 39/400 at Advantage (H Keen). The hit chance equals the spent twin's,
    // and the expected damage counts every hit, the natural 20 included, at the normal mean.
    [Fact]
    public void The_preview_folds_Adamant_and_shows_its_spend_chance()
    {
        TargetPreview Of(GameState s) => Assert.Single(AbilityUse.Preview(R, s, H, WeaponFixtures.Attack, new UnitsTarget([F])).Targets);

        var charged = Scene(7, guarded: false);
        var t = Of(charged);
        Assert.Equal(RollMode.Normal, t.Setup!.Value.Mode);
        Assert.Equal(Rational.Of(1, 20), Assert.Single(t.Attack!.Verbs, v => v.Verb == PropertyRules.AdamantId).Chance);

        var spent = ItemPools.Spend(charged, F, ArmourOf(charged, F), PropertyRules.AdamantId).Next;
        var twin = Of(spent);
        Assert.DoesNotContain(twin.Attack!.Verbs, v => v.Verb == PropertyRules.AdamantId);
        Assert.Equal(twin.Chance, t.Chance);

        var (normal, crits, den) = PreviewKit.Faces(t);
        Assert.True(crits > 0);
        Assert.Equal(PreviewKit.Ratio(normal + crits, den).Multiply(PreviewKit.Mean(R, charged, t, false)), t.ExpectedDamage);
        Assert.NotEqual(twin.ExpectedDamage, t.ExpectedDamage);

        var keen = Of(WeaponFixtures.Give(charged, H, WeaponFixtures.KeenId));
        Assert.Equal(RollMode.Advantage, keen.Setup!.Value.Mode);
        Assert.Equal(Rational.Of(39, 400), Assert.Single(keen.Attack!.Verbs, v => v.Verb == PropertyRules.AdamantId).Chance);
    }

    // Lead's call 7: the ability choice values a guarded crit as a normal hit.
    [Fact]
    public void ChoiceValue_reads_the_crit_guard()
    {
        long Value(GameState s) =>
            WeaponAttack.ChoiceValue(R, s, H, R.Ability(WeaponFixtures.Attack), AttackMode.Melee, F, Ability.Dexterity);

        var charged = Scene(7, weapon: Rapier, dex: 3, guarded: false);
        var spent = ItemPools.Spend(charged, F, ArmourOf(charged, F), PropertyRules.AdamantId).Next;
        Assert.Equal(Armour.AC(R, charged, F, AcAttack.Plain), Armour.AC(R, spent, F, AcAttack.Plain));
        Assert.Equal(RollMode.Normal, Plan(charged).Setup.Mode);
        Assert.Equal(RollMode.Normal, Plan(spent).Setup.Mode);
        Assert.NotNull(Plan(charged).CritGuard);
        Assert.Null(Plan(spent).CritGuard);

        Assert.True(Value(charged) < Value(spent), $"charged {Value(charged)}, spent {Value(spent)}");
    }
}
