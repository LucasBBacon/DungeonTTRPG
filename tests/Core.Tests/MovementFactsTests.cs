using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Xunit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

// The class shares its name with its namespace, so name it explicitly inside this namespace.
using Conditions = Dungeon.Core.Conditions.Conditions;

/// <summary>
/// M1-16c-2 Task 8 (W 7.6 :975-992, W 20.3 :2126-2129, W 21.2 test 32; owner answers 2 and 5; lead's calls 8 and 9): the
/// own-turn movement and attack facts. <see cref="TurnBudget.SquaresMoved"/> counts each own step in combat once (a crawl
/// or a drag step too, the dragger only), and nothing else moves it. <see cref="CombatState.TurnStartAdjacent"/> is taken
/// at the holder's turn start. One write site after the last replan records each own-turn weapon attack once
/// (<see cref="TurnBudget.AttacksDeclared"/>), the targets of a moved attack (<see cref="CombatState.LungeUsed"/>) and
/// the off-hand trigger (<see cref="TurnBudget.LightAttackAction"/>); the opener writes nothing. The hero (1, Strength 2,
/// Dexterity 3) at (0,1); the exposed tough foe (2) at (1,1) unless named. In a fight on the hero's turn unless calm.
/// W 21.2 test 32's "difficult terrain" row cannot be built (<see cref="Turns.StepCost"/> ignores terrain); the crawl row
/// stands in for it.
/// </summary>
public class MovementFactsTests
{
    private static readonly UnitId H = new(1);
    private static readonly UnitId F = new(2);
    private static readonly UnitId X = new(3);
    private static readonly UnitId Y = new(4);

    private const string CourtiersRapier = "item.weapon.courtiers_rapier";
    private const string Dagger = "item.weapon.dagger";
    private const string Handaxe = "item.weapon.handaxe";
    private const string Longsword = "item.weapon.longsword";
    private const string Rapier = "item.weapon.rapier";
    private const string Spear = "item.weapon.spear";
    private const string Shove = "act.shove";
    private const string Grapple = "act.grapple";

    /// <summary>The action-cost weapon attack fixture (<c>WeaponResolutionTests.An_action_cost_weapon_attack_closes_and_never_opens</c>).</summary>
    private const string ActionAttack = "test.weapon_action";

    private static readonly RulesContext Base = Rules();

    private static readonly RulesContext R = RulesWith(
    [
        Base.Ability(Attack) with { Id = ActionAttack, Cost = new AbilityCost(CostKind.Action) },
        AbilityFixtures.Definitions.Single(d => d.Id == AbilityFixtures.Dash),
        OnHitFixture,
        AbilityFixtures.Reaction(AbilityFixtures.ShieldWard, ReactionTrigger.AttackRoll, null),
    ]);

    private static readonly GridMap Open = GridMap.Parse(
        "........",
        "........",
        "........");

    // The hero (holding `extra` abilities too) at (0,1) armed with `weapon` (and `off` in the off hand); the foe (or `foe`)
    // exposed; `others` after them. In a fight in id order (the hero first) unless calm.
    private static GameState Scene(
        RulesContext rules, ulong seed, string? weapon = Dagger, Unit? foe = null, bool calm = false, string[]? extra = null,
        string? off = null, params Unit[] others)
    {
        var plain = Hero(1, 0, 1, str: 2, dex: 3);
        var h = extra is null ? plain : plain with { Abilities = [.. plain.Abilities.Concat(extra).Order(StringComparer.Ordinal)] };
        var s = GameState.Create(Open, [h, foe ?? ToughFoe(2, 1, 1), .. others], seed);
        s = Give(weapon is null && off is null ? s : Arm(rules, s, H, weapon, off), F, AbilityFixtures.Exposed);
        return calm ? s : InFight(s, [.. s.Units.Select(u => u.Id)]);
    }

    private static StepResult Ok(RulesContext rules, GameState s, Command command)
    {
        var r = Engine.Apply(s, command, rules);
        Assert.True(r.Ok, r.Error.ToString());
        return r;
    }

