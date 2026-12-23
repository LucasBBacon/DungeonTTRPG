using Dungeon.Core.Items;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary>The per-phase item transition table (M1-15b Task 2, plan call 2; ITEMS 18.1).</summary>
public class TransitionTableTests
{
    private const LocationKind WeaponSet = LocationKind.WeaponSet;
    private const LocationKind Armour = LocationKind.Armour;
    private const LocationKind Belt = LocationKind.Belt;
    private const LocationKind Pack = LocationKind.Pack;
    private const LocationKind Ground = LocationKind.Ground;
    private const LocationKind Claimed = LocationKind.Claimed;
    private const LocationKind Carried = LocationKind.Carried;

    /// <summary>The call 2 table, written out independently of the implementation: (from, to, phases, event).</summary>
    private static readonly (LocationKind[] From, LocationKind[] To, bool[] Phases, TransitionEvent Event)[] Table =
    [
        ([WeaponSet, Belt, Pack], [WeaponSet, Belt, Pack], [false], TransitionEvent.Moved),
        ([Belt, Pack], [Belt, Pack], [false], TransitionEvent.Merged),
        // Armour on, from a pack or another unit, and off, to a pack (M1-18c Task 2).
        ([Pack, Armour], [Armour], [false], TransitionEvent.Equipped),
        ([Armour], [Pack], [false], TransitionEvent.Equipped),
        ([Pack], [Belt, WeaponSet], [true], TransitionEvent.Moved),
        ([Pack], [Belt], [true], TransitionEvent.Merged),
        ([Ground], [Belt, WeaponSet], [true], TransitionEvent.Moved),
        ([Ground], [Belt], [true], TransitionEvent.Merged),
        ([Ground], [Claimed], [true], TransitionEvent.Claimed),
        // The hand swap (M1-16c-2 Task 14; W 11.3, ITEMS 18.1).
        ([WeaponSet], [WeaponSet], [true], TransitionEvent.Moved),
        ([Carried, WeaponSet, Armour, Belt, Pack, Claimed], [Ground], [false, true], TransitionEvent.Dropped),
    ];

    public static TheoryData<int> Rows()
    {
        var rows = new TheoryData<int>();
        for (var i = 0; i < Table.Length; i++)
        {
            rows.Add(i);
        }

        return rows;
    }

    private static bool InTable(LocationKind from, LocationKind to, bool inCombat, TransitionEvent e) =>
        Table.Any(r => r.Event == e && r.Phases.Contains(inCombat) && r.From.Contains(from) && r.To.Contains(to));

    [Theory]
    [MemberData(nameof(Rows))]
    public void Every_row_of_the_table(int row)
    {
        var (fromKinds, toKinds, phases, e) = Table[row];
        foreach (var from in fromKinds)
        {
            foreach (var to in toKinds)
            {
                foreach (var inCombat in phases)
                {
                    Assert.True(Transitions.Allows(from, to, inCombat, e), $"{from} to {to}, inCombat {inCombat}, {e}");
                }
            }
        }
    }

    [Fact]
    public void Every_combination_outside_the_table_is_forbidden()
    {
        var kinds = Enum.GetValues<LocationKind>();
        var events = Enum.GetValues<TransitionEvent>();
        Assert.Equal(8, kinds.Length);
        Assert.Equal(5, events.Length);

        var checkedCount = 0;
        foreach (var from in kinds)
        {
            foreach (var to in kinds)
            {
                foreach (var inCombat in new[] { false, true })
                {
                    foreach (var e in events)
                    {
                        Assert.True(
                            InTable(from, to, inCombat, e) == Transitions.Allows(from, to, inCombat, e),
                            $"{from} to {to}, inCombat {inCombat}, {e}");
                        checkedCount++;
                    }
                }
            }
        }

        Assert.Equal(8 * 8 * 2 * 5, checkedCount);
    }

    [Theory]
    [InlineData(Pack, Belt, true, "Moved", true)]
    [InlineData(Belt, Pack, true, "Moved", false)]
    [InlineData(WeaponSet, WeaponSet, true, "Moved", true)]
    [InlineData(WeaponSet, Pack, true, "Moved", false)]
    [InlineData(Ground, Belt, false, "Moved", false)]
    [InlineData(Armour, Ground, false, "Dropped", true)]
    [InlineData(Armour, Ground, true, "Dropped", true)]
    [InlineData(Armour, Pack, false, "Moved", false)]
    [InlineData(Armour, Pack, false, "Equipped", true)]
    [InlineData(Armour, Pack, true, "Equipped", false)]
    public void Named_cases(LocationKind from, LocationKind to, bool inCombat, string e, bool allowed) =>
        Assert.Equal(allowed, Transitions.Allows(from, to, inCombat, Enum.Parse<TransitionEvent>(e)));

    [Fact]
    public void Place_events_happen_only_at_the_belt()
    {
        var kinds = Enum.GetValues<LocationKind>();
        var events = Enum.GetValues<PlaceEvent>();
        Assert.Equal(8, kinds.Length);
        Assert.Equal(2, events.Length);

        foreach (var kind in kinds)
        {
            foreach (var e in events)
            {
                Assert.True((kind == Belt) == Transitions.AllowsAt(kind, e), $"{e} at {kind}");
            }
        }
    }

    [Fact]
    public void Nothing_reaches_the_key_ring_from_the_ground()
    {
        foreach (var e in Enum.GetValues<TransitionEvent>())
        {
            Assert.False(Transitions.Allows(Ground, LocationKind.PartyKeys, false, e));
            Assert.False(Transitions.Allows(Ground, LocationKind.PartyKeys, true, e));
        }
    }
}
