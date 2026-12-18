using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Xunit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// M1-16c-2 Task 4 (W 7.1 :671-677; 16a ruling 7; lead's call 6): the verb opt-out input,
/// <see cref="UseAbilityCommand.DeclineVerb"/>. It is refused (<see cref="CommandError.InvalidOption"/>) on an ability that
/// is not a weapon attack and on a weapon attack with no optional verb (unarmed and improvised included), after
/// <see cref="CommandError.NoWeapon"/>; accepted on a weapon whose verb is optional, where the plan drops the verb; and a
/// no-op when the optional verb is off for this attack. The behaviour of a declined Topple, Push and Cleave is pinned by
/// Tasks 6, 7 and 10. The hero (1) at (0,1) faces a tough foe (2) at (1,1), or at (3,1) for a throw; in a fight on the
/// hero's turn.
/// </summary>
public class OptOutTests
{
    private static readonly UnitId H = new(1);
    private static readonly UnitId F = new(2);

    private const string Warhammer = "item.weapon.warhammer";
    private const string Mace = "item.weapon.mace";
    private const string Greataxe = "item.weapon.greataxe";
    private const string Handaxe = "item.weapon.handaxe";
    private const string Longsword = "item.weapon.longsword";

    private static readonly RulesContext R = Rules();

    // The shield family overlaid to a heavy Strength class (AR 7.1), keeping the effect records and the OA ability.
    private static readonly RulesContext HeavyShieldR = RulesWith(
        [AbilityFixtures.Opportunity()],
        ItemFixtures.RepositoryWith(ArmourFixtures.HeavyShieldEdit, EffectsEdit([])));

    private static readonly GridMap Open = GridMap.Parse(
        "......",
        "......",
        "......");

    // The hero armed with `weapon` (none when null), the foe `distance` squares east; in a fight unless `calm`.
    // M1-17d-2 Task 3: `off` is the off-hand item (a shield for a bash); `str` the hero's Strength.
    private static GameState Scene(
        RulesContext rules, string? weapon, int distance = 1, bool calm = false, ulong seed = 7, string? off = null, int str = 2)
    {
        var s = GameState.Create(Open, [Hero(1, 0, 1, str: str), ToughFoe(2, distance, 1)], seed);
        s = Arm(rules, s, H, weapon, off);
        return calm ? s : InFight(s, H, F);
    }

    private static UseAbilityCommand Declined(AttackMode? mode = null) => Command(H, F, mode) with { DeclineVerb = true };

    private static AbilityDefinition AttackDef => R.Ability(Attack);

    // An event as text, a damage roll's parts written out (the record compares its arrays by reference).
    private static string Describe(GameEvent e) => e is DamageRolled d
        ? $"DamageRolled {d.Target} {d.Roll.Crit} " + string.Join("; ", d.Roll.Parts.Select(p => $"{p.Part} [{string.Join(",", p.Faces)}] {p.Raw}"))
        : e.ToString();

    [Fact]
    public void Declining_on_a_non_weapon_ability_is_refused()
    {
        var s = Scene(R, Warhammer);
        var shove = new UseAbilityCommand(H, "act.shove", new UnitsTarget([F]));
        Assert.True(Engine.Apply(s, shove, R).Ok);

        AssertRefused(R, s, shove with { DeclineVerb = true }, CommandError.InvalidOption);
    }

    public static TheoryData<string, AttackMode> NoOptionalVerb => new()
    {
        { Warhammer, AttackMode.Unarmed },
        { Mace, AttackMode.Improvised },
        { "item.weapon.spear", AttackMode.Melee },
        { "item.weapon.greatsword", AttackMode.Melee },
        { "item.weapon.dagger", AttackMode.Melee },
        { "item.weapon.longbow", AttackMode.Melee },
        { "item.weapon.rapier", AttackMode.Melee },
    };

    [Theory]
    [MemberData(nameof(NoOptionalVerb))]
    public void Declining_without_an_optional_verb_is_refused(string weapon, AttackMode mode)
    {
        var s = Scene(R, weapon);
        Assert.True(Use(R, s, H, F, mode).Ok);
        Assert.False(WeaponAttack.Declinable(R, s, H, AttackDef, mode));

        AssertRefused(R, s, Declined(mode), CommandError.InvalidOption);
        Assert.Equal(CommandError.InvalidOption, AbilityUse.Preview(R, s, H, Attack, new UnitsTarget([F]), mode, declineVerb: true).Error);
    }

