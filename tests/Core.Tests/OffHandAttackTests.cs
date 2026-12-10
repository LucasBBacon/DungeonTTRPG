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
/// M1-16c-2 Task 12 (W 11.3 :1263-1273; W 21.2 test 28; lead's call 10): the off-hand attack <c>act.offhand</c> is made
/// with the off hand's weapon and adds no positive ability modifier to its damage: part 0's flat is min(0, Strength)
/// whichever ability rolls (0 for a launcher). It still takes Exploit, through the key the main attack spends. The hero
/// holds a rapier in the main hand and a dagger in the off hand. The off-hand trigger is Task 13's, so each scene sets it
/// by hand: the first action is used and was the light Attack action (<c>ActionsUsed</c> 1, <c>LightAttackAction</c> 1).
/// <para>
/// M1-16c-2 Task 13 (W 11.3 :1263-1276; owner answers 2, 5 and 7; lead's calls 8 and 10): the trigger and the once-per-turn
/// key. Only an Attack-action attack with the main-hand light weapon, melee or thrown, unlocks the off-hand attack
/// (<see cref="CommandError.OffHandNotReady"/> before it), the unlock survives a weapon-set swap, and the attack is made
/// once a turn (<see cref="TurnKeys.OffHand"/>, <see cref="CommandError.OffHandUsed"/>). Those scenes hold a dagger in
/// the main hand and a handaxe in the off hand (<see cref="Dual"/>) unless named, so the off-hand attack costs the bonus.
/// </para>
/// </summary>
public class OffHandAttackTests
{
    private static readonly UnitId H = new(1);
    private static readonly UnitId F = new(2);

    private const string OffHand = "act.offhand";
    private const string Rapier = "item.weapon.rapier";
    private const string Dagger = "item.weapon.dagger";
    private const string Handaxe = "item.weapon.handaxe";
    private const string Longsword = "item.weapon.longsword";

    /// <summary>The action-cost weapon attack fixture (<c>WeaponResolutionTests.An_action_cost_weapon_attack_closes_and_never_opens</c>).</summary>
    private const string ActionAttack = "test.weapon_action";

    private static readonly UnitId X = new(3);

    private static readonly RulesContext R = RulesWith([Rules().Ability(Attack) with { Id = ActionAttack, Cost = new AbilityCost(CostKind.Action) }]);

    private static readonly GridMap Open = GridMap.Parse(
        "................",
        "................",
        "................");

    // The hero (1, Strength str, Dexterity dex) at (0,0) with a rapier in the main hand and a dagger in the off hand, a
    // tough foe (2) at (distance, 0); in a fight on the hero's turn, the trigger set by hand.
    private static GameState Scene(ulong seed, int str, int dex, int distance = 1)
    {
        var s = GameState.Create(Open, [Hero(1, 0, 0, str, dex), ToughFoe(2, distance, 0)], seed);
        s = InFight(Arm(R, s, H, Rapier, Dagger), H, F);
        return Triggered(s);
    }

    // The off-hand trigger, set by hand (Task 13 builds the rule): one action used, and it was the light Attack action.
    private static GameState Triggered(GameState s) =>
        s with
        {
            Units = [.. s.Units.Select(u => u.Id == H ? u with { Budget = u.Budget with { ActionsUsed = 1, LightAttackAction = 1 } } : u)],
        };

    private static GameState SpendExploit(GameState s) =>
        s with { Units = [.. s.Units.Select(u => u.Id == H ? u with { LastUsed = [new TurnKeyUse(TurnKeys.Exploit, s.TurnId)] } : u)] };

    private static int OffInstance(GameState s) => Inventory.At(s, new WeaponSetSlot(H, WeaponSetId.A, Hand.Off))!.Id;

    private static AttackPlan PlanOf(GameState s, AttackMode mode = AttackMode.Melee, string ability = OffHand) =>
        WeaponAttack.Plan(R, s, H, R.Ability(ability), mode, F);

    private static UseAbilityCommand OffHandCommand(AttackMode? mode = null) => new(H, OffHand, new UnitsTarget([F]), mode);

    private static StepResult OffHandUse(GameState s, AttackMode? mode = null) => Engine.Apply(s, OffHandCommand(mode), R);

