using System.Collections.Immutable;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Content;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.ConditionFixtures;
using static Dungeon.Core.Tests.Fixtures;

namespace Dungeon.Core.Tests;

// The classes share their names with their namespaces, so name them explicitly inside this namespace.
using Conditions = Dungeon.Core.Conditions.Conditions;
using Damage = Dungeon.Core.Damage.Damage;
using Effects = Dungeon.Core.Effects.Effects;

/// <summary>
/// M1-13a Task 2 (plan calls 2, 3 and 4): the modifier <c>when</c> gate on a condition's roll-mode modifiers, read per
/// instance against the other party and the instance's source (Review Focus 3); the untyped tick; and the linked
/// <c>onApply</c>, which ends with its parent through the sustained cascade.
/// </summary>
public class ConditionGateTests
{
    private static readonly UnitId P1 = new(1);
    private static readonly UnitId E3 = new(3);
    private static readonly UnitId E4 = new(4);

    private const string Prone = "test.gate.prone";
    private const string Grappled = "test.gate.grappled";
    private const string Fright = "test.gate.fright";
    private const string Brace = "test.gate.brace";
    private const string Bleed = "test.gate.bleed";
    private const string Grip = "test.gate.grip";
    private const string Gripping = "test.gate.gripping";
    private const string Pinned = "test.gate.pinned";
    private const string Immune = "test.gate.immune";

    private static string Mode(string target, string mode, string when) =>
        $$"""{"target": "{{target}}", "rollMode": "{{mode}}", "when": "{{when}}"}""";

    private static readonly string[] Extra =
    [
        // Prone-like: adjacent attackers have advantage, attackers at 2+ disadvantage; its own attacks disadvantage.
        $$"""{"id": "{{Prone}}", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 3}], "modifiers": [{{Mode("attacksAgainst", "advantage", "adjacent")}}, {{Mode("attacksAgainst", "disadvantage", "notAdjacent")}}, {"target": "attackRoll", "rollMode": "disadvantage"}]}""",
        // Grappled-like: disadvantage on attacks against anyone but the holder (the instance's source).
        $$"""{"id": "{{Grappled}}", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 3}], "modifiers": [{{Mode("attackRoll", "disadvantage", "targetIsNotSource")}}]}""",
        // Frightened-like: disadvantage on attacks and skill checks while the source is in sight.
        $$"""{"id": "{{Fright}}", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 2}], "modifiers": [{{Mode("attackRoll", "disadvantage", "sourceInSight")}}, {{Mode("skillCheck", "disadvantage", "sourceInSight")}}]}""",
        // A save advantage gated on adjacency: a save has no other party, so it never applies.
        $$"""{"id": "{{Brace}}", "polarity": "beneficial", "duration": [{"turns": 3}], "modifiers": [{{Mode("saveRoll", "advantage", "adjacent")}}]}""",
        // Bleeding-like: an untyped tick.
        $$"""{"id": "{{Bleed}}", "polarity": "harmful", "tier": "minor", "intensity": {"kind": "valued", "valueCap": 6}, "tick": {"untyped": true}, "duration": [{"turns": 3}]}""",
        // A grapple pair: Grip on the grappled unit gives its source a linked Gripping.
        $$"""{"id": "{{Grip}}", "polarity": "harmful", "tier": "minor", "intensity": {"kind": "binary", "noRefresh": true}, "duration": [{"turns": 2}], "relations": [{"kind": "onApply", "apply": "{{Gripping}}", "to": "source", "linked": true}]}""",
        $$"""{"id": "{{Gripping}}", "polarity": "beneficial"}""",
        $$"""{"id": "{{Pinned}}", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 2}]}""",
    ];

    private static string ImmuneToAll()
    {
        var flags = string.Join(", ", DamageIds.LadderFlags.Where(f => f.StartsWith(DamageIds.ImmunePrefix, StringComparison.Ordinal))
            .Select(f => $$"""{"target": "unit", "flag": "{{f}}"}"""));
        return $$"""{"id": "{{Immune}}", "kind": "trait", "modifiers": [{{flags}}]}""";
    }

    private static readonly RulesContext R = RulesContext.Create(Load([.. EffectRecords, ImmuneToAll()], [.. Records, .. Extra]));

    private static readonly AttackSpec Swing = new(Ability.Strength, false);