    private static TurnBudget Budget(GameState s, UnitId unit) => s.FindUnit(unit)!.Budget;

    private static GameState Prone(GameState s, UnitId unit) =>
        Conditions.Insert(R, s, Conditions.ProneId, unit, new EffectSource(unit), ConditionInsert.None).Next;

    // `s` with turns ended until `unit` next holds the turn.
    private static GameState TurnOf(GameState s, UnitId unit)
    {
        do
        {
            s = Ok(R, s, new EndTurnCommand(s.Combat!.CurrentUnit)).State;
        }
        while (s.Combat!.CurrentUnit != unit);

        return s;
    }

    // --- SquaresMoved: the CountOwnStep seam (W 7.6 :975-980; lead's call 9) ---

    [Fact]
    public void Own_steps_count_one_square_each()
    {
        var s = Scene(R, 7, foe: ToughFoe(2, 6, 1));
        s = Ok(R, s, new MoveCommand(H, Direction.E)).State;
        Assert.Equal(1, Budget(s, H).SquaresMoved);
        s = Ok(R, s, new MoveCommand(H, Direction.E)).State;
        Assert.Equal((2, 2), (Budget(s, H).SquaresMoved, Budget(s, H).MovementUsed));
    }

    [Fact]
    public void A_crawl_counts_one_square_for_its_cost()
    {
        var s = Prone(Scene(R, 7, foe: ToughFoe(2, 6, 1)), H);
        s = Ok(R, s, new MoveCommand(H, Direction.E)).State;
        Assert.Equal((2, 1), (Budget(s, H).MovementUsed, Budget(s, H).SquaresMoved));
    }

    [Fact]
    public void A_drag_counts_for_the_dragger_only()
    {
        // The hero holds the foe at (1,1) and drags it: the hero steps north to (0,0), the foe follows into (0,1).
        var s = Scene(R, 7);
        var (_, held, outcome, _) = Conditions.Run(
            R, s, new ConditionApplication(Conditions.GrappledId, F, new EffectSource(H), ConditionEntry.SkillAction));
        Assert.Equal(ConditionOutcomeKind.Applied, outcome.Kind);

        var r = Ok(R, held, new MoveCommand(H, Direction.N, Drag: true));
        Assert.Contains(r.Events, e => e is ForcedMoved { Kind: ForcedKind.Drag } m && m.Moved == F);
        Assert.Equal((2, 1), (Budget(r.State, H).MovementUsed, Budget(r.State, H).SquaresMoved));
        Assert.Equal(0, Budget(r.State, F).SquaresMoved);
    }

    [Theory]
    [InlineData("stand")]
    [InlineData("shoved")]
    [InlineData("moveCost")]
    public void Standing_pushes_and_move_costs_count_nothing(string row)
    {
        var after = row switch
        {
            // A prone hero stands on its own turn, for half its speed.
            "stand" => Ok(R, Prone(Scene(R, 7), H), new StandCommand(H)).State,

            // An ally (3, at (2,1), holding the turn) shoves the hero 1 square west from (1,1).
            "shoved" => Shoved(),

            // A move:2 cost spends movement and moves nothing.
            "moveCost" => Ok(
                R, Scene(R, 7, extra: [AbilityFixtures.Dash]), new UseAbilityCommand(H, AbilityFixtures.Dash, new UnitsTarget([F]))).State,
            _ => throw new ArgumentOutOfRangeException(nameof(row)),
        };

        Assert.Equal(0, Budget(after, H).SquaresMoved);
        if (row != "shoved")
        {
            Assert.True(Budget(after, H).MovementUsed > 0);
        }
    }

    // The ally (3) shoves the hero, on the ally's turn, on the first seed where the shove moves it.
    private static GameState Shoved()
    {
        GameState Make(ulong seed)
        {
            var s = GameState.Create(Open, [Hero(1, 1, 1), ToughFoe(2, 6, 2), Hero(3, 2, 1, str: 5)], seed);
            return InFight(s, X, H, F);
        }

        StepResult Act(GameState s) => Engine.Apply(s, new UseAbilityCommand(X, Shove, new UnitsTarget([H])), R);
        var r = Act(Make(SeedWhere(Make, Act, r => r.Ok && r.Events.Any(e => e is ForcedMoved m && m.Moved == H && m.Squares == 1))));
        Assert.Equal(new GridPos(0, 1), r.State.FindUnit(H)!.Pos);
        return r.State;
    }

