using System.Collections.Immutable;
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
using Effects = Dungeon.Core.Effects.Effects;

/// <summary>
/// The window skip (M1-17f-2 Task 5; owner answer OQ2 (b); AR 8.1 rule 6, AR 10.4 step 1; lead's calls 11, 12, 13 and
/// 21): when a gear effect applied and the attack's final mode is Disadvantage (<see cref="AttackPlan.WindowShut"/>), the
/// target's reaction window offers, prompts and spends nothing in any tier (<see cref="WindowAttack.GearShut"/>), and the
/// preview folds no window line (<see cref="WeaponAttackPreview.GearShut"/>). On Advantage → Normal, on a cancelling
/// Normal and on a base Disadvantage the window stays open. A suspended attack with gear resumes without tripping
/// <c>Replan</c>; a hand-cleared Raise trips it (the positive control). The cap covers weapon attacks only, so a
/// non-weapon attack's window walks.
/// <para>
/// <see cref="R"/> is <see cref="ChargeFixtures"/>' rules (the repository items, the Forestroke dagger) with the fixture
/// opportunity attack, <see cref="AbilityFixtures"/>' <c>Strike</c> and <c>ShieldWard</c> (rebuilt here: ReactionTests'
/// rules hold no items, so no Ironwood Vest), <see cref="RollModeCapTests.Adv"/>, <see cref="RollModeCapTests.Dis"/> and
/// armour-class adders. "Pending" means a unit after the holder in round 1 wearing <see cref="ForewarnedTests.IronwoodVest"/>
/// (<c>ItemFixtures.Fight</c> opens Forewarned for every unit outside slot 0); each scene states its wearer's slot.
/// Armour is seeded before any AC setter.
/// </para>
/// </summary>
public class WindowSkipTests
{
    private static readonly UnitId H = new(1);
    private static readonly UnitId F = new(2);
    private static readonly UnitId X = new(3);

    private const string Parry = VerbIds.Parry;
    private const string Interpose = InterposeTests.Interpose;
    private const string Vest = ForewarnedTests.IronwoodVest;
    private const string Hide = "item.armour.hide";
    private const string Longsword = "item.weapon.longsword";
    private const string Greataxe = "item.weapon.greataxe";
    private const string Flail = "item.weapon.flail";
    private const string Bonebreaker = "item.weapon.bonebreaker_mace";
    private const int Ac = 15;

    private static string AcId(int delta) => $"test.window_skip.ac.{delta}";

    private static readonly string[] Extra =
    [
        ContestKit.Def(RollModeCapTests.Adv, "condition", ContestKit.Roll("attackRoll", "advantage")),
        ContestKit.Def(RollModeCapTests.Dis, "condition", ContestKit.Roll("attackRoll", "disadvantage")),
        .. Enumerable.Range(-30, 61).Where(n => n != 0).Select(n => ContestKit.Def(AcId(n), "gear", ContestKit.Add("armourClass", n))),
    ];

    internal static readonly RulesContext R = ChargeFixtures.RulesWith(
        [
            AbilityFixtures.Opportunity(),
            AbilityFixtures.Definitions.Single(d => d.Id == AbilityFixtures.Strike),
            AbilityFixtures.Wards.Single(d => d.Id == AbilityFixtures.ShieldWard),
        ],
        Extra);

    private static readonly GridMap Open = GridMap.Parse(
        "........",
        "........",
        "........",
        "........");

    private static GameState Wear(GameState s, UnitId unit, string armour) =>
        ItemFixtures.Seed(R, s, (armour, new ArmourSlot(unit), 1)).State;

    private static Unit Policy(Unit u, string id, ReactionMode mode) => u with { Reactions = Reactions.With(u.Reactions, id, mode) };

    private static StepResult Ok(GameState s, Command command)
    {
        var r = Engine.Apply(s, command, R);
        Assert.True(r.Ok, r.Error.ToString());
        return r;
    }

    private static AnswerDecisionCommand Answer(GameState s, bool take) =>
        new(s.Pending!.Id, take ? Resolution.Take : Resolution.Decline);

    private static bool ReactionUsed(StepResult r, UnitId unit) => r.State.FindUnit(unit)!.Budget.ReactionUsed;

