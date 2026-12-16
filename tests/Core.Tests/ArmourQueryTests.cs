using System.Collections.Immutable;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;

namespace Dungeon.Core.Tests;

// The class shares its name with its namespace, so name it explicitly inside this namespace.
using Effects = Dungeon.Core.Effects.Effects;

/// <summary>
/// The AC query's base (M1-17b Task 3; AR 6.1, 6.2, 10.1; lead's calls 1, 2, 4, 6, 7): <c>armourClass</c> is the visible
/// AC, worn armour's value by the wearer's band plus its Dexterity term plus the active set's trained shield, with traits
/// and conditions folding on top. Values come from the content's <c>items/armour.json</c> (<see cref="ArmourTuning"/>).
/// </summary>
public class ArmourQueryTests
{
    private static readonly UnitId H = Fixtures.Hero;

    private const string Leather = "item.armour.leather";
    private const string Hide = "item.armour.hide";
    private const string ChainShirt = "item.armour.chain_shirt";
    private const string ChainMail = ItemFixtures.ChainMail;
    private const string Shield = ItemFixtures.Shield;

    private const string DexUpId = "test.dex_up";
    private const string PlatedId = "test.plated";

    // A condition-kind +2 on Dexterity, folded before the medium cap (lead's call 4).
    private static readonly string DexUp =
        ContestKit.Def(DexUpId, "condition", ContestKit.Add(StatIds.Number(Ability.Dexterity), 2));

    // Plated's stand-in (lead's call 18): a trait-kind +2 on armourClass, which stacks with the base.
    private static readonly string Plated = ContestKit.Def(PlatedId, "trait", ContestKit.Add(Armour.NumberId, 2));

    private static readonly RulesContext Rules = ItemFixtures.Rules(DexUp, Plated);

    // The hero alone, at level, with Dex, holding items (each count 1), out of combat.
    private static GameState State(int level, int dex, params (string Record, ItemLocation At)[] items)
    {
        var stats = Fixtures.Stats with { Level = level, Abilities = Fixtures.Stats.Abilities.With(Ability.Dexterity, dex) };
        var s = GameState.Create(
            GridMap.Parse("....."),
            [new Unit(H, new GridPos(0, 0), Faction.Party, [], stats, Fixtures.FullHp)],
            7,
            hero: H);
        return ItemFixtures.Seed(Rules, s, [.. items.Select(i => (i.Record, i.At, 1))]).State;
    }

    private static (string, ItemLocation) Worn(string record) => (record, new ArmourSlot(H));

    private static (string, ItemLocation) Held(string record, WeaponSetId set, Hand hand = Hand.Off) =>
        (record, new WeaponSetSlot(H, set, hand));

    private static long Ac(RulesContext rules, GameState s) => Armour.VisibleAC(rules, s, H);

    public static TheoryData<string?, int, int> Bands()
    {
        var rows = new TheoryData<string?, int, int>();
        int[] levels = [0, 4, 5, 8, 9, 12];
        int[] medium = [13, 13, 14, 14, 15, 15];
        int[] heavy = [16, 16, 17, 17, 18, 18];
        for (int i = 0; i < levels.Length; i++)
        {
            // pin: passes at HEAD (10 + Dex); positive control: the armoured rows below.
            rows.Add(null, levels[i], 10);
            rows.Add(Leather, levels[i], 12);
            rows.Add(Hide, levels[i], medium[i]);
            rows.Add(ChainShirt, levels[i], medium[i]);
            rows.Add(ChainMail, levels[i], heavy[i]);
        }

        return rows;
    }

    [Theory]
    [MemberData(nameof(Bands))]
    public void Every_category_at_every_band(string? record, int level, int expected)
    {
        var s = record is null ? State(level, 0) : State(level, 0, Worn(record));
        Assert.Equal(expected, Ac(Rules, s));
    }

    [Theory]
    [InlineData(null, 3, 13)] // pin: passes at HEAD (10 + Dex); positive control: the leather row.
    [InlineData(Leather, 3, 15)]
    [InlineData(Hide, 3, 15)]
    [InlineData(Hide, -1, 12)]
    [InlineData(ChainMail, -1, 16)]
    [InlineData(ChainMail, 3, 16)]
    public void The_Dexterity_modes(string? record, int dex, long expected)
    {
        var s = record is null ? State(1, dex) : State(1, dex, Worn(record));
        Assert.Equal(expected, Ac(Rules, s));
    }

    [Theory]
    [InlineData(Hide, 15)]
    [InlineData(Leather, 16)]
    public void The_cap_reads_folded_Dexterity(string record, long expected)
    {
        var s = Effects.Apply(State(1, 2, Worn(record)), DexUpId, H, new EffectSource(H));
        Assert.Equal(4, Effects.Number(Rules, s, H, StatIds.Number(Ability.Dexterity)));
        Assert.Equal(expected, Ac(Rules, s));
    }

    [Fact]
    public void The_shield_counts_in_the_active_set_only()
    {
        Assert.Equal(12, Ac(Rules, State(1, 0, Held(Shield, WeaponSetId.A))));

        // pin: passes at HEAD (10 + Dex); positive control: set A above.
        Assert.Equal(10, Ac(Rules, State(1, 0, Held(Shield, WeaponSetId.B))));
    }