    [Fact]
    public void Out_of_combat_steps_count_nothing()
    {
        var s = Scene(R, 7, foe: ToughFoe(2, 6, 1), calm: true);
        var r = Ok(R, s, new MoveCommand(H, Direction.E));
        Assert.Equal(new GridPos(1, 1), r.State.FindUnit(H)!.Pos);
        Assert.Equal(0, Budget(r.State, H).SquaresMoved);
    }

    // M1-16e-2 Task 10 (lead's call 18): Driving's step counts one own square through Turns.CountOwnStep and spends no
    // movement. The hero pushes the foe from (1,1) to (2,1) with the Driving warhammer (strengthClass none, so not
    // Strained) and steps into (1,1).
    [Fact]
    public void A_Driving_step_counts_as_moved()
    {
        var rules = SignatureFixtures.Rules();
        GameState Make(ulong seed) => Scene(rules, seed, weapon: SignatureFixtures.DrivingWarhammer);
        StepResult Act(GameState x) => Engine.Apply(x, Command(H, F), rules);
        var s = Make(SeedWhere(Make, Act, PlainHit));
        Assert.False(Weapons.IsStrained(rules, s, H, rules.FindItem(SignatureFixtures.DrivingWarhammer)!));
        var before = Budget(s, H);

        var r = Act(s);
        Assert.True(PlainHit(r));
        Assert.Equal(new GridPos(1, 1), r.State.FindUnit(H)!.Pos);
        Assert.Equal(before.SquaresMoved + 1, Budget(r.State, H).SquaresMoved);
        Assert.Equal(before.MovementUsed, Budget(r.State, H).MovementUsed);
    }

    // --- TurnStartAdjacent (W 20.3 :2126-2129; lead's call 3) ---

    [Fact]
    public void Adjacency_is_taken_at_turn_start()
    {
        // The hero at (0,1); X, an ally, at (0,2) next to it; Y, a foe, at (2,1), 2 away. Y holds the turn first; ending
        // it starts the hero's turn (a real StartTurn). The hero then steps east, next to Y: the list keeps [X].
        var s = Scene(R, 7, foe: ToughFoe(2, 7, 0), others: [Hero(3, 0, 2), ToughFoe(4, 2, 1)]);
        s = InFight(s, Y, H, F, X);
        Assert.Empty(s.Combat!.TurnStartAdjacent);

        s = Ok(R, s, new EndTurnCommand(Y)).State;
        Assert.True(s.Combat!.HoldsTurn(H));
        Assert.Equal([X], s.Combat.TurnStartAdjacent.ToArray());

        s = Ok(R, s, new MoveCommand(H, Direction.E)).State;
        Assert.Equal([X], s.Combat!.TurnStartAdjacent.ToArray());
    }

    [Fact]
    public void The_facts_reset_at_the_next_own_turn()
    {
        // The hero steps 2 east to the foe at (3,1), attacks it (dagger: light, main hand, an Attack action), then steps
        // 2 back west, away from it. Then the round wraps to the hero's next turn.
        var s = Scene(R, 7, foe: ToughFoe(2, 3, 1));
        s = Ok(R, s, new MoveCommand(H, Direction.E)).State;
        s = Ok(R, s, new MoveCommand(H, Direction.E)).State;
        s = Ok(R, s, Command(H, F)).State;
        s = Ok(R, s, new MoveCommand(H, Direction.W)).State;
        s = Ok(R, s, new MoveCommand(H, Direction.W)).State;
        var set = Budget(s, H);
        Assert.Equal((4, 1, 1), (set.SquaresMoved, set.AttacksDeclared, set.LightAttackAction));
        Assert.Equal([F], s.Combat!.LungeUsed.ToArray());

        s = TurnOf(s, H);
        var reset = Budget(s, H);
        Assert.Equal((0, 0, 0), (reset.SquaresMoved, reset.AttacksDeclared, reset.LightAttackAction));
        Assert.Empty(s.Combat!.LungeUsed);
        Assert.Empty(s.Combat.TurnStartAdjacent);
    }

