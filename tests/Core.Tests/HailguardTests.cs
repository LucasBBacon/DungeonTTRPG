using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.ContestKit;

namespace Dungeon.Core.Tests;

// The class shares its name with its namespace, so name it explicitly inside this namespace.
using Conditions = Dungeon.Core.Conditions.Conditions;

/// <summary>
/// Hailguard (M1-17f-2 Task 4; AR 14.5, AR 8.1 rule 6's charges tier; lead's calls 3, 15, 16 and 17; owner answer OQ3 (a)):
/// a ranged weapon attack roll by a non-minion against the holder of a Hailstruck Shield in its active off hand has
/// disadvantage, spending one shield charge (1 / 1 / 2 per rest) on a hit or a miss, and only when it changes the mode.
/// No reaction economy, no faction gate, no training gate; "ask me" fires as <c>always</c> with no prompt; the
/// <c>nonMinion</c> filter is fixed. Below every body-armour tier, and off while the AC holds Raise's charged bonus.
/// <para>
/// The scene (the flipped pin's, <c>ArmourPropertyInertTests.Hailguard_gives_a_ranged_shot_disadvantage</c>): H a party
/// hero at Str 2, Dex 3 with a longbow at (0,1); F a tough foe at (3,1) holding <see cref="Hailstruck"/> in set A's off
/// hand; <c>InFight(H, F)</c> (F in slot 1; F wears nothing, so no Forewarned). <see cref="R"/> is
/// <see cref="RollModeCapTests.R"/>. <see cref="RShield"/> adds the test shield of lead's call 17, holding Raise and
/// Hailguard.
/// </para>
/// </summary>
public class HailguardTests
{
    internal const string Hailstruck = "item.shield.hailstruck_shield";

    private const string TestShield = "item.shield.test_raise_hailguard";
    private const string Longbow = "item.weapon.longbow";
    private const string Longsword = "item.weapon.longsword";
    private const string Handaxe = "item.weapon.handaxe";
    private const string Pike = "item.weapon.pike";
    private const string LightCrossbow = "item.weapon.light_crossbow";
    private const string Incapacitating = "test.hail.incapacitating";

    private static readonly RulesContext R = RollModeCapTests.R;

    // ChargeFixtures.Rules' body with the test notable added (ChargeFixtures.Rules takes effect defs only).
    private static readonly RulesContext RShield = RulesContext.Create(
        ItemFixtures.RepositoryWith(
        [
            .. SignatureFixtures.Edits,
            .. ChargeFixtures.Edits,
            .. PropertyFixtures.Notable(TestShield, "item.shield.shield", "uncommon", "prop.raise", "prop.hailguard"),
            WeaponFixtures.EffectsEdit(
            [
                Def(RollModeCapTests.Adv, "condition", Roll("attackRoll", "advantage")),
                Def(RollModeCapTests.Dis, "condition", Roll("attackRoll", "disadvantage")),
            ]),
        ]),
        pools: AbilityFixtures.PoolTable,
        items: [.. ItemFixtures.All, WeaponFixtures.Wand]);

    // R with Incapacitating: a hard condition that denies the action and the bonus action and implies cond.incapacitated,
    // as DenialFixtures.Stun makes a unit incapacitated (IncapacitationTests). Unlike cond.stunned, the one M1 condition
    // implying it, it gives no attacksAgainst advantage, so the base mode stays Normal (incapacitation is implied-only:
    // Denials.Incapacitated reads Relations.Implied, so holding cond.incapacitated itself does not count).
    private static readonly RulesContext RIncap = RulesContext.Create(
        ItemFixtures.RepositoryWith(
        [
            .. SignatureFixtures.Edits,
            .. ChargeFixtures.Edits,
            WeaponFixtures.EffectsEdit(
            [
                Def(RollModeCapTests.Adv, "condition", Roll("attackRoll", "advantage")),
                Def(RollModeCapTests.Dis, "condition", Roll("attackRoll", "disadvantage")),
            ]),
            ("conditions/conditions.json", text => text.Replace(
                "\"conditions\": [",
                "\"conditions\": [" + $$$"""{"id": "{{{Incapacitating}}}", "polarity": "harmful", "tier": "hard", "denies": {"action": true, "bonus": true}, "duration": [{"turns": 1}], "implies": ["cond.incapacitated"], "boss": {"downgrade": "none"}}, """,
                StringComparison.Ordinal)),
            ConditionFixtures.EquivalenceRows(Incapacitating),
        ]),
        pools: AbilityFixtures.PoolTable,
        items: [.. ItemFixtures.All, WeaponFixtures.Wand]);

