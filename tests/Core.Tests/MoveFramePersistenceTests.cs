using System.Collections.Immutable;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Xunit;
using static Dungeon.Core.Tests.Fixtures;

namespace Dungeon.Core.Tests;

// The classes share their names with their namespaces, so name them explicitly inside this namespace.
using Conditions = Dungeon.Core.Conditions.Conditions;
using Effects = Dungeon.Core.Effects.Effects;

/// <summary>
/// M1-14b Task 6 (plan calls 7 and 8): the suspended step (<see cref="GameState.Moving"/>) saves, loads and digests, and
/// its rules-free structure is checked on load (<c>GameState.CheckRunState</c>); the rules-dependent part throws when the
/// decision is answered. Unless a test says otherwise P1 (the hero) at (3,2) is a Hidden <c>always</c> holder, P2 at
/// (3,1) holds the fixture "ask me" opportunity attack, E3 (Guarded) steps W from (2,2) to (1,2) on its turn, and P4 far
/// off holds a conditionEnded watcher that marks it: P1's attack ends its Hidden, which the frame holds while P2 is asked.
/// </summary>
public class MoveFramePersistenceTests
{
    private static readonly UnitId P1 = new(1);
    private static readonly UnitId P2 = new(2);
    private static readonly UnitId P3 = new(3);
    private static readonly UnitId E3 = new(3);
    private static readonly UnitId P4 = new(4);
    private static readonly UnitId E4 = new(4);
    private static readonly UnitId P5 = new(5);

    private const string Oa = AbilityFixtures.OpportunityAttack;
    private const string OaAsk = "test.oa_ask";
    private const string Guarded = AbilityFixtures.Guarded;
    private const string Watch = "test.watch";
    private const string Mark = "test.mark";

    private static RulesContext R => OpportunityAttackTests.R;

    private static readonly GridMap Open = GridMap.Parse(".........", ".........", ".........", ".........", ".........", ".........");

    private static GridPos P(int x, int y) => new(x, y);

    private static ImmutableArray<string> Sorted(string[] abilities) => [.. abilities.OrderBy(a => a, StringComparer.Ordinal)];

    private static Unit Hero(int id, int x, int y, params string[] abilities) => U(id, x, y) with { Abilities = Sorted(abilities) };

    private static Unit Foe(int id, int x, int y, int hp, params string[] abilities) =>
        new(new UnitId(id), P(x, y), Faction.Enemy, [], EnemyStats, hp) { Abilities = Sorted(abilities) };

    // The units in a fight in id order, `first`'s turn, P1 the hero.
    private static GameState Fight(UnitId first, params Unit[] units)
    {
        var s = GameState.Create(Open, [.. units], 7, hero: P1);
        var order = s.Units.Select(u => u.Id).ToImmutableArray();
        return s with { Combat = new CombatState(order, order.IndexOf(first), 1), Step = ClockStep.Act, Phase = 5 };
    }

    private static GameState With(GameState s, UnitId unit, string effect) =>
        Effects.Apply(s, effect, unit, new EffectSource(unit));

    private static GameState Hidden(GameState s, UnitId unit) =>
        Conditions.Insert(R, s, Catalogue.Hidden, unit, new EffectSource(unit), ConditionInsert.None).Next;

    private static GameState Scene()
    {
        var s = Fight(E3, Hero(1, 3, 2, Oa), Hero(2, 3, 1, OaAsk), Foe(3, 2, 2, 40), Hero(4, 7, 5));
        return Hidden(With(With(s, E3, Guarded), P4, Watch), P1);
    }

    private static StepResult Ok(GameState s, Command c)
    {
        var r = Engine.Apply(s, c, R);
        Assert.True(r.Ok, r.Error.ToString());
        return r;
    }

    private static MoveCommand Step(UnitId mover) => new(mover, Direction.W);

    private static AnswerDecisionCommand Answer(GameState s, bool take) => new(s.Pending!.Id, take ? Resolution.Take : Resolution.Decline);

    // The scene asked: P2 holds the decision, the frame holds P1's Hidden end.
    private static GameState Asked() => Ok(Scene(), Step(E3)).State;

    private static void Check(GameState s) =>
        GameState.CheckRunState(s.Units, s.Hero, s.Combat, s.Ended, s.NextEventSeq, s.Pending, s.Resolution, s.Moving, s.Items);

    private static GameState WithUnit(GameState s, UnitId id, Func<Unit, Unit> change)
    {
        var u = s.FindUnit(id)!;
        return s with { Units = s.Units.SetItem(s.Units.IndexOf(u), change(u)) };
    }

    // An event as text; a damage roll holds an array, so it is spelled out.
    private static string Text(GameEvent e) => e is DamageRolled d
        ? $"DamageRolled {d.Target.Value} {d.Roll.Crit} {string.Join(";", d.Roll.Parts.Select(p => p.ToString()))}"
        : e.ToString()!;

    private static string[] Texts(IEnumerable<GameEvent> events) => [.. events.Select(Text)];

    // --- Round trip ---

