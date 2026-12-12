using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Xunit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// M1-16c-2 Task 7 (W 7.1 :659, W 7.2 rule 4, W 7.5 step 10; owner answers 4 and 6; lead's calls 13 and 15): a warhammer
/// or sling hit whose verb is on and not declined pushes a target no more than one size larger than the wielder 1 square
/// (<see cref="WeaponAttack.PushSquares"/>), as a verb-sourced part after the record's own forced movement
/// (<see cref="WeaponAttack.StepTenParts"/>), planned once from the wielder's square at step 10. A contributing verb part
/// marks the target verb-moved for the round (a later verb-sourced part on it is dropped) and raises the attack's
/// <see cref="VerbFired"/> at step 15: Applied when the target moved, Blocked when it did not. The Medium hero (1,
/// Strength 2) at (0,0) with a warhammer; the exposed tough foe (2) at (1,0); an ally (3, Strength 2, a warhammer) at
/// (3,0) when asked. In a fight on the hero's turn unless calm.
/// </summary>
public class PushTests
{
    private static readonly UnitId H = new(1);
    private static readonly UnitId F = new(2);
    private static readonly UnitId A2 = new(3);

    private const string Warhammer = "item.weapon.warhammer";
    private const string Sling = "item.weapon.sling";
    private const string Gatebreaker = "item.weapon.gatebreaker";

    private static readonly RulesContext R = RulesWith(
        [OnHitFixture, PushOne, PushTwo, PushThree, AbilityFixtures.Reaction(AbilityFixtures.ShieldWard, ReactionTrigger.AttackRoll, null)],
        ItemFixtures.Repository([.. EffectRecords()]));

    private static readonly GridMap Open = GridMap.Parse(
        "..........",
        "..........",
        "..........");

    /// <summary>A wall at (2,0), right behind the foe.</summary>
    private static readonly GridMap Walled = GridMap.Parse(
        "..#.......",
        "..........",
        "..........");

    // The hero (or `hero`, holding `extra` abilities too) armed with `weapon`, the foe (or `foe`) exposed, the ally when
    // asked. In a fight in the hero, ally, foe order unless calm.
    private static GameState Scene(
        RulesContext rules, ulong seed, string weapon = Warhammer, Unit? foe = null, bool ally = false, bool calm = false,
        GridMap? map = null, string[]? extra = null, int level = 1)
    {
        var plain = Hero(1, 0, 0, str: 2, level: level);
        var h = extra is null ? plain : plain with { Abilities = [.. plain.Abilities.Concat(extra).Order(StringComparer.Ordinal)] };
        var f = foe ?? ToughFoe(2, 1, 0);
        Unit[] units = ally ? [h, f, Hero(3, 3, 0, str: 2)] : [h, f];
        var s = GameState.Create(map ?? Open, units, seed);
        s = Arm(rules, s, H, weapon);
        if (ally)
        {
            s = Arm(rules, s, A2, Warhammer);
        }

        s = Give(s, F, AbilityFixtures.Exposed);
        return calm ? s : InFight(s, ally ? [H, A2, F] : [H, F]);
    }

    private static StepResult Ok(RulesContext rules, GameState s, Command command)
    {
        var r = Engine.Apply(s, command, rules);
        Assert.True(r.Ok, r.Error.ToString());
        return r;
    }

    private static StepResult UseRecord(RulesContext rules, GameState s, string ability) =>
        Engine.Apply(s, new UseAbilityCommand(H, ability, new UnitsTarget([F])), rules);

    // The first seeded Scene (through `make`) on which `act` gives a result that is `wanted` (default a plain hit), and
    // that step.
    private static (GameState State, StepResult Step) Hitting(
        Func<ulong, GameState> make, Func<GameState, StepResult> act, Func<StepResult, bool>? wanted = null)
    {
        var s = make(SeedWhere(make, act, wanted ?? PlainHit));
        var r = act(s);
        Assert.True((wanted ?? PlainHit)(r));
        return (s, r);
    }

    // `s` with turns ended until `unit` next holds the turn.
    private static GameState TurnOf(RulesContext rules, GameState s, UnitId unit)
    {
        do
        {
            s = Ok(rules, s, new EndTurnCommand(s.Combat!.CurrentUnit)).State;
        }
        while (s.Combat!.CurrentUnit != unit);

        return s;
    }

    private static bool Pushing(StepResult r) => r.Events.OfType<VerbFired>().Any(v => v.Verb == VerbIds.Push);