    private static readonly UnitId H = new(1);
    private static readonly UnitId F = new(2);
    private static readonly UnitId U = new(3);

    // H (Str 2, Dex 3) at (0,1) with `weapon` (`hOff` in its off hand when given); F a tough foe at (`fx`,1) holding
    // `shield` in `set`'s off hand; U, when asked, a tough foe at (`fx`+1,1) holding Hailstruck. In a fight, H first, unless
    // calm.
    private static GameState Scene(
        RulesContext? rules = null, ulong seed = 7, string weapon = Longbow, string? hOff = null, int fx = 3,
        string shield = Hailstruck, WeaponSetId set = WeaponSetId.A, Func<Unit, Unit>? h = null, Func<Unit, Unit>? f = null,
        bool withU = false, bool calm = false)
    {
        var r = rules ?? R;
        var hero = WeaponFixtures.Hero(1, 0, 1, str: 2, dex: 3);
        var foe = WeaponFixtures.ToughFoe(2, fx, 1);
        List<Unit> units = [h is null ? hero : h(hero), f is null ? foe : f(foe)];
        if (withU)
        {
            units.Add(WeaponFixtures.ToughFoe(3, fx + 1, 1));
        }

        var s = GameState.Create(GridMap.Parse("..........", "..........", ".........."), [.. units], seed);
        s = WeaponFixtures.Arm(r, s, H, weapon, hOff);
        s = WeaponFixtures.Arm(r, s, F, null, shield, set);
        if (withU)
        {
            s = WeaponFixtures.Arm(r, s, U, null, Hailstruck);
        }

        return calm ? s : withU ? WeaponFixtures.InFight(s, H, F, U) : WeaponFixtures.InFight(s, H, F);
    }

    private static AttackPlan Plan(GameState s, AttackMode mode = AttackMode.Melee, RulesContext? rules = null, AttackRole? role = null)
    {
        var r = rules ?? R;
        return WeaponAttack.Plan(r, s, H, r.Ability(WeaponFixtures.Attack), mode, F, role: role);
    }

    private static ItemInstance ShieldOf(GameState s, UnitId holder) =>
        s.Items.Single(i => i.Location.Holder == holder && i.Location is WeaponSetSlot { Hand: Hand.Off });

    private static int? Pool(GameState s, UnitId holder = default, RulesContext? rules = null) =>
        ItemPools.Current(rules ?? R, s, ShieldOf(s, holder == default ? F : holder), PropertyRules.HailguardId);

    private static StepResult Shoot(GameState s, AttackMode? mode = null, RulesContext? rules = null, UnitId? user = null, UnitId? target = null)
    {
        var r = Engine.Apply(s, WeaponFixtures.Command(user ?? H, target ?? F, mode), rules ?? R);
        Assert.True(r.Ok, r.Error.ToString());
        return r;
    }

    private static RollMode Declared(StepResult r) => r.Events.OfType<AttackDeclared>().Single().RollMode;

    private static void AssertSpent(StepResult r, int shield, UnitId? holder = null)
    {
        Assert.Equal(
            [new ItemChargeSpent(holder ?? F, shield, PropertyRules.HailguardId)],
            r.Events.OfType<ItemChargeSpent>().ToArray());
    }

    private static GameState Give(GameState s, UnitId unit, params string[] effects) =>
        effects.Aggregate(s, (state, e) => WeaponFixtures.Give(state, unit, e));

    // --- The spend ---

