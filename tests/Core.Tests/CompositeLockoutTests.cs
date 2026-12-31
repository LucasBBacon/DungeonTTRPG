using System.Collections.Immutable;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

// The classes share their names with their namespaces, so name them explicitly inside this namespace.
using Conditions = Dungeon.Core.Conditions.Conditions;
using Effects = Dungeon.Core.Effects.Effects;

/// <summary>
/// M1-20c Task 6 (VG 12.1, the composite-lockout invariant): whatever else holds a mover, Bar the Way leaves it a legal way
/// to act or escape this turn, its action or its bonus action, unless it spent them itself, and locks it beyond the current
/// turn in no case. The table's rows that M1's records can make are here by name; the others wait for their records (M2-04).
/// V (1) is the created Vanguard at (1,1), its opportunity attack on always; F (3) the exposed foe at (2,1) on its turn,
/// holding every action and <see cref="BonusDash"/>.
/// </summary>
public class CompositeLockoutTests
{
    private static readonly UnitId V = new(1);
    private static readonly UnitId F = new(3);
    private static readonly UnitId X = new(4);

    private const string BonusDash = "test.lockout.bonus_dash";

    private static readonly RulesContext R = RulesContext.Create(
        ItemFixtures.Repository(EffectRecords()),
        abilities:
        [
            new AbilityDefinition(
                AbilityFixtures.File, BonusDash, AbilityKind.AtWill, new AbilityCost(CostKind.Bonus), null,
                new TargetSpec(TargetShape.Self, 0, 0, 0, false), null, [], [], null, Hook: ActionHook.Dash, CombatOnly: true),
        ]);

    private static readonly GridMap Open = GridMap.Parse("...........", "...........", "...........", "...........");

    // The eleven M1 conditions.
    private static readonly ImmutableArray<string> All =
        [.. ItemFixtures.Repository().All<ConditionDefinition>().Select(c => c.Id).Order(StringComparer.Ordinal)];

    // Eight acts that are no weapon attack, by the turn part each is paid with; not every act a unit has. F holds nothing and
    // cannot attack, so no weapon attack is compared (M1-22 adds one, with armed monsters), and Grapple, Frighten, Shove
    // Prone, Hide and Drop Prone are left out. Before the step only six are ever legal: an escape needs a grapple and a Rally
    // something to cure, and none of the sets that come to a stop gives either.
    private static readonly ImmutableArray<(string Part, Command Act)> Acts =
    [
        ("action", new UseAbilityCommand(F, "act.dash", new SelfTarget())),
        ("action", new UseAbilityCommand(F, "act.disengage", new SelfTarget())),
        ("action", new UseAbilityCommand(F, "act.dodge", new SelfTarget())),
        ("action", new UseAbilityCommand(F, "act.search", new SelfTarget())),
        ("action", new UseAbilityCommand(F, "act.shove", new UnitsTarget([V]))),
        ("action", new EscapeCommand(F, Skill.Athletics)),
        ("bonus", new UseAbilityCommand(F, BonusDash, new SelfTarget())),
        ("bonus", new UseAbilityCommand(F, "act.rally", new UnitsTarget([F]))),
    ];

    private static Unit Acting(Unit foe) => foe with
    {
        Abilities = [.. Hero(9, 0, 0).Abilities.Append(BonusDash).Order(StringComparer.Ordinal)],
    };

    private static GameState Scene(ulong seed = 7, params Unit[] others)
    {
        var s = GameState.Create(Open, [ClassFixtures.Created(1, 1, 1), Acting(ToughFoe(3, 2, 1)), .. others], seed, hero: V);
        return InFight(Give(s, F, AbilityFixtures.Exposed), [F, .. s.Units.Select(u => u.Id).Where(id => id != F)]);
    }

    private static GameState Hold(GameState s, string condition) =>
        Conditions.Insert(R, s, condition, F, new EffectSource(V), ConditionInsert.None).Next;

    private static TurnBudget Budget(GameState s, UnitId unit) => s.FindUnit(unit)!.Budget;

    private static GameState With(GameState s, UnitId unit, Func<TurnBudget, TurnBudget> edit)
    {
        var u = s.FindUnit(unit)!;
        return s with { Units = s.Units.Replace(u, u with { Budget = edit(u.Budget) }) };
    }

    private static GameState Ok(GameState s, Command c)
    {
        var r = Engine.Apply(s, c, R);
        Assert.True(r.Ok, r.Error.ToString());
        return r.State;
    }

    private static GameState Stopped(GameState s, Direction d = Direction.E)
    {
        var r = Step(R, s, F, d);
        Assert.Single(r.Events.OfType<MovementStopped>());
        Assert.Equal(0, Turns.MovementLeft(R, r.State, F));
        return r.State;
    }

