using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// M1-16e-3 Task 10 (owner answer 26; lead's calls 12 and 21; Critic B1, S3 and N6; Review Focus 1): Forestroke. The
/// first attack made with a Forestroke item each fight, the opener and reactions included, has one more advantage
/// source (<c>extraAdvantage</c>), from the item's <c>fight</c> pool of 1. It is spent where the attack facts are
/// written (<c>Resolution.RecordAttackFacts</c>, after every <c>Replan</c>, on the hit and the miss branch, before its
/// turn-holder guard), so a resumed attack keeps its mode. Cleave's second attack and an improvised blow never have it.
/// Unless a row says otherwise the hero H (1, Strength 1, level 1, so the heavy Wolfcleaver is not Strained) at (1,1)
/// holds the Wolfcleaver in set A's main hand and attacks the exposed tough foe F (2) at (2,1), in a fight on its turn.
/// </summary>
public class ForestrokeTests
{
    private static readonly UnitId H = new(1);
    private static readonly UnitId F = new(2);
    private static readonly UnitId X = new(3);

    private const string Wolfcleaver = "item.weapon.wolfcleaver";
    private const string Longsword = "item.weapon.longsword";
    private const string Parry = "verb.parry";
    private const string Shove = "act.shove";

    internal static readonly RulesContext R = ChargeFixtures.RulesWith([AbilityFixtures.Opportunity(), TraitCharge]);

    private static readonly GridMap Open = GridMap.Parse(
        "........",
        "........",
        "........",
        "........");

    private static Unit Holding(Unit u, params string[] ids) =>
        u with { Abilities = [.. u.Abilities.Concat(ids).Order(StringComparer.Ordinal)] };

    // H (Strength `str`, Dexterity `dex`, holding `extra`) with `weapon` at (1,1); F at (2,1), exposed when `exposed`; then
    // `others`, each foe exposed. In a fight on H's turn unless `calm`.
    private static GameState Scene(
        ulong seed, string weapon = Wolfcleaver, bool exposed = true, bool calm = false, int str = 1, int dex = 0,
        Unit[]? others = null, params string[] extra)
    {
        Unit[] units = [Holding(Hero(1, 1, 1, str: str, dex: dex), extra), ToughFoe(2, 2, 1), .. others ?? []];
        var s = Arm(R, GameState.Create(Open, units, seed), H, weapon);
        foreach (var unit in units.Where(u => u.Faction == Faction.Enemy && (exposed || u.Id != F)))
        {
            s = Give(s, unit.Id, AbilityFixtures.Exposed);
        }

        return calm ? s : InFight(s, [.. units.Select(u => u.Id)]);
    }

    private static StepResult Ok(RulesContext rules, GameState s, Command command)
    {
        var r = Engine.Apply(s, command, rules);
        Assert.True(r.Ok, r.Error.ToString());
        return r;
    }

    private static AnswerDecisionCommand Answer(GameState s, bool take) =>
        new(s.Pending!.Id, take ? Resolution.Take : Resolution.Decline);

    private static ItemInstance MainHand(GameState s, UnitId unit, WeaponSetId set = WeaponSetId.A) =>
        Inventory.At(s, new WeaponSetSlot(unit, set, Hand.Main))!;

    private static void AssertNotStrained(GameState s, UnitId unit, WeaponSetId set = WeaponSetId.A) =>
        Assert.False(Weapons.IsStrained(R, s, unit, R.FindItem(MainHand(s, unit, set).Record)!));

    // The first attack `source` declared in `r` that is not a Cleave.
    private static AttackDeclared Declared(StepResult r, UnitId source) =>
        r.Events.OfType<AttackDeclared>().First(d => d.Source == source && d.Role != AttackRole.Cleave);

    private static ItemChargeSpent[] Spends(StepResult r) =>
        [.. r.Events.OfType<ItemChargeSpent>().Where(e => e.Pool == PropertyRules.ForestrokeId)];

    private static PoolSpend[] Spent(GameState s, UnitId unit, WeaponSetId set = WeaponSetId.A) =>
        [.. MainHand(s, unit, set).Pools];

