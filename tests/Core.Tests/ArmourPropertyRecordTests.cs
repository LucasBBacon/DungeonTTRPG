using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Content;
using Dungeon.Core.Damage;
using Dungeon.Core.Items;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary>
/// The 18 M1 armour and shield property records of AR 14.2-14.5 (M1-17d-1 Task 2): their tables, hooks, descriptors, SRD
/// flags and strings, Quickdraw made shield-eligible (AR-50), and Forewarned's fight-start window (owner answer Q-W).
/// </summary>
public class ArmourPropertyRecordTests
{
    private static readonly string[] Proofs = ["acid", "cold", "fire", "lightning", "necrotic", "radiant"];

    private static PropertyDefinition Property(string id) => ItemFixtures.Repository().Find<PropertyDefinition>(id)!;

    private static bool IsGear(PropertyTable t) =>
        t is PropertyTable.ArmourMinor or PropertyTable.ArmourMajor or PropertyTable.Averb or PropertyTable.ShieldMinor;

    [Theory]
    [InlineData("prop.adamant", PropertyTable.ArmourMinor, 1)]
    [InlineData("prop.double_ring", PropertyTable.Averb, 1)]
    [InlineData("prop.fitted", PropertyTable.ArmourMinor, 1)]
    [InlineData("prop.forewarned", PropertyTable.ArmourMinor, 1)]
    [InlineData("prop.ghost_step", PropertyTable.Averb, 1)]
    [InlineData("prop.hailguard", PropertyTable.ShieldMinor, 1)]
    [InlineData("prop.low_stance", PropertyTable.Averb, 1)]
    [InlineData("prop.muffled", PropertyTable.ArmourMajor, 2)]
    [InlineData("prop.proof_acid", PropertyTable.ArmourMajor, 2)]
    [InlineData("prop.proof_cold", PropertyTable.ArmourMajor, 2)]
    [InlineData("prop.proof_fire", PropertyTable.ArmourMajor, 2)]
    [InlineData("prop.proof_lightning", PropertyTable.ArmourMajor, 2)]
    [InlineData("prop.proof_necrotic", PropertyTable.ArmourMajor, 2)]
    [InlineData("prop.proof_radiant", PropertyTable.ArmourMajor, 2)]
    [InlineData("prop.raise", PropertyTable.ShieldMinor, 1)]
    [InlineData("prop.shadowed", PropertyTable.ArmourMinor, 1)]
    [InlineData("prop.spiked_boss", PropertyTable.ShieldMinor, 1)]
    [InlineData("prop.unbowed", PropertyTable.ArmourMinor, 1)]
    public void The_gear_records_by_table(string id, PropertyTable table, int value)
    {
        var p = Property(id);
        Assert.Equal((table, value, Wave.M1), (p.Table, p.Value, p.Wave));
    }

    [Fact]
    public void Each_gear_record_carries_its_hook()
    {
        var gear = ItemFixtures.Repository().All<PropertyDefinition>().Where(p => IsGear(p.Table)).ToArray();
        Assert.Equal(18, gear.Length);
        foreach (var p in gear)
        {
            string expected = p.Id.StartsWith("prop.proof_", StringComparison.Ordinal)
                ? "hook.prop.proof"
                : "hook.prop." + p.Id["prop.".Length..];
            Assert.Equal(expected, p.Hook);
        }

        Assert.All(
            PropertyHooks.Known,
            hook => Assert.Contains(gear, p => string.Equals(p.Hook, hook, StringComparison.Ordinal)));
    }

