using Dungeon.Core.Combat;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary>
/// <see cref="Armour.SignatureOn"/> (M1-17f-1 Task 6; lead's call 16; AR 14.1: a verb signature is off whenever its verb
/// is off): true only when the worn armour's record holds the property, the property's table is <c>averb</c>, and the
/// property's verb is on (<see cref="Armour.VerbOn"/>). Repository content. The scene, as
/// <c>ArmourPropertyInertTests</c>' Low Stance pin: P1 (party) at (2,2), E3 (enemy) at (2,3) wearing the named armour, in a
/// fight, P1 first. The property id is the test literal <c>"prop.low_stance"</c>: the src scan
/// (<c>ArchitectureTests.Only_SignatureOn_reads_an_averb_signature</c>) does not see tests.
/// </summary>
public class SignatureOnTests
{
    private const string LowStance = "prop.low_stance";
    private const string BoarHideCoat = "item.armour.boar_hide_coat";
    private const string Hide = "item.armour.hide";
    private const string Jerkin = "item.armour.duskleather_jerkin";

    private static readonly RulesContext Rules = RulesContext.Create(Catalogue.Content);

    private static readonly UnitId E3 = new(3);

    private static GameState Scene(RulesContext rules, string armour, UnitRank rank = UnitRank.Standard)
    {
        var s = GameState.Create(
            GridMap.Parse(".......", ".......", ".......", ".......", "......."),
            [
                Fixtures.U(1, 2, 2),
                new Unit(E3, new GridPos(2, 3), Faction.Enemy, [], Fixtures.EnemyStats, 12) { Rank = rank },
            ],
            7,
            hero: new UnitId(1));
        s = ItemFixtures.Seed(rules, s, (armour, new ArmourSlot(E3), 1)).State;
        return AbilityFixtures.InCombat(s, 1, 3);
    }

    [Fact]
    public void SignatureOn_holds_for_a_worn_signature_whose_verb_is_on()
    {
        Assert.True(Armour.SignatureOn(Rules, Scene(Rules, BoarHideCoat), E3, LowStance));

        // The control: plain hide has the same verb on, but its record does not hold the property.
        var hide = Scene(Rules, Hide);
        Assert.True(Armour.VerbOn(Rules, hide, E3, ArmourVerbIds.SureFooted));
        Assert.False(Armour.SignatureOn(Rules, hide, E3, LowStance));
    }

    public static TheoryData<ArmourVerbOff> Offs => new() { ArmourVerbOff.Untrained, ArmourVerbOff.Minion };

    // No Strained row: hide's strength class is none (families.json:17), so no hide item Strains its wearer. The Strained
    // gate reaches SignatureOn through VerbOn, which ArmourVerbTests.Strained_turns_the_verb_off_reading_Strength_without_conditions pins.
    [Theory]
    [MemberData(nameof(Offs))]
    public void SignatureOn_is_off_when_the_verb_is_off(ArmourVerbOff off)
    {
        var (rules, s) = off switch
        {
            ArmourVerbOff.Untrained => (
                Rules.WithArmourTraining([new UnitArmourTraining(E3, ArmourTraining.Light, true)]), (GameState?)null),
            ArmourVerbOff.Minion => (Rules, Scene(Rules, BoarHideCoat, UnitRank.Minion)),
            _ => throw new ArgumentOutOfRangeException(nameof(off)),
        };
        var state = s ?? Scene(rules, BoarHideCoat);

        Assert.Equal(off, Armour.VerbStatus(rules, state, E3).Off);
        Assert.False(Armour.SignatureOn(rules, state, E3, LowStance));
    }

    [Fact]
    public void SignatureOn_is_false_for_a_non_averb_property()
    {
        // The jerkin's prop.shadowed is an armourMinor record with no verb: it must not reach VerbOn's null throw.
        var s = Scene(Rules, Jerkin);
        Assert.Contains("prop.shadowed", Rules.FindItem(Jerkin)!.Properties);
        Assert.False(Armour.SignatureOn(Rules, s, E3, "prop.shadowed"));
    }

    [Fact]
    public void SignatureOn_is_false_for_an_id_the_rules_lack_and_throws_for_a_missing_unit()
    {
        var s = Scene(Rules, BoarHideCoat);
        Assert.False(Armour.SignatureOn(Rules, s, E3, "prop.no_such"));
        Assert.Throws<ArgumentException>(() => Armour.SignatureOn(Rules, s, new UnitId(99), LowStance));
    }
}