    private static readonly PoolSpend[] Once = [new PoolSpend(PropertyRules.ForestrokeId, 1)];

    // A hit that asks: accepted, its one roll a plain hit, and an OnHit decision pending.
    private static bool Asks(StepResult r) => PlainHit(r) && r.State.Pending is { Kind: DecisionKind.OnHit };

    // An event as text, a damage roll's parts written out (the record compares its arrays by reference).
    private static string Describe(GameEvent e) => e switch
    {
        DamageRolled d => $"DamageRolled {d.Target} {d.Roll.Crit} "
            + string.Join("; ", d.Roll.Parts.Select(p => $"{p.Part} [{string.Join(",", p.Faces)}] {p.Raw}")),
        AbilityCostPaid c => $"AbilityCostPaid {c.User} {c.AbilityId} {c.Charged} [{string.Join(", ", c.Pools)}]",
        _ => e.ToString(),
    };

    // --- The first attack of the fight ---

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_first_attack_has_advantage_and_spends(bool hit)
    {
        GameState Make(ulong seed) => Scene(seed, exposed: hit);
        var s = Make(SeedWhere(Make, x => Use(R, x, H, F), hit ? PlainHit : Missed));
        AssertNotStrained(s, H);
        int axe = MainHand(s, H).Id;
        Assert.Empty(Spent(s, H));

        var r = Use(R, s, H, F);

        Assert.Equal(hit, Rolled(r).Hit);
        Assert.Equal(RollMode.Advantage, Declared(r, H).RollMode);
        var spend = Assert.Single(Spends(r));
        Assert.Equal(new ItemChargeSpent(H, axe, PropertyRules.ForestrokeId), spend);
        Assert.True(r.Events.IndexOf(r.Events.OfType<AttackRolled>().Single()) < r.Events.IndexOf(spend));
        Assert.Equal(Once, Spent(r.State, H));
    }

    [Fact]
    public void The_second_attack_is_normal()
    {
        var rules = R.WithActionsPerTurn(2);
        var first = Ok(rules, Scene(1), Command(H, F));
        Assert.Equal(RollMode.Advantage, Declared(first, H).RollMode);
        Assert.Single(Spends(first));

        var second = Ok(rules, first.State, Command(H, F));
        Assert.Equal(RollMode.Normal, Declared(second, H).RollMode);
        Assert.Empty(Spends(second));
        Assert.Equal(Once, Spent(second.State, H));
    }

    [Fact]
    public void The_opener_has_it_and_round_1_does_not()
    {
        // Answer 26: the opener is the item's first attack of the fight; round 1 does not get it again (unlike Aim). The
        // opener spends round 1's first action, so the rules give two.
        var rules = R.WithActionsPerTurn(2);
        var s = Scene(1, calm: true);
        Assert.Null(s.Combat);

        var opener = Ok(rules, s, Command(H, F));
        Assert.Contains(opener.Events, e => e is CombatStarted);
        Assert.Equal(RollMode.Advantage, Declared(opener, H).RollMode);
        Assert.Single(Spends(opener));
        Assert.Equal(Once, Spent(opener.State, H));

        var t = opener.State;
        while (t.Combat!.CurrentUnit != H)
        {
            t = Ok(rules, t, new EndTurnCommand(t.Combat.CurrentUnit)).State;
        }

        var first = Ok(rules, t, Command(H, F));
        Assert.Equal(RollMode.Normal, Declared(first, H).RollMode);
        Assert.Empty(Spends(first));
    }

    [Fact]
    public void The_next_fight_refills_it()
    {
        var fight1 = Ok(R, Scene(1), Command(H, F));
        Assert.Equal(Once, Spent(fight1.State, H));
        var calm = fight1.State with { Combat = null };

        // The next fight's opener: the fight refill (Turns.FightReady) runs before its plan.
        var fight2 = Ok(R, calm, Command(H, F));
        Assert.Contains(fight2.Events, e => e is CombatStarted);
        Assert.Equal(RollMode.Advantage, Declared(fight2, H).RollMode);
        Assert.Single(Spends(fight2));
        Assert.Equal(Once, Spent(fight2.State, H));
    }

