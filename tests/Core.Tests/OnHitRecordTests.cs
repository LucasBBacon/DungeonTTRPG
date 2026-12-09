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
/// M1-16b-2 Task 8 (ruling 4, WA-33, WA-55): the <c>onHit</c> cost loads, a record that carries it has effects only, and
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
        { "a resolve", OnHit with { Resolve = new SaveResolve(Save.Reflex) }, "resolve" },
        { "a hook", OnHit with { Hook = ActionHook.Dash }, "hook" },
        { "weaponAttack", OnHit with { WeaponAttack = true }, "weaponAttack" },
        { "damage parts", OnHit with { Damage = [new DamagePart(DamageType.Fire, 1, 6, 0)] }, "damage" },
        { "forced movement", OnHit with { ForcedMovement = [new ForcedPart(ForcedKind.Push, 1, false)] }, "forcedMovement" },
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

    private static RulesContext Create(AbilityDefinition a) => RulesContext.Create(
        ContestKit.LoadEffects(ContestKit.Def(Clumsy, "condition", ContestKit.Add("reflex", -50))),
        pools: PoolTable, abilities: [a]);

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