    // P1 (party) at (0,1); E3 adjacent at (1,1); E4 two squares off at (2,1). In round 1, P1's Act phase.
    private static GameState Fight(GridMap? map = null, GridPos? e4 = null) =>
        GameState.Create(
            map ?? GridMap.Parse(".......", ".......", "......."),
            [
                new Unit(P1, new GridPos(0, 1), Faction.Party, [], Fixtures.Stats, FullHp),
                new Unit(E3, new GridPos(1, 1), Faction.Enemy, [], EnemyStats, 12),
                new Unit(E4, e4 ?? new GridPos(2, 1), Faction.Enemy, [], EnemyStats, 12),
            ],
            7,
            RunConfig.M1 with { RouteFloorCount = 3 },
            hero: P1) with
        {
            Floor = 3,
            Combat = new CombatState([P1, E3, E4], 0, 1),
            Step = ClockStep.Act,
            Phase = 5,
        };

    private static GameState Insert(GameState s, string id, UnitId holder, UnitId? source) =>
        Conditions.Insert(R, s, id, holder, new EffectSource(source), ConditionInsert.None).Next;

    private static RollMode Attack(GameState s, UnitId attacker, UnitId defender) =>
        Contests.PrepareAttack(R, s, attacker, defender, Swing).Mode;

    private static GameState Without(GameState s, UnitId unit) =>
        s with { Units = s.Units.Remove(s.FindUnit(unit)!) };

    // --- Prone-like (Review Focus 3) ---

    [Fact]
    public void An_adjacent_attacker_has_advantage_and_one_at_2_has_disadvantage()
    {
        var s = Insert(Fight(), Prone, P1, E3);

        Assert.Equal(RollMode.Advantage, Attack(s, E3, P1));
        Assert.Equal(RollMode.Disadvantage, Attack(s, E4, P1));

        // The boundary is the distance, not who: E4 diagonally adjacent gains the advantage, and at 3 keeps the disadvantage.
        Assert.Equal(RollMode.Advantage, Attack(Insert(Fight(e4: new GridPos(1, 0)), Prone, P1, E3), E4, P1));
        Assert.Equal(RollMode.Disadvantage, Attack(Insert(Fight(e4: new GridPos(3, 2)), Prone, P1, E3), E4, P1));

        // The fold with the source query alone: no other party fails both distance gates closed.
        Assert.Equal(RollMode.Normal, Effects.RollModeOf(R, s, P1, "attacksAgainst"));
    }

    [Fact]
    public void Its_own_attacks_have_disadvantage()
    {
        var s = Insert(Fight(), Prone, P1, E3);

        Assert.Equal(RollMode.Disadvantage, Attack(s, P1, E3));
        Assert.Equal(RollMode.Disadvantage, Attack(s, P1, E4));
    }

    // --- Grappled-like (Review Focus 3) ---

    [Fact]
    public void Grappled_attacks_against_the_holder_are_normal_and_against_another_have_disadvantage()
    {
        // E3 grapples P1: P1's Grappled instance has E3 as its source.
        var s = Insert(Fight(), Grappled, P1, E3);

        Assert.Equal(RollMode.Normal, Attack(s, P1, E3));
        Assert.Equal(RollMode.Disadvantage, Attack(s, P1, E4));

        // Attacks against the grappled unit are untouched.
        Assert.Equal(RollMode.Normal, Attack(s, E4, P1));

        // With no other party the gate fails closed.
        Assert.Equal(RollMode.Normal, Effects.RollModeOf(R, s, [(P1, "attackRoll", (UnitId?)null)]));
    }

    // --- Frightened-like (Review Focus 3) ---

    [Fact]
    public void Frightened_penalty_applies_only_while_the_source_is_in_sight()
    {
        // E3 frightens P1 from (1,1) in the open: the penalty holds on attacks and skill checks.
        var open = Insert(Fight(), Fright, P1, E3);
        Assert.Equal(RollMode.Disadvantage, Attack(open, P1, E4));
        Assert.Equal(RollMode.Disadvantage, Contests.PrepareSkill(R, open, P1, Skill.Athletics, 10).Mode);

        // A wall between P1 and E4, its source: out of sight, the penalty is off, whoever P1 attacks.
        var walled = Insert(Fight(GridMap.Parse("..#....", "..#....", "..#...."), new GridPos(3, 1)), Fright, P1, E4);
        Assert.False(Sight.CanSee(walled.Map, new GridPos(0, 1), new GridPos(3, 1)));
        Assert.Equal(RollMode.Normal, Attack(walled, P1, E3));
        Assert.Equal(RollMode.Normal, Contests.PrepareSkill(R, walled, P1, Skill.Athletics, 10).Mode);

        // A gone source is never in sight.
        var gone = Without(open, E3);
        Assert.Equal(RollMode.Normal, Attack(gone, P1, E4));
        Assert.Equal(RollMode.Normal, Contests.PrepareSkill(R, gone, P1, Skill.Athletics, 10).Mode);

        // So is the environment.
        var environment = Insert(Fight(), Fright, P1, null);
        Assert.Equal(RollMode.Normal, Attack(environment, P1, E4));
    }

