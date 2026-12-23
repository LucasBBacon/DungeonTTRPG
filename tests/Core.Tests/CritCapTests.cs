using Dungeon.Core.Combat;
using Dungeon.Core.Content;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Xunit;

namespace Dungeon.Core.Tests;

// The class shares its name with its namespace, so name it explicitly inside this namespace.
using Conditions = Dungeon.Core.Conditions.Conditions;

/// <summary>
/// The crit-cap pins (M1-17g-2 Task 4; owner answer OQ4 (a) of M1-17g-1; AR 16.2 <c>critDowngradeCapPerFight</c>, AR 8.1
/// rule 7). M1 builds no <c>critDowngradesThisFight</c> counter: the cap is held by the data. Both facts are
/// <b>pin: passes once it compiles</b>, each with an in-fact positive control that fails the pin's own check.
/// Since armour may change after a rest (M1-18c) the argument has a second premise: a unit meets a whole fight in one
/// armour, because no rest runs and no armour changes in a fight
/// (<see cref="ArmourChangeStateTests.No_command_brings_in_a_second_armours_charges_during_a_fight"/>).
/// </summary>
public sealed class CritCapTests
{
    // The sum of the largest uses of every crit-downgrade pool: an upper bound on the downgrades one unit can make in a
    // fight, because each downgrade spends one charge (AdamantTests) and no pool refills inside a fight. It reads the
    // loaded content, since RulesContext exposes no property list.
    private static long LargestUsesSum(ContentSet content)
    {
        long sum = 0;
        foreach (var id in Armour.CritDowngraders)
        {
            var record = Assert.Single(content.All<PropertyDefinition>(), p => string.Equals(p.Id, id, StringComparison.Ordinal));
            Assert.Equal(PropertyTable.ArmourMinor, record.Table);
            var pool = Assert.IsType<PropertyPool>(record.Pool);
            // A tripwire: the loader refuses `turn` today (ReadPool); a per-turn source would break the per-fight sum.
            Assert.NotEqual(RefillTag.Turn, pool.Refill);
            long uses = pool.Uses
                ?? Math.Max(record.Bands!.B1.Uses ?? 0, Math.Max(record.Bands.B2.Uses ?? 0, record.Bands.B3.Uses ?? 0));
            sum = checked(sum + uses);
        }

        return sum;
    }

    [Fact]
    public void Crit_downgrade_uses_never_exceed_the_cap()
    {
        var rules = ItemFixtures.Rules();
        int cap = rules.Armour.CritDowngradeCapPerFight;
        Assert.Equal(ArmourTuning.Default.CritDowngradeCapPerFight, cap);
        Assert.Equal(2, cap);

        Assert.True(LargestUsesSum(ItemFixtures.Repository()) <= cap,
            "A unit could make more gear crit downgrades in a fight than critDowngradeCapPerFight: build "
            + "critDowngradesThisFight (M2-03, owner answer OQ4 (a) of M1-17g-1).");

        // Positive control: Adamant's b3 uses 2 -> 3 breaks the pin.
        const string anchor =
            "\"b3\": {\"uses\": 2}}, \"policy\": {\"kind\": \"always\", \"filter\": \"nonMinion\"}, \"hook\": \"hook.prop.adamant\"";
        var badContent = ItemFixtures.RepositoryWith((PropertiesKind.File, t =>
        {
            Assert.Contains(anchor, t, StringComparison.Ordinal);
            return t.Replace(anchor, anchor.Replace("\"uses\": 2", "\"uses\": 3", StringComparison.Ordinal), StringComparison.Ordinal);
        }));
        var bad = RulesContext.Create(badContent);
        Assert.NotNull(bad);
        Assert.True(LargestUsesSum(badContent) > bad!.Armour.CritDowngradeCapPerFight);
    }

    [Fact]
    public void Adamant_is_the_only_crit_downgrade_source_in_M1()
    {
        var rules = ItemFixtures.Rules();
        Assert.Equal([PropertyRules.AdamantId], [.. Armour.CritDowngraders]);

        // Proof (step 3's second source) is M2-03; a record or verb for it landing here breaks the per-fight sum.
        Assert.NotNull(rules.FindArmourVerb(ArmourVerbIds.Ringed)); // control: the lookup finds a real armour verb
        Assert.Null(rules.FindArmourVerb("averb.proof")); // M2-03

        var repo = ItemFixtures.Repository();
        Assert.Contains(repo.All<PropertyDefinition>(), p => string.Equals(p.Verb, ArmourVerbIds.Ringed, StringComparison.Ordinal)); // control: Double Ring
        Assert.DoesNotContain(repo.All<PropertyDefinition>(), p => string.Equals(p.Verb, "averb.proof", StringComparison.Ordinal)); // M2-03

        // Fortified (step 3's third source) is "beneficial · Later" (CO:2805).
        Assert.NotNull(rules.FindCondition(Conditions.ProneId)); // control: the lookup finds a real condition
        Assert.Null(rules.FindCondition("cond.fortified")); // Later (CO:2805)
    }
}