    // --- Reactions (answer 26; Review Focus 1: the spend sits before RecordAttackFacts' turn-holder guard) ---

    [Fact]
    public void An_OA_first_attack_spends_it()
    {
        // H's OA on F leaving its zone (F steps E from (2,1)).
        var units = new[] { Reacting(Hero(1, 1, 1, str: 1)), ToughFoe(2, 2, 1) };
        var s = Give(Arm(R, GameState.Create(Open, units, 1), H, Wolfcleaver), F, AbilityFixtures.Exposed);
        s = InFight(s, F, H);
        AssertNotStrained(s, H);
        int axe = MainHand(s, H).Id;

        var r = Step(R, s, F, Direction.E);

        var oa = Opportunity(r, H);
        Assert.Equal(RollMode.Advantage, oa.RollMode);
        Assert.Equal(new ItemChargeSpent(H, axe, PropertyRules.ForestrokeId), Assert.Single(Spends(r)));
        Assert.Equal(Once, Spent(r.State, H));
        Assert.Equal(0, r.State.FindUnit(H)!.Budget.AttacksDeclared);
    }

    [Fact]
    public void A_Receive_first_attack_spends_it()
    {
        // The KeepBackTests scene: H at (2,2) with the Forestroke pike; F steps W from (5,2) into its reach.
        var map = GridMap.Parse(".........", ".........", ".........", ".........", ".........");
        var s = GameState.Create(map, [Reacting(Hero(1, 2, 2, str: 1)), ToughFoe(2, 5, 2)], 1);
        s = Give(Arm(R, s, H, ChargeFixtures.ForestrokePike), F, AbilityFixtures.Exposed);
        s = InFight(s, F, H);
        AssertNotStrained(s, H);
        int pike = MainHand(s, H).Id;

        var r = Step(R, s, F, Direction.W);

        Assert.Contains(new ReactionTaken(H, VerbIds.Receive), r.Events);
        var receive = Assert.Single(r.Events.OfType<AttackDeclared>(), d => d.Source == H);
        Assert.Equal((AttackRole.Receive, RollMode.Advantage), (receive.Role, receive.RollMode));
        Assert.Equal(new ItemChargeSpent(H, pike, PropertyRules.ForestrokeId), Assert.Single(Spends(r)));
        Assert.Equal(Once, Spent(r.State, H));
    }

    // --- What never has it ---

    [Fact]
    public void Wide_Cleave_second_attack_never_has_it()
    {
        // X (3) at (0,1), beside the wielder only: Wide Cleave's second target (WideCleaveTests).
        GameState Make(ulong seed) => Scene(seed, others: [ToughFoe(3, 0, 1)]);
        static bool Cleaves(StepResult r) =>
            r.Ok && r.Events.OfType<AttackRolled>().First(a => a.Target == F).Result.Hit
            && r.Events.OfType<AttackDeclared>().Any(d => d.Role == AttackRole.Cleave);
        var s = Make(SeedWhere(Make, x => Use(R, x, H, F), Cleaves));
        AssertNotStrained(s, H);

        var t = Assert.Single(AbilityUse.Preview(R, s, H, Attack, new UnitsTarget([F])).Targets);
        Assert.Equal(RollMode.Advantage, t.Setup!.Value.Mode);
        var line = Assert.Single(t.Attack!.Verbs, v => v.Verb == TurnKeys.Cleave);
        Assert.Equal(X, line.Second);
        Assert.Equal(RollMode.Normal, line.Setup!.Value.Mode);

        var r = Use(R, s, H, F);
        Assert.Equal(RollMode.Advantage, Declared(r, H).RollMode);
        var cleave = Assert.Single(r.Events.OfType<AttackDeclared>(), d => d.Role == AttackRole.Cleave);
        Assert.Equal((X, RollMode.Normal), (cleave.Target, cleave.RollMode));
        Assert.Single(Spends(r));
        Assert.Equal(Once, Spent(r.State, H));
    }