    // --- RecordAttackFacts (lead's call 8; Review Focus 2) ---

    [Fact]
    public void An_attack_after_one_square_uses_no_lunge()
    {
        var s = Scene(R, 7, foe: ToughFoe(2, 2, 1));
        s = Ok(R, s, new MoveCommand(H, Direction.E)).State;
        s = Ok(R, s, Command(H, F)).State;
        Assert.Equal((1, 1), (Budget(s, H).SquaresMoved, Budget(s, H).AttacksDeclared));
        Assert.Empty(s.Combat!.LungeUsed);
    }

    // M1-16e-1 Task 10 (lead's call 20; Review Focus 3): the LungeUsed mark reads the attack's item. Courtier's Rapier
    // (Quick Lunge) marks the target after 1 square. The rapier has Strength class none, so the hero is not Strained.
    [Fact]
    public void An_attack_after_one_square_with_Quick_Lunge_marks_the_target()
    {
        var s = Scene(R, 7, weapon: CourtiersRapier, foe: ToughFoe(2, 2, 1));
        s = Ok(R, s, new MoveCommand(H, Direction.E)).State;
        Assert.False(WeaponAttack.Plan(R, s, H, R.Ability(Attack), AttackMode.Melee, F).Strained);
        s = Ok(R, s, Command(H, F)).State;
        Assert.Equal((1, 1), (Budget(s, H).SquaresMoved, Budget(s, H).AttacksDeclared));
        Assert.Equal([F], s.Combat!.LungeUsed.ToArray());
    }

    // Pin: passes at HEAD; its positive control is An_attack_after_one_square_with_Quick_Lunge_marks_the_target.
    [Fact]
    public void An_attack_after_one_square_with_a_plain_rapier_marks_nothing()
    {
        var s = Scene(R, 7, weapon: Rapier, foe: ToughFoe(2, 2, 1));
        s = Ok(R, s, new MoveCommand(H, Direction.E)).State;
        s = Ok(R, s, Command(H, F)).State;
        Assert.Equal((1, 1), (Budget(s, H).SquaresMoved, Budget(s, H).AttacksDeclared));
        Assert.Empty(s.Combat!.LungeUsed);
    }

    // M1-16e-4 Task 8 (lead's call 24; W 7.6 :983): Lunging's granted steps count as moved, so two of them qualify Lunge.
    // The hero holds the Lunging rapier (strength class none) in its active main hand; the foe is 3 squares off at the
    // turn start. Take naming the foe, two granted steps east to (2,1), next to it, then attack it.
    [Fact]
    public void Two_granted_squares_qualify_Lunge()
    {
        var rules = ChargeFixtures.Rules();
        var s = Scene(rules, 7, weapon: ChargeFixtures.LungingRapier, foe: ToughFoe(2, 3, 1));
        Assert.False(Weapons.IsStrained(rules, s, H, rules.FindItem(ChargeFixtures.LungingRapier)!));
        Assert.True(Training.IsTrained(rules, s, H, rules.FindFamily("family.rapier")!));
        Assert.DoesNotContain(F, s.Combat!.TurnStartAdjacent);

        s = Ok(rules, s, new LungingCommand(H, F)).State;
        s = Ok(rules, s, new MoveCommand(H, Direction.E)).State;
        s = Ok(rules, s, new MoveCommand(H, Direction.E)).State;
        Assert.Equal((2, 0), (Budget(s, H).SquaresMoved, Budget(s, H).MovementUsed));

        var r = Ok(rules, s, Command(H, F));

        var lunge = Assert.Single(r.Events.OfType<VerbFired>(), v => v.Verb == VerbIds.Lunge);
        Assert.Equal((H, VerbResult.Applied), (lunge.Source, lunge.Result));
        Assert.Equal([F], lunge.Targets.ToArray());
        Assert.Contains(F, r.State.Combat!.LungeUsed);
        Assert.Equal((2, 0, 1), (Budget(r.State, H).SquaresMoved, Budget(r.State, H).MovementUsed, Budget(r.State, H).AttacksDeclared));
    }

