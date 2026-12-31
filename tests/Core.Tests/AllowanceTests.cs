using System.Collections.Immutable;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Xunit;
using static Dungeon.Core.Tests.TechniqueKit;

namespace Dungeon.Core.Tests;

/// <summary>
/// The turn allowances (M1-21d Task 2; VG 7.9): one is spent through <see cref="Allowances.Spend"/>, told by
/// <see cref="TurnAllowanceSpent"/>, and back at its owner's turn start. The hero is a level-2 Vanguard with Drive Through.
/// </summary>
public class AllowanceTests
{
    private const string Drive = "talent.vanguard.drive_through";
    private const string DrivePool = "pool.drive_through";

    private static GameState Fight() => Scene(7, PivotKit.Hero(Drive, Press));

    private static (GameState Next, GameEvent[] Told) Spend(GameState s)
    {
        var events = ImmutableArray.CreateBuilder<GameEvent>();
        var next = Allowances.Spend(R, s, H, DrivePool, events);
        return (next, [.. events]);
    }

    private static GameState EndTurn(GameState s, UnitId unit)
    {
        var r = Engine.Apply(s, new EndTurnCommand(unit), R);
        Assert.True(r.Ok, r.Error.ToString());
        return r.State;
    }

    [Fact]
    public void An_allowance_is_spent_once_and_told()
    {
        var s = Fight();
        Assert.Equal(1, Pools.Current(R, s, H, DrivePool));

        var (next, told) = Spend(s);

        Assert.Equal([new TurnAllowanceSpent(H, DrivePool)], told);
        Assert.Equal((0, 2), (Pools.Current(R, next, H, DrivePool), Left(next)));
        Assert.Contains("nothing left of the allowance \"pool.drive_through\"", Assert.Throws<InvalidOperationException>(() => Spend(next)).Message, StringComparison.Ordinal);
    }

    /// <summary>The spend is in the save, so no reload gives it back.</summary>
    [Fact]
    public void A_spent_allowance_stays_spent_through_a_save()
    {
        var loaded = Snapshot.Load(Snapshot.Save(Spend(Fight()).Next));
        Assert.Equal(0, Pools.Current(R, loaded, H, DrivePool));
    }

    /// <summary>Only the owner's turn start gives it back: spent on the foe's turn it is there again on the owner's.</summary>
    [Fact]
    public void The_owners_turn_start_gives_it_back()
    {
        var spent = EndTurn(Spend(Fight()).Next, H);
        Assert.Equal(0, Pools.Current(R, spent, H, DrivePool));
        Assert.Equal(1, Pools.Current(R, EndTurn(spent, F), H, DrivePool));

        var offTurn = Spend(EndTurn(Fight(), H)).Next;
        Assert.Equal(1, Pools.Current(R, EndTurn(offTurn, F), H, DrivePool));
    }

    /// <summary>
    /// A spend on the strike that opens a fight is charged to the striker's first turn, whose start does not give it back; the turn
    /// after does.
    /// </summary>
    [Fact]
    public void An_openers_spend_counts_for_its_first_turn()
    {
        static GameState Quiet(ulong seed) => Scene(seed, PivotKit.Hero(Drive, Press)) with { Combat = null };
        var asked = Attack(Quiet(WeaponFixtures.SeedWhere(Quiet, Attack, WeaponFixtures.PlainHit))).State;
        Assert.True(asked.Combat!.BeforeRound1);

        var spent = Spend(asked).Next;
        Assert.Equal([new PoolSpend(DrivePool, 1)], spent.FindUnit(H)!.Opener!.TurnPools.ToArray());

        var s = MomentumKit.Answer(R, spent, Resolution.Decline).State;
        while (!s.Combat!.HoldsTurn(H))
        {
            s = EndTurn(s, s.Combat.CurrentUnit);
        }

        Assert.Equal((1, 0L), (s.Combat.Round, Pools.Current(R, s, H, DrivePool)));
        s = EndTurn(s, H);
        while (!s.Combat!.HoldsTurn(H))
        {
            s = EndTurn(s, s.Combat.CurrentUnit);
        }

        Assert.Equal(1, Pools.Current(R, s, H, DrivePool));
    }
}