    [Fact]
    public void Against_disadvantage_it_folds_to_normal_and_spends()
    {
        // The AR-40 "not spent when suppressed" rule is M1-17's (lead's call 21).
        var s = Give(Scene(1), H, ShakyId);

        var r = Use(R, s, H, F);

        Assert.Equal(RollMode.Normal, Declared(r, H).RollMode);
        Assert.Single(Spends(r));
        Assert.Equal(Once, Spent(r.State, H));
    }

    // 16c-2 lead's call 8: a shove is no attack. Pin: passes at HEAD; the positive control is
    // The_first_attack_has_advantage_and_spends.
    [Fact]
    public void A_shove_spends_nothing()
    {
        var shoved = Ok(R, Scene(1), new UseAbilityCommand(H, Shove, new UnitsTarget([F])));

        Assert.Equal(0, shoved.State.FindUnit(H)!.Budget.AttacksDeclared);
        Assert.Empty(Spends(shoved));
        Assert.Empty(Spent(shoved.State, H));
    }

    // Lead's call 12 (Critic N6): an improvised blow does not use the item as the weapon its properties describe. Pin:
    // passes at HEAD; the positive control is The_first_attack_has_advantage_and_spends.
    [Fact]
    public void An_improvised_blow_neither_has_nor_spends_it()
    {
        var r = Ok(R, Scene(1), Command(H, F, AttackMode.Improvised));

        var declared = Declared(r, H);
        Assert.Equal((AttackKind.Improvised, RollMode.Normal), (declared.AttackMode, declared.RollMode));
        Assert.Empty(Spends(r));
        Assert.Empty(Spent(r.State, H));
    }

    // --- Its consequences ---

    [Fact]
    public void A_Dexterity_fixture_takes_Exploit()
    {
        // Dexterity 3 > Strength 1: the dagger rolls Dexterity, at advantage, so it takes Exploit (W 6.3).
        GameState Make(ulong seed) => Scene(seed, ChargeFixtures.ForestrokeDagger, dex: 3);
        var s = Make(SeedWhere(Make, x => Use(R, x, H, F), PlainHit));
        AssertNotStrained(s, H);

        var r = Use(R, s, H, F);

        var declared = Declared(r, H);
        Assert.Equal((Ability.Dexterity, RollMode.Advantage), (declared.Ability, declared.RollMode));
        Assert.Single(r.Events.OfType<ExploitApplied>());
        Assert.Single(Spends(r));
    }

    [Fact]
    public void A_swap_to_a_second_Forestroke_item_has_advantage_again()
    {
        // Answer 26: pools are per item, so a set swap is a second advantaged attack. The swap pays the bonus action.
        var rules = R.WithActionsPerTurn(2);
        var s = Scene(1, ChargeFixtures.ForestrokeDagger);
        s = Arm(rules, s, H, Wolfcleaver, set: WeaponSetId.B);
        AssertNotStrained(s, H, WeaponSetId.B);
        int dagger = MainHand(s, H).Id;
        int axe = MainHand(s, H, WeaponSetId.B).Id;

        var first = Ok(rules, s, Command(H, F));
        Assert.Equal(RollMode.Advantage, Declared(first, H).RollMode);
        Assert.Equal(new ItemChargeSpent(H, dagger, PropertyRules.ForestrokeId), Assert.Single(Spends(first)));

        var swapped = Ok(rules, first.State, new SwapWeaponSetsCommand(H));
        Assert.True(swapped.State.FindUnit(H)!.Budget.BonusUsed);

        var second = Ok(rules, swapped.State, Command(H, F));
        Assert.Equal(RollMode.Advantage, Declared(second, H).RollMode);
        Assert.Equal(new ItemChargeSpent(H, axe, PropertyRules.ForestrokeId), Assert.Single(Spends(second)));
        Assert.Equal(Once, Spent(second.State, H));
        Assert.Equal(Once, Spent(second.State, H, WeaponSetId.B));
    }

    // --- The four pins of M1-17f-2 (owner answer Q4): Forestroke is outside the AR-40 roll-mode cap and the charged exclusion ---
    // Each is a pin: passes once written; its positive control is the Forestroke fact above that shows Advantage without
    // gear (The_first_attack_has_advantage_and_spends, An_OA_first_attack_spends_it).