    private static string[] Legal(GameState s) => [.. Acts.Where(a => Engine.Apply(s, a.Act, R).Ok).Select(a => $"{a.Part} {a.Act}")];

    // Both units end their turns until F holds the next one.
    private static GameState NextTurn(GameState s)
    {
        s = Ok(s, new EndTurnCommand(F));
        while (!s.Combat!.HoldsTurn(F))
        {
            s = Ok(s, new EndTurnCommand(s.Combat!.CurrentUnit));
        }

        return s;
    }

    /// <summary>
    /// The invariant, over every set of the eleven M1 conditions held before the step: a foe that can still leave the zone,
    /// and is stopped, has after the stop every act of <see cref="Acts"/> it had before it: Dash, Disengage, Dodge, Search,
    /// Shove and the bonus Dash. It can stand if it is Prone; and its next turn is, to the digest, the one it would have had
    /// without the stop.
    /// </summary>
    [Fact]
    public void A_stopped_unit_can_always_act_and_is_free_next_turn()
    {
        Assert.Equal(11, All.Length);
        var stopped = new List<string[]>();
        for (int bits = 0; bits < 1 << All.Length; bits++)
        {
            string[] set = [.. All.Where((_, i) => (bits & (1 << i)) != 0)];
            var s = set.Aggregate(Scene(), Hold);
            var r = Engine.Apply(s, new MoveCommand(F, Direction.E), R);
            if (!r.Ok || !r.Events.Any(e => e is MovementStopped))
            {
                continue;
            }

            stopped.Add(set);
            var after = r.State;
            string[] acts = Legal(after);
            Assert.NotEmpty(acts);
            Assert.Equal(Legal(s), acts);
            Assert.Equal(set.Contains(Catalogue.Prone), Engine.Apply(after, new StandCommand(F), R).Ok);

            var free = With(after, F, b => b with { Stopped = false, StopGranted = 0, StopUsed = 0 });
            var next = NextTurn(after);
            Assert.False(Budget(next, F).Stopped);
            Assert.Equal(StateDigest.Of(NextTurn(free)), StateDigest.Of(next));
        }

        // The five with which a unit walks and draws the attack, in every mix. The other six never come to a stop here: a unit
        // Grappled, Incapacitated, Stunned or Surprised takes no step, and one Frightened of V in its sight, or Hidden, draws
        // no attack.
        Assert.Equal(32, stopped.Count);
        Assert.Equal(
            [Catalogue.Bleeding, Catalogue.Dazed, Catalogue.Dodging, Catalogue.Grappling, Catalogue.Prone],
            stopped.SelectMany(set => set).Distinct().Order(StringComparer.Ordinal));
    }

    /// <summary>
    /// The same for what lands after the stop: whatever set of the eleven a stopped foe then holds, it has every act of
    /// <see cref="Acts"/> that its unstopped twin has, and its next turn is the twin's to the digest. All 2,048
    /// sets are compared.
    /// </summary>
    [Fact]
    public void Conditions_held_after_the_stop_lock_no_more_than_they_do_alone()
    {
        var stopped = Stopped(Scene());
        for (int bits = 0; bits < 1 << All.Length; bits++)
        {
            var held = All.Where((_, i) => (bits & (1 << i)) != 0).Aggregate(stopped, Hold);
            Assert.True(Budget(held, F).Stopped);
            var free = With(held, F, b => b with { Stopped = false, StopGranted = 0, StopUsed = 0 });
            Assert.Equal(Legal(free), Legal(held));
            Assert.Equal(StateDigest.Of(NextTurn(free)), StateDigest.Of(NextTurn(held)));
        }
    }

    // Row 1, for `leaveZone`: the stop is the keyed attack's own; the mover keeps its action and its bonus action.
    [Fact]
    public void Bar_the_Way_alone_leaves_the_action_and_the_bonus_action()
    {
        var s = Stopped(Scene());
        Assert.Equal((0, false), (Budget(s, F).ActionsUsed, Budget(s, F).BonusUsed));
        Assert.Equal(["action", "bonus"], Legal(s).Select(a => a.Split(' ')[0]).Distinct());
    }

    // Topple and the stop: Prone with no movement, it stands by its action, or Dashes and stands from that.
    [Fact]
    public void Prone_and_stopped_it_can_stand()
    {
        var s = Stopped(Hold(Scene(), Catalogue.Prone));

        var stood = Ok(s, new StandCommand(F));
        Assert.False(Conditions.HoldsProne(stood, F));
        Assert.Equal((1, 0), (Budget(stood, F).ActionsUsed, Budget(stood, F).MovementUsed));

        var dashed = Ok(Ok(s, new UseAbilityCommand(F, BonusDash, new SelfTarget())), new StandCommand(F));
        Assert.False(Conditions.HoldsProne(dashed, F));
        Assert.Equal((0, 3), (Budget(dashed, F).ActionsUsed, Budget(dashed, F).MovementUsed));
    }