    [Fact]
    public void A_pending_move_frame_saves_loads_and_resumes_to_the_same_result()
    {
        var asked = Asked();
        var frame = asked.Moving!;
        Assert.Equal((E3, Direction.W, false, P2, OaAsk), (frame.Mover, frame.Dir, frame.Drag, frame.Reactor, frame.Candidate));
        var ended = Assert.Single(frame.Held);
        Assert.Equal(new ConditionEnded(((ConditionEnded)ended).Seq, Catalogue.Hidden, P1, ((ConditionEnded)ended).Reason), ended);

        var json = Snapshot.Save(asked);
        Assert.Contains("\"moving\":{\"mover\":3,\"dir\":\"W\",\"drag\":false,\"reactor\":2,\"candidate\":\"test.oa_ask\",\"held\":[{\"type\":\"conditionEnded\",\"unit\":1,", json);
        var loaded = Snapshot.Load(json);
        Assert.Equal(json, Snapshot.Save(loaded));
        Assert.Equal(StateDigest.Of(asked), StateDigest.Of(loaded));
        Assert.Equal(frame.Held.ToArray(), loaded.Moving!.Held.ToArray());
        Assert.Null(loaded.Resolution);

        foreach (bool take in new[] { false, true })
        {
            var live = Ok(asked, Answer(asked, take));
            var resumed = Ok(loaded, Answer(loaded, take));
            Assert.Equal(Snapshot.Save(live.State), Snapshot.Save(resumed.State));
            Assert.Equal(StateDigest.Of(live.State), StateDigest.Of(resumed.State));
            Assert.Equal(Texts(live.Events), Texts(resumed.Events));

            // The held Hidden end dispatched once, after the step: P4 is marked once.
            Assert.Null(resumed.State.Moving);
            Assert.Single(resumed.Events.OfType<EffectApplied>(), e => e.EffectId == Mark && e.Holder == P4);
        }
    }

    [Fact]
    public void A_new_frame_defaults_to_Leave() =>
        Assert.Equal(MovePhase.Leave, new MoveFrame(E3, Direction.W, false, P2, OaAsk, []).Phase);

    // M1-16d-2 Task 1 (lead's call 1): a hand-made Enter frame. E3 has stepped W onto (1,2) and holds the turn; P2, a party
    // reactor with its reaction unused, is asked about Receive, which it holds as no ability; the decision is on P2's square.
    private static GameState Entered()
    {
        var asked = Asked();
        var s = WithUnit(asked, E3, u => u with { Pos = P(1, 2) });
        return s with { Moving = asked.Moving! with { Phase = MovePhase.Enter, Candidate = VerbIds.Receive, Held = [] } };
    }

    [Fact]
    public void An_enter_frame_round_trips()
    {
        var entered = Entered();
        Check(entered);
        var frame = entered.Moving!;
        Assert.DoesNotContain(VerbIds.Receive, entered.FindUnit(P2)!.Abilities);
        Assert.Equal(P(1, 2), entered.FindUnit(E3)!.Pos);
        Assert.Equal(entered.FindUnit(P2)!.Pos, entered.Pending!.Source);

        var json = Snapshot.Save(entered);
        Assert.Contains("\"phase\":\"Enter\"", json);
        Assert.Contains("\"candidate\":\"verb.receive\",\"held\":[],\"phase\":\"Enter\"}", json);
        var loaded = Snapshot.Load(json);
        var back = loaded.Moving!;
        Assert.Equal(
            (frame.Mover, frame.Dir, frame.Drag, frame.Reactor, frame.Candidate, frame.Phase),
            (back.Mover, back.Dir, back.Drag, back.Reactor, back.Candidate, back.Phase));
        Assert.Empty(back.Held);
        Assert.Equal(StateDigest.Of(entered), StateDigest.Of(loaded));
        Assert.Equal(json, Snapshot.Save(loaded));
    }

    [Fact]
    public void The_move_frame_changes_the_digest()
    {
        var asked = Asked();
        var f = asked.Moving!;
        var variants = new[]
        {
            asked with { Moving = null },
            asked,
            asked with { Moving = f with { Mover = P1 } },
            asked with { Moving = f with { Dir = Direction.N } },
            asked with { Moving = f with { Drag = true } },
            asked with { Moving = f with { Reactor = P4 } },
            asked with { Moving = f with { Candidate = Oa } },
            asked with { Moving = f with { Held = [] } },
            asked with { Moving = f with { Held = [.. f.Held, .. f.Held] } },
            asked with { Moving = f with { Phase = MovePhase.Enter, Candidate = VerbIds.Receive } },
        };
        var digests = variants.Select(StateDigest.Of).ToArray();
        Assert.Equal(digests.Length, digests.Distinct().Count());

        // A frame with uninitialised held events is refused, as a suspended use's is.
        var unset = asked with { Moving = f with { Held = default } };
        Assert.Throws<ArgumentException>(() => StateDigest.Of(unset));
        Assert.Throws<InvalidOperationException>(() => Snapshot.Save(unset));
    }

    // --- Load-time invariants ---

