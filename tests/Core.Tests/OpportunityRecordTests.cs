using System.Collections.Immutable;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Content;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Dungeon.Core.Stats;
using Dungeon.Core.Validation.Checks;
using Xunit;
using static Dungeon.Core.Tests.AbilityFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// The <c>leaveZone</c> trigger and the opportunity-attack record rules (M1-14b Task 1, plan call 1; W 8, AB 7.2,
/// 7.3): what a <c>leaveZone</c> record must and must not carry, at load and in code, the <c>ifItChangesOutcome</c>
/// refusal on a setting, and the content check's bonus rule kept for wards.
/// </summary>
public class OpportunityRecordTests
{
    private const string AbilitiesFile = "abilities/abilities.json";

    private static readonly UnitId Hero = new(1);
    private static readonly UnitId Two = new(2);

    private static readonly GridMap Open = GridMap.Parse(".....", ".....", ".....");

    // A leaveZone record: the attack, the damage, bonus 0 and policy "always" unless replaced.
    private static string Oa(
        string resolve = """, "resolve": {"attack": "strength", "trained": true}""",
        string damage = """, "damage": [{"type": "piercing", "dice": "1d4"}]""",
        int bonus = 0,
        string policy = "always",
        string extra = "") =>
        $$$"""{"id": "test.oa", "kind": "reaction", "cost": "reaction"{{{resolve}}}{{{damage}}}, "reaction": {"trigger": "leaveZone", "bonus": {{{bonus}}}, "policy": {"kind": "{{{policy}}}"}}{{{extra}}}}""";

    // --- Load ---

    [Fact]
    public void A_leaveZone_record_loads_with_attack_damage_and_bonus_0()
    {
        var a = Load(Abilities(Oa())).Find<AbilityDefinition>("test.oa")!;

        Assert.Equal(AbilityKind.Reaction, a.Kind);
        Assert.Equal(new AbilityCost(CostKind.Reaction), a.Cost);
        Assert.Null(a.Target);
        Assert.Equal(new AttackResolve(new AttackSpec(Ability.Strength, true)), a.Resolve);
        Assert.Equal<DamagePart>([new DamagePart(DamageType.Piercing, 1, 4, 0)], a.Damage.ToArray());
        Assert.Empty(a.Effects);
        Assert.Empty(a.ForcedMovement);
        Assert.Equal(new ReactionSpec(ReactionTrigger.LeaveZone, 0, ReactionMode.Always), a.Reaction);

        // The code-built fixture meets the same rules (RulesContext.Create runs them).
        Assert.Equal(new ReactionSpec(ReactionTrigger.LeaveZone, 0, ReactionMode.Always), OpportunityRules.Ability(OpportunityAttack).Reaction);
        Assert.Null(AbilityRules.Check(Opportunity(), "$.abilities[0]"));
    }

    [Theory]
    [InlineData("", false, "$.abilities[0].resolve")]
    [InlineData(""", "resolve": {"save": "reflex", "onSuccess": "none"}""", false, "$.abilities[0].resolve")]
    [InlineData(""", "resolve": {"skill": "athletics", "against": "fortitude"}""", false, "$.abilities[0].resolve.scope")] // the skill rule, first
    [InlineData(""", "resolve": {"attack": "strength", "trained": true}""", true, "$.abilities[0].damage")]
    public void A_leaveZone_record_without_an_attack_resolve_or_damage_is_refused(string resolve, bool noDamage, string field)
    {
        string record = noDamage ? Oa(resolve: resolve, damage: "") : Oa(resolve: resolve);

        Assert.Equal(field, LoadFails(Abilities(record)).Field);
    }

    [Theory]
    [InlineData(""", "effects": ["test.fx"]""", 0, "$.abilities[0].effects")]
    [InlineData(""", "forcedMovement": [{"kind": "push", "squares": 1, "verbSourced": true}]""", 0, "$.abilities[0].forcedMovement")]
    [InlineData(""", "target": {"shape": "single", "range": 1}""", 0, "$.abilities[0].target")]
    [InlineData("", 1, "$.abilities[0].reaction.bonus")]
    [InlineData("", -1, "$.abilities[0].reaction.bonus")]
    public void A_leaveZone_record_with_effects_forced_movement_a_target_or_a_bonus_is_refused(string extra, int bonus, string field)
    {
        var ex = LoadFails(Abilities(Oa(bonus: bonus, extra: extra)), Effects("""{"id": "test.fx", "kind": "ability"}"""));

        Assert.Equal(field, ex.Field);
    }

    [Fact]
    public void A_leaveZone_record_with_ifItChangesOutcome_is_refused_at_load()
    {
        // The policy needs a roll to judge (AB:551-552), and an opportunity attack has no roll to ward.
        Assert.Equal("$.abilities[0].reaction.policy", LoadFails(Abilities(Oa(policy: "ifItChangesOutcome"))).Field);

        // The same record built in code is refused by the rules context.
        var bad = Opportunity("test.oa_bad", ReactionMode.IfItChangesOutcome);
        Assert.Equal("$.abilities[0].reaction.policy", AbilityRules.Check(bad, "$.abilities[0]")!.Value.Field);
        var ex = Assert.Throws<ContentLoadException>(() => RulesContext.Create(ContestKit.LoadEffects(), pools: PoolTable, abilities: [bad]));
        Assert.Equal("$.abilities[test.oa_bad].reaction.policy", ex.Field);

        // Every other automatic policy loads.
        foreach (var policy in new[] { "always", "never" })
        {
            Assert.NotNull(Load(Abilities(Oa(policy: policy))).Find<AbilityDefinition>("test.oa"));
        }

        Assert.NotNull(Load(Abilities(Oa(policy: "whilePoolAtLeastHalf", extra: """, "pool": {"id": "pool.a", "count": 1}""")))
            .Find<AbilityDefinition>("test.oa"));
    }