    private static GridPos At(GameState s, UnitId unit) => s.FindUnit(unit)!.Pos;

    private static void AssertMarked(GameState s, UnitId unit) =>
        Assert.Equal(new[] { new RoundKeyUse(RoundKeys.VerbMoved, s.Combat!.Round) }, s.FindUnit(unit)!.RoundMarks.ToArray());

    // The one ForcedMoved of `r`, on `unit`, from `from` by `squares` squares east (its stop `stop`).
    private static ForcedMoved AssertMoved(
        StepResult r, UnitId unit, GridPos from, int squares, ForcedStop stop = ForcedStop.Full, UnitId? causer = null)
    {
        var moved = Assert.Single(r.Events.OfType<ForcedMoved>());
        var to = new GridPos(from.X + squares, from.Y);
        Assert.Equal(
            new ForcedMoved(causer ?? H, unit, ForcedKind.Push, from, to, squares, stop, null), moved);
        Assert.Equal(to, At(r.State, unit));
        return moved;
    }

    // Push's VerbFired on `target`, at step 15: just before AbilityResolved, after the forced move.
    private static void AssertVerb(StepResult r, UnitId target, VerbResult result, UnitId? source = null)
    {
        var v = Assert.Single(r.Events.OfType<VerbFired>());
        Assert.Equal((VerbIds.Push, source ?? H, result), (v.Verb, v.Source, v.Result));
        Assert.Equal(new[] { target }, v.Targets.ToArray());
        Assert.IsType<AbilityResolved>(r.Events[^1]);
        Assert.Same(v, r.Events[^2]);
        Assert.True(r.Events.IndexOf(r.Events.OfType<ForcedMoved>().Single()) < r.Events.IndexOf(v));
    }

    // No push of `unit`: no forced events, no Push VerbFired and no mark.
    private static void AssertNoPush(StepResult r, UnitId unit)
    {
        Assert.DoesNotContain(r.Events, e => e is ForcedMoved or Collided);
        Assert.DoesNotContain(r.Events, e => e is UnitMoved m && m.Unit == unit);
        Assert.False(Pushing(r));
        Assert.True(r.State.FindUnit(unit) is not { } u || u.RoundMarks.IsEmpty);
    }

    // --- The push ---

    [Fact]
    public void A_hit_pushes_one_square()
    {
        var (s, r) = Hitting(x => Scene(R, x), x => Use(R, x, H, F));
        Assert.Equal(VerbIds.Push, WeaponAttack.Plan(R, s, H, R.Ability(Attack), AttackMode.Melee, F).Verb?.Id);

        // Step 8's DamageDealt, then step 10's move, then (step 15) VerbFired just before AbilityResolved.
        var moved = AssertMoved(r, F, new GridPos(1, 0), 1);
        int dealt = r.Events.IndexOf(r.Events.OfType<DamageDealt>().Single(d => d.Target == F));
        Assert.True(dealt < r.Events.IndexOf(moved));
        AssertVerb(r, F, VerbResult.Applied);
        AssertMarked(r.State, F);
    }

    [Theory]
    [InlineData(UnitSize.Large, true)]
    [InlineData(UnitSize.Huge, false)]
    public void Size_limits_the_push(UnitSize size, bool pushed)
    {
        var (_, r) = Hitting(x => Scene(R, x, foe: ToughFoe(2, 1, 0) with { Size = size }), x => Use(R, x, H, F));
        if (!pushed)
        {
            AssertNoPush(r, F);
            Assert.Equal(new GridPos(1, 0), At(r.State, F));
            return;
        }

        AssertMoved(r, F, new GridPos(1, 0), 1);
        AssertVerb(r, F, VerbResult.Applied);
        AssertMarked(r.State, F);
    }

    // --- Once per round (W 7.2 rule 4) ---

