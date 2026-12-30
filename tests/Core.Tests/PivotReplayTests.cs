using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Xunit;
using static Dungeon.Core.Tests.PivotKit;
using static Dungeon.Core.Tests.TechniqueKit;

namespace Dungeon.Core.Tests;

/// <summary>
/// Pivot in whole fights (M1-21c Task 4), on shipped content with the fights and the random answers of
/// <see cref="MomentumReplayTests"/>: the log replays, a save cut anywhere goes on to the same end, and every question about the push,
/// and every one that is not asked, is what the rule written again here says.
/// </summary>
public class PivotReplayTests
{
    private const string Pike = "item.weapon.pike";
    private static readonly RulesContext Shipped = ClassFixtures.Rules;

    private static Unit Made(string? talent = Pivot) => ClassFixtures.Levelled(1, 1, 1, 2, talent);

    private static MomentumReplayTests.Played Play(string weapon, ulong seed, Action<GameState, StepResult>? look = null, string? talent = Pivot) =>
        MomentumReplayTests.Play(weapon, seed, look, Made(talent));

    /// <summary>
    /// For a weapon of each kind, the first fight in which a question about the push is answered with another move, on a Cleave's hit
    /// for the greataxe: the log replays to the same bytes, and so does the fight saved and loaded before any one of its commands,
    /// the answer to that question among them.
    /// </summary>
    [Theory]
    [InlineData(Longsword)]
    [InlineData(MomentumKit.Warhammer)]
    [InlineData(Greataxe)]
    [InlineData(Pike)]
    public void A_fight_with_Pivot_replays_and_survives_a_save_at_every_command(string weapon)
    {
        static bool Asks(GameState s) => s.Pending?.Kind == DecisionKind.OnHitTalent;
        bool Wanted(ulong seed)
        {
            bool found = false;
            Play(weapon, seed, (before, r) => found |= Asks(before) && (weapon != Greataxe || before.Resolution!.Secondary is not null)
                && r.Events[0] is DecisionResolved { ChosenOption: not PushChoice.Push });
            return found;
        }

        ulong seed = 1;
        while (!Wanted(seed))
        {
            seed++;
            Assert.True(seed < 500, $"no seed plays {weapon}");
        }

        var (played, start) = (Play(weapon, seed), MomentumReplayTests.Start(weapon, seed, Made()));
        string text = new CommandLog(seed, [.. played.Commands]).Save();
        var replayed = Replay.Run(Snapshot.Load(Snapshot.Save(start)), CommandLog.Load(text).Commands, Shipped);
        Assert.Equal(StateDigest.Bytes(played.Final), StateDigest.Bytes(replayed));

        int cuts = 0;
        for (int cut = 0; cut < played.Commands.Count; cut++)
        {
            var (s, events) = (start, new List<GameEvent>());
            for (int i = 0; i < played.Commands.Count; i++)
            {
                cuts += i == cut && Asks(s) ? 1 : 0;
                var r = Engine.Apply(i == cut ? Snapshot.Load(Snapshot.Save(s)) : s, played.Commands[i], Shipped);
                Assert.True(r.Ok, $"{weapon}, cut {cut}, command {i}: {r.Error}");
                events.AddRange(r.Events);
                s = r.State;
            }

            Assert.Equal(HeroReplayTests.Canon(played.Events), HeroReplayTests.Canon(events));
            Assert.Equal(Snapshot.Save(played.Final), Snapshot.Save(s));
        }

        Assert.True(cuts > 0, "no cut at the question");
    }