    [Fact]
    public void A_Forestroke_opener_against_Forewarned_folds_to_Normal_and_spends()
    {
        // H at Dex 3 with the Forestroke dagger opens out of combat on F in the Ironwood Vest. F is not exposed, so
        // Forestroke is H's only advantage; Forewarned (open: no fight yet) is the one disadvantage. Combat is null.
        var s = Scene(1, ChargeFixtures.ForestrokeDagger, exposed: false, calm: true, dex: 3);
        s = ItemFixtures.Seed(R, s, (ForewarnedTests.IronwoodVest, new ArmourSlot(F), 1)).State;
        Assert.Null(s.Combat);
        AssertNotStrained(s, H);
        int dagger = MainHand(s, H).Id;

        var preview = Assert.Single(AbilityUse.Preview(R, s, H, Attack, new UnitsTarget([F])).Targets);
        Assert.Equal(RollMode.Normal, preview.Setup!.Value.Mode);

        var plan = WeaponAttack.Plan(
            R, Turns.CombatStartView(R, s), H, R.Ability(Attack), AttackMode.Melee, F, role: AttackRole.Primary);
        Assert.Equal(PropertyRules.ForewarnedId, plan.Gear?.Id);
        Assert.False(plan.WindowShut);
        Assert.Equal(0, plan.ExploitDice);

        var r = Use(R, s, H, F);
        Assert.Contains(r.Events, e => e is CombatStarted);
        Assert.Equal(RollMode.Normal, Declared(r, H).RollMode);
        Assert.Equal(new ItemChargeSpent(H, dagger, PropertyRules.ForestrokeId), Assert.Single(Spends(r)));
    }

    [Fact]
    public void A_Forestroke_OA_against_a_Supple_wearer_folds_to_Normal_and_spends()
    {
        // The An_OA_first_attack_spends_it scene with F in leather, unexposed (Forestroke the only advantage).
        var units = new[] { Reacting(Hero(1, 1, 1, str: 1)), ToughFoe(2, 2, 1) };
        var s = Arm(R, GameState.Create(Open, units, 1), H, Wolfcleaver);
        s = ItemFixtures.Seed(R, s, (RollModeCapTests.Leather, new ArmourSlot(F), 1)).State;
        s = InFight(s, F, H);
        AssertNotStrained(s, H);
        int axe = MainHand(s, H).Id;

        var r = Step(R, s, F, Direction.E);

        Assert.Equal(RollMode.Normal, Opportunity(r, H).RollMode);
        Assert.Equal(new ItemChargeSpent(H, axe, PropertyRules.ForestrokeId), Assert.Single(Spends(r)));
    }

    [Fact]
    public void A_thrown_Forestroke_dagger_against_Hailguard_spends_both()
    {
        // Lead's call 16. F at (5,1) is out of melee, so the throw (range 5) is not ranged in melee.
        var s = GameState.Create(Open, [Hero(1, 1, 1, str: 1, dex: 3), ToughFoe(2, 4, 1)], 1);
        s = Arm(R, s, H, ChargeFixtures.ForestrokeDagger);
        s = Arm(R, s, F, null, HailguardTests.Hailstruck);
        s = InFight(s, H, F);
        int dagger = MainHand(s, H).Id;
        int shield = Inventory.At(s, new WeaponSetSlot(F, WeaponSetId.A, Hand.Off))!.Id;

        var r = Ok(R, s, Command(H, F, AttackMode.Throw));

        Assert.Equal(RollMode.Normal, Declared(r, H).RollMode);
        Assert.Equal(
            [new ItemChargeSpent(H, dagger, PropertyRules.ForestrokeId), new ItemChargeSpent(F, shield, PropertyRules.HailguardId)],
            [.. r.Events.OfType<ItemChargeSpent>()]);
    }