    [Fact]
    public void A_second_Push_in_the_same_round_is_dropped()
    {
        // H pushes F to (2,0), beside A2 at (3,0); A2's hit in the same round moves F no farther.
        StepResult Then(GameState x)
        {
            var first = Use(R, x, H, F);
            return !PlainHit(first) ? first : Use(R, TurnOf(R, first.State, A2), A2, F);
        }

        GameState Make(ulong seed) => Scene(R, seed, ally: true);
        var s = Make(SeedWhere(Make, Then, PlainHit));

        var first = Use(R, s, H, F);
        Assert.True(PlainHit(first));
        AssertMoved(first, F, new GridPos(1, 0), 1);
        AssertMarked(first.State, F);

        var t = TurnOf(R, first.State, A2);
        Assert.Equal(first.State.Combat!.Round, t.Combat!.Round);
        Assert.Equal(VerbIds.Push, WeaponAttack.Plan(R, t, A2, R.Ability(Attack), AttackMode.Melee, F).Verb?.Id);
        var second = Use(R, t, A2, F);
        Assert.True(PlainHit(second));
        Assert.DoesNotContain(second.Events, e => e is ForcedMoved or UnitMoved);
        Assert.False(Pushing(second));
        Assert.Equal(new GridPos(2, 0), At(second.State, F));
        AssertMarked(second.State, F);
    }

    [Fact]
    public void The_next_round_pushes_again()
    {
        // Next round H steps east to (1,0), beside F at (2,0), and pushes it to (3,0).
        StepResult Then(GameState x)
        {
            var first = Use(R, x, H, F);
            if (!PlainHit(first))
            {
                return first;
            }

            var stepped = Ok(R, TurnOf(R, first.State, H), new MoveCommand(H, Direction.E));
            return Use(R, stepped.State, H, F);
        }

        GameState Make(ulong seed) => Scene(R, seed);
        var s = Make(SeedWhere(Make, Then, PlainHit));

        var first = Use(R, s, H, F);
        AssertMoved(first, F, new GridPos(1, 0), 1);

        var t = Ok(R, TurnOf(R, first.State, H), new MoveCommand(H, Direction.E)).State;
        Assert.Equal(first.State.Combat!.Round + 1, t.Combat!.Round);
        Assert.Equal(new GridPos(1, 0), At(t, H));
        var second = Use(R, t, H, F);
        Assert.True(PlainHit(second));
        AssertMoved(second, F, new GridPos(2, 0), 1);
        AssertVerb(second, F, VerbResult.Applied);
        AssertMarked(second.State, F);
    }

    [Fact]
    public void An_opener_Push_does_not_block_round_ones_Push()
    {
        // The opener is charged to the hero's round-1 turn (its one action), so a second action is the seam's. The opener
        // pushes F to (2,0); in round 1 H steps east beside it and pushes it again.
        var rules = R.WithActionsPerTurn(2);
        GameState Round1(GameState t)
        {
            while (t.Combat!.CurrentUnit != H)
            {
                t = Ok(rules, t, new EndTurnCommand(t.Combat.CurrentUnit)).State;
            }

            return t;
        }

        StepResult Then(GameState x)
        {
            var opener = Use(rules, x, H, F);
            if (!PlainHit(opener))
            {
                return opener;
            }

            var stepped = Ok(rules, Round1(opener.State), new MoveCommand(H, Direction.E));
            return Use(rules, stepped.State, H, F);
        }

        GameState Make(ulong seed) => Scene(rules, seed, calm: true);
        var s = Make(SeedWhere(Make, Then, PlainHit));

        var opener = Use(rules, s, H, F);
        Assert.True(PlainHit(opener));
        AssertMoved(opener, F, new GridPos(1, 0), 1);
        Assert.True(Pushing(opener));

        // The opener's step settles into round 1, so its own state is already cleared. Its resolution, rebuilt from the
        // calls the engine's opener path makes (combat start, then the opener's use, before the settle loop), wrote the
        // mark under the before-round-1 marker: round 1's start is what clears it.
        var (used, held) = Resolution.Use(
            rules, Turns.BeginCombat(rules, s).Next, H, rules.Ability(Attack), new UnitsTarget([F]), opener: true, mode: AttackMode.Melee);
        Assert.True(held.Combat!.BeforeRound1);
        Assert.Equal(opener.Events.OfType<ForcedMoved>().Single(), used.OfType<ForcedMoved>().Single());
        AssertMarked(held, F);

        var after = Round1(opener.State);
        Assert.Equal(1, after.Combat!.Round);
        Assert.Empty(after.FindUnit(F)!.RoundMarks);
        var stepped = Ok(rules, after, new MoveCommand(H, Direction.E)).State;
        var first = Use(rules, stepped, H, F);
        Assert.True(PlainHit(first));
        AssertMoved(first, F, new GridPos(2, 0), 1);
        AssertVerb(first, F, VerbResult.Applied);
        AssertMarked(first.State, F);
    }

    // --- With the record's own forced movement ---

