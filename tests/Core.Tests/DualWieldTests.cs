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
/// M1-16c-2 Task 12 (W 11.3 :1263-1273; W 21.2 test 29, the attack half; lead's call 10): each hand attacks with its own
/// weapon. <c>act.attack</c> uses the main hand of the active set, <c>act.offhand</c> the off hand, its hand reaching the
/// source, the verb, the declaration (<see cref="AttackRole.OffHand"/>) and a suspended attack's frame. An empty or
/// non-weapon off hand has no off-hand attack, and the off hand makes no improvised or unarmed attack. Every row but the
/// no-weapon one first makes a main-hand dagger <c>act.attack</c>, so it still holds under Task 13's trigger.
/// </summary>
public class DualWieldTests
{
    private static readonly UnitId H = new(1);
    private static readonly UnitId F = new(2);
    private static readonly UnitId A = new(3);

    private const string OffHand = "act.offhand";
    private const string Dagger = "item.weapon.dagger";
    private const string Handaxe = "item.weapon.handaxe";

    private static readonly RulesContext R =
        RulesWith([AbilityFixtures.Reaction(AbilityFixtures.ShieldWard, ReactionTrigger.AttackRoll, null), MonsterStrike]);

    private static readonly GridMap Open = GridMap.Parse(
        "........",
        "........",
        "........");

    // The hero (1) at (0,0) with `main` and `off` in set A, an exposed tough foe (2) at (1,0); with `ally`, a party unit
    // (3) at (0,1), exposed, holding the shield ward (asking when `ward`, else not held at all). The hero's Strength is
    // `str`. In a fight, the hero's turn.
    private static GameState Scene(ulong seed, string? main, string? off, bool ally = false, bool ward = false, int str = 0)
    {
        var units = new List<Unit> { Hero(1, 0, 0, str), ToughFoe(2, 1, 0) };
        if (ally)
        {
            var plain = Hero(3, 0, 1);
            units.Add(ward
                ? plain with
                {
                    Abilities = [.. plain.Abilities.Append(AbilityFixtures.ShieldWard).Order(StringComparer.Ordinal)],
                    Reactions = [new ReactionSetting(AbilityFixtures.ShieldWard, ReactionMode.AskMe)],
                }
                : plain);
        }

        var s = GameState.Create(Open, [.. units], seed);
        s = Give(Arm(R, s, H, main, off), F, AbilityFixtures.Exposed);
        if (ally)
        {
            s = Give(s, A, AbilityFixtures.Exposed);
            return InFight(s, H, F, A);
        }

        return InFight(s, H, F);
    }

    private static UseAbilityCommand OffHandCommand(UnitId target, AttackMode? mode = null) =>
        new(H, OffHand, new UnitsTarget([target]), mode);

    private static StepResult Done(GameState s, Command command)
    {
        var r = Engine.Apply(s, command, R);
        Assert.True(r.Ok, r.Error.ToString());
        return r;
    }

    private static int Instance(GameState s, Hand hand) => Inventory.At(s, new WeaponSetSlot(H, WeaponSetId.A, hand))!.Id;

    // An event as text, its array fields spelled out (records compare arrays by reference).
    private static string Describe(GameEvent e) => e switch
    {
        DamageRolled d => $"DamageRolled {d.Target} {d.Roll.Crit} "
            + string.Join("; ", d.Roll.Parts.Select(p => $"{p.Part} [{string.Join(",", p.Faces)}] {p.Raw}")),
        TargetsLocked l => $"TargetsLocked {l.User} [{string.Join(",", l.Targets)}]",
        AbilityCostPaid c => $"AbilityCostPaid {c.User} {c.AbilityId} {c.Charged} [{string.Join(",", c.Pools)}]",
        _ => e.ToString(),
    };