    private static void AssertPlan(AttackPlan plan, Ability ability, int exploit, params DamagePart[] parts)
    {
        Assert.Equal(ability, plan.Spec.Ability);
        Assert.Equal(exploit, plan.ExploitDice);
        Assert.Equal(parts, plan.Parts.ToArray());
    }

    [Theory]
    [InlineData(-1, 3, AttackMode.Melee, Ability.Dexterity, -1)]
    [InlineData(-1, 3, AttackMode.Throw, Ability.Dexterity, -1)]
    [InlineData(3, 0, AttackMode.Melee, Ability.Strength, 0)]
    [InlineData(0, 3, AttackMode.Melee, Ability.Dexterity, 0)]
    public void The_off_hand_adds_no_positive_modifier(int str, int dex, AttackMode mode, Ability rolled, int flat)
    {
        var s = Scene(7, str, dex, mode == AttackMode.Throw ? 3 : 1);
        var plan = PlanOf(s, mode);

        Assert.Equal(Hand.Off, plan.Source.Hand);
        Assert.Equal(Dagger, plan.Source.Item!.Id);
        Assert.Equal(OffInstance(s), plan.Source.Instance);
        Assert.Equal(mode == AttackMode.Throw ? AttackKind.Throw : AttackKind.Melee, plan.Source.Kind);
        AssertPlan(plan, rolled, 0, new DamagePart(DamageType.Piercing, 1, 4, flat));

        // The main attack of the same hero is unchanged: the rapier, its flat the full Strength for a Strength roll.
        if (mode == AttackMode.Melee)
        {
            var main = PlanOf(s, ability: Attack);
            Assert.Equal(Hand.Main, main.Source.Hand);
            Assert.Equal(Rapier, main.Source.Item!.Id);
            Assert.Equal(main.Spec.Ability == Ability.Strength ? str : Math.Min(0, str), main.Parts[0].Flat);
        }
    }

    // M1-16d-1 Task 2 (W 11.3 :1265-1269, W 7.5 step 1; lead's call 7): the off-hand flat is keyed on the role, not the
    // hand. An opportunity attack made with the off-hand dagger is no off-hand attack: it adds the full Strength to a
    // Strength roll, and still no Dexterity to a melee flat.
    [Theory]
    [InlineData(3, 0, AttackRole.OffHand, 0)]
    [InlineData(3, 0, AttackRole.Opportunity, 3)]
    [InlineData(0, 3, AttackRole.OffHand, 0)]
    [InlineData(0, 3, AttackRole.Opportunity, 0)]
    public void An_off_hand_role_adds_no_positive_modifier_but_an_off_hand_reaction_does(int str, int dex, AttackRole role, int flat)
    {
        var s = Scene(7, str, dex);
        var plan = WeaponAttack.Plan(R, s, H, R.Ability(OffHand), AttackMode.Melee, F, role: role);

        Assert.Equal(Hand.Off, plan.Source.Hand);
        Assert.Equal(Dagger, plan.Source.Item!.Id);
        Assert.Equal(role, plan.Role);
        Assert.Equal(flat, plan.Parts[0].Flat);
        if (str > 0)
        {
            Assert.Equal(Ability.Strength, plan.Spec.Ability);
        }
    }

    [Fact]
    public void A_low_off_hand_roll_still_deals_1_per_part()
    {
        GameState Make(ulong seed) => Give(Scene(seed, -1, 3), F, AbilityFixtures.Exposed);
        static bool One(StepResult r) =>
            PlainHit(r) && r.Events.OfType<DamageRolled>().Single().Roll.Parts[0].Faces.SequenceEqual([1]);
        var s = Make(SeedWhere(Make, x => OffHandUse(x), One));
        var r = OffHandUse(s);

        Assert.True(One(r));
        var declared = r.Events.OfType<AttackDeclared>().Single();
        Assert.Equal(AttackRole.OffHand, declared.Role);
        Assert.Equal(Dagger, declared.Weapon);
        var part = Assert.Single(r.Events.OfType<DamageRolled>().Single().Roll.Parts);
        Assert.Equal(new DamagePart(DamageType.Piercing, 1, 4, -1), part.Part);
        Assert.Equal(1, r.Events.OfType<DamageDealt>().Single().Total);
    }

