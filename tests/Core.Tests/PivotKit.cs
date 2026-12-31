using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Effects;
using Xunit;
using static Dungeon.Core.Tests.MomentumKit;
using static Dungeon.Core.Tests.TechniqueKit;

namespace Dungeon.Core.Tests;

/// <summary>What the Pivot tests share (M1-21c), on the scenes of <see cref="TechniqueKit"/>.</summary>
internal static class PivotKit
{
    public const string Pivot = "talent.vanguard.pivot";

    /// <summary>
    /// The level-2 Vanguard (unit 1, at (1,1)) with <paramref name="talent"/>, holding <paramref name="charges"/> and no other
    /// Technique.
    /// </summary>
    public static Unit Hero(string? talent, params string[] charges)
    {
        var made = ClassFixtures.Levelled(1, 1, 1, 2, talent);
        return made with
        {
            Abilities = [.. made.Abilities.Except([Hew, Press, Empower]).Concat(charges).Order(StringComparer.Ordinal)],
        };
    }

    /// <summary>
    /// The option that shifts the target to (<paramref name="x"/>, <paramref name="y"/>), for a hero at (1,1): 2 and then the place
    /// of the square among the 8 around it, row by row: 2, 3, 4 for (0,0), (1,0), (2,0); 5, 6 for (0,1), (2,1); 7, 8, 9 for (0,2),
    /// (1,2), (2,2). Written out here and not read from the code under test.
    /// </summary>
    public static int To(int x, int y)
    {
        int cell = (3 * y) + x;
        Assert.True(cell is >= 0 and < 9 and not 4 && x is >= 0 and < 3);
        return 2 + (cell > 4 ? cell - 1 : cell);
    }

    /// <summary>
    /// <paramref name="r"/>, which asks about Press, with Press taken as <paramref name="take"/> says. The events are both commands'.
    /// </summary>
    public static StepResult Taken(RulesContext rules, StepResult r, int take = Resolution.Take)
    {
        Assert.True(r.Ok, r.Error.ToString());
        Assert.Equal((DecisionKind.OnHit, Press), (r.State.Pending!.Kind, r.State.Resolution!.Candidate));
        var next = Answer(rules, r.State, take);
        return new StepResult(next.State, [.. r.Events, .. next.Events], next.Error);
    }

    /// <summary>The options of the question about Pivot that <paramref name="r"/> ends on; none when it asks nothing.</summary>
    public static int[] Options(StepResult r)
    {
        if (r.State.Pending is not { } pending)
        {
            return [];
        }

        Assert.Equal((DecisionKind.OnHitTalent, Pivot, Press), (pending.Kind, r.State.Resolution!.Candidate, r.State.Resolution.Taken));
        return [.. pending.Options];
    }

    /// <summary><paramref name="s"/> with its map drawn anew.</summary>
    public static GameState On(GameState s, params string[] rows) => s with { Map = GridMap.Parse(rows) };
}