    [Fact]
    public void Each_hand_attacks_with_its_own_weapon()
    {
        GameState Make(ulong seed) => Scene(seed, Dagger, Handaxe);
        var s = Make(SeedWhere(
            Make, x => Use(R, x, H, F), r => PlainHit(r) && PlainHit(Engine.Apply(r.State, OffHandCommand(F), R))));

        // The main hand: the dagger, whose verb Nick is on but does nothing on the main attack.
        var mainPlan = WeaponAttack.Plan(R, s, H, R.Ability(Attack), AttackMode.Melee, F);
        Assert.Equal(VerbIds.Nick, mainPlan.Verb?.Id);
        Assert.Equal(Hand.Main, mainPlan.Source.Hand);
        Assert.Equal(Instance(s, Hand.Main), mainPlan.Source.Instance);
        var main = Use(R, s, H, F);
        Assert.True(PlainHit(main));
        var mainDeclared = main.Events.OfType<AttackDeclared>().Single();
        Assert.Equal(Dagger, mainDeclared.Weapon);
        Assert.Equal(AttackRole.Primary, mainDeclared.Role);
        Assert.Equal(new DamagePart(DamageType.Piercing, 1, 4, 0), main.Events.OfType<DamageRolled>().Single().Roll.Parts[0].Part);
        Assert.DoesNotContain(main.Events, e => e is VerbFired);

        // The off hand: the handaxe, its verb Cleave (no kill here, so no Cleave).
        var offPlan = WeaponAttack.Plan(R, main.State, H, R.Ability(OffHand), AttackMode.Melee, F);
        Assert.Equal(TurnKeys.Cleave, offPlan.Verb?.Id);
        Assert.Equal(Hand.Off, offPlan.Source.Hand);
        Assert.Equal(Instance(s, Hand.Off), offPlan.Source.Instance);
        var off = Done(main.State, OffHandCommand(F));
        Assert.True(PlainHit(off));
        var offDeclared = off.Events.OfType<AttackDeclared>().Single();
        Assert.Equal(
            new AttackDeclared(H, F, AttackKind.Melee, RollMode.Normal, false, Ability.Dexterity, Handaxe, AttackRole.OffHand), offDeclared);
        Assert.Equal(new DamagePart(DamageType.Slashing, 1, 6, 0), off.Events.OfType<DamageRolled>().Single().Roll.Parts[0].Part);
        Assert.True(off.Events.OfType<AbilityCostPaid>().Single().Charged.BonusUsed);
        Assert.True(off.State.FindUnit(H)!.Budget.BonusUsed);
    }

    [Theory]
    [InlineData(ItemFixtures.Shield)]
    [InlineData(ItemFixtures.Orb)]
    [InlineData(null)]
    public void An_empty_or_non_weapon_off_hand_has_no_off_hand_attack(string? off)
    {
        var s = Scene(7, Dagger, off);
        Assert.Equal(CommandError.NoWeapon, AbilityUse.CheckTarget(R, s, H, OffHand, new UnitsTarget([F])));
        Assert.Equal(CommandError.NoWeapon, AbilityUse.Preview(R, s, H, OffHand, new UnitsTarget([F])).Error);
        AssertRefused(R, s, OffHandCommand(F), CommandError.NoWeapon);

        // The main hand still attacks.
        Ok(R, s, H, F);
    }

    [Fact]
    public void A_monster_has_no_off_hand_attack()
    {
        // A unit with a monster attack profile has no off-hand attack, even holding a weapon in the off hand. NoWeapon
        // comes before Task 13's trigger (AbilityUse.Payable): the monster has no off hand to wait on.
        var s = Scene(7, Dagger, Dagger);
        var monster = R.WithMonsterProfiles([new MonsterAttackProfile(H, MonsterStrike.Id, 0, R.FindItem(Dagger), false, null)]);
        Assert.Equal(CommandError.OffHandNotReady, AbilityUse.CheckTarget(R, s, H, OffHand, new UnitsTarget([F])));
        Assert.Equal(CommandError.NoWeapon, AbilityUse.CheckTarget(monster, s, H, OffHand, new UnitsTarget([F])));

        // After a main-hand dagger attack the hero's off hand is ready, and the monster's still is not.
        var main = Done(s, Command(H, F));
        Assert.Equal(CommandError.None, AbilityUse.CheckTarget(R, main.State, H, OffHand, new UnitsTarget([F])));
        Assert.Equal(CommandError.NoWeapon, AbilityUse.CheckTarget(monster, main.State, H, OffHand, new UnitsTarget([F])));
    }

    [Theory]
    [InlineData(AttackMode.Improvised)]
    [InlineData(AttackMode.Unarmed)]
    [InlineData(AttackMode.Bash)]
    public void An_improvised_unarmed_or_bash_off_hand_attack_is_refused(AttackMode mode)
    {
        var main = Done(Scene(7, Dagger, Dagger), Command(H, F));
        Assert.Equal(CommandError.InvalidOption, AbilityUse.CheckTarget(R, main.State, H, OffHand, new UnitsTarget([F]), mode));
        AssertRefused(R, main.State, OffHandCommand(F, mode), CommandError.InvalidOption);

        // The same hand's melee attack is accepted.
        Assert.Equal(CommandError.None, AbilityUse.CheckTarget(R, main.State, H, OffHand, new UnitsTarget([F])));
    }

