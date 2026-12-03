using System.Collections.Immutable;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Content;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.ConditionFixtures;

namespace Dungeon.Core.Tests;

// The classes share their names with their namespaces, so name them explicitly inside this namespace.
using Conditions = Dungeon.Core.Conditions.Conditions;

/// <summary>
/// M1-13a Task 4 (plan call 8; CO 20.1): the ability <c>effects</c> object form (<c>{condition, value?, duration?,
/// worsen?}</c>), its load checks (the band, <c>worsen</c> only on a limited ability, Grappled with Prone only on a
/// limited ability), and the harmful-use test <see cref="Resolution.IsHarmful"/>.
/// </summary>
public class AbilityEffectFormTests
{
    private const string AbilitiesFile = "abilities/abilities.json";

    private static readonly UnitId P1 = new(1);
    private static readonly UnitId P2 = new(2);
    private static readonly UnitId E3 = new(3);

    /// <summary>Prone's fixed id (CO 18), as a fixture record: harmful, minor, <c>turns:3</c>.</summary>
    private const string CondProne = "cond.prone";

    private static readonly string ProneRecord =
        $$$"""{"id": "{{{CondProne}}}", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 3}]}""";

    private static readonly string[] AllConditions = [.. Records, .. DenialFixtures.Extra, ProneRecord];

    private static readonly GridMap Open = GridMap.Parse(".......", ".......", ".......");

    // --- Loading ---

    [Fact]
    public void A_string_entry_loads_as_before()
    {
        var set = Load(
            AbilitiesJson("""{"id": "test.a", "kind": "atWill", "cost": "action", "target": {"shape": "single", "range": 1}, "effects": ["test.plain", "test.cond.slow"]}"""));
        var a = set.Find<AbilityDefinition>("test.a")!;

        Assert.Equal<AbilityEffect>([new AbilityEffect(Plain, null, null, 0), new AbilityEffect(Slow, null, null, 0)], a.Effects.ToArray());
        Assert.NotNull(RulesContext.Create(set, pools: AbilityFixtures.PoolTable));

        // The one-argument constructor is the string form.
        Assert.Equal(new AbilityEffect(Slow, null, null, 0), new AbilityEffect(Slow));
    }

    [Fact]
    public void An_object_entry_loads_its_overrides()
    {
        var set = Load(AbilitiesJson(
            $$"""{"id": "test.a", "kind": "limited", "cost": "action", "pool": {"id": "pool.camp", "count": 1}, "target": {"shape": "single", "range": 1}, "effects": [{"condition": "{{Burn}}", "value": 4, "duration": [{"turns": 3}], "worsen": 2}]}"""));
        var effect = Assert.Single(set.Find<AbilityDefinition>("test.a")!.Effects);

        Assert.Equal(Burn, effect.Id);
        Assert.Equal(4, effect.Value);
        Assert.Equal<DurationTerm>([new DurationTerm.Turns(3)], effect.Duration!.Value.ToArray());
        Assert.Equal(2, effect.Worsen);
        Assert.NotNull(RulesContext.Create(set, pools: AbilityFixtures.PoolTable));
    }

    [Theory]
    [InlineData("""{"condition": "test.cond.burn"}""", "$.abilities[0].effects[0]")]
    [InlineData("""{"condition": "test.cond.burn", "duration": []}""", "$.abilities[0].effects[0].duration")]
    [InlineData("""{"condition": "test.cond.burn", "worsen": 0}""", "$.abilities[0].effects[0].worsen")]
    [InlineData("""{"value": 2}""", "$.abilities[0].effects[0].condition")]
    [InlineData("""{"condition": "test.cond.burn", "value": 2, "extra": 1}""", "$.abilities[0].effects[0]")]
    [InlineData("""{"condition": "test.cond.burn", "duration": [{"rounds": 2}]}""", "$.abilities[0].effects[0].duration[0].rounds")]
    [InlineData("""3""", "$.abilities[0].effects[0]")]
    public void A_malformed_object_entry_is_refused_by_the_loader(string entry, string field)
    {
        // An unknown member names the entry, and the message names the member.
        var ex = Assert.Throws<ContentLoadException>(() => Load(AbilitiesJson(
            $$"""{"id": "test.a", "kind": "limited", "cost": "action", "pool": {"id": "pool.camp", "count": 1}, "target": {"shape": "single", "range": 1}, "effects": [{{entry}}]}""")));
        Assert.Equal(AbilitiesFile, ex.File);
        Assert.Equal(field, ex.Field);
        if (entry.Contains("extra", StringComparison.Ordinal))
        {
            Assert.Contains("extra", ex.Message);
        }
    }