    [Theory]
    [InlineData(Warhammer, "verb.push")]
    [InlineData(Mace, "verb.topple")]
    [InlineData(Greataxe, "verb.cleave")]
    public void Declining_an_optional_verb_is_accepted(string weapon, string verb)
    {
        var s = Scene(R, weapon);
        Assert.True(WeaponAttack.Declinable(R, s, H, AttackDef, AttackMode.Melee));
        Assert.Equal(verb, WeaponAttack.Plan(R, s, H, AttackDef, AttackMode.Melee, F).Verb?.Id);
        Assert.Null(WeaponAttack.Plan(R, s, H, AttackDef, AttackMode.Melee, F, declineVerb: true).Verb);

        Assert.Equal(CommandError.None, AbilityUse.CheckTarget(R, s, H, Attack, new UnitsTarget([F]), null, declineVerb: true));
        Assert.True(Engine.Apply(s, Declined(), R).Ok);

        var declined = Assert.Single(AbilityUse.Preview(R, s, H, Attack, new UnitsTarget([F]), null, declineVerb: true).Targets).Attack!;
        Assert.Null(declined.Verb);
        Assert.True(declined.Declinable);

        // Declinable does not depend on the input.
        var plain = Assert.Single(AbilityUse.Preview(R, s, H, Attack, new UnitsTarget([F]), null).Targets).Attack!;
        Assert.Equal(verb, plain.Verb);
        Assert.True(plain.Declinable);
    }

    [Fact]
    public void Declining_the_bash_push_is_accepted()
    {
        // M1-17d-2 Task 3 (lead's call 8; pin: passes at HEAD, control Declining_an_optional_verb_is_accepted).
        var s = Scene(R, null, off: ItemFixtures.Shield);
        Assert.True(WeaponAttack.Declinable(R, s, H, AttackDef, AttackMode.Bash));
        Assert.Equal(VerbIds.Push, WeaponAttack.Plan(R, s, H, AttackDef, AttackMode.Bash, F).Verb?.Id);
        Assert.Null(WeaponAttack.Plan(R, s, H, AttackDef, AttackMode.Bash, F, declineVerb: true).Verb);

        Assert.Equal(
            CommandError.None,
            AbilityUse.CheckTarget(R, s, H, Attack, new UnitsTarget([F]), AttackMode.Bash, declineVerb: true));
        Assert.True(Engine.Apply(s, Declined(AttackMode.Bash), R).Ok);

        var declined = Assert.Single(
            AbilityUse.Preview(R, s, H, Attack, new UnitsTarget([F]), AttackMode.Bash, declineVerb: true).Targets).Attack!;
        Assert.Null(declined.Verb);
        Assert.True(declined.Declinable);
    }

    [Fact]
    public void A_longsword_and_Wicket_bash_may_decline()
    {
        // The longsword's Parry is not optional, so only the bash's own verb makes the opt-out legal.
        const string Wicket = "item.shield.wicket_shield";
        var s = Scene(R, Longsword, off: Wicket);
        Assert.False(WeaponAttack.Declinable(R, s, H, AttackDef, AttackMode.Melee));
        Assert.True(WeaponAttack.Declinable(R, s, H, AttackDef, AttackMode.Bash));

        GameState Make(ulong seed) => Scene(R, Longsword, seed: seed, off: Wicket);
        var seeded = Make(SeedWhere(Make, x => Engine.Apply(x, Command(H, F, AttackMode.Bash), R), PlainHit));

        // The positive control: the undeclined bash pushes the foe two squares.
        var plain = Engine.Apply(seeded, Command(H, F, AttackMode.Bash), R);
        var pushed = Assert.Single(plain.Events.OfType<ForcedMoved>());
        Assert.Equal(2, pushed.Squares);

        var declined = Engine.Apply(seeded, Declined(AttackMode.Bash), R);
        Assert.True(declined.Ok, declined.Error.ToString());
        Assert.DoesNotContain(declined.Events, e => e is ForcedMoved);
        Assert.DoesNotContain(declined.Events, e => e is VerbFired { Verb: VerbIds.Push });
    }

    public static TheoryData<string> OffOptional => new() { "untrained warhammer", "thrown handaxe", "untrained bash", "strained bash" };

    [Theory]
    [MemberData(nameof(OffOptional))]
    public void Declining_an_off_optional_verb_changes_nothing(string row)
    {
        var (rules, s, mode) = row switch
        {
            "untrained warhammer" => (R.WithUntrainedUnits([H]), Scene(R, Warhammer), (AttackMode?)null),
            "untrained bash" => (
                R.WithArmourTraining([new UnitArmourTraining(H, ArmourTraining.Heavy, false)]),
                Scene(R, null, off: ItemFixtures.Shield), AttackMode.Bash),
            "strained bash" => (HeavyShieldR, Scene(HeavyShieldR, null, off: ItemFixtures.Shield, str: 0), AttackMode.Bash),
            _ => (R, Scene(R, Handaxe, distance: 3), AttackMode.Throw),
        };
        var ability = rules.Ability(Attack);
        Assert.True(WeaponAttack.Declinable(rules, s, H, ability, mode ?? AttackMode.Melee));
        Assert.Null(WeaponAttack.Plan(rules, s, H, ability, mode ?? AttackMode.Melee, F).Verb);

        var plain = Engine.Apply(s, Command(H, F, mode), rules);
        var declined = Engine.Apply(s, Declined(mode), rules);

        Assert.True(plain.Ok, plain.Error.ToString());
        Assert.True(declined.Ok, declined.Error.ToString());
        Assert.Equal(plain.Events.Select(Describe), declined.Events.Select(Describe));
        Assert.Equal(StateDigest.Of(plain.State), StateDigest.Of(declined.State));
    }

