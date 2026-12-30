using System.Collections.Immutable;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Effects;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

// The class shares its name with its namespace, so name it explicitly inside this namespace.
using Conditions = Dungeon.Core.Conditions.Conditions;

/// <summary>
/// M1-21b: Grim Resolve (VG 7.6), a talent on Patch Up. After the heal it ends one of Dazed, Frightened or Bleeding, in that
/// order, and stands the hero from Prone at no movement. Unit 1 is the level-2 Vanguard with it (31 HP, Recovery 10) at (1,1);
/// unit 2 a tough foe on its east side. <see cref="PatchUpTests"/> holds the same ability without the talent.
/// </summary>
public class GrimResolveTests
{
    private const string PatchUp = "ability.vanguard.patch_up";
    private const string Pool = "pool.second_wind";
    private const string Grim = "talent.vanguard.grim_resolve";

    private static readonly UnitId H = new(1);
    private static readonly UnitId F = new(2);
    private static readonly RulesContext R = ClassFixtures.Rules;

    private static UseAbilityCommand Use => new(H, PatchUp, new SelfTarget());

    private static GameState Calm(int hp, string? talent = Grim) =>
        GameState.Create(
            ClassFixtures.Field, [ClassFixtures.Levelled(1, 1, 1, 2, talent) with { Hp = hp }, ToughFoe(2, 2, 1)], ClassFixtures.FieldSeed, hero: H);

    // The hero, on its turn in a fight, holding the named conditions of the catalogue from the foe; Bleeding at 2.
    private static GameState Scene(int hp, string held, string? talent = Grim) => With(InFight(Calm(hp, talent), H, F), held);

    private static GameState With(GameState s, string held)
    {
        foreach (string id in held.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            int? value = id == "bleeding" ? 2 : null;
            s = Conditions.Insert(R, s, "cond." + id, H, new EffectSource(F), new ConditionInsert(Value: value)).Next;
        }

        return s;
    }

    private static StepResult Ok(GameState s, RulesContext? rules = null, UseAbilityCommand? command = null)
    {
        var r = Engine.Apply(s, command ?? Use, rules ?? R);
        Assert.True(r.Ok, r.Error.ToString());
        return r;
    }

    private static string Held(GameState s) =>
        string.Join(' ', s.Effects.Where(e => e.Holder == H).Select(e => e.EffectId.Replace("cond.", "", StringComparison.Ordinal)).Order(StringComparer.Ordinal));

    private static string Ended(StepResult r) =>
        string.Join(' ', r.Events.OfType<ConditionEnded>().Select(e => $"{e.ConditionId.Replace("cond.", "", StringComparison.Ordinal)}:{e.Reason}"));

    /// <summary>The whole order: the heal and its own cure, then one condition, then the stand; Prone ends as it does after an Escape.</summary>
    [Fact]
    public void It_heals_then_ends_one_condition_then_stands()
    {
        var s = Scene(5, "bleeding frightened dazed prone");

        var r = Ok(s);

        var types = Types(r).ToList();
        int heal = types.IndexOf(typeof(HealApplied)), stood = types.IndexOf(typeof(UnitStood));
        Assert.Equal([typeof(AbilityUsed), typeof(AbilityCostPaid), typeof(TargetsLocked), typeof(HealApplied)], types[..4]);
        Assert.Equal([typeof(ConditionEnded), typeof(ConditionEnded)], types[(heal + 1)..(heal + 3)]);
        Assert.True(stood > heal + 2 && types.IndexOf(typeof(AbilityResolved)) == stood + 1);
        Assert.Equal("bleeding:Cured dazed:Cured prone:Triggered", Ended(r));
        Assert.Equal(new UnitStood(H, StandRoute.Free), r.Events.OfType<UnitStood>().Single());
        Assert.Equal(new HealApplied(H, HealSource.Ability, 10, 10, 0, 15), r.Events.OfType<HealApplied>().Single());
        // An end of Dazed in a fight brings Composed (CO 18.2), here as elsewhere.
        Assert.Equal("composed frightened", Held(r.State));
        Assert.Equal(new TurnBudget(0, 0, true, false, false, false), r.State.FindUnit(H)!.Budget);
        Assert.Equal(0, Pools.Current(R, r.State, H, Pool));
        Assert.Equal(s.Rng, r.State.Rng);
    }

    /// <summary>One condition, the first of the record's order still held after the heal, whatever order they came in.</summary>
    [Theory]
    [InlineData("", "")]
    [InlineData("dazed", "dazed:Cured")]
    [InlineData("frightened", "frightened:Cured")]
    [InlineData("bleeding", "bleeding:Cured")]
    [InlineData("bleeding frightened", "bleeding:Cured frightened:Cured")]
    [InlineData("frightened dazed", "dazed:Cured")]
    [InlineData("prone", "prone:Triggered")]
    [InlineData("grappled", "")]
    public void The_first_condition_still_held_ends(string held, string ended)
    {
        var r = Ok(Scene(5, held));

        Assert.Equal(ended, Ended(r));
        Assert.Equal(held.Contains("prone", StringComparison.Ordinal) ? 1 : 0, r.Events.OfType<UnitStood>().Count());
    }