    [Fact]
    public void An_off_hand_attack_may_exploit()
    {
        // Dexterity at advantage takes Exploit on the off hand too: the dagger's die, part 0's flat min(0, Strength).
        var s = Give(Scene(7, 0, 3), H, KeenId);
        AssertPlan(
            PlanOf(s), Ability.Dexterity, 1, new DamagePart(DamageType.Piercing, 1, 4, 0), new DamagePart(DamageType.Piercing, 1, 4, 0));

        // The key is the main attack's: spent by either, it is gone for both.
        AssertPlan(PlanOf(SpendExploit(s)), Ability.Dexterity, 0, new DamagePart(DamageType.Piercing, 1, 4, 0));

        GameState Make(ulong seed) => Give(Give(Scene(seed, 0, 3), H, KeenId), F, AbilityFixtures.Exposed);
        var hit = Make(SeedWhere(Make, x => OffHandUse(x), PlainHit));
        var r = OffHandUse(hit);
        Assert.True(PlainHit(r));
        Assert.Equal(new ExploitApplied(H, 1, 4, false), r.Events.OfType<ExploitApplied>().Single());
        Assert.Contains(new TurnKeyUse(TurnKeys.Exploit, hit.TurnId), r.State.FindUnit(H)!.LastUsed);
        Assert.Equal(0, PlanOf(r.State, ability: Attack).ExploitDice);
    }

    // --- The trigger and the once-per-turn key (Task 13) ---

    // The hero (1, holding the action-cost fixture too) at (0,0) with `main` and `off` in set A (and `mainB`, `offB` in set
    // B when given), the tough foe (2) at (1,0), exposed. In a fight on the hero's turn unless calm.
    private static GameState Dual(
        RulesContext? rules = null, string? main = Dagger, string? off = Handaxe, string? mainB = null, string? offB = null,
        bool calm = false, ulong seed = 7)
    {
        rules ??= R;
        var plain = Hero(1, 0, 0);
        var hero = plain with { Abilities = [.. plain.Abilities.Append(ActionAttack).Order(StringComparer.Ordinal)] };
        var s = GameState.Create(Open, [hero, ToughFoe(2, 1, 0)], seed);
        s = Arm(rules, s, H, main, off);
        if (mainB is not null || offB is not null)
        {
            s = Arm(rules, s, H, mainB, offB, WeaponSetId.B);
        }

        s = Give(s, F, AbilityFixtures.Exposed);
        return calm ? s : InFight(s, H, F);
    }

    private static StepResult Done(RulesContext rules, GameState s, Command command)
    {
        var r = Engine.Apply(s, command, rules);
        Assert.True(r.Ok, r.Error.ToString());
        return r;
    }

    private static TurnBudget Budget(GameState s) => s.FindUnit(H)!.Budget;

    private static TurnBudget Charged(StepResult r) => r.Events.OfType<AbilityCostPaid>().Single().Charged;

    private static GameState NextOwnTurn(RulesContext rules, GameState s)
    {
        do
        {
            s = Done(rules, s, new EndTurnCommand(s.Combat!.CurrentUnit)).State;
        }
        while (s.Combat!.CurrentUnit != H);

        return s;
    }

    [Fact]
    public void The_off_hand_waits_for_an_attack()
    {
        var s = Dual();
        Assert.Equal(CommandError.OffHandNotReady, AbilityUse.CheckTarget(R, s, H, OffHand, new UnitsTarget([F])));
        Assert.Equal(CommandError.OffHandNotReady, AbilityUse.Preview(R, s, H, OffHand, new UnitsTarget([F])).Error);
        AssertRefused(R, s, OffHandCommand(), CommandError.OffHandNotReady);
    }