    // Topple and the stop, with the Prone that Empower's line makes likelier (M1-20e): the save against Prone has disadvantage,
    // and nothing is added to Prone itself. The foe toppled on the Vanguard's turn is then stopped on its own, stands, and is free on its next.
    [Fact]
    public void Prone_by_Empower_on_Topple_and_stopped_it_can_stand()
    {
        GameState Make(ulong seed)
        {
            var made = TechniqueKit.Vanguard(TechniqueKit.Empower);
            var s = GameState.Create(Open, [made, Acting(ToughFoe(3, 2, 1))], seed, hero: V);
            return InFight(Give(Arm(R, s, V, "item.weapon.mace"), F, AbilityFixtures.Exposed), V, F);
        }

        static StepResult Topple(GameState s)
        {
            var hit = Use(R, s, V, F);
            return hit.State.Pending is { Kind: DecisionKind.OnHit } ? TechniqueKit.Landed(R, hit, TechniqueKit.Empower) : hit;
        }

        var toppled = Topple(Make(SeedWhere(Make, Topple, r => Conditions.HoldsProne(r.State, F)))).State;
        Assert.Equal(1, Pools.Current(R, toppled, V, TechniqueKit.Pool));

        var s = Stopped(Ok(toppled, new EndTurnCommand(V)));

        Assert.True(Conditions.HoldsProne(s, F));
        Assert.Equal(["action", "bonus"], Legal(s).Select(a => a.Split(' ')[0]).Distinct());
        s = Ok(s, new StandCommand(F));
        Assert.False(Conditions.HoldsProne(s, F));
        Assert.False(Budget(NextTurn(s), F).Stopped);
    }

    // Drive Through (M1-21d; VG 7.6): the foe felled by the Vanguard's Press lies where the push left it. On open floor that is
    // outside the zone: it stands and goes with its action and its bonus action unspent, and there is no attack and no stop at all.
    [Fact]
    public void Prone_by_Drive_Through_on_open_floor_lies_outside_the_zone()
    {
        // It falls, and only then is pushed; the push provokes nothing and stops nobody.
        var push = Felled();
        var types = push.Events.Select(e => e.GetType()).ToList();
        Assert.InRange(types.IndexOf(typeof(ConditionApplied)), 0, types.IndexOf(typeof(ForcedMoved)));
        Assert.DoesNotContain(push.Events, e => e is OpportunityAttacked or MovementStopped);
        var felled = push.State;
        Assert.Equal(new GridPos(3, 1), felled.FindUnit(F)!.Pos);
        Assert.False(Budget(felled, V).ReactionUsed || Budget(felled, F).Stopped);
        Assert.True(Conditions.HoldsProne(felled, F));

        var stood = Ok(Ok(felled, new EndTurnCommand(V)), new StandCommand(F));
        var r = Step(R, stood, F, Direction.E);
        Assert.True(r.Ok);
        Assert.DoesNotContain(r.Events, e => e is OpportunityAttacked or MovementStopped);
        Assert.Equal(new GridPos(4, 1), r.State.FindUnit(F)!.Pos);
        Assert.Equal((0, false), (Budget(r.State, F).ActionsUsed, Budget(r.State, F).BonusUsed));
    }

    // The same with a unit behind the foe, which keeps it in the zone: Prone, attacked and stopped as it leaves, it still has its
    // action and its bonus action, stands, and is free on its next turn.
    [Fact]
    public void Prone_by_Drive_Through_in_the_zone_and_stopped_it_can_stand()
    {
        var felled = Felled(ToughFoe(4, 3, 1)).State;
        Assert.Equal(new GridPos(2, 1), felled.FindUnit(F)!.Pos);

        var s = Stopped(Ok(felled, new EndTurnCommand(V)), Direction.NE);

        Assert.True(Conditions.HoldsProne(s, F));
        Assert.Equal(["action", "bonus"], Legal(s).Select(a => a.Split(' ')[0]).Distinct());
        s = Ok(s, new StandCommand(F));
        Assert.False(Conditions.HoldsProne(s, F));
        Assert.False(Budget(NextTurn(s), F).Stopped);
    }