    // The first attack `source` declared in `r` that is not a Cleave.
    private static AttackDeclared Declared(StepResult r, UnitId source) =>
        r.Events.OfType<AttackDeclared>().First(d => d.Source == source && d.Role != AttackRole.Cleave);

    private static VerbPreview[] WindowLines(WeaponAttackPreview a) =>
        [.. a.Verbs.Where(v => v.Verb == Parry || v.Reactor is not null)];

    // --- Supple on an OA shuts even the Parry-only window ---

    // H (1, Str 1, a longsword, reacting) at (1,1); M (2), a tough foe in `armour` at (2,1) with a longsword and Parry on
    // always, steps E out of H's zone on its own turn (M in slot 0, so no Forewarned).
    private static GameState OaScene(string armour)
    {
        var s = GameState.Create(Open, [Reacting(Hero(1, 1, 1, str: 1)), Policy(ToughFoe(2, 2, 1), Parry, ReactionMode.Always)], 1);
        s = Wear(Arm(R, Arm(R, s, H, Longsword), F, Longsword), F, armour);
        return InFight(s, F, H);
    }

    [Fact]
    public void A_Supple_OA_shuts_the_Parry_only_window()
    {
        var s = OaScene(RollModeCapTests.Leather);
        var preview = AbilityUse.PreviewReaction(R, s, H, F, AttackRole.Opportunity);
        Assert.Equal(CommandError.None, preview.Error);
        var attack = Assert.Single(preview.Targets).Attack!;
        Assert.True(attack.GearShut);
        Assert.Empty(WindowLines(attack));

        var r = Step(R, s, F, Direction.E);
        Assert.Equal(RollMode.Disadvantage, Opportunity(r, H).RollMode);
        Assert.DoesNotContain(new ReactionTaken(F, Parry), r.Events);
        Assert.False(ReactionUsed(r, F));

        // Control: M in plain hide (no Supple) parries the OA, and its preview folds the Parry.
        var plain = OaScene(Hide);
        var open = Assert.Single(AbilityUse.PreviewReaction(R, plain, H, F, AttackRole.Opportunity).Targets).Attack!;
        Assert.False(open.GearShut);
        Assert.Equal(Parry, Assert.Single(WindowLines(open)).Verb);
        var c = Step(R, plain, F, Direction.E);
        Assert.Equal(RollMode.Normal, Opportunity(c, H).RollMode);
        Assert.Contains(new ReactionTaken(F, Parry), c.Events);
    }

    // --- A Cleave second ---

    // A hero block on the enemy side (so not a monster, and trained), 60 HP (BindingParryTests' Enemy).
    private static Unit Enemy(int id, int x, int y, int str = 0)
    {
        var u = Hero(id, x, y, str: str);
        return u with { Faction = Faction.Enemy, Stats = u.Stats with { HpTier = HpTier.Table, TableHp = 60 }, Hp = 60 };
    }

    // BindingParryTests' Cleave scene: the axeman E (2, Str 2, a greataxe) at (1,1) strikes the exposed party unit A (3)
    // at (2,1); U (1) at (2,0), in `armour`, with a longsword and Parry on ask me, is the first candidate around A, so E
    // cleaves U. In a fight on E's turn, then U (slot 1, pending in the vest), then A.
    private static GameState CleaveScene(ulong seed, string armour)
    {
        var s = GameState.Create(
            Open, [Policy(Hero(1, 2, 0), Parry, ReactionMode.AskMe), Enemy(2, 1, 1, str: 2), Hero(3, 2, 1)], seed);
        s = Wear(Arm(R, Arm(R, s, H, Longsword), F, Greataxe), H, armour);
        return InFight(Give(s, X, AbilityFixtures.Exposed), F, H, X);
    }

    private static StepResult Cleave(GameState s) =>
        Engine.Apply(s, new UseAbilityCommand(F, Attack, new UnitsTarget([X]), AttackMode.Melee), R);

    // The primary hit A and E declared the Cleave on U.
    private static bool CleavesU(StepResult r) =>
        r.Ok && r.Events.OfType<AttackRolled>().Any(a => a.Target == X && a.Result.Hit)
        && r.Events.OfType<AttackDeclared>().Any(d => d.Role == AttackRole.Cleave && d.Target == H);