    public static TheoryData<string, string, AttackMode?, bool> RangedRows => new()
    {
        { "thrown handaxe, hit", Handaxe, AttackMode.Throw, true },
        { "thrown handaxe, miss", Handaxe, AttackMode.Throw, false },
        { "longbow, hit", Longbow, null, true },
        { "longbow, miss", Longbow, null, false },
    };

    // Lead's call 16: the spend is on a hit and on a miss.
    [Theory]
    [MemberData(nameof(RangedRows))]
    public void A_ranged_shot_spends_Hailguard_on_a_hit_and_a_miss(string row, string weapon, AttackMode? mode, bool hit)
    {
        _ = row;
        GameState Make(ulong seed) => Scene(seed: seed, weapon: weapon);
        ulong seed = WeaponFixtures.SeedWhere(
            Make, x => Engine.Apply(x, WeaponFixtures.Command(H, F, mode), R),
            r => r.Ok && WeaponFixtures.Rolled(r).Hit == hit);
        Assert.NotEqual(0UL, seed);
        var s = Make(seed);
        int shield = ShieldOf(s, F).Id;

        var r = Shoot(s, mode);
        Assert.Equal(hit, WeaponFixtures.Rolled(r).Hit);
        Assert.Equal(RollMode.Disadvantage, Declared(r));
        AssertSpent(r, shield);
        Assert.Equal(0, Pool(r.State));
    }

    public static TheoryData<string> CloseRows => new() { "longsword", "pike at reach 2", "shield bash", "improvised longbow", "unarmed" };

    // A close attack is no ranged weapon attack (WeaponAttack.IsMeleeRoll), so Hailguard never reads it.
    [Theory]
    [MemberData(nameof(CloseRows))]
    public void A_close_attack_has_no_Hailguard(string row)
    {
        var (s, mode) = row switch
        {
            "longsword" => (Scene(weapon: Longsword, fx: 1), AttackMode.Melee),
            "pike at reach 2" => (Scene(weapon: Pike, fx: 2), AttackMode.Melee),
            "shield bash" => (Scene(weapon: Longsword, hOff: ItemFixtures.Shield, fx: 1), AttackMode.Bash),
            "improvised longbow" => (Scene(fx: 1), AttackMode.Improvised),
            _ => (Scene(fx: 1), AttackMode.Unarmed),
        };

        var plan = Plan(s, mode);
        Assert.Equal((RollMode.Normal, (GearMode?)null), (plan.Setup.Mode, plan.Gear));

        var r = Shoot(s, mode);
        Assert.Equal(RollMode.Normal, Declared(r));
        Assert.Empty(r.Events.OfType<ItemChargeSpent>());
        Assert.Equal(1, Pool(r.State));
    }

    [Fact]
    public void An_empty_pool_has_no_Hailguard()
    {
        var s = Scene();
        s = ChargeFixtures.Spend(s, F, ShieldOf(s, F).Id, PropertyRules.HailguardId);
        Assert.Equal(0, Pool(s));

        Assert.Null(Plan(s).Gear);
        var r = Shoot(s);
        Assert.Equal(RollMode.Normal, Declared(r));
        Assert.Empty(r.Events.OfType<ItemChargeSpent>());
    }