    [Fact]
    public void A_fixture_push_and_Push_sum()
    {
        var (_, r) = Hitting(x => Scene(R, x, extra: [PushOneId]), x => UseRecord(R, x, PushOneId));
        AssertMoved(r, F, new GridPos(1, 0), 2);
        AssertVerb(r, F, VerbResult.Applied);
        AssertMarked(r.State, F);
    }

    [Fact]
    public void A_fixture_push_into_a_wall_collides()
    {
        var (_, r) = Hitting(x => Scene(R, x, map: Walled, extra: [PushOneId]), x => UseRecord(R, x, PushOneId));
        var moved = AssertMoved(r, F, new GridPos(1, 0), 0, ForcedStop.Wall);
        var collided = Assert.Single(r.Events.OfType<Collided>());
        Assert.Equal(new Collided(H, F, null, new GridPos(1, 0), CollisionNumbers.Flat), collided);
        Assert.True(r.Events.IndexOf(moved) < r.Events.IndexOf(collided));
        Assert.Equal(2, r.Events.OfType<DamageDealt>().Count(d => d.Target == F));
        AssertVerb(r, F, VerbResult.Blocked);
        AssertMarked(r.State, F);
    }

    [Fact]
    public void A_verb_only_push_into_a_wall_is_blocked()
    {
        var (_, r) = Hitting(x => Scene(R, x, map: Walled), x => Use(R, x, H, F));
        AssertMoved(r, F, new GridPos(1, 0), 0, ForcedStop.Wall);
        Assert.DoesNotContain(r.Events, e => e is Collided);
        Assert.Single(r.Events.OfType<DamageDealt>(), d => d.Target == F);
        AssertVerb(r, F, VerbResult.Blocked);
        AssertMarked(r.State, F);
    }

    [Fact]
    public void A_cut_verb_part_does_not_fire()
    {
        // The record's 3 squares fill the cut to 3, so the verb part keeps none: no VerbFired and no mark.
        var (s, r) = Hitting(x => Scene(R, x, extra: [PushThreeId]), x => UseRecord(R, x, PushThreeId));
        Assert.Equal(VerbIds.Push, WeaponAttack.Plan(R, s, H, R.Ability(PushThreeId), AttackMode.Melee, F).Verb?.Id);
        AssertMoved(r, F, new GridPos(1, 0), 3);
        Assert.False(Pushing(r));
        Assert.Empty(r.State.FindUnit(F)!.RoundMarks);
    }

    // --- No push ---

    [Fact]
    public void A_declined_push_does_not_move()
    {
        StepResult Declined(GameState x) => Engine.Apply(x, Command(H, F) with { DeclineVerb = true }, R);
        var (_, r) = Hitting(x => Scene(R, x), Declined);
        AssertNoPush(r, F);
        Assert.Equal(new GridPos(1, 0), At(r.State, F));
    }

    [Fact]
    public void A_sling_pushes_at_range()
    {
        var (s, r) = Hitting(x => Scene(R, x, Sling, foe: ToughFoe(2, 5, 0)), x => Use(R, x, H, F));
        Assert.Equal(AttackKind.Launcher, Assert.Single(r.Events.OfType<AttackDeclared>()).AttackMode);
        Assert.Equal(VerbIds.Push, WeaponAttack.Plan(R, s, H, R.Ability(Attack), AttackMode.Melee, F).Verb?.Id);
        AssertMoved(r, F, new GridPos(5, 0), 1);
        AssertVerb(r, F, VerbResult.Applied);
        AssertMarked(r.State, F);
    }

    // --- Resume (Review Focus 2) ---

    // The ward scene (WeaponFrameTests' Scene): the hero at (0,0) with a warhammer attacks its exposed ally (2) at (1,0),
    // who holds the shield ward on ask; a tough foe (3) far off keeps the fight going.
    private static GameState WardScene(ulong seed)
    {
        var plain = Hero(2, 1, 0);
        var ally = plain with
        {
            Abilities = [.. plain.Abilities.Append(AbilityFixtures.ShieldWard).Order(StringComparer.Ordinal)],
            Reactions = [new ReactionSetting(AbilityFixtures.ShieldWard, ReactionMode.AskMe)],
        };
        var s = GameState.Create(Open, [Hero(1, 0, 0, str: 2), ally, ToughFoe(3, 7, 2)], seed);
        s = Give(Arm(R, s, H, Warhammer), ally.Id, AbilityFixtures.Exposed);
        return InFight(s, H, ally.Id, new UnitId(3));
    }