    [Fact]
    public void when_on_a_non_roll_mode_modifier_is_refused()
    {
        string add = $$"""{"id": "test.gate.bad", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 1}], "modifiers": [{"target": "speed", "add": -1, "when": "adjacent"}]}""";
        var ex = Assert.Throws<ContentLoadException>(() => Load(EffectRecords, [add]));
        Assert.Equal("$.conditions[0].modifiers[0].when", ex.Field);

        string flag = $$"""{"id": "test.gate.bad", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 1}], "modifiers": [{"target": "unit", "flag": "incapacitated", "when": "sourceInSight"}]}""";
        Assert.Equal("$.conditions[0].modifiers[0].when", Assert.Throws<ContentLoadException>(() => Load(EffectRecords, [flag])).Field);

        string unknown = $$"""{"id": "test.gate.bad", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 1}], "modifiers": [{{Mode("attackRoll", "disadvantage", "nearby")}}]}""";
        Assert.Equal("$.conditions[0].modifiers[0].when", Assert.Throws<ContentLoadException>(() => Load(EffectRecords, [unknown])).Field);
    }

    [Fact]
    public void when_on_a_plain_effect_is_refused()
    {
        string effect = $$"""{"id": "test.gate.plain", "kind": "trait", "modifiers": [{{Mode("attackRoll", "advantage", "adjacent")}}]}""";
        var ex = Assert.Throws<ContentLoadException>(() => Load([effect], []));
        Assert.Equal("effects/effects.json", ex.File);
        Assert.Equal("$.effects[0].modifiers[0].when", ex.Field);
    }

    [Fact]
    public void An_adjacent_gate_fails_closed_on_a_save()
    {
        // E3 stands adjacent, yet a save has no other party: the gated advantage does not apply.
        var s = Insert(Fight(), Brace, P1, E3);

        Assert.Equal(RollMode.Normal, Contests.PrepareSave(R, s, P1, Save.Reflex, 10).Mode);
    }

    // --- The untyped tick (plan call 2) ---

    [Fact]
    public void An_untyped_tick_ignores_immunity()
    {
        // P1 is immune to every damage type; a typed part deals nothing, an untyped one passes the ladder at Normal.
        var s = Effects.Apply(Fight(), Immune, P1, new EffectSource(P1));
        var typed = Damage.Resolve(R, s, P1, new DamageRoll([new PartRoll(new DamagePart(DamageType.Fire, 0, 0, 3), [], 3)], false), tick: true);
        Assert.Equal(0, typed.Total);
        var untyped = Damage.Resolve(R, s, P1, new DamageRoll([new PartRoll(DamagePart.UntypedFlat(3), [], 3)], false), tick: true);
        Assert.Equal(3, untyped.Total);
        Assert.Equal(LadderStep.Normal, Assert.Single(untyped.Parts).Step);

        // The record reads as an untyped tick, and the turn-start batch deals its value through immunity.
        Assert.Null(R.Condition(Bleed).Tick!.DamageType);
        s = Conditions.Insert(R, s, Bleed, P1, new EffectSource(E3), new ConditionInsert(Value: 4)).Next;
        int firings = 0;
        var (events, next) = Clock.TurnStart(R, s, P1, ref firings);
        Assert.Equal(4, Assert.Single(events.OfType<DamageDealt>()).Total);
        Assert.Equal(FullHp - 4, next.FindUnit(P1)!.Hp);

        // The out-of-combat 1-HP floor still applies to an untyped tick.
        var calm = s with { Combat = null, Step = ClockStep.None };
        var floored = Damage.Resolve(R, calm, P1, new DamageRoll([new PartRoll(DamagePart.UntypedFlat(100), [], 100)], false), tick: true);
        Assert.Equal((1, ClampReason.OutOfCombat), (floored.HpAfter, floored.Clamp!.Value));
    }