    [Theory]
    [InlineData("hit")]
    [InlineData("miss")]
    [InlineData("ward")]
    [InlineData("onHit")]
    public void Each_weapon_attack_is_declared_once(string row)
    {
        StepResult r = row switch
        {
            "hit" => Seeded(seed => Scene(R, seed), x => Ok(R, x, Command(H, F)), PlainHit),
            "miss" => Seeded(seed => Give(Scene(R, seed), F, AbilityFixtures.Guarded), x => Ok(R, x, Command(H, F)), Missed),
            "ward" => Resumed(WardScene, DecisionKind.Reaction),
            "onHit" => Resumed(seed => Scene(R, seed, extra: [OnHitId]), DecisionKind.OnHit),
            _ => throw new ArgumentOutOfRangeException(nameof(row)),
        };

        // A resumed step raises no AttackDeclared of its own (Resumed checks the asking step's one).
        Assert.Equal(row is "hit" or "miss" ? 1 : 0, r.Events.OfType<AttackDeclared>().Count());
        Assert.Equal(1, Budget(r.State, H).AttacksDeclared);
    }

    // The step `act` gives on the first seeded state (through `make`) where it is `wanted`.
    private static StepResult Seeded(Func<ulong, GameState> make, Func<GameState, StepResult> act, Func<StepResult, bool> wanted)
    {
        var r = act(make(SeedWhere(make, act, wanted)));
        Assert.True(wanted(r));
        return r;
    }

    // The ward scene: the hero attacks its exposed ally (2) at (1,1), who holds the shield ward on ask; a tough foe (3)
    // far off keeps the fight going.
    private static GameState WardScene(ulong seed)
    {
        var plain = Hero(2, 1, 1);
        var ally = plain with
        {
            Abilities = [.. plain.Abilities.Append(AbilityFixtures.ShieldWard).Order(StringComparer.Ordinal)],
            Reactions = [new ReactionSetting(AbilityFixtures.ShieldWard, ReactionMode.AskMe)],
        };
        return Scene(R, seed, foe: ally, others: [ToughFoe(3, 7, 2)]);
    }

    // The hero's attack on unit 2 suspends on a `kind` decision; nothing is recorded while it waits. Declined, it resumes
    // into a hit (the first such seed); the resumed step is returned.
    private static StepResult Resumed(Func<ulong, GameState> make, DecisionKind kind)
    {
        StepResult Resume(GameState x)
        {
            var asked = Engine.Apply(x, Command(H, F), R);
            return asked.State.Pending is { } pending && pending.Kind == kind
                ? Engine.Apply(asked.State, new AnswerDecisionCommand(pending.Id, Resolution.Decline), R)
                : asked;
        }

        bool Hit(StepResult r) => r.Ok && r.State.Resolution is null && r.Events.Any(e => e is DamageDealt d && d.Target == F);
        var s = make(SeedWhere(make, Resume, Hit));

        var asked = Ok(R, s, Command(H, F));
        Assert.Equal(kind, asked.State.Pending!.Kind);
        Assert.Single(asked.Events.OfType<AttackDeclared>());
        Assert.Equal(0, Budget(asked.State, H).AttacksDeclared);

        var resumed = Ok(R, asked.State, new AnswerDecisionCommand(asked.State.Pending.Id, Resolution.Decline));
        Assert.True(Hit(resumed));
        return resumed;
    }

    [Fact]
    public void Skewers_second_unit_is_not_an_attack()
    {
        // The spear hits the foe and skewers X behind it, exposed, on the same roll.
        GameState Make(ulong seed)
        {
            var s = Scene(R, seed, Spear, others: [ToughFoe(3, 2, 1)]);
            return Give(s, X, AbilityFixtures.Exposed);
        }

        var r = Seeded(Make, x => Ok(R, x, Command(H, F)), r => PlainHit(r) && r.Events.Any(e => e is DamageDealt d && d.Target == X));
        Assert.Single(r.Events.OfType<AttackDeclared>());
        Assert.Equal(1, Budget(r.State, H).AttacksDeclared);
    }