    [Theory]
    [InlineData("ward")]
    [InlineData("onHit")]
    public void A_declined_push_stays_declined_after_a_suspension(string ask)
    {
        // The ward row suspends at step 5 on the ally's ward (declined on resume); the onHit row at step 7 on the hero's
        // onHit fixture (declined). The resumed hit pushes nothing; undeclined, the same seed pushes.
        bool ward = ask == "ward";
        var target = ward ? new UnitId(2) : F;
        var kind = ward ? DecisionKind.Reaction : DecisionKind.OnHit;
        GameState Make(ulong seed) => ward ? WardScene(seed) : Scene(R, seed, extra: [OnHitId]);
        StepResult Resumed(GameState x, bool declined)
        {
            var asked = Engine.Apply(x, Command(H, target) with { DeclineVerb = declined }, R);
            return asked.State.Pending is { } pending && pending.Kind == kind
                ? Engine.Apply(asked.State, new AnswerDecisionCommand(pending.Id, Resolution.Decline), R)
                : asked;
        }

        // A hit, judged on the resumed step: the attack ended and dealt damage to the target.
        bool Hit(StepResult r) =>
            r.Ok && r.State.Resolution is null && r.Events.Any(e => e is DamageDealt d && d.Target == target);

        var s = Make(SeedWhere(Make, x => Resumed(x, true), Hit));
        var asked = Ok(R, s, Command(H, target) with { DeclineVerb = true });
        Assert.Equal(kind, asked.State.Pending!.Kind);
        Assert.True(asked.State.Resolution!.DeclineVerb);

        var resumed = Resumed(s, true);
        Assert.True(Hit(resumed));
        AssertNoPush(resumed, target);
        Assert.Equal(new GridPos(1, 0), At(resumed.State, target));

        var undeclined = Resumed(s, false);
        Assert.True(Hit(undeclined));
        AssertMoved(undeclined, target, new GridPos(1, 0), 1);
        AssertVerb(undeclined, target, VerbResult.Applied);
    }

    // --- Push on an opportunity attack (M1-16d-1 Task 6; W 8 :1034-1046; lead's call 8) ---
    //
    // The hero (1, Strength 2, a warhammer, the fixture OA on always) at (0,0); the exposed tough foe (2) at (1,1), on its
    // turn, steps E to (2,1), leaving the hero's zone. The push runs along the line (0,0) -> (1,1), so it moves the foe to
    // (2,2). (The line is diagonal so a wall behind the foe leaves an orthogonal step open: a diagonal step past an
    // orthogonal wall would be a corner cut.)

    private static readonly RulesContext OaR = RulesWith([AbilityFixtures.Opportunity()]);

    /// <summary>A wall at (2,2), behind the foe on the push's line.</summary>
    private static readonly GridMap WalledDiagonal = GridMap.Parse(
        "..........",
        "..........",
        "..#.......");

    private static readonly GridPos OaStart = new(1, 1);
    private static readonly GridPos OaTo = new(2, 1);
    private static readonly GridPos OaPushed = new(2, 2);

    private static GameState OaScene(ulong seed, GridMap? map = null, Func<Unit, Unit>? foe = null, string weapon = Warhammer)
    {
        var f = ToughFoe(2, 1, 1);
        var s = GameState.Create(map ?? Open, [Reacting(Hero(1, 0, 0, str: 2)), foe is null ? f : foe(f)], seed);
        s = Give(Arm(OaR, s, H, weapon), F, AbilityFixtures.Exposed);
        return InFight(s, F, H);
    }

    private static StepResult Leave(GameState s) => Ok(OaR, s, new MoveCommand(F, Direction.E));

    // The first OaScene (through `make`) on which the foe's step draws a plain OA hit.
    private static GameState OaHitting(Func<ulong, GameState> make) =>
        make(SeedWhere(make, x => Engine.Apply(x, new MoveCommand(F, Direction.E), OaR), PlainHit));

    private static VerbFired PushVerb(StepResult r, VerbResult result)
    {
        var v = Assert.Single(r.Events.OfType<VerbFired>());
        Assert.Equal((VerbIds.Push, H, result), (v.Verb, v.Source, v.Result));
        Assert.Equal(new[] { F }, v.Targets.ToArray());
        return v;
    }