    /// <summary>A hero of the same level without the talent has Patch Up as it was, another talent held or none.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("talent.vanguard.pivot")]
    public void Without_the_talent_nothing_is_added(string? talent)
    {
        var shown = AbilityUse.Preview(R, Scene(5, "dazed prone", talent), H, PatchUp, new SelfTarget()).Heal!;
        Assert.Equal((null, false), (shown.Ends, shown.Stands));
        Assert.Equal("bleeding:Cured", Ended(Ok(Scene(5, "bleeding frightened dazed prone", talent))));
        AssertRefused(R, Scene(31, "dazed prone", talent), Use, CommandError.FullHealth);
    }

    /// <summary>
    /// Decided by the lead under the owner's standing delegation (Q5): at full HP the use is refused unless the talent would act.
    /// It then costs what it always does and heals nothing, so the heal itself ends no Bleeding: the talent may.
    /// </summary>
    [Theory]
    [InlineData("", false)]
    [InlineData("grappled", false)]
    [InlineData("dazed", true)]
    [InlineData("frightened", true)]
    [InlineData("bleeding", true)]
    [InlineData("prone", true)]
    public void At_full_HP_it_is_used_only_where_the_talent_acts(string held, bool acts)
    {
        var s = Scene(31, held);
        Assert.Equal(acts ? CommandError.None : CommandError.FullHealth, AbilityUse.CheckUsable(R, s, H, PatchUp));
        if (!acts)
        {
            AssertRefused(R, s, Use, CommandError.FullHealth);
            return;
        }

        var r = Ok(s);
        Assert.Equal(new HealApplied(H, HealSource.Ability, 10, 0, 10, 31), r.Events.OfType<HealApplied>().Single());
        Assert.Equal((true, 0), (r.State.FindUnit(H)!.Budget.BonusUsed, Pools.Current(R, r.State, H, Pool)));
        Assert.DoesNotContain(held, Held(r.State).Split(' '));
    }

    /// <summary>The stand gives no reaction, uses no movement, and needs none: a grappled hero (speed 0) stands and stays held.</summary>
    [Fact]
    public void It_stands_at_speed_0_and_provokes_nothing()
    {
        // The foe can react: it does to a step out of its reach.
        static GameState Watched(string held)
        {
            var scene = Scene(5, held);
            var foe = scene.FindUnit(F)!;
            return scene with { Units = scene.Units.SetItem(scene.Units.IndexOf(foe), foe with { Abilities = ["react.opportunity"] }) };
        }

        var step = Engine.Apply(Watched(""), new MoveCommand(H, Direction.W), R);
        Assert.True(step.State.Pending is not null || step.Events.OfType<ReactionTaken>().Any());

        var s = Watched("prone grappled");
        Assert.Equal(0, Dungeon.Core.Effects.Effects.Number(R, s, H, "speed"));

        var r = Ok(s);

        Assert.Null(r.State.Pending);
        Assert.Empty(r.Events.OfType<ReactionTaken>());
        Assert.Equal("grappled", Held(r.State));
        Assert.Equal(0, r.State.FindUnit(H)!.Budget.MovementUsed);
    }

    /// <summary>What an end brings comes with it: the frightener is remembered, and the end of Dazed gives back the action beside the bonus.</summary>
    [Fact]
    public void An_ended_condition_takes_its_riders_with_it()
    {
        Assert.Equal(F, Assert.Single(Ok(Scene(5, "frightened")).State.FindUnit(H)!.FrightenedBy));

        var s = Scene(5, "dazed");
        var dodge = new UseAbilityCommand(H, "act.dodge", new SelfTarget());
        // Dazed is the action or the bonus action, not both (CO 18.2).
        AssertRefused(R, Ok(s, command: dodge).State, Use, CommandError.BonusActionDenied);
        Assert.Equal("composed dodging", Held(Ok(Ok(s).State, command: dodge).State));
    }

    /// <summary>A hero that may take no bonus action has no Patch Up, so the talent never ends Stunned, nor acts under it.</summary>
    [Fact]
    public void An_incapacitated_hero_cannot_use_it()
    {
        AssertRefused(R, Scene(5, "stunned dazed prone"), Use, CommandError.BonusActionDenied);
        AssertRefused(R, Scene(31, "stunned prone"), Use, CommandError.BonusActionDenied);
    }