    /// <summary>
    /// Whatever is answered, over 300 seeds of each weapon: Press taken on the hero's turn asks about exactly the places the target
    /// can go to on this open field: a free square next to both it and the hero, or, from 2 squares away, toward the hero. (There
    /// always is one here; <see cref="PivotTests.With_no_other_move_the_push_lands_unasked"/> is the other case.) The answer moves it there, if it still stands, and the weapon then does not push; nothing is paid for in that command. Off the
    /// hero's turn every forced move is a push. Each case is met.
    /// </summary>
    [Fact]
    public void Every_question_and_every_answer_follows_the_rule()
    {
        var met = new SortedDictionary<string, int>(StringComparer.Ordinal);
        void Meet(string what) => met[what] = met.GetValueOrDefault(what) + 1;
        foreach (string weapon in new[] { Longsword, MomentumKit.Warhammer, Greataxe, Pike })
        {
            for (ulong seed = 1; seed <= 300; seed++)
            {
                string at = $"{weapon}, seed {seed}";
                Play(weapon, seed, (before, r) =>
                {
                    var frame = before.Resolution;
                    int? option = r.Events[0] is DecisionResolved d ? d.ChosenOption : null;
                    if (before.Pending is { Kind: DecisionKind.OnHit } && frame!.Candidate == Press && option != Resolution.Decline)
                    {
                        int[] options = Expected(before, frame.Secondary ?? frame.Locked[frame.Index]);
                        Assert.True(r.State.Pending is { Kind: DecisionKind.OnHitTalent } asked && options.SequenceEqual(asked.Options), at);
                        return;
                    }

                    Assert.NotEqual(DecisionKind.OnHitTalent, r.State.Pending?.Kind);
                    if (before.Pending?.Kind != DecisionKind.OnHitTalent)
                    {
                        Assert.All(r.Events.OfType<ForcedMoved>(), m => Assert.Equal(ForcedKind.Push, m.Kind));
                        return;
                    }

                    // The answer to the question: the damage, then the move it names, on the target.
                    var target = frame!.Secondary ?? frame.Locked[frame.Index];
                    Assert.DoesNotContain(r.Events, e => e is AbilityCostPaid or MomentumCashedIn);
                    Meet(frame.Secondary is null ? "a first hit" : "a Cleave's hit");
                    var kind = option switch { 0 => ForcedKind.Push, 1 => ForcedKind.Pull, _ => ForcedKind.Shift };
                    if (r.State.FindUnit(target) is not { } stands)
                    {
                        // To the damage, or to a push or a pull that collided.
                        Assert.All(r.Events.OfType<ForcedMoved>().Where(m => m.Moved == target), m => Assert.Equal(kind, m.Kind));
                        Meet("fell");
                        return;
                    }

                    var moved = r.Events.OfType<ForcedMoved>().Single(m => m.Moved == target);
                    Assert.True(moved.Kind == kind && moved.To == stands.Pos, at);
                    Assert.True(kind == ForcedKind.Push || !r.Events.Any(e => e is VerbFired { Verb: VerbIds.Push }), at);
                    Assert.True(kind != ForcedKind.Shift || option == To(stands.Pos.X - before.FindUnit(H)!.Pos.X + 1, stands.Pos.Y - before.FindUnit(H)!.Pos.Y + 1), at);
                    Meet(kind.ToString());
                });
            }
        }

        // Coverage only: a change to the draws of the fights may move it.
        string told = string.Join("; ", met.Select(m => $"{m.Key}: {m.Value}"));
        Assert.True(met.Count == 6 && met.Values.All(n => n >= 5), told);
    }

    // What the hit of `target` may ask on the open field of 7 by 3, from the squares alone.
    private static int[] Expected(GameState s, UnitId target)
    {
        var (hero, foe) = (s.FindUnit(H)!.Pos, s.FindUnit(target)!.Pos);
        if (GridPos.Distance(hero, foe) > 1)
        {
            return [0, 1];
        }

        var options = new List<int> { 0 };
        for (int y = hero.Y - 1; y <= hero.Y + 1; y++)
        {
            for (int x = hero.X - 1; x <= hero.X + 1; x++)
            {
                var to = new GridPos(x, y);
                if (x is >= 0 and < 7 && y is >= 0 and < 3 && GridPos.Distance(to, foe) == 1 && s.UnitAt(to) is null)
                {
                    options.Add(To(x - hero.X + 1, y - hero.Y + 1));
                }
            }
        }

        return [.. options];
    }

    /// <summary>
    /// The preview shows the attack with every charge declined, so Pivot changes nothing in it.
    /// </summary>
    [Theory]
    [InlineData(Longsword)]
    [InlineData(MomentumKit.Warhammer)]
    [InlineData(Greataxe)]
    public void The_preview_is_the_same_with_Pivot(string weapon)
    {
        string Shown(string? talent)
        {
            var preview = AbilityUse.Preview(Shipped, MomentumReplayTests.Start(weapon, 1, Made(talent)), H, "act.attack", new UnitsTarget([F]));
            Assert.Equal(CommandError.None, preview.Error); // two refusals would be equal too
            return System.Text.Json.JsonSerializer.Serialize(preview);
        }

        Assert.Equal(Shown(null), Shown(Pivot));
    }
}
