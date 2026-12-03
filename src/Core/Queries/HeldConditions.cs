using System;
using System.Collections.Immutable;
using Dungeon.Core.Conditions;
using Dungeon.Core.Effects;

namespace Dungeon.Core;

/// <summary>Read-only questions about a game state. Queries never change the state.</summary>
public static partial class Queries
{
    /// <summary>
    /// The condition instances <paramref name="unit"/> holds, in seq order (M1-13a plan call 15; owner ruling 3), each with
    /// its frame (CO 15.1): <see cref="ConditionShape.Ring"/> for Steeled, Unyielding and composure,
    /// <see cref="ConditionShape.Square"/> for harmful, <see cref="ConditionShape.Round"/> for beneficial and
    /// <see cref="ConditionShape.Diamond"/> for tokens. An implied record (<c>implies</c>) is never an instance, so it is
    /// not listed: it collapses into its parent's icon (CO 18.2). An unknown unit holds nothing.
    /// </summary>
    public static ImmutableArray<HeldConditionView> HeldConditions(RulesContext rules, GameState s, UnitId unit)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);

        // s.Effects is kept sorted by seq, so this walk is in seq order.
        var views = ImmutableArray.CreateBuilder<HeldConditionView>();
        foreach (var e in s.Effects)
        {
            if (e.Holder != unit || e.Condition is null)
            {
                continue;
            }

            var definition = rules.Condition(e.EffectId);
            views.Add(new HeldConditionView(e.Seq, e.EffectId, e.Condition.Value, e.Source, ShapeOf(definition)));
        }

        return views.ToImmutable();
    }

    private static ConditionShape ShapeOf(ConditionDefinition definition)
    {
        if (Conditions.Conditions.IsCoreId(definition.Id))
        {
            return ConditionShape.Ring;
        }

        return definition.Polarity switch
        {
            ConditionPolarity.Harmful => ConditionShape.Square,
            ConditionPolarity.Beneficial => ConditionShape.Round,
            _ => ConditionShape.Diamond,
        };
    }
}
