using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Effects;
using Xunit;
using static Dungeon.Core.Tests.TechniqueKit;

namespace Dungeon.Core.Tests;

/// <summary>What the Momentum tests share (M1-20f), on the scenes of <see cref="TechniqueKit"/>.</summary>
internal static class MomentumKit
{
    public const string Warhammer = "item.weapon.warhammer";

    /// <summary>The Momentum the hero holds in <paramref name="s"/>.</summary>
    public static Momentum? Held(GameState s) => s.FindUnit(H)!.Momentum;

    /// <summary><paramref name="s"/> with the hero holding <paramref name="momentum"/>.</summary>
    public static GameState Holding(GameState s, Momentum? momentum)
    {
        var hero = s.FindUnit(H)!;
        return s with { Units = s.Units.Replace(hero, hero with { Momentum = momentum }) };
    }

    /// <summary><paramref name="s"/> with <paramref name="spent"/> of the hero's Techniques spent, 0 to 2.</summary>
    public static GameState Spent(GameState s, int spent) => spent == 0 ? s : Pools.Spend(R, s, H, Pool, spent).Next;

    /// <summary>
    /// The pending question answered with the option <paramref name="option"/> (<see cref="Resolution.Decline"/>,
    /// <see cref="Resolution.Take"/> or <see cref="Resolution.TakeFree"/>), wherever it stands in the question's list.
    /// </summary>
    public static StepResult Answer(RulesContext rules, GameState s, int option)
    {
        int at = s.Pending!.Options.IndexOf(option);
        Assert.True(at >= 0, $"The question about {s.Resolution!.Candidate} does not offer {option}.");
        var r = Engine.Apply(s, new AnswerDecisionCommand(s.Pending.Id, at), rules);
        Assert.True(r.Ok, r.Error.ToString());
        return r;
    }

    /// <summary>
    /// <paramref name="r"/> with its questions answered in order: each <paramref name="answers"/> names the candidate it expects
    /// and the option it takes. No question may be left. The events are the whole use's.
    /// </summary>
    public static StepResult Answered(RulesContext rules, StepResult r, params (string Candidate, int Option)[] answers)
    {
        Assert.True(r.Ok, r.Error.ToString());
        foreach (var (candidate, option) in answers)
        {
            Assert.Equal(candidate, r.State.Resolution?.Candidate);
            var next = Answer(rules, r.State, option);
            r = new StepResult(next.State, [.. r.Events, .. next.Events], next.Error);
        }

        Assert.Null(r.State.Pending);
        return r;
    }

    /// <summary>The Momentum events of <paramref name="r"/>, in order.</summary>
    public static GameEvent[] Told(StepResult r) => [.. r.Events.Where(e => e is MomentumGained or MomentumCashedIn or MomentumEnded)];
}