    [Fact]
    public void An_opportunity_attack_with_Push_ends_the_movers_segment()
    {
        var s = OaHitting(x => OaScene(x));
        var before = s.FindUnit(F)!.Budget;
        var r = Leave(s);

        Assert.Equal(AttackRole.Opportunity, Opportunity(r, H).Role);
        var forced = Assert.Single(r.Events.OfType<ForcedMoved>());
        Assert.Equal(new ForcedMoved(H, F, ForcedKind.Push, OaStart, OaPushed, 1, ForcedStop.Full, null), forced);

        // Exactly one UnitMoved for the mover, the push's, raised before its ForcedMoved; nothing moves after the OA's
        // last event, its Push VerbFired.
        var moved = Assert.Single(r.Events.OfType<UnitMoved>(), m => m.Unit == F);
        Assert.Equal(new UnitMoved(F, OaStart, OaPushed), moved);
        Assert.True(r.Events.IndexOf(moved) < r.Events.IndexOf(forced));
        int verb = r.Events.IndexOf(PushVerb(r, VerbResult.Applied));
        Assert.DoesNotContain(r.Events.Skip(verb + 1), e => e is UnitMoved);

        // No movement spent, no own square counted; the push's mark is set.
        var after = r.State.FindUnit(F)!;
        Assert.Equal(OaPushed, after.Pos);
        Assert.Equal((before.MovementUsed, before.SquaresMoved), (after.Budget.MovementUsed, after.Budget.SquaresMoved));
        AssertMarked(r.State, F);
    }

    [Fact]
    public void A_blocked_Push_on_an_opportunity_attack_lets_the_step_go_on()
    {
        // Pin: passes at HEAD (the walk always stepped); it guards lead's call 8: a 0-square push does not displace, so
        // the step goes on (precedent A_verb_only_push_into_a_wall_is_blocked).
        var s = OaHitting(x => OaScene(x, WalledDiagonal));
        var before = s.FindUnit(F)!.Budget;
        var r = Leave(s);

        var forced = Assert.Single(r.Events.OfType<ForcedMoved>());
        Assert.Equal(new ForcedMoved(H, F, ForcedKind.Push, OaStart, OaStart, 0, ForcedStop.Wall, null), forced);
        int verb = r.Events.IndexOf(PushVerb(r, VerbResult.Blocked));
        var moved = Assert.Single(r.Events.OfType<UnitMoved>(), m => m.Unit == F);
        Assert.Equal(new UnitMoved(F, OaStart, OaTo), moved);
        Assert.True(r.Events.IndexOf(moved) > verb);
        var after = r.State.FindUnit(F)!;
        Assert.Equal(OaTo, after.Pos);
        Assert.Equal(before.MovementUsed + 1, after.Budget.MovementUsed);
        Assert.Equal(before.SquaresMoved + 1, after.Budget.SquaresMoved);
    }

    [Fact]
    public void A_second_verb_push_in_the_round_is_dropped_on_a_reaction()
    {
        // Pin: passes at HEAD (W 7.2 rule 4 reads the round mark on any attack). The foe was verb-moved earlier this round
        // (the mark set by hand): the OA's hit pushes nothing, and the step's UnitMoved follows.
        var s = OaHitting(x => OaScene(x, foe: f => f with { RoundMarks = [new RoundKeyUse(RoundKeys.VerbMoved, 1)] }));
        Assert.Equal(1, s.Combat!.Round);
        var r = Leave(s);

        Assert.True(PlainHit(r));
        Assert.DoesNotContain(r.Events, e => e is ForcedMoved or Collided);
        Assert.False(Pushing(r));
        int rolled = r.Events.IndexOf(r.Events.OfType<AttackRolled>().Single());
        var moved = Assert.Single(r.Events.OfType<UnitMoved>());
        Assert.Equal(new UnitMoved(F, OaStart, OaTo), moved);
        Assert.True(r.Events.IndexOf(moved) > rolled);
        Assert.Equal(OaTo, At(r.State, F));
        AssertMarked(r.State, F);
    }

    // --- Heavy Push b1 (M1-16e-2 Task 3; W 18.4; lead's calls 1 and 10) ---
    //
    // Gatebreaker (a warhammer holding prop.heavy_push, pushSquares 2) pushes 2 squares while Push is on: one verb-sourced
    // part through WeaponAttack.PushSquares, so the cut to 3, the verb-moved drop, the size limit and the reaction-attack
    // Push apply unchanged. The warhammer has strengthClass none, so Gatebreaker is never Strained.

