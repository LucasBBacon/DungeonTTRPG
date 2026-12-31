using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.DriveKit;
using static Dungeon.Core.Tests.TechniqueKit;

namespace Dungeon.Core.Tests;

/// <summary>
/// Drive Through in whole fights (M1-21d Task 6), on shipped content with the fights and the random answers of
/// <see cref="MomentumReplayTests"/>: the log replays, a save cut anywhere goes on to the same end, and every question, every one that
/// is not asked and every Shove is what the rule written again here says.
/// </summary>
public class DriveThroughReplayTests
{
    private const string Mace = "item.weapon.mace";
    private const string Pike = "item.weapon.pike";
    private static readonly RulesContext Shipped = ClassFixtures.Rules;

    private static Unit Made(string? talent = Drive) => ClassFixtures.Levelled(1, 1, 1, 2, talent);

    private static MomentumReplayTests.Played Play(string weapon, ulong seed, Action<GameState, StepResult>? look = null) =>
        MomentumReplayTests.Play(weapon, seed, look, Made());

    /// <summary>
    /// For a weapon of each kind, the first fight with a Shove both on the hero's turn, by an answer, and off it; for the greataxe one
    /// on a Cleave's hit instead. The log replays to the same bytes, and so does the fight saved and loaded before any one of its
    /// commands, the answer to the question among them.
    /// </summary>
    [Theory]
    [InlineData(Longsword)]
    [InlineData(MomentumKit.Warhammer)]
    [InlineData(Greataxe)]
    [InlineData(Mace)]
    public void A_fight_with_Drive_Through_replays_and_survives_a_save_at_every_command(string weapon)
    {
        static bool Asks(GameState s) => s.Pending?.Kind == DecisionKind.OnHitTalent;
        bool Wanted(ulong seed)
        {
            bool answered = false, off = false;
            Play(weapon, seed, (before, r) =>
            {
                bool shoves = r.Events.Any(e => e is TurnAllowanceSpent);
                answered |= shoves && Asks(before) && (weapon != Greataxe || before.Resolution!.Secondary is not null);
                off |= shoves && !Asks(before);
            });
            return answered && (off || weapon == Greataxe);
        }

        ulong seed = 1;
        while (!Wanted(seed))
        {
            seed++;
            Assert.True(seed < 1000, $"no seed plays {weapon}");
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
    /// Whatever is answered, over 300 seeds of each weapon. The allowance and Topple's count are kept here from the events alone, and
    /// the squares counted on the open field. On the hero's turn a charge that is taken asks about exactly what
    /// <see cref="Expected"/> says; the answer Shoves if one is chosen and the target stands, for Prone or for the square. Off it,
    /// a policy's charge Shoves when one square more acts, and nobody falls. Each case is met.
    /// </summary>
    [Fact]
    public void Every_question_and_every_Shove_follows_the_rule()
    {
        var met = new SortedDictionary<string, int>(StringComparer.Ordinal);
        void Meet(string what) => met[what] = met.GetValueOrDefault(what) + 1;
        foreach (string weapon in new[] { Longsword, MomentumKit.Warhammer, Greataxe, Mace, Pike })
        {
            for (ulong seed = 1; seed <= 300; seed++)
            {
                string at = $"{weapon}, seed {seed}";
                bool left = true;
                var counted = new SortedSet<int>();
                Play(weapon, seed, (before, r) =>
                {
                    // The Shove of this command, if any, is judged with what was left and counted before it.
                    bool own = Turns.OwnTurn(before, H);
                    var shove = r.Events.OfType<SkillContested>().SingleOrDefault();
                    Assert.Equal(shove is not null, r.Events.Contains(new TurnAllowanceSpent(H, DrivePool)));
                    var frame = before.Resolution;
                    var asked = r.State.Pending is { Kind: DecisionKind.OnHitTalent } p ? p : null;
                    if (own && before.Pending is { Kind: DecisionKind.OnHit }
                        && ((DecisionResolved)r.Events[0]).ChosenOption != Resolution.Decline)
                    {
                        var target = frame!.Secondary ?? frame.Locked[frame.Index];
                        int[] options = Expected(before, target, weapon, frame.Candidate!, left, counted.Contains(target.Value));
                        Assert.Equal(options is [0] ? [] : options, asked is null ? [] : [.. asked.Options]);
                        Meet(options is [0] ? "unasked" : "asked " + string.Join(',', options));
                    }
                    else
                    {
                        Assert.Null(asked);
                    }

                    if (before.Pending?.Kind == DecisionKind.OnHitTalent)
                    {
                        int option = ((DecisionResolved)r.Events[0]).ChosenOption;
                        var target = frame!.Secondary ?? frame.Locked[frame.Index];
                        bool stood = r.Events.OfType<ForcedMoved>().Any(m => m.Moved == target);
                        Assert.True((shove is not null) == (option != 0 && stood), at);
                        if (shove is not null)
                        {
                            Assert.Equal(target, shove.Against);
                            Assert.Equal(
                                option == 1 && shove.Success,
                                weapon != Mace && r.Events.Any(e => e is ConditionApplied { ConditionId: Catalogue.Prone } a && a.Holder == target && a.Source == new EffectSource(H)));
                            Assert.Equal(Squares(before, target, weapon, frame.Taken!, option == 2 && shove.Success), r.Events.OfType<ForcedMoved>().First(m => m.Moved == target).Squares);
                            Meet($"answered {option}, {(shove.Success ? "won" : "lost")}");
                            if (option == 1 && shove.Success)
                            {
                                counted.Add(target.Value);
                            }
                        }
                    }
                    else if (!own && r.Events.OfType<AbilityCostPaid>().SingleOrDefault(e => e.AbilityId is Press or Empower) is { AbilityId: var charge })
                    {
                        var target = r.Events.OfType<AttackRolled>().First().Target;
                        bool stood = r.Events.OfType<ForcedMoved>().Any(m => m.Moved == target);
                        Assert.True((shove is not null) == (stood && Expected(before, target, weapon, charge, left, counted: true).Contains(2)), at);
                        Assert.DoesNotContain(r.Events, e => e is ConditionApplied { ConditionId: Catalogue.Prone, Source: var by } && by == new EffectSource(H) && weapon != Mace);
                        Meet(shove is null ? "off turn, none" : $"off turn, {(shove.Success ? "won" : "lost")}");
                        if (shove is not null)
                        {
                            Assert.Equal(Squares(before, target, weapon, charge, shove.Success), r.Events.OfType<ForcedMoved>().First(m => m.Moved == target).Squares);
                        }
                    }
                    else
                    {
                        Assert.Null(shove);
                    }

                    // What the command leaves of the two: a mace's Topple counts whatever its save, a new round clears them all.
                    left &= shove is null;
                    foreach (var save in r.Events.OfType<SaveRolled>())
                    {
                        counted.Add(save.Target.Value);
                    }

                    if (r.State.Combat is { } fight && before.Combat is { } was)
                    {
                        if (fight.Round != was.Round)
                        {
                            counted.Clear();
                        }

                        left |= fight.CurrentUnit == H && was.CurrentUnit != H;
                        Assert.Equal(left ? 1 : 0, Pools.Current(Shipped, r.State, H, DrivePool));
                    }
                });
            }
        }

        // Coverage only: a change to the draws of the fights may move it.
        string told = string.Join("; ", met.Select(m => $"{m.Key}: {m.Value}"));
        Assert.True(met.Count == 11 && met.Values.All(n => n >= 5), told);
    }

    // What `charge`, taken by the hero on a hit of `target`, may ask, from the squares, the allowance and Topple's count. Press
    // pushes with every weapon, Empower with the warhammer alone.
    private static int[] Expected(GameState s, UnitId target, string weapon, string charge, bool left, bool counted)
    {
        if (!(charge == Press || (charge == Empower && weapon == MomentumKit.Warhammer)) || !left || GridPos.Distance(s.FindUnit(H)!.Pos, s.FindUnit(target)!.Pos) > 1)
        {
            return [0];
        }

        // A mace Topples whom it hits while the count is there, so it leaves the Shove none.
        bool prone = !counted && weapon != Mace && !Dungeon.Core.Conditions.Conditions.HoldsProne(s, target);
        var (n, free) = (Reach(s, target, weapon, charge), Free(s, target));
        return [0, .. prone ? [1] : Array.Empty<int>(), .. free >= n ? [2] : Array.Empty<int>()];
    }

    // How far the push goes: Press 1, a warhammer's 1 more unless a verb moved the target this round, and Empower makes that 2 alone.
    private static int Reach(GameState s, UnitId target, string weapon, string charge) =>
        charge == Empower || weapon == MomentumKit.Warhammer && !GameState.RoundMarked(s, target, RoundKeys.VerbMoved) ? 2 : 1;

    private static int Squares(GameState s, UnitId target, string weapon, string charge, bool farther) =>
        Math.Min(Free(s, target), Reach(s, target, weapon, charge) + (farther ? 1 : 0));

    // The free squares of the field of 7 by 3 straight away from the hero behind `target`.
    private static int Free(GameState s, UnitId target)
    {
        var (hero, at) = (s.FindUnit(H)!.Pos, s.FindUnit(target)!.Pos);
        var (dx, dy) = (Math.Sign(at.X - hero.X), Math.Sign(at.Y - hero.Y));
        for (int n = 0; ; n++)
        {
            at = new GridPos(at.X + dx, at.Y + dy);
            if (at.X is < 0 or > 6 || at.Y is < 0 or > 2 || s.UnitAt(at) is not null)
            {
                return n;
            }
        }
    }

    /// <summary>The preview shows the attack with every charge declined, so Drive Through changes nothing in it.</summary>
    [Theory]
    [InlineData(Longsword)]
    [InlineData(MomentumKit.Warhammer)]
    [InlineData(Greataxe)]
    public void The_preview_is_the_same_with_Drive_Through(string weapon)
    {
        string Shown(string? talent)
        {
            var preview = AbilityUse.Preview(Shipped, MomentumReplayTests.Start(weapon, 1, Made(talent)), H, "act.attack", new UnitsTarget([F]));
            Assert.Equal(CommandError.None, preview.Error); // two refusals would be equal too
            return System.Text.Json.JsonSerializer.Serialize(preview);
        }

        Assert.Equal(Shown(null), Shown(Drive));
    }
}