    [Fact]
    public void The_descriptors_match_AR_14()
    {
        Assert.Equal([ArmourCategory.Heavy], Property("prop.fitted").Eligible!.ArmourCategories.ToArray());
        Assert.Equal([ArmourCategory.Heavy], Property("prop.muffled").Eligible!.ArmourCategories.ToArray());
        Assert.Equal(["prop.fitted"], Property("prop.muffled").Eligible!.NotWith.ToArray());
        Assert.Equal([ArmourCategory.Light], Property("prop.shadowed").Eligible!.ArmourCategories.ToArray());

        var unbowed = Property("prop.unbowed");
        Assert.Equal(["family.hide"], unbowed.Eligible!.NotFamilies.ToArray());
        Assert.Equal(["prone"], unbowed.Negates.ToArray());
        Assert.Equal([EffectKind.PreventCondition], unbowed.EffectKinds.ToArray());

        var lowStance = Property("prop.low_stance");
        Assert.Equal(["prone", "shove"], lowStance.Negates.ToArray());
        Assert.Equal("averb.sure_footed", lowStance.Verb);
        Assert.Equal("averb.ringed", Property("prop.double_ring").Verb);
        Assert.Equal("averb.supple", Property("prop.ghost_step").Verb);

        var forewarned = Property("prop.forewarned");
        Assert.Equal(PropertyWindow.FightStart, forewarned.Window);
        Assert.Equal([EffectKind.IncomingDisadvantage], forewarned.EffectKinds.ToArray());

        Assert.Equal([ShieldKind.Shield], Property("prop.hailguard").Eligible!.ShieldKinds.ToArray());
        var spiked = Property("prop.spiked_boss");
        Assert.Equal([ShieldKind.Shield], spiked.Eligible!.ShieldKinds.ToArray());
        Assert.Equal(TypeChangeMode.Whole, spiked.TypeChange!.Mode);
        Assert.Equal([DamageType.Piercing], spiked.TypeChange.DamageTypes.ToArray());
        Assert.Equal([EffectKind.TypeChange], spiked.EffectKinds.ToArray());

        foreach (string element in Proofs)
        {
            var proof = Property("prop.proof_" + element);
            Assert.Equal(Enum.Parse<DamageType>(element, ignoreCase: true), proof.Resist!.DamageType);
            Assert.Equal([EffectKind.Resistance], proof.EffectKinds.ToArray());
            Assert.Equal([PropertyTest.Type], proof.Test.ToArray());
        }

        foreach (string id in new[] { "prop.adamant", "prop.hailguard", "prop.raise", "prop.unbowed" })
        {
            var p = Property(id);
            Assert.Equal(new PropertyPool(RefillTag.Rest, null), p.Pool);
            Assert.Equal((1, 1, 2), (p.Bands!.At(0).Uses, p.Bands.At(1).Uses, p.Bands.At(2).Uses));
        }

        Assert.Equal(new PropertyPool(RefillTag.Fight, 1), Property("prop.shadowed").Pool);
        // Re-pinned in M1-17f-1 Task 3: Raise is live; its record grants ability.item.raise and declares chargedAc.
        Assert.Equal(new PropertyGrant("ability.item.raise", false), Property("prop.raise").Grants);
        Assert.Equal([EffectKind.ChargedAc], Property("prop.raise").EffectKinds.ToArray());
        // Re-pinned in M1-17f-1 Task 4: Shadowed is live; its record grants ability.item.shadowed.
        Assert.Equal(new PropertyGrant("ability.item.shadowed", false), Property("prop.shadowed").Grants);
        Assert.Null(Property("prop.hailguard").Reaction);
        // M1-17f-2 Task 3 (lead's call 14): Hailguard carries an automatic gear policy, not a reaction descriptor.
        Assert.Equal(new VerbPolicy(ReactionMode.Always, VerbTargetFilter.NonMinion), Property("prop.hailguard").Policy);
        // Re-pinned in M1-17g-1 Task 4: Unbowed carries the same automatic gear policy (owner answers OQ2 (a), OQ3 (b)).
        Assert.Equal(new VerbPolicy(ReactionMode.Always, VerbTargetFilter.NonMinion), Property("prop.unbowed").Policy);
        // Re-pinned in M1-17g-2 Task 2: Adamant carries the same automatic gear policy (owner answers OQ2 (a), OQ3 (b) of M1-17g-1).
        Assert.Equal(new VerbPolicy(ReactionMode.Always, VerbTargetFilter.NonMinion), Property("prop.adamant").Policy);
        // Re-pinned in M1-17g-1 Task 3: Double Ring's fight pool (AR 14.4; lead's call 7).
        Assert.Equal(new PropertyPool(RefillTag.Fight, null), Property("prop.double_ring").Pool);
        var doubleRing = Property("prop.double_ring").Bands!;
        Assert.Equal((2, 2, 3), (doubleRing.At(0).Uses, doubleRing.At(1).Uses, doubleRing.At(2).Uses));

        // AR-50: Quickdraw is eligible on shields, and only that eligibility is set.
        var quickdraw = Property(PropertyRules.QuickdrawId).Eligible!;
        Assert.True(quickdraw.Shields);
        Assert.False(quickdraw.Melee);
        Assert.Null(quickdraw.NotVerb);
        Assert.Empty(quickdraw.FamilyTags);
        Assert.Empty(quickdraw.ArmourCategories);
        Assert.Empty(quickdraw.NotFamilies);
        Assert.Empty(quickdraw.ShieldKinds);
        Assert.Empty(quickdraw.NotWith);
    }