    // The b3 band (levels 9 and up) gives two uses: two shots across two turns spend both, and a third rolls Normal.
    [Fact]
    public void Band_3_gives_two_uses()
    {
        // F a party hero at level 9 at (3,1) holding Hailstruck; H an enemy archer (a tough foe with act.attack and a
        // longbow) at (0,1). H holds the turn.
        var s = GameState.Create(
            GridMap.Parse("..........", "..........", ".........."),
            [
                WeaponFixtures.ToughFoe(1, 0, 1) with { Abilities = [WeaponFixtures.Attack] },
                WeaponFixtures.Hero(2, 3, 1, level: 9),
            ],
            7);
        s = WeaponFixtures.Arm(R, s, H, Longbow);
        s = WeaponFixtures.Arm(R, s, F, null, Hailstruck);
        s = WeaponFixtures.InFight(s, H, F);
        int shield = ShieldOf(s, F).Id;
        Assert.Equal(2, Pool(s));

        StepResult Next(GameState state, UnitId unit)
        {
            var r = Engine.Apply(state, new EndTurnCommand(unit), R);
            Assert.True(r.Ok, r.Error.ToString());
            return r;
        }

        var first = Shoot(s);
        Assert.Equal(RollMode.Disadvantage, Declared(first));
        AssertSpent(first, shield);
        Assert.Equal(1, Pool(first.State));

        var again = Next(Next(first.State, H).State, F).State;
        Assert.True(again.Combat!.HoldsTurn(H));
        var second = Shoot(again);
        Assert.Equal(RollMode.Disadvantage, Declared(second));
        AssertSpent(second, shield);
        Assert.Equal(0, Pool(second.State));

        var third = Shoot(Next(Next(second.State, H).State, F).State);
        Assert.Equal(RollMode.Normal, Declared(third));
        Assert.Empty(third.Events.OfType<ItemChargeSpent>());
    }

    public static TheoryData<string> OffHandRows => new() { "set B", "seam" };

    // Lead's call 15: read from the active set's off hand only, never from a MonsterArmours seam unit. The positive
    // control for both rows is the flipped pin's scene (set A, no seam entry; Hailguard_gives_a_ranged_shot_disadvantage).
    [Theory]
    [MemberData(nameof(OffHandRows))]
    public void Hailguard_is_read_from_the_active_off_hand_only(string row)
    {
        var (s, rules) = row == "set B"
            ? (Scene(set: WeaponSetId.B), R)
            : (Scene(), R.WithMonsterArmour([new MonsterArmour(F, null, null, R.FindItem(Hailstruck))]));

        var plan = Plan(s, rules: rules);
        Assert.Equal((RollMode.Normal, (GearMode?)null), (plan.Setup.Mode, plan.Gear));

        var r = Shoot(s, rules: rules);
        Assert.Equal(RollMode.Normal, Declared(r));
        Assert.Equal(1, Pool(r.State, rules: rules));

        // The control, on the same scene: set A with no seam entry shoots at Disadvantage and spends.
        var control = Shoot(Scene());
        Assert.Equal(RollMode.Disadvantage, Declared(control));
        Assert.Equal(0, Pool(control.State));
    }

    public static TheoryData<string> NoReactionRows => new() { "untrained shield", "reaction used", "incapacitated" };

    // Lead's call 15: no reaction economy, no incapacitation gate and no training gate.
    [Theory]
    [MemberData(nameof(NoReactionRows))]
    public void Hailguard_is_no_reaction(string row)
    {
        var s = Scene();
        var rules = R;
        switch (row)
        {
            case "untrained shield":
                rules = R.WithArmourTraining([new UnitArmourTraining(F, ArmourTraining.Heavy, false)]);
                break;
            case "reaction used":
                s = s with { Units = [.. s.Units.Select(u => u.Id == F ? u with { Budget = u.Budget with { ReactionUsed = true } } : u)] };
                break;
            default:
                rules = RIncap;
                s = Conditions.Insert(RIncap, s, Incapacitating, F, new EffectSource(H), ConditionInsert.None).Next;
                Assert.True(Conditions.Incapacitated(RIncap, s, F));
                break;
        }

        bool used = s.FindUnit(F)!.Budget.ReactionUsed;
        int shield = ShieldOf(s, F).Id;

        var r = Shoot(s, rules: rules);
        Assert.Equal(RollMode.Disadvantage, Declared(r));
        AssertSpent(r, shield);
        Assert.Empty(r.Events.OfType<ReactionTaken>());
        Assert.Equal(used, r.State.FindUnit(F)!.Budget.ReactionUsed);
    }

    public static TheoryData<ReactionMode, RollMode, int> PolicyRows => new()
    {
        { ReactionMode.Never, RollMode.Normal, 1 },
        { ReactionMode.Always, RollMode.Disadvantage, 0 },
        // OQ3 (a): ask me fires as always, with no prompt.
        { ReactionMode.AskMe, RollMode.Disadvantage, 0 },
        // On bands 1/1/2 at least half is always true while a charge is left.
        { ReactionMode.WhilePoolAtLeastHalf, RollMode.Disadvantage, 0 },
    };