    /// <summary>A wall at (3,0), 2 squares behind the foe: the first square of a 2-square push is open.</summary>
    private static readonly GridMap WalledFar = GridMap.Parse(
        "...#......",
        "..........",
        "..........");

    /// <summary>As <see cref="Open"/>, two rows taller, so a diagonal OA push of 2 from (1,1) lands on (3,3).</summary>
    private static readonly GridMap OpenTall = GridMap.Parse(
        "..........",
        "..........",
        "..........",
        "..........",
        "..........");

    [Fact]
    public void A_Gatebreaker_hit_pushes_2()
    {
        var (s, r) = Hitting(x => Scene(R, x, Gatebreaker), x => Use(R, x, H, F));
        Assert.False(Weapons.IsStrained(R, s, H, R.FindItem(Gatebreaker)!));
        Assert.Equal(VerbIds.Push, WeaponAttack.Plan(R, s, H, R.Ability(Attack), AttackMode.Melee, F).Verb?.Id);

        // One move of 2 squares: a UnitMoved per square, then one ForcedMoved, then Push's VerbFired.
        AssertMoved(r, F, new GridPos(1, 0), 2);
        Assert.Equal(
            new[] { new UnitMoved(F, new GridPos(1, 0), new GridPos(2, 0)), new UnitMoved(F, new GridPos(2, 0), new GridPos(3, 0)) },
            r.Events.OfType<UnitMoved>().Where(m => m.Unit == F).ToArray());
        AssertVerb(r, F, VerbResult.Applied);
        AssertMarked(r.State, F);
    }

    [Fact]
    public void A_wall_after_1_square_is_Applied_without_collision()
    {
        // The verb part alone never collides (ForcedMovement's collision needs a part that is not verb-sourced).
        var (_, r) = Hitting(x => Scene(R, x, Gatebreaker, map: WalledFar), x => Use(R, x, H, F));
        AssertMoved(r, F, new GridPos(1, 0), 1, ForcedStop.Wall);
        Assert.DoesNotContain(r.Events, e => e is Collided);
        Assert.Single(r.Events.OfType<DamageDealt>(), d => d.Target == F);
        AssertVerb(r, F, VerbResult.Applied);
        AssertMarked(r.State, F);
    }

    [Fact]
    public void A_fixture_push_plus_Heavy_Push_is_cut_to_3()
    {
        // The record's 2 and Heavy Push's 2 are cut to 3 from the last part: Push's part keeps 1, so it contributes.
        var (s, r) = Hitting(x => Scene(R, x, Gatebreaker, extra: [PushTwoId]), x => UseRecord(R, x, PushTwoId));
        var plan = WeaponAttack.Plan(R, s, H, R.Ability(PushTwoId), AttackMode.Melee, F);
        Assert.Equal(VerbIds.Push, plan.Verb?.Id);
        Assert.Equal(
            new[] { new ForcedPart(ForcedKind.Push, 2, false), new ForcedPart(ForcedKind.Push, 2, true) },
            WeaponAttack.StepTenParts(R, s, H, F, R.Ability(PushTwoId), plan).ToArray());
        AssertMoved(r, F, new GridPos(1, 0), 3);
        AssertVerb(r, F, VerbResult.Applied);
        AssertMarked(r.State, F);
    }

    [Fact]
    public void An_OA_with_Gatebreaker_pushes_2_and_ends_the_segment()
    {
        // As An_opportunity_attack_with_Push_ends_the_movers_segment: the push runs along (0,0) -> (1,1), 2 squares.
        var s = OaHitting(x => OaScene(x, OpenTall, weapon: Gatebreaker));
        Assert.False(Weapons.IsStrained(OaR, s, H, OaR.FindItem(Gatebreaker)!));
        var before = s.FindUnit(F)!.Budget;
        var r = Leave(s);

        var pushedTo = new GridPos(3, 3);
        Assert.Equal(AttackRole.Opportunity, Opportunity(r, H).Role);
        var forced = Assert.Single(r.Events.OfType<ForcedMoved>());
        Assert.Equal(new ForcedMoved(H, F, ForcedKind.Push, OaStart, pushedTo, 2, ForcedStop.Full, null), forced);

        // The mover's only UnitMoveds are the push's two, raised before its ForcedMoved; nothing moves after Push's
        // VerbFired.
        var moved = r.Events.OfType<UnitMoved>().Where(m => m.Unit == F).ToArray();
        Assert.Equal(new[] { new UnitMoved(F, OaStart, OaPushed), new UnitMoved(F, OaPushed, pushedTo) }, moved);
        Assert.True(r.Events.IndexOf(moved[^1]) < r.Events.IndexOf(forced));
        int verb = r.Events.IndexOf(PushVerb(r, VerbResult.Applied));
        Assert.DoesNotContain(r.Events.Skip(verb + 1), e => e is UnitMoved);

        var after = r.State.FindUnit(F)!;
        Assert.Equal(pushedTo, after.Pos);
        Assert.Equal((before.MovementUsed, before.SquaresMoved), (after.Budget.MovementUsed, after.Budget.SquaresMoved));
        AssertMarked(r.State, F);
    }