    [Fact]
    public void Bad_move_frames_are_format_errors()
    {
        var asked = Asked();
        var f = asked.Moving!;
        var combat = asked.Combat!;
        var pending = asked.Pending!;
        var strike = Engine.Apply(HeldEventsTests.AskFight(), HeldEventsTests.StrikeBoth, AbilityFixtures.HeldRules).State.Resolution!;

        var cases = new (string Name, GameState State)[]
        {
            ("both frames set", asked with { Resolution = strike }),
            ("no pending decision", asked with { Pending = null }),
            ("out of combat", asked with { Combat = null }),
            ("before round 1", asked with { Combat = combat with { Current = 0, BeforeRound1 = true } }),
            ("unknown direction", asked with { Moving = f with { Dir = (Direction)99 } }),
            ("the mover gone", asked with { Moving = f with { Mover = new UnitId(99) } }),
            ("the mover not on its turn", asked with { Combat = combat with { Current = 0 } }),
            ("the mover's turn vacated", asked with { Combat = combat with { TurnVacated = true } }),
            ("the reactor gone", asked with { Moving = f with { Reactor = new UnitId(99) } }),
            ("the reactor not party", asked with { Moving = f with { Reactor = E3 } }),
            ("the reactor of the mover's faction", asked with { Moving = f with { Mover = P1 }, Combat = combat with { Current = 0 } }),
            ("the reaction used", WithUnit(asked, P2, u => u with { Budget = u.Budget with { ReactionUsed = true } })),
            ("the candidate not held", asked with { Moving = f with { Candidate = Oa } }),
            ("the candidate not a content id", asked with { Moving = f with { Candidate = "Not An Id" } }),
            ("the decision off the reactor's square", asked with { Pending = pending with { Source = P(0, 0) } }),
            ("the decision naming another unit", asked with { Pending = pending with { Unit = P1, Source = P(3, 2) } }),
            ("a bad held event", asked with { Moving = f with { Held = [new ConditionEnded(0, Catalogue.Hidden, P1, ConditionEndReason.Triggered)] } }),

            // M1-16d-2 Task 1 (lead's call 1): the phase is defined, and Enter if and only if the candidate is Receive. In the
            // last row P2 holds verb.receive, so only the explicit Leave refusal can throw.
            ("unknown phase", asked with { Moving = f with { Phase = (MovePhase)99 } }),
            ("Enter with the OA candidate", asked with { Moving = f with { Phase = MovePhase.Enter } }),
            ("Leave with Receive", WithUnit(asked, P2, u => u with { Abilities = Sorted([.. u.Abilities, VerbIds.Receive]) }) with { Moving = f with { Candidate = VerbIds.Receive } }),

            // M1-16e-4 Task 6 (lead's call 13): an Enter frame may ask about Kiter's Step, a Leave frame never. P2 holds the
            // id, so only the explicit Leave refusal can throw.
            ("Leave with Kiter's Step", LeaveKiter(asked)),
        };

        foreach (var (name, s) in cases)
        {
            var thrown = Assert.Throws<ArgumentException>(() => Check(s));
            Assert.True(thrown.ParamName == "moving", $"{name}: {thrown.Message}");
            Assert.True(Throws<SnapshotFormatException>(() => Snapshot.Load(Snapshot.Save(s))), name);
        }

        Assert.Contains(
            "a Leave frame cannot ask about 'prop.kiters_step'",
            Assert.Throws<ArgumentException>(() => Check(LeaveKiter(asked))).Message,
            StringComparison.Ordinal);

        // An uninitialised held list, and a held event the save cannot carry.
        Assert.Equal("moving", Assert.Throws<ArgumentException>(() => Check(asked with { Moving = f with { Held = default } })).ParamName);
        var json = Snapshot.Save(asked);
        var held = json[json.IndexOf("\"held\":[{\"type\":\"conditionEnded\"", StringComparison.Ordinal)..];
        held = held[..(held.IndexOf(']') + 1)];
        Assert.Throws<SnapshotFormatException>(() => Snapshot.Load(json.Replace(held, "\"held\":[{\"type\":\"unitStood\",\"unit\":1}]")));
        Assert.Throws<SnapshotFormatException>(() => Snapshot.Load(json.Replace(held, "\"held\":[null]")));
        Assert.Throws<SnapshotFormatException>(() => Snapshot.Load(json.Replace("\"dir\":\"W\"", "\"dir\":\"99\"")));
        Assert.Contains("\"phase\":\"Leave\"", json);
        Assert.Throws<SnapshotFormatException>(() => Snapshot.Load(json.Replace("\"phase\":\"Leave\"", "\"phase\":\"Sideways\"")));

        // The sound frame passes, and so does an Enter frame asking about verb.receive, which the reactor holds as no
        // ability (M1-16d-2 Task 1).
        Check(asked);
        var entered = asked with { Moving = f with { Phase = MovePhase.Enter, Candidate = VerbIds.Receive } };
        Assert.DoesNotContain(VerbIds.Receive, entered.FindUnit(P2)!.Abilities);
        Check(entered);
        Assert.Equal(MovePhase.Enter, Snapshot.Load(Snapshot.Save(entered)).Moving!.Phase);

        // M1-16e-4 Task 6 (lead's call 13; Critic B1): an Enter frame asking about Kiter's Step passes, though P2 holds no
        // Kiter item: the load checks structure only, and the answer re-checks the rest.
        var kiter = KiterEntered(asked);
        Assert.Null(ItemPools.HeldPayer(R, kiter, P2, kiter.FindUnit(P2)!.ActiveSet, PropertyRules.KitersStepId));
        Check(kiter);
        var loadedKiter = Snapshot.Load(Snapshot.Save(kiter));
        Assert.Equal((MovePhase.Enter, PropertyRules.KitersStepId), (loadedKiter.Moving!.Phase, loadedKiter.Moving.Candidate));
    }