    [Theory]
    [MemberData(nameof(PolicyRows))]
    public void Hailguard_policy_rows(ReactionMode setting, RollMode mode, int pool)
    {
        // F a party hero at (3,1) holding Hailstruck; H an enemy archer at (0,1). H holds the turn.
        var s = GameState.Create(
            GridMap.Parse("..........", "..........", ".........."),
            [
                WeaponFixtures.ToughFoe(1, 0, 1) with { Abilities = [WeaponFixtures.Attack] },
                WeaponFixtures.Hero(2, 3, 1),
            ],
            7);
        s = WeaponFixtures.Arm(R, s, H, Longbow);
        s = WeaponFixtures.Arm(R, s, F, null, Hailstruck);
        s = WeaponFixtures.InFight(s, H, F);
        var set = Engine.Apply(s, new SetReactionPolicyCommand(F, PropertyRules.HailguardId, setting), R);
        Assert.True(set.Ok, set.Error.ToString());
        Assert.Equal(setting, Reactions.Mode(R, set.State, F, PropertyRules.HailguardId));

        var r = Shoot(set.State);
        Assert.Equal(mode, Declared(r));
        Assert.Equal(pool, Pool(r.State));
        Assert.Null(r.State.Pending);
        Assert.Empty(r.Events.OfType<DecisionRequested>());
    }

    // --- The priority (lead's call 5) ---

    [Fact]
    public void Forewarned_outranks_Hailguard()
    {
        // F in the Ironwood Vest in slot 1 (Forewarned open), holding Hailstruck.
        var s = ItemFixtures.Seed(R, Scene(calm: true), (ForewarnedTests.IronwoodVest, new ArmourSlot(F), 1)).State;
        s = WeaponFixtures.InFight(s, H, F);

        Assert.Equal(PropertyRules.ForewarnedId, Plan(s).Gear?.Id);
        var r = Shoot(s);
        Assert.Equal(RollMode.Disadvantage, Declared(r));
        Assert.Empty(r.Events.OfType<ItemChargeSpent>());
        Assert.Equal(1, Pool(r.State));
    }

    [Fact]
    public void Ghost_Step_outranks_Hailguard_on_a_Receive()
    {
        // F in Tumbler's Leathers in slot 0 (F holds the turn, so Forewarned is closed), holding Hailstruck.
        var s = ItemFixtures.Seed(R, Scene(calm: true), (ForewarnedTests.TumblersLeathers, new ArmourSlot(F), 1)).State;
        s = WeaponFixtures.InFight(s, F, H);

        var plan = Plan(s, role: AttackRole.Receive);
        Assert.Equal(ArmourVerbIds.Supple, plan.Gear?.Id);
        Assert.Null(plan.Gear?.Instance);
        Assert.Equal(1, Pool(s));
    }

    // --- Where the spend runs (lead's call 16) ---

    [Fact]
    public void A_ranged_opener_spends_Hailguard()
    {
        // Out of combat: H's longbow opener on F spends before RecordAttackFacts' turn guard.
        var s = Scene(calm: true);
        Assert.Null(s.Combat);
        int shield = ShieldOf(s, F).Id;

        var r = Shoot(s);
        Assert.Equal(RollMode.Disadvantage, Declared(r));
        AssertSpent(r, shield);
        Assert.Equal(0, Pool(r.State));
    }

