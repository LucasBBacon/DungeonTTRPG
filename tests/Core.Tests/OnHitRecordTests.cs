using System.Collections.Immutable;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Content;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.AbilityFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// M1-16b-2 Task 8 (ruling 4, WA-33, WA-55): the <c>onHit</c> cost loads, what a record that carries it may hold, and
/// a command use of one is refused <see cref="CommandError.OnHitOnly"/>.
/// </summary>
public class OnHitRecordTests
{
    private const string AbilitiesFile = "abilities/abilities.json";
    private const string OnHitId = "test.onhit";

    private static readonly UnitId Hero = new(1);
    private static readonly UnitId Two = new(2);

    private const string Plain =
        """{"id": "test.a", "kind": "limited", "cost": "onHit", "pool": {"id": "pool.fight", "count": 1}, "effects": ["test.fx"]}""";

    // The fixture onHit ability, kept out of AbilityFixtures.Definitions so no shipped fixture unit holds it.
    private static readonly AbilityDefinition OnHit = Build();

    private static readonly RulesContext OnHitRules = RulesContext.Create(
        ContestKit.LoadEffects(ContestKit.Def(Clumsy, "condition", ContestKit.Add("reflex", -50))),
        pools: PoolTable,
        abilities: [.. Definitions, .. Wards, OnHit]);

    private static AbilityDefinition Build() => new(
        AbilityFixtures.File, OnHitId, AbilityKind.Limited, new AbilityCost(CostKind.OnHit), new PoolUse("pool.fight", 1), null, null,
        [], [new AbilityEffect(Clumsy)], null);

    [Fact]
    public void A_target_less_onHit_record_loads()
    {
        var set = Load(Abilities(Plain), Effects("""{"id": "test.fx", "kind": "ability"}"""));
        var a = set.Find<AbilityDefinition>("test.a")!;
        Assert.Equal(new AbilityCost(CostKind.OnHit), a.Cost);
        Assert.Null(a.Target);
        Assert.Equal(new PoolUse("pool.fight", 1), a.Pool);
        Assert.Equal<AbilityEffect>([new("test.fx")], a.Effects.ToArray());
        Assert.NotNull(OnHitRules.Ability(OnHitId));
    }

    [Fact]
    public void An_onHit_cost_with_a_count_is_unknown()
    {
        Assert.Contains("\"onHit\"", Plain, StringComparison.Ordinal);
        Assert.Equal("$.abilities[0].cost", LoadFails(Abilities(Plain.Replace("\"onHit\"", "\"onHit:3\"", StringComparison.Ordinal))).Field);
    }

    public static TheoryData<string, AbilityDefinition, string> Refusals() => new()
    {
        { "a reaction block", OnHit with { Reaction = new ReactionSpec(ReactionTrigger.AttackRoll, 2, ReactionMode.Always) }, "reaction" },
        { "a target", OnHit with { Target = new TargetSpec(TargetShape.Single, 1, 1, 0, false) }, "target" },
        { "an attack resolve", OnHit with { Resolve = new AttackResolve(new AttackSpec(Ability.Strength, true)) }, "resolve" },

        // Pin: passes at HEAD (a skill resolve was refused at resolve before rule 3 was lifted for saves).
        { "a skill resolve", OnHit with { Resolve = new SkillResolve(Skill.Athletics, Defence.Fortitude, SkillScope.Target, false, false) }, "resolve" },
        { "a hook", OnHit with { Hook = ActionHook.Dash }, "hook" },
        { "weaponAttack", OnHit with { WeaponAttack = true }, "weaponAttack" },
    };

    [Theory]
    [MemberData(nameof(Refusals))]
    public void An_onHit_record_carrying_what_it_may_not_is_refused(string name, AbilityDefinition built, string field)
    {
        var ex = Assert.Throws<ContentLoadException>(() => Create(built));
        Assert.True($"$.abilities[{OnHitId}].{field}" == ex.Field, $"{name}: {ex.Field}");
    }

    [Fact]
    public void The_control_is_accepted()
    {
        Assert.NotNull(Create(OnHit));
    }

    // M1-20a-1 (Hew): an onHit ability may carry damage parts, of a type of its own or of the weapon that hit.
    [Fact]
    public void An_onHit_record_with_damage_parts_loads()
    {
        Assert.NotNull(Create(OnHit with { Damage = [new DamagePart(DamageType.Fire, 1, 6, 0)] }));
        Assert.NotNull(Create(OnHit with { Damage = [new DamagePart(default, 1, 4, 0, FromWeapon: true)] }));
    }

    private static RulesContext Create(AbilityDefinition a) => RulesContext.Create(
        ContestKit.LoadEffects(ContestKit.Def(Clumsy, "condition", ContestKit.Add("reflex", -50))),
        pools: PoolTable, abilities: [a]);

    // The condition fixtures (every record with its effect definition) plus a plain ability effect.
    private static RulesContext CreateWithCondition(AbilityDefinition a) => RulesContext.Create(
        ConditionFixtures.Load([.. ConditionFixtures.EffectRecords, ContestKit.Def("test.fx", "ability")], ConditionFixtures.Records),
        pools: PoolTable, abilities: [a]);