    [Fact]
    public void A_Cleave_second_on_a_pending_Forewarned_unit_shuts_its_window()
    {
        GameState Make(ulong seed) => CleaveScene(seed, Vest);
        ulong seed = SeedWhere(Make, Cleave, CleavesU);
        Assert.NotEqual(0UL, seed);
        var r = Cleave(Make(seed));

        var second = Assert.Single(r.Events.OfType<AttackDeclared>(), d => d.Role == AttackRole.Cleave);
        Assert.Equal(RollMode.Disadvantage, second.RollMode);
        Assert.Null(r.State.Pending);
        Assert.Null(r.State.Resolution);
        Assert.DoesNotContain(r.Events, e => e is ReactionTaken);
        Assert.False(ReactionUsed(r, H));

        // Control: U in plain hide is asked on the Cleave.
        GameState Plain(ulong x) => CleaveScene(x, Hide);
        var asked = Cleave(Plain(SeedWhere(Plain, Cleave, CleavesU)));
        Assert.Equal((DecisionKind.Reaction, H), (asked.State.Pending!.Kind, asked.State.Pending.Unit));
        Assert.Equal((Parry, (UnitId?)H), (asked.State.Resolution!.Candidate, asked.State.Resolution.Secondary));
    }

    // --- Where the window stays open (OQ2 (b); lead's call 3) ---

    // ParryTests' scene: P (1) at (0,0) with a longsword and Parry on ask me, in the vest in slot 1 (pending); E (2) a
    // tough foe at (1,0) holding act.attack (an unarmed strike) and `onE`, in slot 0.
    private static GameState Duel(params string[] onE)
    {
        var s = GameState.Create(
            Open, [Policy(Hero(1, 0, 0), Parry, ReactionMode.AskMe), ToughFoe(2, 1, 0) with { Abilities = [Attack] }], 7);
        s = InFight(Wear(Arm(R, s, H, Longsword), H, Vest), F, H);
        return onE.Aggregate(s, (x, e) => Give(x, F, e));
    }

    private static AttackPlan DuelPlan(GameState s) => WeaponAttack.Plan(R, s, F, R.Ability(Attack), AttackMode.Unarmed, H);

    private static StepResult DuelStrike(GameState s) => Ok(s, new UseAbilityCommand(F, Attack, new UnitsTarget([H]), AttackMode.Unarmed));

    private static void AssertAsked(StepResult r)
    {
        Assert.Equal((DecisionKind.Reaction, H), (r.State.Pending!.Kind, r.State.Pending.Unit));
        Assert.Equal(Parry, r.State.Resolution!.Candidate);
    }

    [Fact]
    public void Advantage_to_Normal_keeps_the_window_open()
    {
        var s = Duel(RollModeCapTests.Adv);
        var plan = DuelPlan(s);
        Assert.Equal(RollMode.Normal, plan.Setup.Mode);
        Assert.Equal(new GearMode(PropertyRules.ForewarnedId, null, RollMode.Advantage), plan.Gear);
        Assert.False(plan.WindowShut);

        var preview = AbilityUse.Preview(R, s, F, Attack, new UnitsTarget([H]), AttackMode.Unarmed);
        Assert.Equal(CommandError.None, preview.Error);
        var attack = Assert.Single(preview.Targets).Attack!;
        Assert.False(attack.GearShut);
        Assert.Equal(Parry, Assert.Single(WindowLines(attack)).Verb);

        var r = DuelStrike(s);
        Assert.Equal(RollMode.Normal, Declared(r, F).RollMode);
        AssertAsked(r);
    }

    [Fact]
    public void A_cancelling_Normal_keeps_the_window_open()
    {
        var s = Duel(RollModeCapTests.Adv, RollModeCapTests.Dis);
        var plan = DuelPlan(s);
        Assert.Equal((RollMode.Normal, (GearMode?)null), (plan.Setup.Mode, plan.Gear));

        var r = DuelStrike(s);
        Assert.Equal(RollMode.Normal, Declared(r, F).RollMode);
        AssertAsked(r);
    }

    [Fact]
    public void A_base_Disadvantage_keeps_the_window_open()
    {
        var s = Duel(RollModeCapTests.Dis);
        var plan = DuelPlan(s);
        Assert.Equal((RollMode.Disadvantage, (GearMode?)null), (plan.Setup.Mode, plan.Gear));
        Assert.False(plan.WindowShut);

        var r = DuelStrike(s);
        Assert.Equal(RollMode.Disadvantage, Declared(r, F).RollMode);
        AssertAsked(r);
    }