    // The asked scene's frame as a Leave frame asking about Kiter's Step, P2 holding the id as an ability.
    private static GameState LeaveKiter(GameState asked) =>
        WithUnit(asked, P2, u => u with { Abilities = Sorted([.. u.Abilities, PropertyRules.KitersStepId]) })
            with { Moving = asked.Moving! with { Candidate = PropertyRules.KitersStepId } };

    // The asked scene's frame as an Enter frame asking about Kiter's Step on E3's step E: the rebuilt start is (1,2), at
    // distance 2 from P2 at (3,1), and E3 on (2,2) is next to P2.
    private static GameState KiterEntered(GameState asked) =>
        asked with { Moving = asked.Moving! with { Phase = MovePhase.Enter, Candidate = PropertyRules.KitersStepId, Dir = Direction.E } };

    private static bool Throws<T>(Action act)
        where T : Exception
    {
        try
        {
            act();
            return false;
        }
        catch (T)
        {
            return true;
        }
    }

    [Fact]
    public void A_save_missing_moving_is_a_format_error()
    {
        foreach (var s in new[] { Scene(), Asked() })
        {
            var json = Snapshot.Save(s);
            // Version 14 writes the inventory after it (M1-15a plan call 3).
            int start = json.IndexOf("\"moving\":", StringComparison.Ordinal);
            var moving = json[start..json.IndexOf(",\"items\":", start, StringComparison.Ordinal)];
            Assert.Equal(s.Moving is null, moving == "\"moving\":null");
            Assert.Contains("," + moving + ",\"items\":", json);
            Assert.Throws<SnapshotFormatException>(() => Snapshot.Load(json.Replace("," + moving, string.Empty)));
        }

        // Each of the frame's fields is required too.
        var asked = Snapshot.Save(Asked());
        foreach (var field in new[] { "\"mover\":3,", "\"dir\":\"W\",", "\"drag\":false,", "\"reactor\":2,", "\"candidate\":\"test.oa_ask\"," })
        {
            Assert.Contains(field, asked);
            Assert.Throws<SnapshotFormatException>(() => Snapshot.Load(asked.Replace(field, string.Empty)));
        }

        // M1-16d-2 Task 1: the phase is the frame's last field, so its leading comma goes with it and the JSON stays valid.
        Assert.Contains(",\"phase\":\"Leave\"}", asked);
        Assert.Throws<SnapshotFormatException>(() => Snapshot.Load(asked.Replace(",\"phase\":\"Leave\"", string.Empty)));
    }

    // --- The rules-dependent part, checked on the answer ---

    [Fact]
    public void A_resumed_frame_whose_candidate_is_not_a_leaveZone_reaction_throws()
    {
        // P2 also holds a ward, and a hand-edited frame asks about it: the load takes it (the structure is sound), the
        // answer refuses it.
        var asked = Asked();
        var ward = WithUnit(asked, P2, u => u with { Abilities = Sorted([.. u.Abilities, AbilityFixtures.ShieldWard]) });
        ward = ward with { Moving = ward.Moving! with { Candidate = AbilityFixtures.ShieldWard } };
        var loaded = Snapshot.Load(Snapshot.Save(ward));
        Assert.Equal(AbilityFixtures.ShieldWard, loaded.Moving!.Candidate);
        foreach (bool take in new[] { false, true })
        {
            Assert.Throws<InvalidOperationException>(() => Engine.Apply(loaded, Answer(loaded, take), R));
        }

        // The reactor no longer in the zone: P2 moved off to (3,0), its decision with it.
        var away = WithUnit(asked, P2, u => u with { Pos = P(3, 0) });
        away = away with { Pending = away.Pending! with { Source = P(3, 0) } };
        Assert.Throws<InvalidOperationException>(() => Engine.Apply(Snapshot.Load(Snapshot.Save(away)), Answer(away, false), R));

        // The mover exempt: E3 has Disengaged.
        var exempt = WithUnit(asked, E3, u => u with { Budget = u.Budget with { Disengaged = true } });
        Assert.Throws<InvalidOperationException>(() => Engine.Apply(Snapshot.Load(Snapshot.Save(exempt)), Answer(exempt, true), R));

        // M1-16d-1 Task 6 (lead's call 1; Review Focus 5): the resumed reactor is re-checked through Threat.Provokes and
        // the step through CheckMove, on both answers. The hand-edited states are answered as they stand.
        void Refused(GameState s, string? message = null)
        {
            foreach (bool take in new[] { false, true })
            {
                var thrown = Assert.Throws<InvalidOperationException>(() => Engine.Apply(s, Answer(s, take), R));
                if (message is not null)
                {
                    Assert.Contains(message, thrown.Message, StringComparison.Ordinal);
                }
            }
        }

        // Pin: passes at HEAD (Task 3's Provokes). The reactor is the unit the step drags: E3 grapples P2 (beside it), and
        // the frame drags. The control: the same state with an undragged frame resumes.
        var (_, grappled, outcome, _) = Conditions.Run(
            R, asked, new ConditionApplication(Catalogue.Grappled, P2, new EffectSource(E3), ConditionEntry.SkillAction));
        Assert.Equal(ConditionOutcomeKind.Applied, outcome.Kind);
        Ok(grappled, Answer(grappled, take: false));
        Refused(grappled with { Moving = grappled.Moving! with { Drag = true } }, "does not provoke");

        // Pin: passes at HEAD (Task 3's Provokes). The reactor at 0 HP.
        Refused(WithUnit(asked, P2, u => u with { Hp = 0 }), "does not provoke");

        // Pin: passes at HEAD (Task 3's Provokes). The reactor of the mover's faction (hand-edited).
        Refused(WithUnit(asked, P2, u => u with { Faction = Faction.Enemy }), "does not provoke");

        // The step no longer legal: P4 now stands on (1,2), the square the step reaches. Before Task 6 the walk went on and
        // the throw came from Step's re-check; now the resume refuses the frame.
        var blocked = WithUnit(asked, P4, u => u with { Pos = P(1, 2) });
        Assert.Equal(P(1, 2), E3Pos(blocked).Step(Direction.W));
        Refused(blocked, "can no longer be taken");

        // Pin: passes at HEAD (Task 3's Provokes). The reactor no longer provokes: E3 now at (4,0), so its square and the
        // square W of it, (3,0), are both next to P2 at (3,1).
        Refused(WithUnit(asked, E3, u => u with { Pos = P(4, 0) }), "does not provoke");
    }

