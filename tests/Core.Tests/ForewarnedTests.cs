using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;

namespace Dungeon.Core.Tests;

// The class shares its name with its namespace, so name it explicitly inside this namespace.
using Conditions = Dungeon.Core.Conditions.Conditions;

/// <summary>
/// Forewarned (M1-17f-2 Task 2; AR 14.2, AR 16.3 <c>forewarnedOpen</c>; lead's calls 8, 9 and 10): attack rolls against
/// the wearer have disadvantage until its first own turn (<see cref="Turns.FirstTurnPending"/>), inside the roll-mode cap.
/// A property, so it survives an untrained or minion wearer. The opener's own action ends its striker's window, and a
/// lost first turn ends it too.
/// <para>
/// The scene (<see cref="RollModeCapTests"/>' <see cref="RollModeCapTests.R"/>): H a party hero at Str 2 with a longsword
/// at (0,0); F a tough foe at (1,0) holding <c>act.attack</c>, in <see cref="IronwoodVest"/> unless stated; G a tough foe
/// at (2,0) holding <c>act.attack</c>; F and G each with a longsword. H attacks F, role Primary. <c>ItemFixtures.Fight</c> opens Forewarned for every
/// unit outside slot 0; each scene states F's slot.
/// </para>
/// </summary>
public class ForewarnedTests
{
    internal const string IronwoodVest = "item.armour.ironwood_vest";
    internal const string TumblersLeathers = "item.armour.tumblers_leathers";
    internal const string HoundCollarMail = "item.armour.hound_collar_mail";

    private const string Hide = "item.armour.hide";
    private const string Longsword = "item.weapon.longsword";

    private static readonly RulesContext R = RollModeCapTests.R;

    private static readonly UnitId H = new(1);
    private static readonly UnitId F = new(2);
    private static readonly UnitId G = new(3);

    private static GameState Calm(string armour = IronwoodVest, ulong seed = 7, Func<Unit, Unit>? f = null)
    {
        var foe = WeaponFixtures.ToughFoe(2, 1, 0) with { Abilities = [WeaponFixtures.Attack] };
        var s = GameState.Create(
            GridMap.Parse("......", "......", "......"),
            [
                WeaponFixtures.Hero(1, 0, 0, str: 2),
                f is null ? foe : f(foe),
                WeaponFixtures.ToughFoe(3, 2, 0) with { Abilities = [WeaponFixtures.Attack] },
            ],
            seed);
        s = WeaponFixtures.Arm(R, WeaponFixtures.Arm(R, WeaponFixtures.Arm(R, s, H, Longsword), F, Longsword), G, Longsword);
        return ItemFixtures.Seed(R, s, (armour, new ArmourSlot(F), 1)).State;
    }

    private static AttackPlan Plan(GameState s, RulesContext? rules = null, UnitId? user = null, UnitId? target = null)
    {
        var r = rules ?? R;
        return WeaponAttack.Plan(r, s, user ?? H, r.Ability(WeaponFixtures.Attack), AttackMode.Melee, target ?? F, role: AttackRole.Primary);
    }

    private static GameState Turn(GameState s, Func<CombatState, CombatState> edit) => s with { Combat = edit(s.Combat!) };

    public static TheoryData<string, RollMode, bool> WindowRows => new()
    {
        { "F holds the turn", RollMode.Normal, true },
        { "vacated past F", RollMode.Normal, true },
        { "round 2", RollMode.Normal, true },
        { "before round 1", RollMode.Disadvantage, false },
        // Lead's call 8: with no fight, the window is open.
        { "out of combat", RollMode.Disadvantage, false },
        { "plain hide", RollMode.Normal, true },
    };

    [Theory]
    [MemberData(nameof(WindowRows))]
    public void Forewarned_window_rows(string row, RollMode mode, bool noGear)
    {
        var s = row switch
        {
            // F in slot 0.
            "F holds the turn" => WeaponFixtures.InFight(Calm(), F, H),
            // F in slot 0; the turn has passed to slot 2 and was vacated.
            "vacated past F" => Turn(WeaponFixtures.InFight(Calm(), F, H, G), c => c with { Current = 2, TurnVacated = true }),
            // F in slot 1, in round 2.
            "round 2" => Turn(WeaponFixtures.InFight(Calm(), H, F), c => c with { Current = 0, Round = 2 }),
            // F in slot 1, the fight held before round 1.
            "before round 1" => Turn(WeaponFixtures.InFight(Calm(), H, F), c => c with { BeforeRound1 = true }),
            "out of combat" => Calm(),
            // F in plain hide in slot 1.
            _ => WeaponFixtures.InFight(Calm(Hide), H, F),
        };

        var plan = Plan(s);
        Assert.Equal((mode, noGear), (plan.Setup.Mode, plan.Gear is null));
        if (!noGear)
        {
            Assert.Equal(new GearMode(PropertyRules.ForewarnedId, null, RollMode.Normal), plan.Gear);
        }
    }

    public static TheoryData<string> SwitchOffRows => new() { "untrained", "minion" };

    // Lead's call 10: Forewarned is a property, not a verb signature, so it outlives the verb's switch-off. No Strained
    // row: hide has no Strength class.
    [Theory]
    [MemberData(nameof(SwitchOffRows))]
    public void Forewarned_survives_the_verb_switch_off(string row)
    {
        // F in slot 1.
        var (rules, s) = row == "untrained"
            ? (R.WithArmourTraining([new UnitArmourTraining(F, ArmourTraining.None, false)]), WeaponFixtures.InFight(Calm(), H, F))
            : (R, WeaponFixtures.InFight(Calm(f: u => u with { Rank = UnitRank.Minion }), H, F));

        Assert.False(Armour.VerbOn(rules, s, F, ArmourVerbIds.SureFooted));
        var plan = Plan(s, rules);
        Assert.Equal(RollMode.Disadvantage, plan.Setup.Mode);
        Assert.Equal(PropertyRules.ForewarnedId, plan.Gear?.Id);
    }

