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

    private static readonly RulesContext R = Rules();

    private static readonly GridMap Open = GridMap.Parse(
        "......",
        "......",
        "......");

    // The hero armed with `weapon` (none when null), the foe `distance` squares east; in a fight unless `calm`.
    private static GameState Scene(RulesContext rules, string? weapon, int distance = 1, bool calm = false, ulong seed = 7)
    {
        var s = GameState.Create(Open, [Hero(1, 0, 1, str: 2), ToughFoe(2, distance, 1)], seed);
        s = Arm(rules, s, H, weapon);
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

    public static TheoryData<string> OffOptional => new() { "untrained warhammer", "thrown handaxe" };

    [Theory]
    [MemberData(nameof(OffOptional))]
    public void Declining_an_off_optional_verb_changes_nothing(string row)
    {
        var (rules, s, mode) = row switch
        {
            "untrained warhammer" => (R.WithUntrainedUnits([H]), Scene(R, Warhammer), (AttackMode?)null),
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
}