    private static GridPos E3Pos(GameState s) => s.FindUnit(E3)!.Pos;

    [Fact]
    public void A_resume_asks_no_provoker_at_or_below_the_reactor()
    {
        // Pin: passes at HEAD (Engine.cs ResolveMoveReaction's id filter); it guards the filter through Task 6's rewrite.
        // P1 (3,1) holds the always record set to never, P2 (3,2) the ask-me one, P3 (3,3) the always one; E4 (Guarded,
        // 40 HP) steps W from (2,2), leaving all three zones. P1 provokes but does not fire, and P2 is asked.
        var start = Fight(
            E4,
            Hero(1, 3, 1, Oa) with { Reactions = [new ReactionSetting(Oa, ReactionMode.Never)] },
            Hero(2, 3, 2, OaAsk),
            Hero(3, 3, 3, Oa),
            Foe(4, 2, 2, 40));
        start = With(start, E4, Guarded);
        Assert.Equal([P1, P2, P3], Queries.Provokers(R, start, E4, Direction.W, false).ToArray());

        var asked = Ok(start, Step(E4)).State;
        Assert.Equal(P2, asked.Moving!.Reactor);
        Assert.False(asked.FindUnit(P1)!.Budget.ReactionUsed);

        // P1's override hand-edited to always while the step is suspended: the resume still asks no provoker at or below
        // P2.
        var edited = WithUnit(asked, P1, u => u with { Reactions = [new ReactionSetting(Oa, ReactionMode.Always)] });
        Assert.Equal(ReactionMode.Always, Reactions.Mode(R, edited, P1, Oa));
        var r = Ok(edited, Answer(edited, take: false));
        Assert.Equal([P3], r.Events.OfType<OpportunityAttacked>().Select(e => e.Reactor).ToArray());
        Assert.False(r.State.FindUnit(P1)!.Budget.ReactionUsed);
        Assert.Equal(new UnitMoved(E4, P(2, 2), P(1, 2)), Assert.Single(r.Events.OfType<UnitMoved>()));
    }

    // --- The held set ---

    [Fact]
    public void The_move_frame_held_set_is_the_suspended_use_held_set()
    {
        var asked = Asked();
        var frame = asked.Moving!;
        GameState Holding(GameEvent e) => asked with { Moving = frame with { Held = [e] } };

        // What Provoke holds in 14b: the Hidden end of an attacking reactor (Task 5's report), within the set.
        Assert.All(frame.Held, e => Assert.IsType<ConditionEnded>(e));

        // Not held, as for a suspended use: Stand and Escape are commands, and so is a use that heals with Grim Resolve, which
        // raises UnitStood too (M1-21b). None runs inside a walk, and the heal never suspends: it has no resolve and no damage
        // (AbilityRules.CheckHeal). A step that lets a heal ask a question must add UnitStood to the held set.
        foreach (var e in new GameEvent[] { new UnitStood(P1, StandRoute.Movement), new GrappleEscaped(P1, E3) })
        {
            var s = Holding(e);
            Assert.Throws<ArgumentException>(() => Check(s));
            Assert.Throws<InvalidOperationException>(() => Snapshot.Save(s));
            Assert.Throws<ArgumentException>(() => StateDigest.Of(s));
        }

        // Every other core rule event is in the held set: validated, saved, loaded and digested. An opportunity attack
        // starts no fight and no turn, so the excluded events cannot reach a move frame either. A new rule event must join
        // the held set or this exclusion list.
        var excluded = new[] { typeof(CombatStarted), typeof(TurnStarted), typeof(TurnEnded), typeof(UnitStood), typeof(GrappleEscaped) };
        var samples = new GameEvent[]
        {
            new AbilityResolved(P2, AbilityFixtures.TwoStrike),
            new ConditionApplied(4, "cond.prone", P1, new EffectSource(P2), 1, true),
            new ConditionEnded(4, "cond.prone", P1, ConditionEndReason.Triggered),
            new UnitDied(P1, new GridPos(0, 1)),
            new UnitMoved(P2, new GridPos(2, 1), new GridPos(3, 1)),
            new TurnStartLost(P1, 1),
        };
        foreach (var rule in RuleEvents.Core.Where(r => !excluded.Contains(r.EventType)))
        {
            var sample = samples.SingleOrDefault(e => e.GetType() == rule.EventType);
            Assert.True(sample is not null, $"Rule event {rule.Id} ({rule.EventType.Name}) is neither held nor excluded.");
            var s = Holding(sample);
            Check(s);
            Assert.Equal([sample], Snapshot.Load(Snapshot.Save(s)).Moving!.Held.ToArray());
            Assert.NotEqual(StateDigest.Of(asked), StateDigest.Of(s));
        }
    }

