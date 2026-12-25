using System.Collections.Immutable;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Content;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Dungeon.Sim.Tools;
using Xunit;

namespace Dungeon.Core.Tests;

// The class shares its name with its namespace, so name it explicitly inside this namespace.
using Conditions = Dungeon.Core.Conditions.Conditions;

/// <summary>
/// M1-14b Task 2 (plan call 2; AB 7.2): the Disengage action, read from the repository's content. It spends the action and
/// sets <see cref="TurnBudget.Disengaged"/>, which clears with the budget (the unit's own turn start, fight start and
/// end), is saved and digested, is never carried in an opener charge, and save version 13.
/// </summary>
public class DisengageTests
{
    private static readonly UnitId P1 = new(1);
    private static readonly UnitId P2 = new(2);
    private static readonly UnitId E3 = new(3);

    private const string Disengage = "act.disengage";
    private const string Dash = "act.dash";

    private static readonly ImmutableArray<string> Held = [Dash, Disengage];

    private static readonly ContentSet Content =
        ContentLoader.Load(ContentDirectory.Read(Path.Combine(RepoRoot.Find(), "content")));

    private static readonly RulesContext R = RulesContext.Create(Content);

    private static readonly GridMap Open = GridMap.Parse(".........", ".........", ".........", ".........", ".........");

    // P1 (party) at (2,2), P2 (party) at (3,2), E3 (enemy) at (2,3), every unit holding Dash and Disengage; out of combat.
    private static GameState Calm() =>
        GameState.Create(
            Open,
            [
                Fixtures.U(1, 2, 2) with { Abilities = Held },
                Fixtures.U(2, 3, 2) with { Abilities = Held },
                new Unit(E3, new GridPos(2, 3), Faction.Enemy, [], Fixtures.EnemyStats, 12) { Abilities = Held },
            ],
            7,
            hero: P1);

    // As Calm, in round 1 of a fight in the order P1, P2, E3, P1 holding the turn.
    private static GameState Fight() => AbilityFixtures.InCombat(Calm(), 1, 2, 3);

    private static StepResult Apply(GameState s, Command c) => Engine.Apply(s, c, R);

    private static GameState Ok(GameState s, Command c)
    {
        var r = Apply(s, c);
        Assert.True(r.Ok, r.Error.ToString());
        return r.State;
    }

    // Refused at no cost: the same state (so the same digest, combat counter and tick) and no events.
    private static void AssertRefused(GameState s, Command c, CommandError e)
    {
        var digest = StateDigest.Of(s);
        var r = Apply(s, c);
        Assert.Equal(e, r.Error);
        Assert.Same(s, r.State);
        Assert.Empty(r.Events);
        Assert.Equal(digest, StateDigest.Of(r.State));
        Assert.Equal(s.Rng.Combat.Counter, r.State.Rng.Combat.Counter);
        Assert.Equal(s.Tick, r.State.Tick);
    }

    private static UseAbilityCommand Self(UnitId user, string ability) => new(user, ability, new SelfTarget());

    private static TurnBudget Budget(GameState s, UnitId unit) => s.FindUnit(unit)!.Budget;

    private static GameState WithBudget(GameState s, UnitId unit, TurnBudget budget)
    {
        var u = s.FindUnit(unit)!;
        return s with { Units = s.Units.SetItem(s.Units.IndexOf(u), u with { Budget = budget }) };
    }

    private static GameState Disengaged(GameState s, UnitId unit) =>
        WithBudget(s, unit, Budget(s, unit) with { Disengaged = true });

    // --- The action ---