    [Fact]
    public void An_opener_writes_no_facts()
    {
        // Owner answer 5: the opener (a dagger, the foe adjacent) is no own-turn attack. An ally (3) far off may take
        // slot 0, so the opener's own budget is seen before any turn start resets it. The opener's charge spends round
        // 1's first action, so the rules give two.
        var rules = R.WithActionsPerTurn(2);
        GameState Make(ulong seed) => Scene(rules, seed, calm: true, others: [Hero(3, 7, 0)]);
        StepResult Open(GameState x) => Engine.Apply(x, Command(H, F), rules);

        // Another unit holds round 1's first turn: the hero's budget is the opener's.
        var other = Seeded(Make, Open, r => r.Ok && r.State.Combat is { } c && !c.HoldsTurn(H) && c.Order[0] != H);
        var opened = Budget(other.State, H);
        Assert.Equal(1, opened.ActionsUsed);
        Assert.Equal((0, 0, 0), (opened.SquaresMoved, opened.AttacksDeclared, opened.LightAttackAction));
        Assert.Empty(other.State.Combat!.LungeUsed);

        // The hero holds slot 0: round 1's first turn starts fresh, its adjacency taken by BeginRound1's StartTurn.
        var first = Seeded(Make, Open, r => r.Ok && r.State.Combat is { } c && c.HoldsTurn(H) && c.Order[0] == H);
        var fresh = Budget(first.State, H);
        Assert.Equal((0, 0, 0), (fresh.SquaresMoved, fresh.AttacksDeclared, fresh.LightAttackAction));
        Assert.Empty(first.State.Combat!.LungeUsed);
        Assert.Equal([F], first.State.Combat.TurnStartAdjacent.ToArray());
    }

    [Theory]
    [InlineData("dagger", 1, 1)]
    [InlineData("thrown", 1, 1)]
    [InlineData("handaxe", 1, 1)]
    [InlineData("untrained", 1, 1)]
    [InlineData("longsword", 0, 1)]
    [InlineData("improvised", 0, 1)]
    [InlineData("unarmed", 0, 1)]
    [InlineData("shove", 0, 0)]
    [InlineData("grapple", 0, 0)]
    [InlineData("action", 0, 1)]
    // M1-17d-2 (lead's call 17): the bash beside a light main dagger counts as an attack declared and never sets the trigger.
    [InlineData("bash", 0, 1)]
    public void Only_a_light_main_hand_Attack_action_attack_sets_the_trigger(string row, int trigger, int declared)
    {
        // Owner answer 2: an Attack-action attack with the main-hand light weapon, melee or thrown, untrained or not.
        var rules = row == "untrained" ? R.WithUntrainedUnits([H]) : R;
        string weapon = row switch
        {
            "handaxe" => Handaxe,
            "longsword" => Longsword,
            _ => Dagger,
        };
        var s = row == "bash"
            ? Scene(rules, 7, Dagger, off: ItemFixtures.Shield, extra: [ActionAttack])
            : Scene(rules, 7, weapon, extra: [ActionAttack]);
        var command = row switch
        {
            "bash" => Command(H, F, AttackMode.Bash),
            "thrown" => Command(H, F, AttackMode.Throw),
            "improvised" => Command(H, F, AttackMode.Improvised),
            "unarmed" => Command(H, F, AttackMode.Unarmed),
            "shove" => new UseAbilityCommand(H, Shove, new UnitsTarget([F])),
            "grapple" => new UseAbilityCommand(H, Grapple, new UnitsTarget([F])),
            "action" => new UseAbilityCommand(H, ActionAttack, new UnitsTarget([F])),
            _ => Command(H, F),
        };

        var budget = Budget(Ok(rules, s, command).State, H);
        Assert.Equal(1, budget.ActionsUsed);
        Assert.Equal((trigger, declared), (budget.LightAttackAction, budget.AttacksDeclared));
    }
}
