using System;
using System.Collections.Immutable;
using Dungeon.Core.Items;

namespace Dungeon.Core.AbilityModel;

/// <summary>
/// The closed table of W 20.1 verb hooks this build knows: one hook id, <c>hook.&lt;verb id&gt;</c>, per built verb, with the
/// trigger it runs on (the verb record's own <c>trigger</c>, which the loader checks against it). A verb of a later wave
/// has no hook. A new hook is a rules-version change.
/// </summary>
internal static class VerbHooks
{
    private static readonly (string Id, VerbTrigger Trigger)[] Table =
    [
        ("hook.verb.aim", VerbTrigger.OnAttack),
        ("hook.verb.cleave", VerbTrigger.OnHit),
        ("hook.verb.graze", VerbTrigger.OnMiss),
        ("hook.verb.lunge", VerbTrigger.OnAttack),
        ("hook.verb.nick", VerbTrigger.OffHandAttack),
        ("hook.verb.parry", VerbTrigger.EnemyMeleeRoll),
        ("hook.verb.pry", VerbTrigger.OnAttack),
        ("hook.verb.push", VerbTrigger.OnHit),
        ("hook.verb.receive", VerbTrigger.EnemyEntersZone),
        ("hook.verb.skewer", VerbTrigger.OnHit),
        ("hook.verb.topple", VerbTrigger.OnHit),
    ];

    /// <summary>The known hook ids, ordinal-sorted.</summary>
    internal static ImmutableArray<string> Known { get; } = KnownIds();

    /// <summary>The trigger of the hook <paramref name="hookId"/>, or null when the id is unknown.</summary>
    internal static VerbTrigger? TriggerOf(string hookId)
    {
        foreach (var (id, trigger) in Table)
        {
            if (string.Equals(id, hookId, StringComparison.Ordinal))
            {
                return trigger;
            }
        }

        return null;
    }

    private static ImmutableArray<string> KnownIds()
    {
        var ids = ImmutableArray.CreateBuilder<string>(Table.Length);
        foreach (var (id, _) in Table)
        {
            ids.Add(id);
        }

        ids.Sort(StringComparer.Ordinal);
        return ids.MoveToImmutable();
    }
}