    [Fact]
    public void An_attack_unlocks_one_off_hand_attack()
    {
        var main = Done(R, Dual(), Command(H, F));
        Assert.Equal((1, 1), (Budget(main.State).ActionsUsed, Budget(main.State).LightAttackAction));

        var off = Done(R, main.State, OffHandCommand());
        var b = Budget(off.State);
        Assert.True(b.BonusUsed);
        Assert.True(Charged(off).BonusUsed);
        Assert.Contains(new TurnKeyUse(TurnKeys.OffHand, main.State.TurnId), off.State.FindUnit(H)!.LastUsed);

        // Lead's call 8: the off-hand attack is an attack; it neither sets nor clears the trigger.
        Assert.Equal((2, 1), (b.AttacksDeclared, b.LightAttackAction));
        Assert.Equal(AttackRole.OffHand, off.Events.OfType<AttackDeclared>().Single().Role);

        Assert.Equal(CommandError.OffHandUsed, AbilityUse.CheckTarget(R, off.State, H, OffHand, new UnitsTarget([F])));
        AssertRefused(R, off.State, OffHandCommand(), CommandError.OffHandUsed);
    }

    [Fact]
    public void The_next_turn_is_fresh()
    {
        var main = Done(R, Dual(), Command(H, F));
        var off = Done(R, main.State, OffHandCommand());
        var next = NextOwnTurn(R, off.State);
        Assert.True(next.TurnId > main.State.TurnId);
        Assert.Equal(0, Budget(next).LightAttackAction);
        AssertRefused(R, next, OffHandCommand(), CommandError.OffHandNotReady);

        // The last turn's key does not block this turn's off-hand attack.
        var again = Done(R, Done(R, next, Command(H, F)).State, OffHandCommand());
        Assert.Contains(new TurnKeyUse(TurnKeys.OffHand, next.TurnId), again.State.FindUnit(H)!.LastUsed);
    }

    [Fact]
    public void A_thrown_dagger_unlocks_it()
    {
        var thrown = Done(R, Dual(), Command(H, F, AttackMode.Throw));
        Assert.Equal(AttackKind.Throw, thrown.Events.OfType<AttackDeclared>().Single().AttackMode);
        Assert.Equal(1, Budget(thrown.State).LightAttackAction);
        Done(R, thrown.State, OffHandCommand());
    }

    [Theory]
    [InlineData("shove")]
    [InlineData("shove_prone")]
    [InlineData("grapple")]
    [InlineData("improvised")]
    [InlineData("unarmed")]
    [InlineData("action")]
    public void Other_attacks_do_not_unlock_it(string row)
    {
        // Owner answer 2: a skill contest, an improvised or unarmed attack and an action-cost weapon attack never unlock it.
        var command = row switch
        {
            "shove" => new UseAbilityCommand(H, "act.shove", new UnitsTarget([F])),
            "shove_prone" => new UseAbilityCommand(H, "act.shove_prone", new UnitsTarget([F])),
            "grapple" => new UseAbilityCommand(H, "act.grapple", new UnitsTarget([F])),
            "improvised" => Command(H, F, AttackMode.Improvised),
            "unarmed" => Command(H, F, AttackMode.Unarmed),
            "action" => new UseAbilityCommand(H, ActionAttack, new UnitsTarget([F])),
            _ => throw new ArgumentOutOfRangeException(nameof(row)),
        };

        var first = Done(R, Dual(), command);
        Assert.Equal((1, 0), (Budget(first.State).ActionsUsed, Budget(first.State).LightAttackAction));
        AssertRefused(R, first.State, OffHandCommand(), CommandError.OffHandNotReady);
    }

    [Fact]
    public void A_non_light_main_then_a_set_swap_does_not_unlock_it()
    {
        var s = Dual(main: Longsword, off: null, mainB: Dagger, offB: Handaxe);
        var main = Done(R, s, Command(H, F));
        Assert.Equal(Longsword, main.Events.OfType<AttackDeclared>().Single().Weapon);
        var swapped = Done(R, main.State, new SwapWeaponSetsCommand(H)).State;
        Assert.Equal(Handaxe, Weapons.Held(R, swapped, H, Hand.Off)!.Id);
        AssertRefused(R, swapped, OffHandCommand(), CommandError.OffHandNotReady);
    }

    [Fact]
    public void The_unlock_survives_a_set_swap()
    {
        // Owner answer 7: the dagger attack in set A unlocks set B's light off hand, a Nick dagger, after the swap.
        var s = Dual(off: ItemFixtures.Shield, mainB: Handaxe, offB: Dagger);
        var main = Done(R, s, Command(H, F));
        var swapped = Done(R, main.State, new SwapWeaponSetsCommand(H)).State;
        Assert.True(Budget(swapped).BonusUsed);
        Assert.Equal(1, Budget(swapped).LightAttackAction);

        var nick = Done(R, swapped, OffHandCommand());
        Assert.Equal(default, Charged(nick));
        Assert.Equal(Dagger, nick.Events.OfType<AttackDeclared>().Single().Weapon);
        Assert.Equal(1, Budget(nick.State).LightAttackAction);
    }