    [Fact]
    public void NoWeapon_comes_before_the_opt_out_refusal()
    {
        var s = Scene(R, weapon: null);
        AssertRefused(R, s, Command(H, F, AttackMode.Melee), CommandError.NoWeapon);

        AssertRefused(R, s, Declined(AttackMode.Melee), CommandError.NoWeapon);
        AssertRefused(R, s, Declined(AttackMode.Bash), CommandError.NoWeapon);
    }

    [Fact]
    public void An_opener_may_decline()
    {
        var s = Scene(R, Warhammer, calm: true);
        Assert.Null(s.Combat);

        var r = Engine.Apply(s, Declined(), R);

        Assert.True(r.Ok, r.Error.ToString());
        Assert.NotNull(r.State.Combat);
        Assert.Contains(r.Events, e => e is AttackDeclared);
    }

    public static TheoryData<string> ShippedWeapons()
    {
        var data = new TheoryData<string>();
        foreach (var item in ItemFixtures.Repository([.. EffectRecords()]).All<ItemDefinition>()
                     .Where(i => i.Weapon is not null && i.Id.StartsWith("item.weapon.", StringComparison.Ordinal)))
        {
            data.Add(item.Id);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(ShippedWeapons))]
    public void Declinable_matches_the_command_boundary(string weapon)
    {
        int checkedRows = 0;
        foreach (var mode in new[] { AttackMode.Melee, AttackMode.Throw, AttackMode.Improvised, AttackMode.Unarmed })
        {
            // Adjacent for melee, improvised and unarmed (and a launcher's shot, in its range); in thrown range for a throw.
            var s = Scene(R, weapon, distance: mode == AttackMode.Throw ? 3 : 1);
            var target = new UnitsTarget([F]);
            if (AbilityUse.CheckTarget(R, s, H, Attack, target, mode) != CommandError.None)
            {
                // Refused before the opt-out is read; the order is pinned by NoWeapon_comes_before_the_opt_out_refusal.
                continue;
            }

            checkedRows++;
            var declined = AbilityUse.CheckTarget(R, s, H, Attack, target, mode, declineVerb: true);
            bool declinable = WeaponAttack.Declinable(R, s, H, AttackDef, mode);
            Assert.Equal(declinable, declined == CommandError.None);
            Assert.Equal(declinable ? CommandError.None : CommandError.InvalidOption, declined);
            Assert.Equal(declinable, Assert.Single(AbilityUse.Preview(R, s, H, Attack, target, mode).Targets).Attack!.Declinable);
        }

        Assert.True(checkedRows > 0, $"No row of {weapon} was checked.");
    }

    public static TheoryData<string> ShippedShields()
    {
        var data = new TheoryData<string>();
        foreach (var item in ItemFixtures.Repository([.. EffectRecords()]).All<ItemDefinition>()
                     .Where(i => i.Shield?.Bash is not null && i.Id.StartsWith("item.shield.", StringComparison.Ordinal)))
        {
            data.Add(item.Id);
        }

        return data;
    }

    [Fact]
    public void Four_shipped_shields_bash()
    {
        Assert.Equal(4, ShippedShields().Count);
    }

    [Theory]
    [MemberData(nameof(ShippedShields))]
    public void Declinable_matches_the_command_boundary_for_a_bash(string shield)
    {
        // M1-17d-2 Task 3 (lead's call 8): the bash's own verb is read, the shield held in the off hand.
        var s = Scene(R, null, off: shield);
        var target = new UnitsTarget([F]);
        Assert.Equal(CommandError.None, AbilityUse.CheckTarget(R, s, H, Attack, target, AttackMode.Bash));
        Assert.True(WeaponAttack.Declinable(R, s, H, AttackDef, AttackMode.Bash));
        Assert.Equal(CommandError.None, AbilityUse.CheckTarget(R, s, H, Attack, target, AttackMode.Bash, declineVerb: true));
        Assert.True(Assert.Single(AbilityUse.Preview(R, s, H, Attack, target, AttackMode.Bash).Targets).Attack!.Declinable);
    }
}