    [Fact]
    public void An_object_entry_naming_a_plain_effect_is_refused()
    {
        var ex = CreateFails(AbilitiesJson(
            $$"""{"id": "test.a", "kind": "atWill", "cost": "action", "target": {"shape": "single", "range": 1}, "effects": [{"condition": "{{Plain}}", "value": 2}]}"""));
        Assert.Equal("$.abilities[0].effects[0].condition", ex.Field);

        // Code-built: an override on a plain effect is refused the same way.
        var built = Built("test.b", AbilityKind.AtWill, null, new AbilityEffect(Plain, null, [new DurationTerm.Turns(1)], 0));
        Assert.Equal("$.abilities[test.b].effects[0].condition", Assert.Throws<ContentLoadException>(() => Rules(built)).Field);
    }

    [Fact]
    public void An_object_entry_sets_value_and_duration()
    {
        // A Bleeding-like valued record (Burn: minor, valued to 5, turns:2) lands at value 4 for 3 turns.
        var ability = Built("test.bleed", AbilityKind.AtWill, null, new AbilityEffect(Burn, 4, [new DurationTerm.Turns(3)], 0));
        var rules = Rules(ability);
        var r = Use(rules, Fight(ability.Id), ability.Id, E3);

        var applied = Assert.Single(r.Events.OfType<ConditionApplied>());
        Assert.Equal((Burn, E3, 4, true), (applied.ConditionId, applied.Holder, applied.Value, applied.New));
        var state = StateOf(r.State, Burn, E3);
        Assert.Equal(4, state.Value);
        Assert.Equal<DurationTerm>([new DurationTerm.Turns(3)], state.Terms.ToArray());

        // The string form lands the record's own: value 1, turns:2.
        var plain = Built("test.plain_bleed", AbilityKind.AtWill, null, new AbilityEffect(Burn));
        r = Use(Rules(plain), Fight(plain.Id), plain.Id, E3);
        state = StateOf(r.State, Burn, E3);
        Assert.Equal(1, state.Value);
        Assert.Equal<DurationTerm>([new DurationTerm.Turns(2)], state.Terms.ToArray());
    }

    [Fact]
    public void An_override_outside_the_band_is_refused()
    {
        // Burn is minor: at most turns:3 (CO 5.3), and valued to 5.
        var tooLong = Built("test.a", AbilityKind.AtWill, null, new AbilityEffect(Burn, null, [new DurationTerm.Turns(4)], 0));
        var ex = Assert.Throws<ContentLoadException>(() => Rules(tooLong));
        Assert.Equal("$.abilities[test.a].effects[0].duration[0].turns", ex.Field);
        Assert.Contains("CO 5.3", ex.Message);

        var tooHigh = Built("test.a", AbilityKind.AtWill, null, new AbilityEffect(Burn, 6, null, 0));
        Assert.Equal("$.abilities[test.a].effects[0].value", Assert.Throws<ContentLoadException>(() => Rules(tooHigh)).Field);
        var zero = Built("test.a", AbilityKind.AtWill, null, new AbilityEffect(Burn, 0, null, 0));
        Assert.Equal("$.abilities[test.a].effects[0].value", Assert.Throws<ContentLoadException>(() => Rules(zero)).Field);

        // A binary record takes value 1 only.
        var binary = Built("test.a", AbilityKind.AtWill, null, new AbilityEffect(Slow, 2, null, 0));
        Assert.Equal("$.abilities[test.a].effects[0].value", Assert.Throws<ContentLoadException>(() => Rules(binary)).Field);

        // An empty code-built override is refused.
        var empty = Built("test.a", AbilityKind.AtWill, null, new AbilityEffect(Burn, null, ImmutableArray<DurationTerm>.Empty, 0));
        Assert.Equal("$.abilities[test.a].effects[0].duration", Assert.Throws<ContentLoadException>(() => Rules(empty)).Field);

        // Through the loader, with the file position.
        var loaded = CreateFails(AbilitiesJson(
            $$"""{"id": "test.a", "kind": "atWill", "cost": "action", "target": {"shape": "single", "range": 1}, "effects": [{"condition": "{{Burn}}", "duration": [{"turns": 4}]}]}"""));
        Assert.Equal("$.abilities[0].effects[0].duration[0].turns", loaded.Field);

        // The controls: inside the band and the cap.
        Assert.NotNull(Rules(Built("test.a", AbilityKind.AtWill, null, new AbilityEffect(Burn, 5, [new DurationTerm.Turns(3)], 0))));
    }