    [Fact]
    public void Disengage_spends_the_action_and_sets_Disengaged()
    {
        var s = Fight();
        long left = Turns.MovementLeft(R, s, P1);
        var r = Apply(s, Self(P1, Disengage));
        Assert.True(r.Ok, r.Error.ToString());

        Assert.Equal(new TurnBudget(0, 1, false, false, false, false, Disengaged: true), Budget(r.State, P1));
        Assert.Equal(left, Turns.MovementLeft(R, r.State, P1));
        Assert.Contains(r.Events, e => e is AbilityResolved { User: var u, AbilityId: Disengage } && u == P1);
        Assert.Equal(s.Rng.Combat.Counter, r.State.Rng.Combat.Counter);

        // The record's shape (plan call 2).
        var ability = R.Ability(Disengage);
        Assert.Equal(ActionHook.Disengage, ability.Hook);
        Assert.Equal(new AbilityCost(CostKind.Action), ability.Cost);
        Assert.Equal(TargetShape.Self, ability.Target!.Shape);
        Assert.Null(ability.Resolve);
        Assert.True(ability.CombatOnly);
        Assert.Equal("Disengage", Content.Find<StringEntry>($"ability.{Disengage}.name")!.Text);
    }

    [Fact]
    public void Disengage_twice_needs_two_actions()
    {
        // One action a turn in M1: the second Disengage is refused at no cost, and the bit stays set.
        var s = Ok(Fight(), Self(P1, Disengage));
        AssertRefused(s, Self(P1, Disengage), CommandError.NoActionLeft);
        Assert.Equal(CommandError.NoActionLeft, AbilityUse.CheckTarget(R, s, P1, Disengage, new SelfTarget()));
        Assert.True(Budget(s, P1).Disengaged);
        Assert.Equal(1, Budget(s, P1).ActionsUsed);
    }

    [Fact]
    public void A_disengage_record_with_a_resolve_is_refused()
    {
        const string Plain = """{"id": "test.a", "kind": "atWill", "cost": "action", "target": {"shape": "self"}, "hook": "disengage"}""";
        Assert.Equal(ActionHook.Disengage, LoadAbilities(Plain).Find<AbilityDefinition>("test.a")!.Hook);

        var ex = Assert.Throws<ContentLoadException>(() => LoadAbilities(Plain.Replace(
            "}, \"hook\"", "}, \"resolve\": {\"skill\": \"stealth\", \"against\": \"passivePerception\", \"scope\": \"hide\"}, \"hook\"",
            StringComparison.Ordinal)));
        Assert.Equal("$.abilities[0].hook", ex.Field);
    }

    [Fact]
    public void An_unknown_hook_message_names_disengage()
    {
        var unknown = R.Ability(Disengage) with { Hook = (ActionHook)99 };
        var problem = AbilityRules.Check(unknown, "$.abilities[0]");
        Assert.NotNull(problem);
        Assert.Equal("$.abilities[0].hook", problem.Value.Field);
        // Re-pinned in M1-17f-1 Task 3 (critic S1): the raise hook joins the list; M1-20b: onslaught.
        Assert.Equal("unknown hook 99; the hooks are none, dash, rally, disengage, raise and onslaught.", problem.Value.Problem);
    }

    [Fact]
    public void Disengage_refusals()
    {
        // No action left: a Dash spent it.
        AssertRefused(Ok(Fight(), Self(P1, Dash)), Self(P1, Disengage), CommandError.NoActionLeft);

        // Stunned denies the action.
        var stunned = Conditions.Insert(R, Fight(), Catalogue.Stunned, P1, new EffectSource(E3), ConditionInsert.None).Next;
        AssertRefused(stunned, Self(P1, Disengage), CommandError.ActionDenied);

        // Not P2's turn.
        AssertRefused(Fight(), Self(P2, Disengage), CommandError.NotYourTurn);

        // Out of combat (combatOnly; it opens no fight).
        AssertRefused(Calm(), Self(P1, Disengage), CommandError.NotInCombat);
        Assert.Equal(CommandError.NotInCombat, AbilityUse.CheckTarget(R, Calm(), P1, Disengage, new SelfTarget()));
    }