    // --- Two asks in one step (controller ruling R3) ---

    [Fact]
    public void A_second_ask_in_the_same_step_carries_the_held_events_and_they_dispatch_once()
    {
        // A = P1 at (3,1), Hidden, on always; B = P2 at (3,2) and C = P3 at (3,3) on "ask me"; E4 (Guarded, 40 HP) steps
        // W from (2,2), leaving all three zones; P5 far off holds the conditionEnded watcher.
        var start = Fight(E4, Hero(1, 3, 1, Oa), Hero(2, 3, 2, OaAsk), Hero(3, 3, 3, OaAsk), Foe(4, 2, 2, 40), Hero(5, 7, 5));
        start = Hidden(With(With(start, E4, Guarded), P5, Watch), P1);

        var first = Ok(start, Step(E4));
        var hiddenEnded = Assert.Single(first.Events.OfType<ConditionEnded>(), e => e.Holder == P1 && e.ConditionId == Catalogue.Hidden);
        Assert.Equal(P2, first.State.Moving!.Reactor);
        Assert.Equal([hiddenEnded], first.State.Moving.Held.ToArray());

        // Decline B: the walk reaches C, which is asked; the second frame carries A's held end.
        var second = Ok(first.State, Answer(first.State, take: false));
        Assert.IsType<DecisionRequested>(second.Events[^1]);
        Assert.Equal(P3, second.State.Moving!.Reactor);
        Assert.Equal(P3, second.State.Pending!.Unit);
        Assert.Equal([hiddenEnded], second.State.Moving.Held.ToArray());
        Assert.DoesNotContain(second.Events, e => e is EffectApplied or UnitMoved or ConditionEnded);

        // Saved and loaded, it is still there.
        var loaded = Snapshot.Load(Snapshot.Save(second.State));
        Assert.Equal([hiddenEnded], loaded.Moving!.Held.ToArray());
        Assert.Equal(StateDigest.Of(second.State), StateDigest.Of(loaded));

        foreach (bool take in new[] { false, true })
        {
            var r = Ok(loaded, Answer(loaded, take));
            Assert.Null(r.State.Moving);
            Assert.Null(r.State.Pending);
            var marked = Assert.Single(r.Events.OfType<EffectApplied>(), e => e.EffectId == Mark);
            Assert.Equal(P5, marked.Holder);
            int moved = r.Events.IndexOf(Assert.Single(r.Events.OfType<UnitMoved>()));
            Assert.True(r.Events.IndexOf(marked) > moved);
            Assert.DoesNotContain(r.Events, e => e is ConditionEnded);
            Assert.Single(r.State.Effects, e => e.EffectId == Mark && e.Holder == P5);
            Assert.Equal(take, r.State.FindUnit(P3)!.Budget.ReactionUsed);
            Assert.False(r.State.FindUnit(P2)!.Budget.ReactionUsed);
        }
    }

    // --- M1-16d-2 Task 7: the Enter frame (lead's calls 2 and 28; Review Focus 2) ---
    //
    // On the weapon fixtures' rules: P1 (the hero, a pike, Strength 1) at (2,2), its Receive on ask me; E2 (a tough foe)
    // at (5,2) steps W to (4,2) on its turn, entering P1's reach from distance 3, and P1 is asked (an Enter frame).

    private static readonly UnitId E2 = new(2);
    private const string Pike = "item.weapon.pike";
    private static readonly RulesContext WR = WeaponFixtures.Rules();

    private static GameState EnterScene(params Unit[] extra)
    {
        var s = GameState.Create(
            Open, [WeaponFixtures.Hero(1, 2, 2, str: 1), WeaponFixtures.ToughFoe(2, 5, 2), .. extra], 7, hero: P1);
        s = WeaponFixtures.InFight(WeaponFixtures.Arm(WR, s, P1, Pike), [E2, P1, .. extra.Select(u => u.Id)]);
        var set = Engine.Apply(s, new SetReactionPolicyCommand(P1, VerbIds.Receive, ReactionMode.AskMe), WR);
        Assert.True(set.Ok, set.Error.ToString());
        return set.State;
    }

    private static GameState EnterAsked(GameState s, MoveCommand move)
    {
        var r = Engine.Apply(s, move, WR);
        Assert.True(r.Ok, r.Error.ToString());
        Assert.Equal((MovePhase.Enter, P1), (r.State.Moving?.Phase, r.State.Moving?.Reactor));
        return r.State;
    }

    private static readonly MoveCommand EnterWest = new(E2, Direction.W);