    [Fact]
    public void The_set_swap_moves_the_shield_part_both_ways()
    {
        var s = State(1, 0, Held(Shield, WeaponSetId.B));
        Assert.Equal(10, Ac(Rules, s));
        Assert.Equal(0, Armour.ShieldPart(Rules, s, H));

        var swapped = Engine.Apply(s, new SwapWeaponSetsCommand(H), Rules);
        Assert.Equal(CommandError.None, swapped.Error);
        Assert.Equal(12, Ac(Rules, swapped.State));
        Assert.Equal(2, Armour.ShieldPart(Rules, swapped.State, H));

        var back = Engine.Apply(swapped.State, new SwapWeaponSetsCommand(H), Rules);
        Assert.Equal(CommandError.None, back.Error);
        Assert.Equal(10, Ac(Rules, back.State));
        Assert.Equal(0, Armour.ShieldPart(Rules, back.State, H));
    }

    // pin: passes at HEAD (10 + Dex, and the off hand already blocks the versatile die); positive control:
    // Mail_and_a_shield_on_the_fixture_hero_is_eighteen and The_shield_counts_in_the_active_set_only's set A.
    [Fact]
    public void An_untrained_shield_gives_no_AC_but_still_blocks_the_versatile_die()
    {
        var foe = new UnitId(2);
        var rules = WeaponFixtures.Rules().WithArmourTraining([new UnitArmourTraining(H, ArmourTraining.Heavy, false)]);
        var s = GameState.Create(
            GridMap.Parse("....."), [WeaponFixtures.Hero(1, 0, 0), WeaponFixtures.Foe(2, 1, 0)], 7);
        s = WeaponFixtures.Arm(rules, s, H, "item.weapon.longsword", Shield);
        s = WeaponFixtures.InFight(s, H, foe);

        Assert.Equal(10, Armour.VisibleAC(rules, s, H));
        Assert.Equal(0, Armour.ShieldPart(rules, s, H));

        // As WeaponAttackTests.Versatile_follows_the_off_hand: the shield keeps the longsword on its one-handed d8.
        var plan = WeaponAttack.Plan(rules, s, H, rules.Ability(WeaponFixtures.Attack), AttackMode.Melee, foe);
        Assert.Equal([new DamagePart(DamageType.Slashing, 1, 8, 0)], plan.Parts.ToArray());
    }

    [Fact]
    public void Untrained_worn_armour_keeps_its_value()
    {
        var rules = Rules.WithArmourTraining([new UnitArmourTraining(H, ArmourTraining.None, true)]);
        Assert.Equal(16, Ac(rules, State(1, 0, Worn(ChainMail))));
    }

    [Fact]
    public void A_trait_kind_armourClass_add_stacks()
    {
        var s = Effects.Apply(State(1, 0, Worn(ChainMail)), PlatedId, H, new EffectSource(H));
        Assert.Equal(18, Ac(Rules, s));
    }

    [Fact]
    public void Mail_and_a_shield_on_the_fixture_hero_is_eighteen()
    {
        var s = State(1, 2, Worn(ChainMail), Held(Shield, WeaponSetId.A));
        Assert.Equal(18, Ac(Rules, s));
        Assert.Equal(2, Armour.ShieldPart(Rules, s, H));
    }

    // pin: passes at HEAD (10 + Dex); positive control: Mail_and_a_shield_on_the_fixture_hero_is_eighteen.
    [Fact]
    public void Empty_rules_read_ten_plus_Dexterity()
    {
        var s = Fixtures.RingState();
        Assert.Equal(10, Armour.VisibleAC(RulesContext.Empty, s, H));
        Assert.Equal(0, Armour.ShieldPart(RulesContext.Empty, s, H));
    }

    [Fact]
    public void An_unknown_worn_record_throws_naming_the_item()
    {
        var s = State(1, 0, Worn(ChainMail));
        var ex = Assert.Throws<InvalidOperationException>(() => Armour.VisibleAC(RulesContext.Empty, s, H));
        Assert.Contains(ChainMail, ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_non_armour_record_in_the_armour_slot_throws()
    {
        var s = State(1, 0, Worn(ItemFixtures.Longsword));
        var ex = Assert.Throws<InvalidOperationException>(() => Ac(Rules, s));
        Assert.Contains(ItemFixtures.Longsword, ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ShieldPart_throws_for_a_unit_not_in_the_state()
    {
        Assert.Throws<ArgumentException>(() => Armour.ShieldPart(Rules, State(1, 0), new UnitId(9)));
    }

    [Theory]
    [InlineData(DexMode.Full, 3, 3)]
    [InlineData(DexMode.Full, -1, -1)]
    [InlineData(DexMode.Capped, 3, 2)]
    [InlineData(DexMode.Capped, -1, -1)]
    [InlineData(DexMode.None, 3, 0)]
    [InlineData(DexMode.None, -1, 0)]
    public void DexTerm_reads_the_mode(DexMode mode, long dex, long expected) =>
        Assert.Equal(expected, Armour.DexTerm(mode, 2, dex));

    [Fact]
    public void DexTerm_throws_for_an_unknown_mode() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => Armour.DexTerm((DexMode)99, 2, 0));
}