    [Fact]
    public void A_suspended_off_hand_attack_resumes()
    {
        // The off-hand dagger on the warded ally asks; declined, it lands as the same attack with no ward at all.
        static StepResult Main(GameState s) => Engine.Apply(s, Command(H, F), R);
        GameState Make(ulong seed) => Scene(seed, Dagger, Dagger, ally: true, ward: true);
        StepResult Answered(GameState s)
        {
            var asked = Done(Main(s).State, OffHandCommand(A)).State;
            return Engine.Apply(asked, new AnswerDecisionCommand(asked.Pending!.Id, Resolution.Decline), R);
        }

        ulong seed = SeedWhere(Make, Answered, PlainHit);
        var warded = Make(seed);
        var first = Main(warded);
        Assert.True(first.Ok);
        var asked = Done(first.State, OffHandCommand(A));
        var frame = asked.State.Resolution!;
        Assert.Equal(OffHand, frame.AbilityId);
        Assert.Equal(Instance(warded, Hand.Off), frame.Weapon);
        Assert.NotEqual(Instance(warded, Hand.Main), frame.Weapon);
        Assert.Equal(AttackRole.OffHand, asked.Events.OfType<AttackDeclared>().Single().Role);

        // The resume replans with the off hand (Replan's instance check) and finishes the attack.
        var done = Done(asked.State, new AnswerDecisionCommand(asked.State.Pending!.Id, Resolution.Decline));
        Assert.True(PlainHit(done));
        Assert.Null(done.State.Resolution);
        Assert.Equal(typeof(AbilityResolved), Types(done)[^1]);

        // The baseline: the same seed, the ally holding no ward.
        var plain = Scene(seed, Dagger, Dagger, ally: true);
        var baseFirst = Main(plain);
        Assert.Equal(first.Events.Select(Describe).ToArray(), baseFirst.Events.Select(Describe).ToArray());
        var baseline = Done(baseFirst.State, OffHandCommand(A));
        Assert.Null(baseline.State.Resolution);
        static bool Kept(GameEvent e) => e is not (DecisionRequested or DecisionResolved);
        Assert.Equal(
            baseline.Events.Where(Kept).Select(Describe).ToArray(),
            asked.Events.Concat(done.Events).Where(Kept).Select(Describe).ToArray());
        Assert.Equal(baseline.State.FindUnit(A)!.Hp, done.State.FindUnit(A)!.Hp);
        Assert.Equal(baseline.State.FindUnit(H)!.Budget, done.State.FindUnit(H)!.Budget);
        Assert.Equal(baseline.State.FindUnit(H)!.LastUsed.ToArray(), done.State.FindUnit(H)!.LastUsed.ToArray());
    }

    [Fact]
    public void A_resumed_off_hand_attack_resolves_as_the_off_hand()
    {
        // Strength 2: the main dagger adds 2, the off-hand dagger min(0, 2) = 0. The off-hand dagger (Nick) on the warded
        // ally asks; declined, the resume replans it as the off-hand attack.
        GameState Make(ulong seed) => Scene(seed, Dagger, Dagger, ally: true, ward: true, str: 2);
        StepResult Answered(GameState s)
        {
            var asked = Done(Done(s, Command(H, F)).State, OffHandCommand(A)).State;
            return Engine.Apply(asked, new AnswerDecisionCommand(asked.Pending!.Id, Resolution.Decline), R);
        }

        var s = Make(SeedWhere(Make, Answered, PlainHit));
        Assert.Equal(2, WeaponAttack.Plan(R, s, H, R.Ability(Attack), AttackMode.Melee, F).Parts[0].Flat);
        var main = Done(s, Command(H, F));
        var asked = Done(main.State, OffHandCommand(A));
        Assert.NotNull(asked.State.Pending);
        Assert.Equal(OffHand, asked.State.Resolution!.AbilityId);
        var declared = asked.Events.OfType<AttackDeclared>().Single();
        Assert.Equal((Dagger, AttackRole.OffHand), (declared.Weapon, declared.Role));
        Assert.Equal(default, asked.Events.OfType<AbilityCostPaid>().Single().Charged);
        Assert.Equal(1, asked.State.FindUnit(H)!.Budget.AttacksDeclared);

        var done = Done(asked.State, new AnswerDecisionCommand(asked.State.Pending!.Id, Resolution.Decline));
        Assert.True(PlainHit(done));
        Assert.DoesNotContain(done.Events, e => e is AttackDeclared);
        Assert.Equal(new DamagePart(DamageType.Piercing, 1, 4, 0), done.Events.OfType<DamageRolled>().Single().Roll.Parts[0].Part);
        var budget = done.State.FindUnit(H)!.Budget;
        Assert.Equal((2, 1, false), (budget.AttacksDeclared, budget.LightAttackAction, budget.BonusUsed));
        Assert.Contains(new TurnKeyUse(TurnKeys.OffHand, s.TurnId), done.State.FindUnit(H)!.LastUsed);
    }
}