    // --- M1-16e-3 (lead's calls 15 and 16): an onHit ability may carry a save resolve and forced movement ---

    [Fact]
    public void An_onHit_save_resolve_loads()
    {
        // test.cond.slow is a minor record, so the hard-condition rule is not reached.
        Assert.NotNull(CreateWithCondition(OnHit with
        {
            Resolve = new SaveResolve(Save.Fortitude),
            Effects = [new AbilityEffect(ConditionFixtures.Slow)],
        }));
    }

    [Fact]
    public void An_onHit_non_verb_push_loads()
    {
        Assert.NotNull(Create(OnHit with { ForcedMovement = [new ForcedPart(ForcedKind.Push, 2, false)] }));
    }

    [Fact]
    public void An_onHit_verb_push_loads()
    {
        Assert.NotNull(Create(OnHit with { ForcedMovement = [new ForcedPart(ForcedKind.Push, 1, true)] }));
    }

    [Fact]
    public void An_onHit_save_with_a_plain_effect_is_refused()
    {
        var ex = Assert.Throws<ContentLoadException>(() => CreateWithCondition(OnHit with
        {
            Resolve = new SaveResolve(Save.Fortitude),
            Effects = [new AbilityEffect("test.fx")],
        }));
        Assert.Equal($"$.abilities[{OnHitId}].effects[0]", ex.Field);
        Assert.Contains("gates conditions only", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void An_onHit_save_with_a_condition_kind_definition_is_refused()
    {
        // Clumsy is a condition-kind effect definition with no condition record: the record is what counts.
        var ex = Assert.Throws<ContentLoadException>(() => Create(OnHit with { Resolve = new SaveResolve(Save.Fortitude) }));
        Assert.Equal($"$.abilities[{OnHitId}].effects[0]", ex.Field);
        Assert.Contains("gates conditions only", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void An_onHit_push_of_4_is_refused()
    {
        var ex = Assert.Throws<ContentLoadException>(() => Create(OnHit with { ForcedMovement = [new ForcedPart(ForcedKind.Push, 4, false)] }));
        Assert.Equal($"$.abilities[{OnHitId}].forcedMovement[0].squares", ex.Field);
        Assert.Contains("1 to 3", ex.Message, StringComparison.Ordinal);
    }

    // --- The command refusal ---

    private static GameState Fight(Func<GameState, GameState>? edit = null)
    {
        var s = InCombat(GameState.Create(GridMap.Parse(".....", ".....", "....."), [Party(1, 1, 1), Foe(2, 2, 1)], 7, hero: Hero), 1, 2);
        s = Edit(s, Hero, u => u with { Abilities = [.. AllIds.Add(OnHitId).Sort(StringComparer.Ordinal)] });
        return edit is null ? s : edit(s);
    }

    private static GameState Edit(GameState s, UnitId id, Func<Unit, Unit> change)
    {
        var u = s.FindUnit(id)!;
        return s with { Units = s.Units.SetItem(s.Units.IndexOf(u), change(u)) };
    }

    public enum Stage { CheckUsable, CheckTarget, Preview, Apply }

    [Theory]
    [InlineData(Stage.CheckUsable)]
    [InlineData(Stage.CheckTarget)]
    [InlineData(Stage.Preview)]
    [InlineData(Stage.Apply)]
    public void A_command_use_of_an_onHit_ability_is_refused_OnHitOnly(Stage stage)
    {
        var s = Fight();
        var target = new UnitsTarget([Two]);
        switch (stage)
        {
            case Stage.CheckUsable:
                Assert.Equal(CommandError.OnHitOnly, AbilityUse.CheckUsable(OnHitRules, s, Hero, OnHitId));
                break;
            case Stage.CheckTarget:
                Assert.Equal(CommandError.OnHitOnly, AbilityUse.CheckTarget(OnHitRules, s, Hero, OnHitId, target));
                break;
            case Stage.Preview:
                Assert.Equal(CommandError.OnHitOnly, AbilityUse.Preview(OnHitRules, s, Hero, OnHitId, target).Error);
                break;
            default:
                var r = Engine.Apply(s, new UseAbilityCommand(Hero, OnHitId, target), OnHitRules);
                Assert.Equal(CommandError.OnHitOnly, r.Error);
                Assert.Empty(r.Events);
                Assert.Same(s, r.State);
                break;
        }
    }

    [Fact]
    public void OnHitOnly_comes_after_ReactionOnly_and_before_NotYourTurn()
    {
        // Off turn (foe 2 holds it), the unit's onHit ability is refused OnHitOnly, not NotYourTurn.
        var s = Fight(f => f with { Combat = f.Combat! with { Current = 1 } });
        Assert.Equal(CommandError.OnHitOnly, AbilityUse.CheckUsable(OnHitRules, s, Hero, OnHitId));
        Assert.Equal(CommandError.NotYourTurn, AbilityUse.CheckUsable(OnHitRules, s, Hero, Strike));

        // A reaction is still ReactionOnly first.
        Assert.Equal(CommandError.ReactionOnly, AbilityUse.CheckUsable(OnHitRules, s, Hero, Ward));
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