    [Theory]
    [InlineData(9)]
    [InlineData(12)]
    public void Levels_9_and_12_still_push_2(int level)
    {
        // Lead's call 10: the b3 "choose 1-3" has no input in M1, so every band pushes the record's 2.
        var (s, r) = Hitting(x => Scene(R, x, Gatebreaker, level: level), x => Use(R, x, H, F));
        Assert.Equal(level, s.FindUnit(H)!.Stats.Level);
        Assert.False(Weapons.IsStrained(R, s, H, R.FindItem(Gatebreaker)!));
        AssertMoved(r, F, new GridPos(1, 0), 2);
        AssertVerb(r, F, VerbResult.Applied);
    }

    [Fact]
    public void Heavy_Push_keeps_the_size_limit()
    {
        // Pin: passes at HEAD (the size limit drops the verb part whatever its squares); positive control
        // A_Gatebreaker_hit_pushes_2.
        var (s, r) = Hitting(x => Scene(R, x, Gatebreaker, foe: ToughFoe(2, 1, 0) with { Size = UnitSize.Huge }), x => Use(R, x, H, F));
        Assert.False(Weapons.IsStrained(R, s, H, R.FindItem(Gatebreaker)!));
        AssertNoPush(r, F);
        Assert.Equal(new GridPos(1, 0), At(r.State, F));
    }

    [Fact]
    public void An_already_verb_moved_target_drops_the_whole_part()
    {
        // Pin: passes at HEAD (the verb-moved drop takes the whole part, 1 square or 2).
        var (s, r) = Hitting(x => GameState.MarkRound(Scene(R, x, Gatebreaker), F, RoundKeys.VerbMoved), x => Use(R, x, H, F));
        Assert.False(Weapons.IsStrained(R, s, H, R.FindItem(Gatebreaker)!));
        Assert.DoesNotContain(r.Events, e => e is ForcedMoved or Collided);
        Assert.DoesNotContain(r.Events, e => e is UnitMoved m && m.Unit == F);
        Assert.False(Pushing(r));
        Assert.Equal(new GridPos(1, 0), At(r.State, F));
        AssertMarked(r.State, F);
    }

    [Theory]
    [InlineData("declined")]
    [InlineData("untrained")]
    public void A_declined_or_untrained_Gatebreaker_does_not_push(string row)
    {
        // Pin: passes at HEAD (the verb is off, so no verb part); positive control A_Gatebreaker_hit_pushes_2. No Strained
        // row: the warhammer has strengthClass none, so Gatebreaker cannot be Strained.
        var rules = row == "untrained" ? R.WithUntrainedUnits([H]) : R;
        StepResult Act(GameState x) => Engine.Apply(x, Command(H, F) with { DeclineVerb = row == "declined" }, rules);
        var (s, r) = Hitting(x => Scene(rules, x, Gatebreaker), Act);
        Assert.False(Weapons.IsStrained(rules, s, H, rules.FindItem(Gatebreaker)!));
        if (row == "untrained")
        {
            Assert.Null(WeaponAttack.Plan(rules, s, H, rules.Ability(Attack), AttackMode.Melee, F).Verb);
        }

        AssertNoPush(r, F);
        Assert.Equal(new GridPos(1, 0), At(r.State, F));
    }

    [Fact]
    public void A_plain_warhammer_still_pushes_1()
    {
        // Pin: passes at HEAD; it guards the default: an item with no pushSquares pushes 1.
        var (_, r) = Hitting(x => Scene(R, x), x => Use(R, x, H, F));
        AssertMoved(r, F, new GridPos(1, 0), 1);
        AssertVerb(r, F, VerbResult.Applied);
    }
}