    [Fact]
    public void A_Forestroke_OA_against_a_raised_Supple_wearer_keeps_Advantage()
    {
        // Critic S2: F raised on its own turn (reachable) in leather, so its AC holds Raise's +2 and Supple is excluded;
        // Forestroke is outside the exclusion and keeps its Advantage. F is unexposed.
        GameState Make(ulong seed, bool raised)
        {
            var units = new[] { Reacting(Hero(1, 1, 1, str: 1, dex: 3)), ToughFoe(2, 2, 1) };
            var s = Arm(R, GameState.Create(Open, units, seed), H, ChargeFixtures.ForestrokeDagger);
            s = Arm(R, s, F, null, RaiseTests.TollTakers);
            s = ItemFixtures.Seed(R, s, (RollModeCapTests.Leather, new ArmourSlot(F), 1)).State;
            s = InFight(s, F, H);
            return raised
                ? s with { Units = [.. s.Units.Select(u => u.Id == F ? u with { Budget = u.Budget with { Raised = true } } : u)] }
                : s;
        }

        static bool OaHits(StepResult r) =>
            r.Ok && r.Events.OfType<AttackRolled>().Single(a => a.Target == F).Result.Hit;
        ulong seed = SeedWhere(x => Make(x, true), x => Step(R, x, F, Direction.E), OaHits);
        Assert.NotEqual(0UL, seed);
        var s = Make(seed, true);
        AssertNotStrained(s, H);

        var r = Step(R, s, F, Direction.E);

        Assert.Equal(RollMode.Advantage, Opportunity(r, H).RollMode);
        Assert.Single(Spends(r));
        Assert.True(r.Events.OfType<AttackRolled>().Single(a => a.Target == F).Result.Hit);
        Assert.Single(r.Events.OfType<ExploitApplied>());

        // The control: without Raise, Supple applies and the same attack folds to Normal.
        Assert.Equal(RollMode.Normal, Opportunity(Step(R, Make(seed, false), F, Direction.E), H).RollMode);
    }

    // --- Resumes (Critic B1; Review Focus 1: Replan compares the frame's roll mode, so the spend follows every Replan) ---