    // M1-17f-1 Task 3 (S12): chargedAc is appended last, after resistance.
    [Fact]
    public void ChargedAc_is_the_last_effect_kind()
    {
        Assert.Equal(EffectKind.Resistance + 1, EffectKind.ChargedAc);
        Assert.Equal(EffectKind.ChargedAc, Enum.GetValues<EffectKind>().Max());
    }

    [Fact]
    public void The_SRD_records_are_Fitted_and_Adamant()
    {
        var srd = ItemFixtures.Repository().All<PropertyDefinition>().Where(p => p.Srd).Select(p => p.Id).ToArray();
        Assert.Equal(["prop.adamant", "prop.fitted"], srd);
        Assert.Equal(srd, ItemFixtures.Repository().All<PropertyDefinition>().Where(p => p.Adapted).Select(p => p.Id).ToArray());
        Assert.Equal(srd, ItemFixtures.Repository().All<PropertyDefinition>().Where(p => p.SrdSource is not null).Select(p => p.Id).ToArray());

        foreach (var (id, item) in new[] { ("prop.adamant", "Adamantine Armor"), ("prop.fitted", "Mithral Armor") })
        {
            string source = Property(id).SrdSource!;
            Assert.StartsWith("SRD 5.2.1, ", source, StringComparison.Ordinal);
            Assert.Contains(item, source, StringComparison.Ordinal);
            Assert.Contains("(p. ", source, StringComparison.Ordinal);
            Assert.Contains("; adapted: ", source, StringComparison.Ordinal);
        }
    }

    [Theory]
    [InlineData("prop.adamant", "Adamant")]
    [InlineData("prop.double_ring", "Double Ring")]
    [InlineData("prop.fitted", "Fitted")]
    [InlineData("prop.forewarned", "Forewarned")]
    [InlineData("prop.ghost_step", "Ghost Step")]
    [InlineData("prop.hailguard", "Hailguard")]
    [InlineData("prop.low_stance", "Low Stance")]
    [InlineData("prop.muffled", "Muffled")]
    [InlineData("prop.proof_acid", "Acidproof")]
    [InlineData("prop.proof_cold", "Coldproof")]
    [InlineData("prop.proof_fire", "Fireproof")]
    [InlineData("prop.proof_lightning", "Lightningproof")]
    [InlineData("prop.proof_necrotic", "Necroticproof")]
    [InlineData("prop.proof_radiant", "Radiantproof")]
    [InlineData("prop.raise", "Raise")]
    [InlineData("prop.shadowed", "Shadowed")]
    [InlineData("prop.spiked_boss", "Spiked Boss")]
    [InlineData("prop.unbowed", "Unbowed")]
    public void The_names_and_texts(string id, string name)
    {
        var content = ItemFixtures.Repository();
        Assert.Equal(name, content.Find<StringEntry>(id + ".name")!.Text);
        Assert.Equal(StringField.Name, content.Find<StringEntry>(id + ".name")!.Field);
        Assert.Equal(StringField.Line, content.Find<StringEntry>(id + ".text")!.Field);
        if (id.StartsWith("prop.proof_", StringComparison.Ordinal))
        {
            Assert.Equal($"You resist {id["prop.proof_".Length..]} damage.", content.Find<StringEntry>(id + ".text")!.Text);
        }
    }

    [Fact]
    public void Fireproofs_text()
    {
        Assert.Equal("You resist fire damage.", ItemFixtures.Repository().Find<StringEntry>("prop.proof_fire.text")!.Text);
    }

    [Fact]
    public void Forewarned_is_not_always_on_by_its_window()
    {
        Assert.False(PropertyFacts.From(Property("prop.forewarned")).AlwaysOn);
        Assert.True(PropertyFacts.From(Property("prop.fitted")).AlwaysOn);
        Assert.True(PropertyFacts.From(Property("prop.muffled")).AlwaysOn);
        Assert.All(Proofs, e => Assert.True(PropertyFacts.From(Property("prop.proof_" + e)).AlwaysOn));
        Assert.All(
            new[] { "prop.unbowed", "prop.adamant", "prop.raise", "prop.hailguard" },
            id => Assert.False(PropertyFacts.From(Property(id)).AlwaysOn));
    }
}