    [Fact]
    public void Disengaged_clears_at_the_units_next_turn_start_and_at_fight_start_and_end()
    {
        // The unit's own next turn start: the bit lasts through the other units' turns, then clears.
        var s = Ok(Fight(), Self(P1, Disengage));
        s = Ok(s, new EndTurnCommand(P1));
        Assert.Equal(P2, s.Combat!.CurrentUnit);
        Assert.True(Budget(s, P1).Disengaged);
        s = Ok(s, new EndTurnCommand(P2));
        Assert.Equal(E3, s.Combat!.CurrentUnit);
        Assert.True(Budget(s, P1).Disengaged);
        s = Ok(s, new EndTurnCommand(E3));
        Assert.Equal(P1, s.Combat!.CurrentUnit);
        Assert.Equal(default, Budget(s, P1));

        // Fight start: every budget starts fresh.
        var calm = Disengaged(Disengaged(Calm(), P1), E3);
        var (_, fight) = Turns.StartCombat(R, calm);
        Assert.All(fight.Units, u => Assert.False(u.Budget.Disengaged));

        // Fight end: the last enemy dies and every budget is fresh.
        var won = Disengaged(Disengaged(Fight(), P1), P2);
        var lethal = new DamageRoll([new PartRoll(new DamagePart(DamageType.Slashing, 0, 0, 30), [], 30)], false);
        var (_, killed) = Harm.Deal(R, won, E3, lethal);
        var (_, over) = CombatEnd.EndIfWon(R, killed);
        Assert.Null(over.Combat);
        Assert.All(over.Units, u => Assert.False(u.Budget.Disengaged));
    }

    // --- Save version 13 ---

    [Fact]
    public void A_budget_with_Disengaged_saves_loads_and_digests_differently()
    {
        var plain = Fight();
        var s = Disengaged(plain, P1);
        var json = Snapshot.Save(s);
        Assert.StartsWith("{" + SaveText.Version + ",", json);
        Assert.Contains("\"movementGranted\":0,\"disengaged\":true,\"attacksUsed\":0", json);

        var loaded = Snapshot.Load(json);
        Assert.True(Budget(loaded, P1).Disengaged);
        Assert.Equal(json, Snapshot.Save(loaded));
        Assert.Equal(StateDigest.Of(s), StateDigest.Of(loaded));

        Assert.NotEqual(StateDigest.Of(plain), StateDigest.Of(s));
        Assert.NotEqual(StateDigest.Of(Disengaged(plain, P2)), StateDigest.Of(s));
    }

    [Fact]
    public void A_save_missing_disengaged_is_a_format_error()
    {
        var json = Snapshot.Save(Calm());
        Assert.Contains(",\"disengaged\":false", json);
        Assert.Throws<SnapshotFormatException>(() => Snapshot.Load(json.Replace(",\"disengaged\":false", "")));
    }

    [Fact]
    public void A_v12_save_is_refused()
    {
        var json = Snapshot.Save(Calm()).Replace("{" + SaveText.Version + ",", "{\"version\":12,");
        var ex = Assert.Throws<SnapshotVersionException>(() => Snapshot.Load(json));
        Assert.Equal(12, ex.Found);
        Assert.Contains($"it reads version {SaveText.Current}", ex.Message);
    }