    /// <summary>In a fight the preview is the resolution's own result, field by field, and changes nothing.</summary>
    [Theory]
    [InlineData(5, "bleeding frightened dazed prone", "bleeding", "cond.dazed", true)]
    [InlineData(5, "bleeding prone", "bleeding", null, true)]
    [InlineData(31, "bleeding frightened", "", "cond.frightened", false)]
    [InlineData(31, "bleeding", "", "cond.bleeding", false)]
    [InlineData(5, "", "", null, false)]
    public void Preview_equals_resolution(int hp, string held, string cures, string? ends, bool stands)
    {
        var s = Scene(hp, held);
        string digest = StateDigest.Of(s).ToString()!;

        var shown = AbilityUse.Preview(R, s, H, PatchUp, new SelfTarget()).Heal!;
        var r = Ok(s);

        Assert.Equal((cures, ends, stands), (string.Join(' ', shown.Cures).Replace("cond.", "", StringComparison.Ordinal), shown.Ends, shown.Stands));
        var heal = r.Events.OfType<HealApplied>().Single();
        Assert.Equal((heal.Amount, heal.Healed, heal.Overheal, heal.HpAfter), (shown.Amount, shown.Healed, shown.Overheal, shown.HpAfter));
        string[] cured = [.. r.Events.OfType<ConditionEnded>().Where(e => e.Reason == ConditionEndReason.Cured).Select(e => e.ConditionId)];
        Assert.Equal(cured, ends is null ? [.. shown.Cures] : [.. shown.Cures, ends]);
        Assert.Equal(stands, r.Events.OfType<UnitStood>().Any());
        Assert.Equal(digest, StateDigest.Of(s).ToString());
    }

    /// <summary>
    /// Out of combat the use is a tick, whose own damage comes first: at full HP Bleeding hurts, the heal then ends it, and the
    /// talent ends Dazed. No Composed comes outside a fight. The preview is of the state before that damage, as a potion's is.
    /// </summary>
    [Fact]
    public void Out_of_combat_the_ticks_own_damage_comes_first()
    {
        var s = With(Calm(31), "bleeding dazed");

        var r = Ok(s);

        Assert.Equal(new HealApplied(H, HealSource.Ability, 10, 2, 8, 31), r.Events.OfType<HealApplied>().Single());
        Assert.Equal("bleeding:Cured dazed:Cured", Ended(r));
        Assert.Equal(("", s.Tick + 1), (Held(r.State), r.State.Tick));
        Assert.Equal(0, AbilityUse.Preview(R, s, H, PatchUp, new SelfTarget()).Heal!.Healed);
        AssertRefused(R, Calm(31), Use, CommandError.FullHealth);

        var shown = AbilityUse.Preview(R, With(Calm(31), "bleeding"), H, PatchUp, new SelfTarget()).Heal!;
        Assert.Equal((Catalogue.Bleeding, false, 0), (shown.Ends, shown.Stands, shown.Cures.Length));
    }

    /// <summary>The record decides, not the code: its list and order, its kinds, and the feature it modifies.</summary>
    [Fact]
    public void The_talents_record_says_what_is_added()
    {
        RulesContext Edited(string from, string to) =>
            RulesContext.Create(ItemFixtures.RepositoryWith(ClassRecordKit.Swap("classes/talents.json", from, to)));
        var s = Scene(5, "frightened dazed prone");

        const string Ends = "[\"cond.dazed\", \"cond.frightened\", \"cond.bleeding\"]";
        Assert.Equal("frightened:Cured prone:Triggered", Ended(Ok(s, Edited(Ends, "[\"cond.frightened\", \"cond.dazed\"]"))));
        Assert.Equal("dazed:Cured", Ended(Ok(s, Edited("\"condition.end\", \"stand.free\"", "\"condition.end\""))));
        // A list that names Prone cures it, and leaves nothing to stand from.
        var cured = Ok(Scene(5, "prone"), Edited(Ends, "[\"cond.prone\"]"));
        Assert.Equal(("prone:Cured", 0), (Ended(cured), cured.Events.OfType<UnitStood>().Count()));
        Assert.Equal("", Ended(Ok(s, Edited(
            "\"trigger\": \"bonusAction\",\n   \"modifies\": \"feature.vanguard.patch_up\"", "\"trigger\": \"ownTurn\",\n   \"modifies\": \"feature.vanguard.onslaught\""))));
    }

    /// <summary>It is on Patch Up alone: another heal of the hero ends and stands nothing.</summary>
    [Fact]
    public void Another_heal_has_none_of_it()
    {
        var rules = RulesContext.Create(ItemFixtures.Repository(), abilities: [R.Ability(PatchUp) with { Id = "test.heal" }]);
        var s = Scene(5, "dazed prone");
        var hero = s.FindUnit(H)!;
        s = s with { Units = s.Units.SetItem(s.Units.IndexOf(hero), hero with { Abilities = [.. hero.Abilities, "test.heal"] }) };

        Assert.Equal("", Ended(Ok(s, rules, new UseAbilityCommand(H, "test.heal", new SelfTarget()))));
    }
}