    // --- The setting ---

    [Fact]
    public void Setting_ifItChangesOutcome_on_a_leaveZone_reaction_is_PolicyNeedsRoll_at_no_cost()
    {
        var s = Duel();

        AssertRefused(s, new SetReactionPolicyCommand(Hero, OpportunityAttack, ReactionMode.IfItChangesOutcome), CommandError.PolicyNeedsRoll);
        AssertRefused(s, new SetReactionPolicyCommand(Two, OpportunityAttack, ReactionMode.IfItChangesOutcome), CommandError.PolicyNeedsRoll);

        // The earlier refusals come first: an unknown unit, an ability the unit does not hold, and "ask me" on a foe.
        AssertRefused(s, new SetReactionPolicyCommand(new UnitId(9), OpportunityAttack, ReactionMode.IfItChangesOutcome), CommandError.UnknownUnit);
        var bare = Edit(s, Hero, u => u with { Abilities = [Strike] });
        AssertRefused(bare, new SetReactionPolicyCommand(Hero, OpportunityAttack, ReactionMode.IfItChangesOutcome), CommandError.UnknownAbility);
        AssertRefused(s, new SetReactionPolicyCommand(Two, OpportunityAttack, ReactionMode.AskMe), CommandError.AskMeIsPartyOnly);
        AssertRefused(s, new SetReactionPolicyCommand(Hero, OpportunityAttack, ReactionMode.WhilePoolAtLeastHalf), CommandError.PolicyNeedsPool);

        // Every other policy is taken; a ward still takes ifItChangesOutcome.
        foreach (var mode in new[] { ReactionMode.Always, ReactionMode.Never, ReactionMode.AskMe })
        {
            var r = Engine.Apply(s, new SetReactionPolicyCommand(Hero, OpportunityAttack, mode), OpportunityRules);
            Assert.True(r.Ok);
            Assert.Equal(mode, Reactions.Mode(OpportunityRules, r.State, Hero, OpportunityAttack));
        }

        Assert.True(Engine.Apply(s, new SetReactionPolicyCommand(Hero, ShieldWard, ReactionMode.IfItChangesOutcome), OpportunityRules).Ok);
    }

    // --- The content check ---

    [Fact]
    public void A_ward_still_needs_a_bonus_of_1_or_more()
    {
        const string Policy = """, "policy": {"kind": "always"}""";
        foreach (var trigger in new[] { "attackRoll", "ownSave" })
        {
            foreach (int bonus in new[] { 0, -1 })
            {
                var failure = Assert.Single(new ReactionHasPolicyCheck().Run(Load(Abilities(Ward(trigger, bonus, Policy)))));
                Assert.Equal("$.abilities[0].reaction.bonus", failure.Field);
            }

            Assert.Empty(new ReactionHasPolicyCheck().Run(Load(Abilities(Ward(trigger, 1, Policy)))));
        }

        // A leaveZone record's bonus 0 is not a ward's, so the check passes it.
        Assert.Empty(new ReactionHasPolicyCheck().Run(Load(Abilities(Oa()))));
    }

    private static string Ward(string trigger, int bonus, string policy) =>
        $$$"""{"id": "test.r", "kind": "reaction", "cost": "reaction", "reaction": {"trigger": "{{{trigger}}}", "bonus": {{{bonus}}}{{{policy}}}}}""";

    // The hero (1,1) and foe 2 (2,1), each holding the opportunity attack and the shield ward; foe 2's turn of round 1.
    private static GameState Duel()
    {
        ImmutableArray<string> held = [.. new[] { OpportunityAttack, ShieldWard, Strike }.OrderBy(id => id, StringComparer.Ordinal)];
        return InCombat(
            GameState.Create(Open, [Party(1, 1, 1) with { Abilities = held }, Foe(2, 2, 1) with { Abilities = held }], 7, hero: Hero),
            2,
            1);
    }

    private static GameState Edit(GameState s, UnitId id, Func<Unit, Unit> edit)
    {
        var u = s.FindUnit(id)!;
        return s with { Units = s.Units.SetItem(s.Units.IndexOf(u), edit(u)) };
    }

    private static void AssertRefused(GameState s, Command c, CommandError e)
    {
        var r = Engine.Apply(s, c, OpportunityRules);
        Assert.Equal(e, r.Error);
        Assert.Empty(r.Events);
        Assert.Same(s, r.State);
    }

    private static ContentFile Abilities(params string[] records) =>
        new(AbilitiesFile, "{\"abilities\": [" + string.Join(", ", records) + "]}");

    private static ContentFile Effects(params string[] records) =>
        new("effects/effects.json", "{\"effects\": [" + string.Join(", ", records) + "]}");

    private static ContentSet Load(params ContentFile[] files) =>
        ContentLoader.Load(files, [new AbilitiesKind(), new EffectsKind()]);

    private static ContentLoadException LoadFails(params ContentFile[] files) =>
        Assert.Throws<ContentLoadException>(() => Load(files));
}