    [Fact]
    public void An_opener_charge_carrying_Disengaged_is_refused()
    {
        // The fight held before round 1, the hero's action paid and its budget Disengaged (so only the charge is wrong).
        var held = Turns.BeginCombat(R, Calm()).Next;
        var action = new TurnBudget(0, 1, false, false, false, false);
        held = WithBudget(held, P1, action with { Disengaged = true });

        Assert.Throws<ArgumentException>(() => Turns.MarkOpener(held, P1, new OpenerCharge(action with { Disengaged = true }, [])));
        Assert.False(GameState.Includes(action, action with { Disengaged = true }));
        Assert.True(GameState.Includes(action with { Disengaged = true }, action));

        // The good mark loads (with the hero's slot later and the marker cleared); the same mark carrying the bit does not.
        var marked = Turns.MarkOpener(held, P1, new OpenerCharge(action, []));
        var later = marked with { Combat = new CombatState([P2, E3, P1], 0, 1) };
        var json = Snapshot.Save(later);
        Assert.Equal(json, Snapshot.Save(Snapshot.Load(json)));
        const string Charged = "\"charged\":{\"movementUsed\":0,\"actionsUsed\":1,\"bonusUsed\":false,\"reactionUsed\":false,"
            + "\"freeUsed\":false,\"campSpent\":false,\"movementGranted\":0,\"disengaged\":false,\"attacksUsed\":0,\"attacksAllowed\":0,\"actionWeapon\":null,\"bonusWeapon\":null,\"squaresMoved\":0,\"attacksDeclared\":0,\"lightAttackAction\":0,\"raised\":false,\"extraActions\":0,\"stopped\":false,\"stopGranted\":0,\"stopUsed\":0}";
        Assert.Contains(Charged, json);
        Assert.Throws<SnapshotFormatException>(
            () => Snapshot.Load(json.Replace(Charged, Charged.Replace("\"disengaged\":false", "\"disengaged\":true"))));
    }

    // M1-16b-2 WA-38: an opener charge never holds an open Attack action or a weapon id.
    [Theory]
    [InlineData(1, 2, null, null)]
    [InlineData(0, 0, 4, null)]
    [InlineData(0, 0, null, 4)]
    public void An_opener_charge_holding_an_attack_counter_or_a_weapon_id_is_refused(
        int used, int allowed, int? actionWeapon, int? bonusWeapon)
    {
        var held = Turns.BeginCombat(R, Calm()).Next;
        var action = new TurnBudget(0, 1, false, false, false, false);
        var bad = action with { AttacksUsed = used, AttacksAllowed = allowed, ActionWeapon = actionWeapon, BonusWeapon = bonusWeapon };
        held = WithBudget(held, P1, action);

        var ex = Assert.Throws<ArgumentException>(() => Turns.MarkOpener(held, P1, new OpenerCharge(bad, [])));
        Assert.Contains("an opener charge holds an open Attack action or a weapon id", ex.Message);

        var marked = Turns.MarkOpener(held, P1, new OpenerCharge(action, []));
        var json = Snapshot.Save(marked with { Combat = new CombatState([P2, E3, P1], 0, 1) });
        const string Tail = "\"attacksUsed\":0,\"attacksAllowed\":0,\"actionWeapon\":null,\"bonusWeapon\":null,\"squaresMoved\":0,\"attacksDeclared\":0,\"lightAttackAction\":0,\"raised\":false,\"extraActions\":0,\"stopped\":false,\"stopGranted\":0,\"stopUsed\":0}";
        string badTail = $"\"attacksUsed\":{used},\"attacksAllowed\":{allowed},\"actionWeapon\":{actionWeapon?.ToString() ?? "null"},"
            + $"\"bonusWeapon\":{bonusWeapon?.ToString() ?? "null"},\"squaresMoved\":0,\"attacksDeclared\":0,\"lightAttackAction\":0,\"raised\":false,\"extraActions\":0,\"stopped\":false,\"stopGranted\":0,\"stopUsed\":0}}";
        string charged = "\"charged\":{";
        int at = json.IndexOf(charged, StringComparison.Ordinal);
        Assert.True(at >= 0);
        int tailAt = json.IndexOf(Tail, at, StringComparison.Ordinal);
        Assert.True(tailAt >= 0);
        var edited = json[..tailAt] + badTail + json[(tailAt + Tail.Length)..];
        var load = Assert.Throws<SnapshotFormatException>(() => Snapshot.Load(edited));
        Assert.Contains("an opener charge holds an open Attack action or a weapon id", load.Message);
    }

    private static ContentSet LoadAbilities(string record) =>
        ContentLoader.Load(
            [new ContentFile("abilities/abilities.json", "{\"abilities\": [" + record + "]}")],
            [new AbilitiesKind(), new EffectsKind()]);
}