    // --- Floorer under a shut window ---

    // `unit`'s armour class set to `ac`.
    private static GameState WithAc(GameState s, UnitId unit, int ac)
    {
        long delta = ac - Effects.Number(R, s, unit, "armourClass");
        return delta == 0 ? s : Give(s, unit, AcId((int)delta));
    }

    // FloorerTests' scene: the hero (1, Str 2) at (0,1) with Bonebreaker; the tough foe F (2) at (1,1) in `armour`, with a
    // longsword and Parry on always, at AC 15, Frail (every save fails). In a fight on the hero's turn, F in slot 1.
    private static GameState FloorScene(ulong seed, string armour)
    {
        var s = GameState.Create(Open, [Hero(1, 0, 1, str: 2), Policy(ToughFoe(2, 1, 1), Parry, ReactionMode.Always)], seed);
        s = Wear(Arm(R, Arm(R, s, H, Bonebreaker), F, Longsword), F, armour);
        s = Give(WithAc(s, F, Ac), F, FrailId);
        return InFight(s, H, F);
    }

    private static StepResult Swing(GameState s) => Engine.Apply(s, Command(H, F), R);

    // A miss of the plain AC by 1 or 2, not a natural 1.
    private static bool NearMiss(StepResult r) =>
        r.Ok && Rolled(r) is { Hit: false, Roll.Kept: > 1 } a && Ac - a.Total is >= 1 and <= 2;

    private static bool Toppling(StepResult r) => r.Events.OfType<VerbFired>().Any(v => v.Verb == VerbIds.Topple);

    [Fact]
    public void Floorer_floors_a_near_miss_under_a_shut_window()
    {
        GameState Make(ulong seed) => FloorScene(seed, Vest);
        ulong seed = SeedWhere(Make, Swing, NearMiss);
        Assert.NotEqual(0UL, seed);
        var s = Make(seed);
        Assert.True(WeaponAttack.Plan(R, s, H, R.Ability(Attack), AttackMode.Melee, F).WindowShut);
        var r = Swing(s);

        // FloorerTests.AssertMissByTopples: the roll meets the plain AC and the near miss topples.
        Assert.Equal(Ac, Rolled(r).Target);
        Assert.DoesNotContain(r.Events, e => e is ReactionTaken);
        var save = Assert.Single(r.Events.OfType<SaveRolled>());
        Assert.Equal(F, save.Target);
        Assert.False(save.Result.Success);
        Assert.Equal(Conditions.ProneId, Assert.Single(r.Events.OfType<ConditionApplied>()).ConditionId);
        var topple = Assert.Single(r.Events.OfType<VerbFired>());
        Assert.Equal((VerbIds.Topple, H, VerbResult.Applied), (topple.Verb, topple.Source, topple.Result));

        // Control (on its own seed): in plain hide the always Parry fires on a near miss of the plain AC, and a warded
        // near miss never floors (FloorerQualifies).
        GameState Plain(ulong x) => FloorScene(x, Hide);
        ulong plainSeed = SeedWhere(Plain, Swing, NearMiss);
        Assert.NotEqual(0UL, plainSeed);
        var c = Swing(Plain(plainSeed));
        Assert.Contains(new ReactionTaken(F, Parry), c.Events);
        Assert.Equal(Ac + WeaponAttack.ParryBonus, Rolled(c).Target);
        Assert.DoesNotContain(c.Events, e => e is SaveRolled or ConditionApplied);
        Assert.False(Toppling(c));
    }

    // --- Pry under a shut window (lead's call 21) ---