    [Fact]
    public void An_enter_frame_saves_loads_and_resumes_to_the_same_result()
    {
        var asked = EnterAsked(EnterScene(), EnterWest);
        var json = Snapshot.Save(asked);
        Assert.Contains("\"candidate\":\"verb.receive\",\"held\":[{\"type\":\"unitMoved\"", json);
        Assert.Contains(",\"phase\":\"Enter\"}", json);
        var loaded = Snapshot.Load(json);
        Assert.Equal(json, Snapshot.Save(loaded));
        Assert.Equal(StateDigest.Of(asked), StateDigest.Of(loaded));
        Assert.Equal(MovePhase.Enter, loaded.Moving!.Phase);

        foreach (bool take in new[] { false, true })
        {
            var live = Engine.Apply(asked, Answer(asked, take), WR);
            var resumed = Engine.Apply(loaded, Answer(loaded, take), WR);
            Assert.True(live.Ok, live.Error.ToString());
            Assert.True(resumed.Ok, resumed.Error.ToString());
            Assert.Equal(Snapshot.Save(live.State), Snapshot.Save(resumed.State));
            Assert.Equal(StateDigest.Of(live.State), StateDigest.Of(resumed.State));
            Assert.Equal(Texts(live.Events), Texts(resumed.Events));

            // Carry (a): the loaded Enter frame resumes through the Enter branch, never the Leave path (which would refuse
            // verb.receive as no leaveZone reaction, or step again): no step, no opportunity attack, and the take is a
            // Receive.
            Assert.DoesNotContain(resumed.Events, e => e is UnitMoved or OpportunityAttacked);
            Assert.Equal(take, resumed.Events.Contains(new ReactionTaken(P1, VerbIds.Receive)));
            Assert.Equal(P(4, 2), resumed.State.FindUnit(E2)!.Pos);
            Assert.Null(resumed.State.Moving);
            Assert.Null(resumed.State.Pending);
        }
    }

    [Fact]
    public void A_resumed_enter_frame_whose_reactor_no_longer_receives_throws()
    {
        var asked = EnterAsked(EnterScene(), EnterWest);
        var f = asked.Moving!;

        // The drag scene: E2 grapples the party P3 at (6,2) and drags it W; P3 follows onto (5,2), the step's start.
        var dragScene = EnterScene(WeaponFixtures.Hero(3, 6, 2));
        var (_, grappled, outcome, _) = Conditions.Run(
            WR, dragScene, new ConditionApplication(Catalogue.Grappled, P3, new EffectSource(E2), ConditionEntry.SkillAction));
        Assert.Equal(ConditionOutcomeKind.Applied, outcome.Kind);
        var dragged = EnterAsked(grappled, new MoveCommand(E2, Direction.W, Drag: true));
        Assert.Equal(P(5, 2), dragged.FindUnit(P3)!.Pos);

        // The positive controls: both sound frames resume on either answer.
        foreach (var sound in new[] { asked, dragged })
        {
            foreach (bool take in new[] { false, true })
            {
                var r = Engine.Apply(sound, Answer(sound, take), WR);
                Assert.True(r.Ok, r.Error.ToString());
            }
        }

        var cases = new (string Name, GameState State)[]
        {
            // The reactor's pike now in its spare set: no Receive weapon.
            ("the pike in the spare set", WithUnit(asked, P1, u => u with { ActiveSet = WeaponSetId.B })),

            // E2 now on (3,2): the rebuilt start (4,2) is inside P1's zone, so the step did not enter from outside.
            ("the start inside the zone", WithUnit(asked, E2, u => u with { Pos = P(3, 2) })),

            // The mover exempt.
            ("the mover Disengaged", WithUnit(asked, E2, u => u with { Budget = u.Budget with { Disengaged = true } })),

            // E2 now on the west edge (0,2), inside P1's reach-2 zone, and the frame's step E: the rebuilt start (-1,2) is
            // off the map. Only the walkable check stands between the resume and reading that square.
            ("the start off the map", WithUnit(asked, E2, u => u with { Pos = P(0, 2) }) with { Moving = f with { Dir = Direction.E } }),

            // The rebuilt start (5,2) is a wall.
            ("the start a wall", asked with { Map = asked.Map.With(P(5, 2), Tile.Wall) }),

            // A drag with no held unit.
            ("a drag holding no unit", asked with { Moving = f with { Drag = true } }),

            // A drag whose held unit is not on the rebuilt start: P3 now on (5,3).
            ("the held unit off the start", WithUnit(dragged, P3, u => u with { Pos = P(5, 3) })),
        };

        Assert.Equal(P(-1, 2), P(0, 2).Step(Direction.E.Opposite()));
        Assert.False(asked.Map.InBounds(P(-1, 2)));
        Assert.True(Threat.InZone(WR, asked, asked.FindUnit(P1)!, P(0, 2)));
        foreach (var (name, s) in cases)
        {
            foreach (bool take in new[] { false, true })
            {
                var thrown = Record.Exception(() => Engine.Apply(s, Answer(s, take), WR));
                Assert.True(
                    thrown?.GetType() == typeof(InvalidOperationException),
                    $"{name} ({(take ? "take" : "decline")}): {thrown?.GetType().Name ?? "no exception"}: {thrown?.Message}");
            }
        }

        // Check 1: the sound frame answered under rules where verb.receive is inert (its wave moved to M2, which gives no
        // hook).
        var inert = RulesContext.Create(
            ItemFixtures.RepositoryWith(
                ("items/verbs.json", t => t
                .Replace("{\"id\": \"verb.receive\", \"kind\": \"guard\", \"wave\": \"M1\"", "{\"id\": \"verb.receive\", \"kind\": \"guard\", \"wave\": \"M2\"", StringComparison.Ordinal)
                .Replace(", \"hook\": \"hook.verb.receive\"", string.Empty, StringComparison.Ordinal)),
                ClassRecordKit.Swap("classes/empower.json", "\"verb.receive\", \"wave\": \"M1\"", "\"verb.receive\", \"wave\": \"M2\"")), // a line has its verb's wave
            pools: AbilityFixtures.PoolTable,
            items: [.. ItemFixtures.All, WeaponFixtures.Wand]);
        Assert.True(Waves.IsInert(inert.FindVerb(VerbIds.Receive)!.Wave));
        foreach (bool take in new[] { false, true })
        {
            var thrown = Record.Exception(() => Engine.Apply(asked, Answer(asked, take), inert));
            Assert.True(thrown?.GetType() == typeof(InvalidOperationException), $"inert verb: {thrown?.GetType().Name}: {thrown?.Message}");
            Assert.Contains("built reaction verb", thrown!.Message, StringComparison.Ordinal);
        }
    }
    // --- M1-16e-4 Task 6: the Kiter's Step frame (lead's call 13; Critic B1; Review Focus 1) ---

