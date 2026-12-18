using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary>
/// M1-17g-1: Ringed (<c>averb.ringed</c>, chain shirt and chain mail), the first Bleeding each fight that would land on the
/// wearer is stopped at the CO 9.2 gear step. Task 1 lands <see cref="ArmourVerbFired"/> and the Ringed id.
/// </summary>
public sealed class RingedTests
{
    internal const string ChainShirt = "item.armour.chain_shirt";
    internal const string LinkmendersShirt = "item.armour.linkmenders_shirt";
    internal const string BleedId = "test.ringed.bleed";
    internal const string BleedSaveId = "test.ringed.bleed_save";

    private static readonly RulesContext R = ItemFixtures.Rules();

    // pin: passes once it compiles. Positive control: a registered rule event (ConditionApplied) raises one.
    [Fact]
    public void ArmourVerbFired_raises_no_rule_event()
    {
        Assert.True(R.EventsRaisedBy(new ArmourVerbFired(new UnitId(1), ArmourVerbIds.Ringed, "cond.bleeding")).IsEmpty);
        Assert.False(R.EventsRaisedBy(new ConditionApplied(1, "cond.bleeding", new UnitId(1), new EffectSource(new UnitId(2)), 1, true)).IsEmpty);
    }
}
