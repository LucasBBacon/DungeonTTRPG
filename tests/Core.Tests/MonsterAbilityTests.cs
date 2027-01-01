using Dungeon.Core.AbilityModel;
using Dungeon.Core.Content;
using Dungeon.Core.Stats;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary>M1-22a Task 2: the attack records of the Kennel Wood's four monsters (ENM 5.3, 5.4; W 17.10, 20.1), and their names.</summary>
public class MonsterAbilityTests
{
    private static readonly string[] Ids =
        ["atk.huntsman_maul", "atk.poacher_knife", "atk.poacher_sling", "natural.bite", "natural.claw"];

    public static TheoryData<string> AllIds => [.. Ids];

    private static AbilityDefinition Ability(string id)
    {
        var ability = ItemFixtures.Repository().Find<AbilityDefinition>(id);
        Assert.True(ability is not null, $"there is no ability \"{id}\"");
        return ability;
    }

    // The weapon or the natural block gives the die, the type and the reach, and the monster's row the flat (ENM 5.3), so a record
    // has no damage part, no range and no number of its own.
    [Theory]
    [MemberData(nameof(AllIds))]
    public void Each_record_is_an_at_will_weapon_attack_of_one_attack(string id)
    {
        var a = Ability(id);
        Assert.Equal((AbilityKind.AtWill, new AbilityCost(CostKind.Attack), true, true), (a.Kind, a.Cost, a.WeaponAttack, a.CombatOnly));
        Assert.Equal(new TargetSpec(TargetShape.Single, 0, 1, 0, false), a.Target);
        Assert.Equal((null, null, null), (a.Pool, a.Resolve, a.Reaction));
        Assert.Empty(a.Damage);
        Assert.Empty(a.ForcedMovement);
    }

    // ENM 5.3: each monster at-will declares its attack ability. The knife rolls Strength: the Poacher's weak melee, and no Exploit.
    [Theory]
    [InlineData("atk.huntsman_maul", Stats.Ability.Strength)]
    [InlineData("atk.poacher_knife", Stats.Ability.Strength)]
    [InlineData("atk.poacher_sling", Stats.Ability.Dexterity)]
    [InlineData("natural.bite", Stats.Ability.Strength)]
    [InlineData("natural.claw", Stats.Ability.Strength)]
    public void Each_record_declares_the_ability_it_rolls(string id, Ability rolls) => Assert.Equal(rolls, Ability(id).DeclaredAbility);

    /// <summary>W 17.10: the claw applies Bleeding on a hit, value 1 and for the condition's own time; no other record applies anything.</summary>
    [Fact]
    public void Only_the_claw_applies_a_condition()
    {
        Assert.Equal<AbilityEffect>([new AbilityEffect("cond.bleeding", 1, null, 0)], Ability("natural.claw").Effects);
        Assert.All(Ids.Where(id => id != "natural.claw"), id => Assert.Empty(Ability(id).Effects));
    }

    [Theory]
    [InlineData("atk.huntsman_maul", "Hunting Maul")]
    [InlineData("atk.poacher_knife", "Hunting Knife")]
    [InlineData("atk.poacher_sling", "Hunting Sling")]
    [InlineData("natural.bite", "Bite")]
    [InlineData("natural.claw", "Claw")]
    public void Each_record_has_its_name(string id, string name)
    {
        var set = ItemFixtures.Repository();
        var entry = set.Find<StringEntry>($"ability.{id}.name");
        Assert.Equal((name, StringField.Name), (entry?.Text, entry?.Field));

        // No check reads an ability's name, so this holds each to the list: a name that it retires or renames fails here.
        var listed = set.All<NameListRecord>()
            .Where(r => r.Name == name || r.Name.StartsWith(name + " (", StringComparison.Ordinal))
            .ToList();
        Assert.NotEmpty(listed);
        Assert.All(listed, r => Assert.Equal("final", r.OutcomeKind));
    }
}