    // pin: passes once it compiles; positive control: A_ranged_shot_spends_Hailguard_on_a_hit_and_a_miss. Lead's call 12:
    // a Skewer second unit shares the primary's roll and gets no gear.
    [Fact]
    public void A_launcher_Skewer_second_unit_spends_nothing()
    {
        // H with a light crossbow at (0,1); plain F at (4,1) with no shield; U behind it at (5,1) holding Hailstruck.
        GameState Make(ulong seed)
        {
            var s = GameState.Create(
                GridMap.Parse("..........", "..........", ".........."),
                [WeaponFixtures.Hero(1, 0, 1, str: 2, dex: 3), WeaponFixtures.ToughFoe(2, 4, 1), WeaponFixtures.ToughFoe(3, 5, 1)],
                seed);
            s = WeaponFixtures.Arm(R, s, H, LightCrossbow);
            s = WeaponFixtures.Arm(R, s, U, null, Hailstruck);
            return WeaponFixtures.InFight(s, H, F, U);
        }

        static bool SkewersU(StepResult r) =>
            r.Ok && r.Events.OfType<VerbFired>().Any(v => v.Verb == TurnKeys.Skewer && v.Targets.Contains(U) && v.Result == VerbResult.Applied);

        ulong seed = WeaponFixtures.SeedWhere(Make, x => Engine.Apply(x, WeaponFixtures.Command(H, F), R), SkewersU);
        Assert.NotEqual(0UL, seed);
        var r = Shoot(Make(seed));
        Assert.True(SkewersU(r));
        Assert.Contains(r.Events.OfType<DamageDealt>(), d => d.Target == U);
        Assert.DoesNotContain(r.Events.OfType<ItemChargeSpent>(), e => e.Item == ShieldOf(r.State, U).Id);
        Assert.Equal(1, Pool(r.State, U));
    }

    // --- Never spent for nothing (Review Focus 2) ---

    // Lead's call 3: a roll cancelled to Normal (D-15) is not changed by one more disadvantage, so Hailguard keeps its charge.
    [Fact]
    public void A_cancelling_Normal_keeps_the_charge()
    {
        var s = Give(Scene(), H, RollModeCapTests.Adv, RollModeCapTests.Dis);

        var plan = Plan(s);
        Assert.Equal((RollMode.Normal, (GearMode?)null), (plan.Setup.Mode, plan.Gear));
        var r = Shoot(s);
        Assert.Equal(RollMode.Normal, Declared(r));
        Assert.Empty(r.Events.OfType<ItemChargeSpent>());
        Assert.Equal(1, Pool(r.State));
    }

    // Lead's call 17: unreachable on M1 content (Raise and Hailguard sit on different shields), so pinned on a test shield
    // holding both.
    [Fact]
    public void The_charged_exclusion_keeps_Hailguards_charge()
    {
        var properties = RShield.FindItem(TestShield)!.Properties;
        Assert.Contains("prop.raise", properties);
        Assert.Contains("prop.hailguard", properties);

        // Hand-set after the fight helper (17f-1 Global Constraints): F's budget is Raised.
        var unraised = Scene(rules: RShield, shield: TestShield);
        var s = unraised with
        {
            Units = [.. unraised.Units.Select(u => u.Id == F ? u with { Budget = u.Budget with { Raised = true } } : u)],
        };

        var plan = Plan(s, rules: RShield);
        Assert.Equal((RollMode.Normal, (GearMode?)null), (plan.Setup.Mode, plan.Gear));
        var r = Shoot(s, rules: RShield);
        Assert.Equal(RollMode.Normal, Declared(r));
        Assert.Empty(r.Events.OfType<ItemChargeSpent>());
        Assert.Equal(1, Pool(r.State, rules: RShield));

        // The control: not raised, the same shot rolls at Disadvantage and spends.
        var control = Shoot(unraised, rules: RShield);
        Assert.Equal(RollMode.Disadvantage, Declared(control));
        AssertSpent(control, ShieldOf(unraised, F).Id);
        Assert.Equal(0, Pool(control.State, rules: RShield));
    }

    // Lead's call 16: HailguardOf has ForestrokeOf's Cleave guard, though Cleave is melee-only.
    [Fact]
    public void HailguardOf_is_null_on_a_Cleave_second()
    {
        var s = Scene();
        var source = Plan(s).Source;

        Assert.Null(Armour.HailguardOf(R, s, H, F, source, AttackRole.Cleave));
        Assert.Equal(ShieldOf(s, F).Id, Armour.HailguardOf(R, s, H, F, source, AttackRole.Primary));
    }
}