    [Fact]
    public void worsen_on_an_at_will_is_refused()
    {
        var atWill = Built("test.a", AbilityKind.AtWill, null, new AbilityEffect(Burn, null, null, 2));
        var ex = Assert.Throws<ContentLoadException>(() => Rules(atWill));
        Assert.Equal("$.abilities[test.a].effects[0].worsen", ex.Field);
        Assert.Contains("CO 20.1", ex.Message);

        // A limited ability on a turn pool is not limited for this rule; a negative worsen is refused.
        var turnPool = Built("test.a", AbilityKind.Limited, new PoolUse("pool.turn", 1), new AbilityEffect(Burn, null, null, 2));
        Assert.Equal("$.abilities[test.a].effects[0].worsen", Assert.Throws<ContentLoadException>(() => Rules(turnPool)).Field);
        var negative = Built("test.a", AbilityKind.Limited, new PoolUse(AbilityFixtures.CampPool, 1), new AbilityEffect(Burn, null, null, -1));
        Assert.Equal("$.abilities[test.a].effects[0].worsen", Assert.Throws<ContentLoadException>(() => Rules(negative)).Field);

        // Through the loader.
        var loaded = CreateFails(AbilitiesJson(
            $$"""{"id": "test.a", "kind": "atWill", "cost": "action", "target": {"shape": "single", "range": 1}, "effects": [{"condition": "{{Burn}}", "worsen": 1}]}"""));
        Assert.Equal("$.abilities[0].effects[0].worsen", loaded.Field);
    }

    [Fact]
    public void worsen_on_a_limited_ability_raises_the_value_to_the_cap()
    {
        var ability = Built("test.worsen", AbilityKind.Limited, new PoolUse("pool.fight", 1), new AbilityEffect(Burn, null, null, 4));
        var rules = Rules(ability);

        // No instance: the worsen is ignored and the base value lands (CO 6.4).
        var r = Use(rules, Fight(ability.Id), ability.Id, E3);
        Assert.Equal(1, StateOf(r.State, Burn, E3).Value);

        // Held at 3: raised by 4, capped at 5.
        var s = Fight(ability.Id);
        (_, s) = Conditions.Apply(rules, s, new ConditionApplication(Burn, E3, new EffectSource(P2), ConditionEntry.TriggerAction, Value: 3));
        Assert.Equal(3, StateOf(s, Burn, E3).Value);
        r = Use(rules, s, ability.Id, E3);
        Assert.Equal(5, StateOf(r.State, Burn, E3).Value);
    }

    [Fact]
    public void An_ability_applying_grappled_and_prone_must_be_limited()
    {
        var atWill = Built("test.a", AbilityKind.AtWill, null, new AbilityEffect(Conditions.GrappledId), new AbilityEffect(CondProne));
        var ex = Assert.Throws<ContentLoadException>(() => Rules(atWill));
        Assert.Equal("$.abilities[test.a].effects", ex.Field);
        Assert.Contains("CO 18.4", ex.Message);

        // A turn pool is not limited; a camp pool is. Either alone is fine on an at-will.
        Assert.Throws<ContentLoadException>(() => Rules(atWill with { Kind = AbilityKind.Limited, Pool = new PoolUse("pool.turn", 1) }));
        Assert.NotNull(Rules(atWill with { Kind = AbilityKind.Limited, Pool = new PoolUse(AbilityFixtures.CampPool, 1) }));
        Assert.NotNull(Rules(Built("test.a", AbilityKind.AtWill, null, new AbilityEffect(Conditions.GrappledId))));
        Assert.NotNull(Rules(Built("test.a", AbilityKind.AtWill, null, new AbilityEffect(CondProne))));
    }