    // pin: passes once it compiles; positive control: the plain-hide control of
    // InterposeTests.A_gear_shut_window_does_not_take_an_always_Interpose.
    [Fact]
    public void PriedInterpose_stays_policy_free_under_a_shut_window()
    {
        // InterposeTests' Attacking scene: H (1) at (0,1) with a flail on its turn; F (2) at (1,1) in the vest, slot 1
        // (pending); the enemy Interposer I (3) at (2,0), beside F, on always.
        var s = GameState.Create(Open, [Hero(1, 0, 1), ToughFoe(2, 1, 1), InterposeTests.Interposer(3, 2, 0, ReactionMode.Always)], 1);
        s = InFight(Wear(Arm(R, s, H, Flail), F, Vest), H, F, X);
        var plan = WeaponAttack.Plan(R, s, H, R.Ability(Attack), AttackMode.Melee, F);
        Assert.True(plan.PriedInterpose);
        Assert.True(plan.WindowShut);

        var r = Ok(s, Command(H, F));
        var pry = Assert.Single(r.Events.OfType<VerbFired>(), v => v.Verb == VerbIds.Pry);
        Assert.Equal((H, VerbResult.Applied), (pry.Source, pry.Result));
        Assert.Equal(new[] { F }, pry.Targets.ToArray());
        Assert.DoesNotContain(r.Events, e => e is ReactionTaken);
        Assert.False(ReactionUsed(r, X));
    }

    // --- A suspended attack with gear resumes (Review Focus 4; lead's call 13) ---

    // ForestrokeTests.A_Forestroke_attack_resumed_from_a_Parry_window_keeps_its_mode's scene: the foe F (2, act.attack)
    // at (2,1) with the Forestroke dagger; the party hero A (1) at (1,1) with a longsword and Parry on `mode`, in the
    // vest in slot 1 (pending). Forestroke's advantage meets Forewarned's disadvantage: Advantage → Normal.
    private static GameState Resumable(ulong seed, ReactionMode mode)
    {
        var s = GameState.Create(Open, [Policy(Hero(1, 1, 1, str: 1), Parry, mode), ToughFoe(2, 2, 1) with { Abilities = [Attack] }], seed);
        s = Wear(Arm(R, Arm(R, s, H, Longsword), F, ChargeFixtures.ForestrokeDagger), H, Vest);
        return InFight(s, F, H);
    }

    private static StepResult Stab(GameState s) => Engine.Apply(s, Command(F, H, AttackMode.Melee), R);

    private static ItemChargeSpent[] ForestrokeSpends(StepResult r) =>
        [.. r.Events.OfType<ItemChargeSpent>().Where(e => e.Pool == PropertyRules.ForestrokeId)];