    [Fact]
    public void A_resumed_Kiter_frame_whose_reactor_holds_no_Kiter_item_throws()
    {
        // The frame loads (structure only), and the answer re-runs the whole offer: P2 is party, unused, alive and ungated,
        // E3 stepped from (1,2) (walkable, distance 2 from P2) to (2,2) (distance 1), so only the missing payer fails it.
        var kiter = KiterEntered(Asked());
        Assert.True(kiter.Map.IsWalkable(P(1, 2)));
        Assert.Equal((2, 1), (GridPos.Distance(P(1, 2), P(3, 1)), GridPos.Distance(E3Pos(kiter), P(3, 1))));
        var loaded = Snapshot.Load(Snapshot.Save(kiter));
        foreach (bool take in new[] { false, true })
        {
            var thrown = Record.Exception(() => Engine.Apply(loaded, Answer(loaded, take), R));
            Assert.True(thrown?.GetType() == typeof(InvalidOperationException), $"{take}: {thrown?.GetType().Name}: {thrown?.Message}");
            Assert.Contains("is not offered Kiter's Step", thrown!.Message, StringComparison.Ordinal);
        }
    }

    // On the charge fixtures' rules: the archer P1 (Strength 1) at (3,2) holds the Kiter's crossbow in its active main
    // hand, on ask me; the tough foe E2 steps E from (1,2) to (2,2) on its turn and K is asked (an Enter frame).
    private static readonly RulesContext KR = ChargeFixtures.Rules();

    private static GameState KiterAsked()
    {
        var s = GameState.Create(Open, [WeaponFixtures.Hero(1, 3, 2, str: 1), WeaponFixtures.ToughFoe(2, 1, 2)], 7, hero: P1);
        s = ItemFixtures.Seed(KR, s, [(ChargeFixtures.KitersCrossbow, new WeaponSetSlot(P1, WeaponSetId.A, Hand.Main), 1)]).State;
        Assert.False(Weapons.IsStrained(KR, s, P1, KR.FindItem(ChargeFixtures.KitersCrossbow)!));
        s = WeaponFixtures.InFight(s, E2, P1);
        var set = Engine.Apply(s, new SetReactionPolicyCommand(P1, PropertyRules.KitersStepId, ReactionMode.AskMe), KR);
        Assert.True(set.Ok, set.Error.ToString());
        var r = Engine.Apply(set.State, new MoveCommand(E2, Direction.E), KR);
        Assert.True(r.Ok, r.Error.ToString());
        Assert.Equal((MovePhase.Enter, P1, PropertyRules.KitersStepId), (r.State.Moving?.Phase, r.State.Moving?.Reactor, r.State.Moving?.Candidate));
        return r.State;
    }

    [Fact]
    public void A_Kiter_frame_saves_loads_and_resumes_to_the_same_result()
    {
        var asked = KiterAsked();
        var json = Snapshot.Save(asked);
        Assert.Contains("\"candidate\":\"prop.kiters_step\",\"held\":[{\"type\":\"unitMoved\"", json);
        Assert.Contains(",\"phase\":\"Enter\"}", json);
        var loaded = Snapshot.Load(json);
        Assert.Equal(json, Snapshot.Save(loaded));
        Assert.Equal(StateDigest.Of(asked), StateDigest.Of(loaded));

        foreach (bool take in new[] { false, true })
        {
            var live = Engine.Apply(asked, Answer(asked, take), KR);
            var resumed = Engine.Apply(loaded, Answer(loaded, take), KR);
            Assert.True(live.Ok, live.Error.ToString());
            Assert.True(resumed.Ok, resumed.Error.ToString());
            Assert.Equal(Snapshot.Save(live.State), Snapshot.Save(resumed.State));
            Assert.Equal(StateDigest.Of(live.State), StateDigest.Of(resumed.State));
            Assert.Equal(Texts(live.Events), Texts(resumed.Events));

            // The loaded frame resumes through the Kiter branch: the take steps P1 away, the decline moves nobody.
            Assert.Equal(take, resumed.Events.Contains(new ReactionTaken(P1, PropertyRules.KitersStepId)));
            Assert.Equal(take ? P(4, 2) : P(3, 2), resumed.State.FindUnit(P1)!.Pos);
            Assert.Equal(P(2, 2), resumed.State.FindUnit(E2)!.Pos);
            Assert.Null(resumed.State.Moving);
            Assert.Null(resumed.State.Pending);
        }
    }
}