    // --- Harmful uses (plan call 8) ---

    [Fact]
    public void A_harmful_use_is_harmful_and_a_buff_on_an_ally_is_not()
    {
        var strike = Built("test.form_strike", AbilityKind.AtWill, null, new AbilityEffect(Slow)) with
        {
            Resolve = new AttackResolve(new AttackSpec(Dungeon.Core.Stats.Ability.Strength, true)),
        };
        var buff = Built("test.buff", AbilityKind.AtWill, null, new AbilityEffect(Ward));
        var rules = Rules(strike, buff);
        var s = Fight(strike.Id, buff.Id);

        // A real attack on a foe is harmful, hit or miss.
        var attack = Use(rules, s, strike.Id, E3);
        Assert.Single(attack.Events.OfType<AttackRolled>());
        Assert.True(Resolution.IsHarmful(rules, s, P1, attack.Events));

        // A real buff on an ally is not.
        var ally = Use(rules, s, buff.Id, P2);
        Assert.Single(ally.Events.OfType<ConditionApplied>());
        Assert.False(Resolution.IsHarmful(rules, s, P1, ally.Events));

        // Event by event, judged on the state before the use.
        var source = new EffectSource(P1);
        Assert.True(Resolution.IsHarmful(rules, s, P1, [new AttackRolled(P1, E3, default)]));
        Assert.False(Resolution.IsHarmful(rules, s, P1, [new AttackRolled(P1, P2, default)]));
        Assert.True(Resolution.IsHarmful(rules, s, P1, [new SaveRolled(E3, default)]));
        Assert.False(Resolution.IsHarmful(rules, s, P1, [new SaveRolled(P2, default)]));
        Assert.True(Resolution.IsHarmful(rules, s, P1, [new SaveAutoFailed(E3, Save.Reflex)]));
        Assert.False(Resolution.IsHarmful(rules, s, P1, [new SaveAutoFailed(P2, Save.Reflex)]));
        Assert.True(Resolution.IsHarmful(rules, s, P1, [new ConditionApplied(1, Slow, E3, source, 1, true)]));
        Assert.False(Resolution.IsHarmful(rules, s, P1, [new ConditionApplied(1, Slow, P2, source, 1, true)]));
        Assert.False(Resolution.IsHarmful(rules, s, P1, [new ConditionApplied(1, Ward, E3, source, 1, true)]));
        Assert.False(Resolution.IsHarmful(rules, s, P1, [new EffectApplied(1, Plain, E3, source)]));
        Assert.False(Resolution.IsHarmful(rules, s, P1, []));

        // Only the user's own acts count where the event names its actor.
        Assert.False(Resolution.IsHarmful(rules, s, P1, [new AttackRolled(P2, E3, default)]));
        Assert.False(Resolution.IsHarmful(rules, s, P1, [new ConditionApplied(1, Slow, E3, new EffectSource(P2), 1, true)]));
        Assert.False(Resolution.IsHarmful(rules, s, P1, [new ConditionResisted(Slow, E3, new EffectSource(null), ConditionResistReason.Blocked)]));

        // No resolve, no roll: damage dealt to a foe, or a harmful condition attempted on one and resisted, is harmful.
        Assert.True(Resolution.IsHarmful(rules, s, P1, [new DamageDealt(1, E3, 2, 10)]));
        Assert.False(Resolution.IsHarmful(rules, s, P1, [new DamageDealt(1, P2, 2, 10)]));
        Assert.True(Resolution.IsHarmful(rules, s, P1, [new ConditionResisted(Slow, E3, source, ConditionResistReason.Blocked)]));
        Assert.False(Resolution.IsHarmful(rules, s, P1, [new ConditionResisted(Ward, E3, source, ConditionResistReason.Blocked)]));
        Assert.False(Resolution.IsHarmful(rules, s, P1, [new ConditionResisted(Slow, P2, source, ConditionResistReason.Blocked)]));

        // The same, from real no-resolve uses: a damaging zap, and a harmful condition resisted (Float blocks Prone).
        var zap = Built("test.form_zap", AbilityKind.AtWill, null) with { Damage = [new DamagePart(DamageType.Fire, 0, 0, 2)] };
        var hex = Built("test.form_hex", AbilityKind.AtWill, null, new AbilityEffect(Prone));
        var noRoll = Rules(zap, hex);
        var fight = Fight(zap.Id, hex.Id);
        var zapped = Use(noRoll, fight, zap.Id, E3);
        Assert.Single(zapped.Events.OfType<DamageDealt>());
        Assert.DoesNotContain(zapped.Events, e => e is AttackRolled or SaveRolled or SaveAutoFailed or ConditionApplied);
        Assert.True(Resolution.IsHarmful(noRoll, fight, P1, zapped.Events));

        var (_, held) = Conditions.Apply(noRoll, fight, new ConditionApplication(Float, E3, new EffectSource(E3), ConditionEntry.TriggerAction));
        Assert.Contains(held.Effects, e => e.EffectId == Float && e.Holder == E3);
        var resisted = Use(noRoll, held, hex.Id, E3);
        Assert.Single(resisted.Events.OfType<ConditionResisted>());
        Assert.DoesNotContain(resisted.Events, e => e is AttackRolled or SaveRolled or SaveAutoFailed or ConditionApplied or DamageDealt);
        Assert.True(Resolution.IsHarmful(noRoll, held, P1, resisted.Events));

        // A foe's use against the party is harmful too.
        Assert.True(Resolution.IsHarmful(rules, s, E3, [new SaveRolled(P1, default)]));
    }