    // The Never run's roll is one Parry would change (the d20 is drawn before the window, so the AskMe run draws the same).
    private static StepResult AskedResumable()
    {
        var plan = WeaponAttack.Plan(R, Resumable(1, ReactionMode.Never), F, R.Ability(Attack), AttackMode.Melee, H);
        Assert.Equal(RollMode.Normal, plan.Setup.Mode);
        Assert.Equal(new GearMode(PropertyRules.ForewarnedId, null, RollMode.Advantage), plan.Gear);
        long plain = plan.Setup.Target;
        ulong seed = SeedWhere(
            x => Resumable(x, ReactionMode.Never), Stab,
            r => r.Ok && Rolled(r) is { Roll.Kept: > 1 and < 20 } a && a.Total - plain is >= 0 and <= 1);
        Assert.NotEqual(0UL, seed);

        var asked = Stab(Resumable(seed, ReactionMode.AskMe));
        Assert.True(asked.Ok, asked.Error.ToString());
        AssertAsked(asked);
        Assert.Equal(RollMode.Normal, Declared(asked, F).RollMode);
        Assert.Empty(ForestrokeSpends(asked));
        return asked;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_Forewarned_Advantage_to_Normal_attack_resumes(bool take)
    {
        var asked = AskedResumable();

        var answered = Ok(asked.State, Answer(asked.State, take));

        Assert.Null(answered.State.Pending);
        Assert.Equal(take, answered.Events.Contains(new ReactionTaken(H, Parry)));
        Assert.Single(ForestrokeSpends(answered));
    }

    // A save refuses a weapon set held by an enemy (GameState.CheckLocation), so the Forestroke dagger cannot cross a
    // save in F's hands: this row's advantage is RollModeCapTests.Adv on the foe's unarmed strike instead (the Duel
    // scene). The resumed answer from the loaded state must match the live one.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_Forewarned_Advantage_to_Normal_attack_resumes_across_a_save(bool take)
    {
        var s = Duel(RollModeCapTests.Adv);
        Assert.Equal(new GearMode(PropertyRules.ForewarnedId, null, RollMode.Advantage), DuelPlan(s).Gear);
        var asked = DuelStrike(s);
        Assert.Equal(RollMode.Normal, Declared(asked, F).RollMode);
        AssertAsked(asked);

        string json = Snapshot.Save(asked.State);
        var loaded = Snapshot.Load(json);
        Assert.Equal(json, Snapshot.Save(loaded));
        Assert.Equal(StateDigest.Bytes(asked.State), StateDigest.Bytes(loaded));

        var live = Ok(asked.State, Answer(asked.State, take));
        var answered = Ok(loaded, Answer(loaded, take));

        Assert.Null(answered.State.Pending);
        Assert.Equal(take, answered.Events.Contains(new ReactionTaken(H, Parry)));
        Assert.Equal(Snapshot.Save(live.State), Snapshot.Save(answered.State));
        Assert.Equal(live.Events.Select(e => e.ToString()), answered.Events.Select(e => e.ToString()));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_hand_cleared_Raise_on_a_Forewarned_target_throws(bool take)
    {
        // Hand-set (lead's call 18: no legal play raises a unit before its first turn). F (2) with a plain longsword
        // attacks A (1, slot 1, pending, the vest, a longsword and the Toll-Taker's Shield, Parry on ask me), whose Raise
        // is set after the fight helper: the charged exclusion suppresses Forewarned, so the attack is Normal and asks.
        var s = GameState.Create(
            Open, [Policy(Hero(1, 1, 1, str: 1), Parry, ReactionMode.AskMe), ToughFoe(2, 2, 1) with { Abilities = [Attack] }], 7);
        s = Wear(Arm(R, Arm(R, s, H, Longsword, RaiseTests.TollTakers), F, Longsword), H, Vest);
        s = InFight(s, F, H);
        s = s with { Units = [.. s.Units.Select(u => u.Id == H ? u with { Budget = u.Budget with { Raised = true } } : u)] };
        var plan = WeaponAttack.Plan(R, s, F, R.Ability(Attack), AttackMode.Melee, H);
        Assert.Equal((RollMode.Normal, (GearMode?)null), (plan.Setup.Mode, plan.Gear));

        var asked = Stab(s);
        Assert.True(asked.Ok, asked.Error.ToString());
        AssertAsked(asked);

        // The Raise hand-cleared while the decision is pending: the replan now has Forewarned, so it rolls at Disadvantage.
        var cleared = asked.State with
        {
            Units = [.. asked.State.Units.Select(u => u.Id == H ? u with { Budget = u.Budget with { Raised = false } } : u)],
        };
        var ex = Assert.Throws<InvalidOperationException>(() => Engine.Apply(cleared, Answer(cleared, take), R));
        Assert.Contains("its plan now rolls", ex.Message);
        Assert.Contains("at Disadvantage", ex.Message);
    }

    // --- The non-weapon window (lead's call 12) ---

    // pin: passes once it compiles (the non-weapon site passes no GearShut); positive control:
    // ReactionTests.A_gear_shut_window_fires_no_ward, whose GearShut rows do shut the same ward.
    [Fact]
    public void A_non_weapon_attack_on_a_pending_Forewarned_target_walks_its_window()
    {
        // The target T (1), a party unit at (1,1) holding ShieldWard (always), in the vest in slot 1 (pending); foe 2 at
        // (2,1) strikes it with the fixture Strike, an ability with an attack resolve (not a weapon attack).
        var t = AbilityFixtures.Party(1, 1, 1) with { Abilities = [AbilityFixtures.ShieldWard] };
        var foe = AbilityFixtures.Foe(2, 2, 1) with { Abilities = [AbilityFixtures.Strike] };
        var s = InFight(Wear(GameState.Create(Open, [t, foe], 7, hero: H), H, Vest), F, H);
        Assert.True(Turns.FirstTurnPending(s, H));

        var r = Ok(s, new UseAbilityCommand(F, AbilityFixtures.Strike, new UnitsTarget([H])));

        Assert.DoesNotContain(r.Events, e => e is AttackDeclared);
        Assert.Equal(new ReactionTaken(H, AbilityFixtures.ShieldWard), Assert.Single(r.Events.OfType<ReactionTaken>()));
    }
}