    [Fact]
    public void The_unlock_survives_a_set_swap_to_a_bonus_off_hand()
    {
        // Owner answer 7: still unlocked after the swap, but the swap spent the bonus action the handaxe needs.
        var s = Dual(off: ItemFixtures.Shield, mainB: Dagger, offB: Handaxe);
        var main = Done(R, s, Command(H, F));
        var swapped = Done(R, main.State, new SwapWeaponSetsCommand(H)).State;
        Assert.Equal(1, Budget(swapped).LightAttackAction);
        AssertRefused(R, swapped, OffHandCommand(), CommandError.NoBonusActionLeft);
    }

    [Fact]
    public void A_Cleave_follow_up_does_not_unlock_it()
    {
        // Task 10's scene: the hero (Strength 2) at (1,1) makes the action-cost handaxe attack on a 1-HP foe at (2,1) and
        // cleaves the tough foe at (2,0); its off hand holds a dagger. Neither attack is an Attack-action attack.
        GameState Make(ulong seed)
        {
            var plain = Hero(1, 1, 1, str: 2);
            var hero = plain with { Abilities = [.. plain.Abilities.Append(ActionAttack).Order(StringComparer.Ordinal)] };
            var s = GameState.Create(Open, [hero, Foe(2, 2, 1) with { Hp = 1 }, ToughFoe(3, 2, 0)], seed);
            s = Give(Give(Arm(R, s, H, Handaxe, Dagger), F, AbilityFixtures.Exposed), X, AbilityFixtures.Exposed);
            return InFight(s, H, F, X);
        }

        StepResult Strike(GameState x) => Engine.Apply(x, new UseAbilityCommand(H, ActionAttack, new UnitsTarget([F])), R);
        static bool Cleaved(StepResult r) => r.Ok && r.Events.OfType<AttackDeclared>().Any(d => d.Role == AttackRole.Cleave);
        var r = Strike(Make(SeedWhere(Make, Strike, Cleaved)));
        Assert.True(Cleaved(r));

        var b = Budget(r.State);
        Assert.Equal((1, 2, 0), (b.ActionsUsed, b.AttacksDeclared, b.LightAttackAction));
        AssertRefused(R, r.State, new UseAbilityCommand(H, OffHand, new UnitsTarget([X])), CommandError.OffHandNotReady);
    }

    [Fact]
    public void An_off_hand_attack_keeps_the_Attack_action_open()
    {
        var rules = R.WithAttacksPerAction(2);
        var first = Done(rules, Dual(rules), Command(H, F));
        var opened = Budget(first.State);
        Assert.Equal((1, 1, 2), (opened.ActionsUsed, opened.AttacksUsed, opened.AttacksAllowed));

        var off = Done(rules, first.State, OffHandCommand());
        var after = Budget(off.State);
        Assert.Equal((1, 1, 2), (after.ActionsUsed, after.AttacksUsed, after.AttacksAllowed));
        Assert.True(after.BonusUsed);

        var second = Done(rules, off.State, Command(H, F));
        Assert.Equal(default, Charged(second));
        Assert.Equal(1, Budget(second.State).ActionsUsed);
    }

    [Fact]
    public void An_opener_never_unlocks_the_off_hand()
    {
        // Owner answer 5. The opener's charge spends round 1's first action, so the rules give two.
        var rules = R.WithActionsPerTurn(2);
        var calm = Dual(rules, calm: true);
        AssertRefused(rules, calm, OffHandCommand(), CommandError.OffHandNotReady);

        var opener = Done(rules, calm, Command(H, F));
        var t = opener.State;
        while (t.Combat!.CurrentUnit != H)
        {
            t = Done(rules, t, new EndTurnCommand(t.Combat.CurrentUnit)).State;
        }

        Assert.Equal(0, Budget(t).LightAttackAction);
        AssertRefused(rules, t, OffHandCommand(), CommandError.OffHandNotReady);
    }
}
