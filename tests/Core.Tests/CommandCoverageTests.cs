using Dungeon.Core.AbilityModel;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary>Every command type reaches the log and comes back (M1-18a Task 1).</summary>
public class CommandCoverageTests
{
    private static readonly UnitId Hero = new(1);
    private static readonly UnitId Ally = new(2);

    /// <summary>
    /// One of each command, its optional fields set away from their defaults, so a field the log drops changes the
    /// command read back. A new command type needs a sample here.
    /// </summary>
    private static readonly Command[] Samples =
    [
        new MoveCommand(Hero, Direction.E, Drag: true),
        new AnswerDecisionCommand(new DecisionId(3), 1),
        new EndTurnCommand(Hero),

        // A self target: an ImmutableArray inside a target would compare by reference.
        new UseAbilityCommand(Hero, "test.guard", new SelfTarget(), AttackMode.Throw, DeclineVerb: true, Cure: "cond.dazed"),
        new SetReactionPolicyCommand(Hero, "ward.shield", ReactionMode.Never),
        new SetOnHitPolicyCommand(Hero, OnHitPolicy.Always),
        new StandCommand(Hero),
        new EscapeCommand(Hero, Skill.Acrobatics),
        new ReleaseCommand(Hero),
        new MoveItemCommand(2, new ItemPlace(PlaceKind.WeaponSet, Ally, WeaponSetId.B, Hand.Off, 1)),
        new SwapWeaponSetsCommand(Hero),
        new SwapHandsCommand(Hero),
        new RetrieveCommand(3, new ItemPlace(PlaceKind.Belt, Hero, WeaponSetId.B, Hand.Off, 2)),
        new PickUpCommand(Hero, 4),
        new LungingCommand(Hero, Ally),
        new DrinkCommand(Hero, 5),
        new ShortRestCommand(),
    ];

    [Fact]
    public void Every_command_type_has_a_log_round_trip_sample()
    {
        var types = typeof(Command).Assembly.GetTypes()
            .Where(t => !t.IsAbstract && typeof(Command).IsAssignableFrom(t))
            .ToArray();
        var sampled = Samples.Select(c => c.GetType()).ToArray();
        var missing = types.Except(sampled).Select(t => t.Name).Order(StringComparer.Ordinal).ToArray();

        Assert.True(missing.Length == 0, "No log round-trip sample for: " + string.Join(", ", missing));
        Assert.Equal(types.Length, sampled.Length);

        Assert.All(Samples, sample =>
        {
            var text = new CommandLog(7, [sample]).Save();
            var loaded = CommandLog.Load(text);
            Assert.Equal(text, loaded.Save());

            // A field the log never writes would leave both texts equal.
            Assert.Equal(sample, Assert.Single(loaded.Commands));
        });
    }
}
