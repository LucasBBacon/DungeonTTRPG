using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Xunit;
using static Dungeon.Core.Tests.MomentumKit;
using static Dungeon.Core.Tests.TechniqueKit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>What the Drive Through tests share (M1-21d), on the scenes of <see cref="TechniqueKit"/>.</summary>
internal static class DriveKit
{
    public const string Drive = "talent.vanguard.drive_through";
    public const string DrivePool = "pool.drive_through";

    /// <summary>A condition that blocks Prone, as no M1 condition does.</summary>
    public const string Rooted = "test.drive.rooted";

    /// <summary>The shipped content with <see cref="Rooted"/>, and the abilities of <see cref="TechniqueKit"/> that push.</summary>
    public static readonly RulesContext D = RulesOn();

    /// <summary><see cref="D"/> with <paramref name="edits"/> made to the content first.</summary>
    public static RulesContext RulesOn(params (string File, Func<string, string> Edit)[] edits) => RulesContext.Create(
        ItemFixtures.RepositoryWith(
        [
            .. edits,
            EffectsEdit([]),
            ClassRecordKit.Append(
                "conditions/conditions.json",
                $$$"""{"id": "{{{Rooted}}}", "polarity": "beneficial", "duration": [{"turns": 3}], "relations": [{"kind": "blocks", "target": {"condition": "cond.prone"}}]}"""),
            ConditionFixtures.EquivalenceRows(Rooted),
        ]),
        abilities: [PushCharge, Sweep, Shoving],
        items: ItemFixtures.All);

    /// <summary>The level-2 Vanguard at (1,1) with Drive Through and <paramref name="charges"/>.</summary>
    public static Unit Driver(params string[] charges) => PivotKit.Hero(Drive, charges);

    /// <summary>The driver with Press alone, armed with <paramref name="weapon"/>, against the foe, on the driver's turn.</summary>
    public static GameState Make(ulong seed, string weapon = Longsword, Unit? foe = null, Unit? third = null) =>
        Scene(seed, Driver(Press), weapon, foe, third);

    /// <summary>The hero's attack on the foe under <see cref="D"/>.</summary>
    public static StepResult Strike(GameState s) => Use(D, s, H, F);

    /// <summary>
    /// The first plain hit of the scenes <paramref name="make"/> builds, with <paramref name="charge"/> taken as
    /// <paramref name="take"/> says. The events are both commands'.
    /// </summary>
    public static StepResult Asked(
        Func<ulong, GameState> make, string charge = Press, int take = Resolution.Take, RulesContext? rules = null,
        Func<GameState, StepResult>? act = null)
    {
        act ??= s => Use(rules ?? D, s, H, F);
        return Taken(rules ?? D, act(make(SeedWhere(make, act, PlainHit))), charge, take);
    }

    /// <summary><paramref name="hit"/>, which asks about <paramref name="charge"/>, with it taken as <paramref name="take"/> says.</summary>
    public static StepResult Taken(RulesContext rules, StepResult hit, string charge = Press, int take = Resolution.Take)
    {
        Assert.True(hit.Ok, hit.Error.ToString());
        Assert.Equal((DecisionKind.OnHit, charge), (hit.State.Pending!.Kind, hit.State.Resolution!.Candidate));
        var next = Answer(rules, hit.State, take);
        return new StepResult(next.State, [.. hit.Events, .. next.Events], next.Error);
    }

    /// <summary>
    /// The first plain hit with <paramref name="charge"/> taken whose question is answered with <paramref name="option"/> and whose
    /// Shove is then won or lost, as <paramref name="won"/> says: the state that asked, and the answer's result.
    /// </summary>
    public static (GameState Asked, StepResult Result) Shoved(
        Func<ulong, GameState> make, int option, bool won = true, string charge = Press, RulesContext? rules = null)
    {
        for (ulong seed = 1; seed < 2000; seed++)
        {
            var hit = Use(rules ?? D, make(seed), H, F);
            if (!PlainHit(hit))
            {
                continue;
            }

            var asked = Taken(rules ?? D, hit, charge).State;
            var r = Answer(rules ?? D, asked, option);
            if (Contest(r).Success == won)
            {
                return (asked, r);
            }
        }

        throw new InvalidOperationException("No seed gives the wanted Shove.");
    }

    /// <summary>The options of the question about Drive Through that <paramref name="r"/> ends on; none when it asks nothing.</summary>
    public static int[] Options(StepResult r)
    {
        if (r.State.Pending is not { } pending)
        {
            return [];
        }

        Assert.Equal((DecisionKind.OnHitTalent, Drive), (pending.Kind, r.State.Resolution!.Candidate));
        return [.. pending.Options];
    }

    public static SkillContested Contest(StepResult r) => Assert.Single(r.Events.OfType<SkillContested>());

    public static ForcedMoved Moved(StepResult r) => Assert.Single(r.Events.OfType<ForcedMoved>());

    /// <summary>What the hero has left of its allowance: 1 or 0.</summary>
    public static long Allowance(GameState s) => Pools.Current(D, s, H, DrivePool);

    public static bool Prone(GameState s, UnitId unit) => Dungeon.Core.Conditions.Conditions.HoldsProne(s, unit);

    /// <summary><paramref name="s"/> with <paramref name="condition"/> on <paramref name="unit"/>, from itself.</summary>
    public static GameState Holds(GameState s, string condition, UnitId unit) =>
        Dungeon.Core.Conditions.Conditions.Insert(
            D, s, condition, unit, new EffectSource(unit), Dungeon.Core.Conditions.ConditionInsert.None).Next;

    /// <summary><paramref name="s"/> with <paramref name="armour"/> worn by the foe, in a fight that begins anew.</summary>
    public static GameState Wearing(GameState s, string armour) =>
        InFight(ItemFixtures.Seed(D, s with { Combat = null }, (armour, new ArmourSlot(F), 1)).State, [.. s.Combat!.Order]);
}