    [Fact]
    public void Hound_Collar_Mail_is_Forewarned()
    {
        // F in slot 1.
        var plan = Plan(WeaponFixtures.InFight(Calm(HoundCollarMail), H, F));
        Assert.Equal(RollMode.Disadvantage, plan.Setup.Mode);
        Assert.Equal(PropertyRules.ForewarnedId, plan.Gear?.Id);
    }

    // Review Focus 1: the opener is previewed with no fight and resolved after BeginCombat, at the same mode.
    [Fact]
    public void An_opener_against_a_Forewarned_target_previews_and_resolves_at_Disadvantage()
    {
        var s = Calm();
        Assert.Null(s.Combat);

        var preview = AbilityUse.Preview(R, s, H, WeaponFixtures.Attack, new UnitsTarget([F]), AttackMode.Melee);
        Assert.Equal(CommandError.None, preview.Error);
        Assert.Equal(RollMode.Disadvantage, Assert.Single(preview.Targets).Setup!.Value.Mode);

        var r = Engine.Apply(s, WeaponFixtures.Command(H, F, AttackMode.Melee), R);
        Assert.True(r.Ok, r.Error.ToString());
        Assert.Equal(RollMode.Disadvantage, Assert.Single(r.Events.OfType<AttackDeclared>()).RollMode);
    }

    // Lead's call 9: the opener is its striker's own turn, so it ends the striker's Forewarned, before and after the settle.
    [Fact]
    public void An_opener_is_no_longer_Forewarned()
    {
        // H a party hero in Tumbler's Leathers with a longsword at (0,0); F a tough foe at (1,0) with a longsword (it
        // survives the hit); G a second enemy in the Ironwood Vest at (2,1), adjacent to F but not to H.
        GameState Make(ulong seed)
        {
            var s = GameState.Create(
                GridMap.Parse("......", "......", "......"),
                [
                    WeaponFixtures.Hero(1, 0, 0, str: 2),
                    WeaponFixtures.ToughFoe(2, 1, 0) with { Abilities = [WeaponFixtures.Attack] },
                    WeaponFixtures.ToughFoe(3, 2, 1) with { Abilities = [WeaponFixtures.Attack] },
                ],
                seed);
            s = WeaponFixtures.Arm(R, WeaponFixtures.Arm(R, s, H, Longsword), F, Longsword);
            return ItemFixtures.Seed(R, s, (TumblersLeathers, new ArmourSlot(H), 1), (IronwoodVest, new ArmourSlot(G), 1)).State;
        }

        // Before round 1: the state the opener resolves on (ApplyOpener's calls; the scene has no combatStarted trigger).
        var calm = Make(7);
        var (_, s) = Resolution.Use(
            R, Turns.BeginCombat(R, calm).Next, H, R.Ability(WeaponFixtures.Attack), new UnitsTarget([F]), opener: true,
            mode: AttackMode.Melee);
        Assert.True(s.Combat!.BeforeRound1);
        Assert.NotNull(s.FindUnit(H)!.Opener);
        Assert.True(Turns.OwnTurn(s, H));
        Assert.False(Turns.FirstTurnPending(s, H));
        var against = Plan(s, user: F, target: H);
        Assert.Equal(RollMode.Normal, against.Setup.Mode);
        Assert.Null(against.Gear);

        // The control: G has not acted, so its window is open.
        Assert.True(Turns.FirstTurnPending(s, G));
        Assert.Equal(PropertyRules.ForewarnedId, Plan(s, user: F, target: G).Gear?.Id);

        // After the settle: a seed on which H is outside slot 0, so round 1 starts on another unit.
        ulong seed = 0;
        StepResult result = default!;
        for (ulong x = 1; x < 2000 && seed == 0; x++)
        {
            var r = Engine.Apply(Make(x), WeaponFixtures.Command(H, F, AttackMode.Melee), R);
            if (r.Ok && r.State.Combat is { } c && c.CurrentUnit != H)
            {
                (seed, result) = (x, r);
            }
        }

        Assert.NotEqual(0UL, seed);
        Assert.NotEqual(H, result.State.Combat!.CurrentUnit);
        Assert.False(result.State.Combat.BeforeRound1);
        Assert.False(Turns.OwnTurn(result.State, H));
        Assert.False(Turns.FirstTurnPending(result.State, H));
        Assert.Null(Plan(result.State, user: F, target: H).Gear);
    }

    // Lead's call 9: StartTurn makes F the holder before the lost-turn check, so a lost first turn closes the window.
    [Fact]
    public void A_lost_first_turn_closes_the_window()
    {
        // F in slot 1, stunned: it loses its first turn start.
        var s = WeaponFixtures.InFight(Calm(), H, F, G);
        s = Conditions.Insert(R, s, Catalogue.Stunned, F, new EffectSource(H), ConditionInsert.None).Next;

        // The positive control: before H ends its turn, G's attack on F is Forewarned's.
        Assert.Equal(PropertyRules.ForewarnedId, Plan(s, user: G, target: F).Gear?.Id);

        var r = Engine.Apply(s, new EndTurnCommand(H), R);
        Assert.True(r.Ok, r.Error.ToString());
        Assert.Contains(new TurnStartLost(F, 1), r.Events);
        Assert.False(Turns.FirstTurnPending(r.State, F));
        Assert.Null(Plan(r.State, user: G, target: F).Gear);
    }
}
