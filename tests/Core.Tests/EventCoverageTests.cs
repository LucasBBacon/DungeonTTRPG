using System.Runtime.CompilerServices;
using Dungeon.Core.Items;
using Xunit;
using static Dungeon.Core.Tests.Fixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// Every event type is either folded by <see cref="InventoryFold"/> or listed as not (M1-18a Task 1). The fold ends in
/// <c>_ =&gt; s</c>, so a forgotten arm would otherwise pass unnoticed.
/// </summary>
public class EventCoverageTests
{
    private static readonly Type[] Folded =
    [
        typeof(ItemCreated), typeof(ItemMoved), typeof(ItemMerged), typeof(ItemDropped), typeof(ItemClaimed),
        typeof(WeaponSetsSwapped), typeof(ItemChargeSpent), typeof(CoinChanged),
        typeof(ItemUsed), typeof(ItemDestroyed), typeof(SupplyChanged), typeof(ItemEquipped),
    ];

    private static readonly Type[] NotFolded =
    [
        typeof(UnitMoved), typeof(MoveDenied), typeof(TickAdvanced), typeof(DecisionRequested),
        typeof(DecisionResolved), typeof(TileChanged), typeof(EffectApplied), typeof(HookFired), typeof(CombatStarted),
        typeof(TurnStarted), typeof(TurnEnded), typeof(DamageDealt), typeof(DamageClamped), typeof(UnitDied),
        typeof(RunEnded), typeof(CombatEnded), typeof(AbilityUsed), typeof(AbilityCostPaid), typeof(TargetsLocked),
        typeof(AttackRolled), typeof(AttackDeclared), typeof(ExploitApplied), typeof(VerbFired), typeof(SaveRolled),
        typeof(SaveAutoFailed), typeof(SkillContested), typeof(DamageRolled), typeof(ReactionTaken),
        typeof(OpportunityAttacked), typeof(AbilityResolved), typeof(ConditionApplied), typeof(ConditionEnded),
        typeof(TurnStartLost), typeof(UnitStood), typeof(GrappleEscaped), typeof(ConditionResisted),
        typeof(ForcedMoved), typeof(Collided), typeof(LungingGranted), typeof(ArmourVerbFired),
        typeof(HealApplied), typeof(RestCompleted), typeof(RestInterrupted), typeof(MovementStopped),
        typeof(EmpowerApplied), typeof(MomentumGained), typeof(MomentumCashedIn), typeof(MomentumEnded),
        typeof(TurnAllowanceSpent), typeof(ExperienceGained), typeof(AntechamberCatchUp),
        typeof(LevelGained),
    ];

    [Fact]
    public void Every_event_type_is_folded_or_listed_as_not_folded()
    {
        var types = typeof(GameEvent).Assembly.GetTypes()
            .Where(t => !t.IsAbstract && typeof(GameEvent).IsAssignableFrom(t))
            .ToArray();
        var listed = Folded.Concat(NotFolded).ToArray();
        var missing = types.Except(listed).Select(t => t.Name).Order(StringComparer.Ordinal).ToArray();

        Assert.Empty(Folded.Intersect(NotFolded));
        Assert.True(missing.Length == 0, "Neither folded nor listed as not folded: " + string.Join(", ", missing));
        Assert.Equal(types.Length, listed.Length);

        // The lists against the fold itself, on a state with no items. An event with every field unset is enough to tell
        // an arm from the discard: an arm refuses it or builds a state, and the discard returns the state given.
        var state = ShrineState();
        Assert.Empty(state.Items);
        Assert.All(NotFolded, type => Assert.Same(state, InventoryFold.Apply(state, Blank(type))));
        Assert.All(Folded, type =>
        {
            GameState? after = null;
            var refused = Record.Exception(() => after = InventoryFold.Apply(state, Blank(type)));
            if (refused is null)
            {
                Assert.NotSame(state, after);
            }
            else
            {
                Assert.IsType<InvalidOperationException>(refused);
            }
        });
    }

    private static GameEvent Blank(Type type) => (GameEvent)RuntimeHelpers.GetUninitializedObject(type);
}