    // V's turn, still open: F, exposed at (2,1), hit with Press and felled by the Shove of Drive Through.
    private static StepResult Felled(params Unit[] others)
    {
        GameState Make(ulong seed)
        {
            var s = GameState.Create(Open, [PivotKit.Hero(DriveKit.Drive, TechniqueKit.Press), Acting(ToughFoe(3, 2, 1)), .. others], seed, hero: V);
            return InFight(Give(Arm(R, s, V, "item.weapon.longsword"), F, AbilityFixtures.Exposed), V, F);
        }

        static StepResult Fell(GameState s)
        {
            var hit = Use(R, s, V, F);
            return hit.State.Pending is { Kind: DecisionKind.OnHit }
                ? MomentumKit.Answer(R, MomentumKit.Answer(R, hit.State, Resolution.Take).State, 1)
                : hit;
        }

        return Fell(Make(SeedWhere(Make, Fell, r => Conditions.HoldsProne(r.State, F))));
    }

    // Grappled and Prone: held after the stop, it has no speed to stand with, and its action still tries an escape.
    [Fact]
    public void Grappled_and_Prone_and_stopped_it_can_try_an_escape()
    {
        var s = Hold(Hold(Stopped(Scene()), Catalogue.Prone), Catalogue.Grappled);
        Assert.Equal(0, Effects.Number(R, s, F, "speed"));

        var r = Engine.Apply(s, new EscapeCommand(F, Skill.Athletics), R);

        Assert.True(r.Ok, r.Error.ToString());
        Assert.Equal(1, Budget(r.State, F).ActionsUsed);
    }

    // The last row, "every movement source after a stop": a Dash and a bonus-action Dash each add their speed.
    [Theory]
    [InlineData(new[] { "act.dash" }, 6)]
    [InlineData(new[] { BonusDash }, 6)]
    [InlineData(new[] { "act.dash", BonusDash }, 12)]
    public void A_Dash_by_either_turn_part_adds_movement_after_the_stop(string[] dashes, int left)
    {
        var s = Stopped(Scene());
        foreach (string dash in dashes)
        {
            s = Ok(s, new UseAbilityCommand(F, dash, new SelfTarget()));
        }

        Assert.Equal(left, Turns.MovementLeft(R, s, F));
        Assert.Equal(new GridPos(3, 1), Step(R, s, F, Direction.E).State.FindUnit(F)!.Pos);
    }

    // M1-20b's carry. Only the party holds Onslaught and only a foe is stopped in M1, so the marker is written by hand.
    [Fact]
    public void An_Onslaught_Dash_adds_movement_after_the_stop()
    {
        var s = InFight(GameState.Create(Open, [ClassFixtures.Created(1, 1, 1), ToughFoe(3, 9, 3)], 7, hero: V), V, F);
        s = With(s, V, b => b.WithStop());
        long speed = Effects.Number(R, s, V, "speed");
        var dash = new UseAbilityCommand(V, "act.dash", new SelfTarget());

        s = Ok(s, dash);
        Assert.Equal(speed, Turns.MovementLeft(R, s, V));
        s = Ok(Ok(s, new UseAbilityCommand(V, "ability.vanguard.onslaught", new SelfTarget())), dash);
        Assert.Equal(2 * speed, Turns.MovementLeft(R, s, V));
    }

    // Forced movement by an ally: X at (1,2) shoves the stopped F from (2,1) to (3,0), out of V's zone, with V's reaction
    // back since its turn. F's own step along the same squares would draw the attack; the shove draws no attack and no stop,
    // and spends no movement of F's.
    [Fact]
    public void An_allys_push_moves_a_stopped_unit()
    {
        GameState Make(ulong seed) => Ok(
            Step(R, Give(Scene(seed, Acting(ToughFoe(4, 1, 2))), F, FrailId), F, Direction.NE).State, new EndTurnCommand(F));
        StepResult Shove(GameState s) => Engine.Apply(s, new UseAbilityCommand(X, "act.shove", new UnitsTarget([F])), R);

        GameState AtX(ulong seed)
        {
            var s = Make(seed);
            return s.Combat!.HoldsTurn(X) ? s : Ok(s, new EndTurnCommand(V));
        }

        var s = AtX(SeedWhere(AtX, Shove, r => Budget(r.State, F).Stopped && r.Events.Any(e => e is ForcedMoved)));
        var (from, to) = (new GridPos(2, 1), new GridPos(3, 0));
        Assert.True(Budget(s, F).Stopped);
        Assert.Equal(from, s.FindUnit(F)!.Pos);
        Assert.True(Threat.Provokes(R, s, s.FindUnit(F)!, s.FindUnit(V)!, from, to, null));

        var r = Shove(s);

        Assert.Equal(to, r.State.FindUnit(F)!.Pos);
        Assert.Equal(Budget(s, F), Budget(r.State, F));
        Assert.DoesNotContain(r.Events, e => e is OpportunityAttacked or MovementStopped);
    }
}