    [Fact]
    public void untyped_and_damageType_together_are_refused()
    {
        string both = """{"id": "test.gate.bad", "polarity": "harmful", "tier": "minor", "tick": {"untyped": true, "damageType": "fire"}, "duration": [{"turns": 1}]}""";
        var ex = Assert.Throws<ContentLoadException>(() => Load(EffectRecords, [both]));
        Assert.Equal("$.conditions[0].tick.untyped", ex.Field);

        string isFalse = """{"id": "test.gate.bad", "polarity": "harmful", "tier": "minor", "tick": {"untyped": false}, "duration": [{"turns": 1}]}""";
        Assert.Equal("$.conditions[0].tick.untyped", Assert.Throws<ContentLoadException>(() => Load(EffectRecords, [isFalse])).Field);

        string neither = """{"id": "test.gate.bad", "polarity": "harmful", "tier": "minor", "tick": {}, "duration": [{"turns": 1}]}""";
        Assert.Equal("$.conditions[0].tick.damageType", Assert.Throws<ContentLoadException>(() => Load(EffectRecords, [neither])).Field);
    }

    // --- The linked onApply (plan call 4) ---

    [Fact]
    public void A_linked_onApply_ends_with_its_parent()
    {
        var (_, s, outcome, _) = Conditions.Run(R, Fight(), new ConditionApplication(Grip, P1, new EffectSource(E3), ConditionEntry.SkillAction));
        Assert.Equal(ConditionOutcomeKind.Applied, outcome.Kind);
        var parent = Assert.Single(s.Effects, e => e.EffectId == Grip && e.Holder == P1);
        var child = Assert.Single(s.Effects, e => e.EffectId == Gripping && e.Holder == E3);
        Assert.Equal(parent.Seq, child.Condition!.SustainedBy);
        Assert.Empty(child.Condition.Terms);

        var (ended, after) = Conditions.End(R, s, parent.Seq, ConditionEndReason.Cured);
        Assert.Equal(
            [new ConditionEnded(parent.Seq, Grip, P1, ConditionEndReason.Cured), new ConditionEnded(child.Seq, Gripping, E3, ConditionEndReason.Ended)],
            ended.OfType<ConditionEnded>().ToArray());
        Assert.DoesNotContain(after.Effects, e => e.EffectId == Gripping);

        // An unlinked onApply still sets no sustainer.
        var (_, knocked, _, _) = Conditions.Run(R, Fight(), new ConditionApplication(Knock, P1, new EffectSource(E3), ConditionEntry.SkillAction));
        Assert.Null(Assert.Single(knocked.Effects, e => e.EffectId == ConditionFixtures.Prone).Condition!.SustainedBy);
    }

    [Fact]
    public void A_linked_onApply_needs_a_beneficial_termless_record_and_a_noRefresh_parent()
    {
        string Parent(string apply, string intensity = """, "intensity": {"kind": "binary", "noRefresh": true}""") =>
            $$"""{"id": "test.gate.parent", "polarity": "harmful", "tier": "minor"{{intensity}}, "duration": [{"turns": 2}], "relations": [{"kind": "onApply", "apply": "{{apply}}", "to": "source", "linked": true}]}""";

        // A harmful child is refused (the rules context: cross-record).
        var harmful = Assert.Throws<ContentLoadException>(() => RulesContext.Create(Load(EffectRecords, [Parent(Pinned), .. Records, Extra[7]])));
        Assert.Equal("$.conditions[0].relations[0].apply", harmful.Field);

        // A beneficial child with duration terms is refused.
        var timed = Assert.Throws<ContentLoadException>(() => RulesContext.Create(Load(EffectRecords, [Parent(Ward), .. Records])));
        Assert.Equal("$.conditions[0].relations[0].apply", timed.Field);

        // A parent that refreshes is refused at load (the record alone).
        var refreshes = Assert.Throws<ContentLoadException>(() => Load(EffectRecords, [Parent(Gripping, ""), Extra[6]]));
        Assert.Equal("$.conditions[0].relations[0].linked", refreshes.Field);

        // linked is written true or left out, and belongs to onApply only.
        string isFalse = Parent(Gripping).Replace("\"linked\": true", "\"linked\": false", StringComparison.Ordinal);
        Assert.Equal("$.conditions[0].relations[0].linked", Assert.Throws<ContentLoadException>(() => Load(EffectRecords, [isFalse, Extra[6]])).Field);
        string onEnd = $$"""{"id": "test.gate.parent", "polarity": "harmful", "tier": "minor", "intensity": {"kind": "binary", "noRefresh": true}, "duration": [{"turns": 2}], "relations": [{"kind": "onEnd", "except": ["cancelled"], "apply": "{{Gripping}}", "linked": true}]}""";
        Assert.Equal("$.conditions[0].relations[0].linked", Assert.Throws<ContentLoadException>(() => Load(EffectRecords, [onEnd, Extra[6]])).Field);

        // The good shape loads.
        _ = RulesContext.Create(Load(EffectRecords, [.. Records, Parent(Gripping), Extra[6]]));
    }
}