    // The first Scene (H holding the trait charge) on which H's attack on F asks, calm when `calm`.
    private static GameState Asking(bool calm = false)
    {
        GameState Make(ulong seed) => Scene(seed, calm: calm, extra: TraitChargeId);
        return Make(SeedWhere(Make, x => Use(R, x, H, F), Asks));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_Forestroke_attack_resumed_from_an_OnHit_ask_keeps_its_mode(bool take)
    {
        var s = Asking();
        AssertNotStrained(s, H);
        var asked = Use(R, s, H, F);
        Assert.True(Asks(asked));
        Assert.Equal(RollMode.Advantage, Declared(asked, H).RollMode);
        Assert.Equal(RollMode.Advantage, asked.State.Resolution!.Roll.Mode);
        Assert.Empty(Spends(asked));
        Assert.Empty(Spent(asked.State, H));

        var answered = Ok(R, asked.State, Answer(asked.State, take));

        Assert.Equal(take, answered.Events.Any(e => e is EffectApplied { EffectId: TraitMarkId }));
        Assert.Single(Spends(answered));
        Assert.Equal(Once, Spent(answered.State, H));
        Assert.Null(answered.State.Pending);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_Forestroke_attack_resumed_from_a_Parry_window_keeps_its_mode(bool take)
    {
        // Parry answers an attacker of another faction only, so the Forestroke dagger is the foe F's (2, act.attack, at
        // (2,1)); the party hero A (1, at (1,1)) holds a longsword with Parry "ask me". The roll is one Parry would change
        // (seeded on the Never run; the d20 is drawn before the window, so the AskMe run draws the same).
        var a = new UnitId(1);
        GameState Make(ulong seed, ReactionMode mode)
        {
            var hero = Hero(1, 1, 1, str: 1) with { Reactions = [new ReactionSetting(Parry, mode)] };
            var foe = ToughFoe(2, 2, 1) with { Abilities = [Attack] };
            var s = GameState.Create(Open, [hero, foe], seed);
            s = Arm(R, Arm(R, s, a, Longsword), F, ChargeFixtures.ForestrokeDagger);
            return InFight(s, F, a);
        }

        StepResult Strike(GameState s) => Engine.Apply(s, Command(F, a, AttackMode.Melee), R);
        long plain = WeaponAttack.Plan(R, Make(1, ReactionMode.Never), F, R.Ability(Attack), AttackMode.Melee, a).Setup.Target;
        bool Close(StepResult r) =>
            r.Ok && Rolled(r) is { Roll.Kept: > 1 and < 20 } x && x.Total - plain >= 0 && x.Total - plain <= 1;
        ulong seed = SeedWhere(x => Make(x, ReactionMode.Never), Strike, Close);

        var asked = Strike(Make(seed, ReactionMode.AskMe));
        Assert.True(asked.Ok, asked.Error.ToString());
        Assert.Equal((DecisionKind.Reaction, a), (asked.State.Pending!.Kind, asked.State.Pending.Unit));
        Assert.Equal(Parry, asked.State.Resolution!.Candidate);
        Assert.Equal(RollMode.Advantage, Declared(asked, F).RollMode);
        Assert.Empty(Spends(asked));
        Assert.Empty(Spent(asked.State, F));

        var answered = Ok(R, asked.State, Answer(asked.State, take));

        Assert.Equal(take, answered.Events.Contains(new ReactionTaken(a, Parry)));
        Assert.Single(Spends(answered));
        Assert.Equal(Once, Spent(answered.State, F));
    }

    [Fact]
    public void A_pending_Forestroke_attack_round_trips()
    {
        var start = Asking();
        var use = Command(H, F);
        var asked = Ok(R, start, use).State;
        Assert.Equal(DecisionKind.OnHit, asked.Pending!.Kind);
        Assert.Empty(Spent(asked, H));

        string json = Snapshot.Save(asked);
        var loaded = Snapshot.Load(json);
        Assert.Equal(json, Snapshot.Save(loaded));
        Assert.Equal(StateDigest.Of(asked), StateDigest.Of(loaded));
        Assert.Empty(Spent(loaded, H));

        foreach (bool take in new[] { false, true })
        {
            var answer = Answer(asked, take);
            var fromOriginal = Ok(R, asked, answer);
            var fromLoaded = Ok(R, loaded, answer);
            Assert.Equal(StateDigest.Of(fromOriginal.State), StateDigest.Of(fromLoaded.State));
            Assert.Equal(fromOriginal.Events.Select(Describe), fromLoaded.Events.Select(Describe));
            Assert.Single(Spends(fromLoaded));
            Assert.Equal(Once, Spent(fromLoaded.State, H));

            var log = CommandLog.Load(new CommandLog(start.RunSeed, [use, answer]).Save());
            Assert.Equal(StateDigest.Of(fromOriginal.State), StateDigest.Of(Replay.Run(start, log.Commands, R)));
        }
    }

    [Fact]
    public void A_suspended_Forestroke_opener_saves()
    {
        // Critic N4: ItemChargeSpent raises no rule event, and nothing is spent before the answer, so no held event
        // carries it.
        var start = Asking(calm: true);
        Assert.Null(start.Combat);
        var asked = Use(R, start, H, F);
        Assert.Contains(asked.Events, e => e is CombatStarted);
        Assert.True(asked.State.Combat!.BeforeRound1);
        Assert.Equal(RollMode.Advantage, Declared(asked, H).RollMode);
        Assert.Empty(Spends(asked));
        Assert.DoesNotContain(asked.State.Resolution!.Held, e => e is ItemChargeSpent);
        Assert.Empty(Spent(asked.State, H));

        string json = Snapshot.Save(asked.State);
        var loaded = Snapshot.Load(json);
        Assert.Equal(json, Snapshot.Save(loaded));

        foreach (bool take in new[] { false, true })
        {
            var fromOriginal = Ok(R, asked.State, Answer(asked.State, take));
            var fromLoaded = Ok(R, loaded, Answer(loaded, take));
            Assert.Equal(StateDigest.Of(fromOriginal.State), StateDigest.Of(fromLoaded.State));
            Assert.Equal(fromOriginal.Events.Select(Describe), fromLoaded.Events.Select(Describe));
            Assert.Single(Spends(fromLoaded));
            Assert.Equal(Once, Spent(fromLoaded.State, H));
        }
    }
}