    // --- Helpers ---

    private static ContentFile AbilitiesJson(params string[] records) =>
        new(AbilitiesFile, "{\"abilities\": [" + string.Join(", ", records) + "]}");

    private static ContentSet Load(ContentFile abilities) =>
        ContentLoader.Load(
            [abilities, EffectsFile([.. EffectRecords]), ConditionsFile(AllConditions)],
            [new AbilitiesKind(), new EffectsKind(), new ConditionsKind()]);

    private static ContentLoadException CreateFails(ContentFile abilities) =>
        Assert.Throws<ContentLoadException>(() => RulesContext.Create(Load(abilities), pools: AbilityFixtures.PoolTable));

    private static RulesContext Rules(params AbilityDefinition[] abilities) =>
        DenialFixtures.Create([], AllConditions, abilities);

    // A single-target ability, range 6, no roll and no damage, applying `effects`.
    private static AbilityDefinition Built(string id, AbilityKind kind, PoolUse? pool, params AbilityEffect[] effects) =>
        new(AbilityFixtures.File, id, kind, new AbilityCost(CostKind.Action), pool,
            new TargetSpec(TargetShape.Single, 6, 1, 0, false), null, [], [.. effects], null);

    // P1 (1,1) and P2 (1,2) of the party, foe 3 at (2,1); P1's turn of round 1, holding the fixtures and `extra`.
    private static GameState Fight(params string[] extra)
    {
        ImmutableArray<string> held = [.. AbilityFixtures.AllIds.Concat(extra).OrderBy(id => id, StringComparer.Ordinal)];
        return AbilityFixtures.InCombat(
            GameState.Create(
                Open,
                [AbilityFixtures.Party(1, 1, 1) with { Abilities = held }, AbilityFixtures.Party(2, 1, 2), AbilityFixtures.Foe(3, 2, 1)],
                7,
                hero: P1),
            1, 2, 3);
    }

    private static StepResult Use(RulesContext rules, GameState s, string ability, UnitId target)
    {
        var r = Engine.Apply(s, new UseAbilityCommand(P1, ability, new UnitsTarget([target])), rules);
        Assert.True(r.Ok, r.Error.ToString());
        return r;
    }

    private static ConditionState StateOf(GameState s, string id, UnitId holder) =>
        Assert.Single(s.Effects, e => e.EffectId == id && e.Holder == holder).Condition!;
}
