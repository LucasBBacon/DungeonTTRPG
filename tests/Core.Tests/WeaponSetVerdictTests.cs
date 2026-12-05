using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary>
/// The full W 11.1 <see cref="Inventory.CheckSet"/> verdict table over the fixture weapons, shield and orb (M1-16a Task 5
/// Step 0, Review Focus 1): pinned on the code before <c>light</c> moved from a tag to <c>weapon.light</c>, so the rewire
/// must leave every cell unchanged.
/// </summary>
public class WeaponSetVerdictTests
{
    private static readonly RulesContext Rules = ItemFixtures.Rules();

    // Row and column order: empty, longsword, dagger, handaxe, greataxe, shield, orb.
    private static readonly string?[] Ids =
    [
        null,
        ItemFixtures.Longsword,
        ItemFixtures.Dagger,
        ItemFixtures.Handaxe,
        ItemFixtures.Greataxe,
        ItemFixtures.Shield,
        ItemFixtures.Orb,
    ];

    private const CommandError N = CommandError.None;
    private const CommandError W = CommandError.WrongHand;
    private const CommandError B = CommandError.HandBlocked;

    // Rows are the main hand, columns the off hand, both in Ids order.
    private static readonly CommandError[][] Expected =
    [
        /* main empty     */ [N, W, B, B, W, N, N],
        /* main longsword */ [N, W, B, B, W, N, N],
        /* main dagger    */ [N, W, N, N, W, N, N],
        /* main handaxe   */ [N, W, N, N, W, N, N],
        /* main greataxe  */ [N, W, B, B, W, B, B],
        /* main shield    */ [W, W, W, W, W, W, W],
        /* main orb       */ [W, W, W, W, W, W, W],
    ];

    [Fact]
    public void CheckSet_verdicts_survive_the_light_rewire()
    {
        var actual = new List<string>();
        var wanted = new List<string>();
        for (int m = 0; m < Ids.Length; m++)
        {
            for (int o = 0; o < Ids.Length; o++)
            {
                string cell = $"({Ids[m] ?? "empty"}, {Ids[o] ?? "empty"}) ";
                wanted.Add(cell + Expected[m][o]);
                actual.Add(cell + Inventory.CheckSet(Rules, Def(Ids[m]), Def(Ids[o])));
            }
        }

        Assert.Equal(49, actual.Count);
        Assert.Equal(wanted, actual);
    }

    private static ItemDefinition? Def(string? id) => id is null ? null : Rules.FindItem(id)!;
}
