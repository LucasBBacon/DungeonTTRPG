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

    // --- The named condition (Task 4) ---

    private static UseAbilityCommand Naming(string condition) => Use with { Cure = "cond." + condition };

    /// <summary>
    /// The named condition ends in place of the first, and no other. Decided by the lead under the owner's standing delegation
    /// (S2): it is checked before the heal, so where the heal itself ends the named Bleeding, the talent ends nothing more. At
    /// full HP in a fight nothing is gained, so the heal ends no Bleeding and the talent does.
    /// </summary>
    [Theory]
    [InlineData(5, "frightened", "frightened dazed", "frightened:Cured")]
    [InlineData(5, "dazed", "frightened dazed", "dazed:Cured")]
    [InlineData(5, "frightened", "bleeding frightened dazed prone", "bleeding:Cured frightened:Cured prone:Triggered")]
    [InlineData(5, "bleeding", "bleeding frightened dazed prone", "bleeding:Cured prone:Triggered")]
    [InlineData(31, "bleeding", "bleeding frightened dazed", "bleeding:Cured")]
    public void The_named_condition_ends_and_no_other(int hp, string named, string held, string ended)
    {
        var s = Scene(hp, held);

        var shown = AbilityUse.Preview(R, s, H, PatchUp, new SelfTarget(), cure: "cond." + named).Heal!;
        var r = Ok(s, command: Naming(named));

        Assert.Equal(ended, Ended(r));
        string[] cured = [.. r.Events.OfType<ConditionEnded>().Where(e => e.Reason == ConditionEndReason.Cured).Select(e => e.ConditionId)];
        Assert.Equal(cured, shown.Ends is null ? [.. shown.Cures] : [.. shown.Cures, shown.Ends]);
    }

    /// <summary>A name that cannot be honoured is refused before anything is paid, in the check, the command and the preview alike.</summary>
    [Theory]
    [InlineData("frightened", "dazed")] // on the list, not held
    [InlineData("prone", "dazed prone")] // held, not on the list: the stand needs no name
    [InlineData("grappled", "dazed grappled")]
    [InlineData("", "dazed")]
    public void A_condition_that_cannot_be_ended_is_refused(string named, string held)
    {
        var s = Scene(5, held);

        AssertRefused(R, s, Naming(named), CommandError.InvalidOption);
        Assert.Equal(CommandError.InvalidOption, AbilityUse.CheckTarget(R, s, H, PatchUp, new SelfTarget(), cure: "cond." + named));
        Assert.Equal(CommandError.InvalidOption, AbilityUse.Preview(R, s, H, PatchUp, new SelfTarget(), cure: "cond." + named).Error);
    }

    /// <summary>Only the heal the talent is on takes a name: not Patch Up without it, another ability, or an attack that opens a fight.</summary>
    [Fact]
    public void A_name_is_refused_where_no_talent_ends_a_condition()
    {
        AssertRefused(R, Scene(5, "dazed", "talent.vanguard.pivot"), Naming("dazed"), CommandError.InvalidOption);
        AssertRefused(R, Scene(5, "dazed", null), Naming("dazed"), CommandError.InvalidOption);
        AssertRefused(R, Scene(5, "dazed"), Naming("dazed") with { AbilityId = "act.dodge" }, CommandError.InvalidOption);
        var attack = new UseAbilityCommand(H, Attack, new UnitsTarget([F]), AttackMode.Unarmed);
        AssertRefused(R, With(Calm(5), "dazed"), attack with { Cure = Catalogue.Dazed }, CommandError.InvalidOption);
        Ok(With(Calm(5), "dazed"), command: attack);
    }

    /// <summary>What another unit holds is not the hero's: it neither allows the use at full HP nor can be named.</summary>
    [Fact]
    public void A_condition_of_the_foe_does_not_count()
    {
        static GameState FoeDazed(int hp) => Conditions.Insert(R, Scene(hp, ""), Catalogue.Dazed, F, new EffectSource(H), ConditionInsert.None).Next;

        AssertRefused(R, FoeDazed(31), Use, CommandError.FullHealth);
        AssertRefused(R, FoeDazed(5), Naming("dazed"), CommandError.InvalidOption);
    }

    /// <summary>The place of a bad mode: after the reasons of the action bar, before those of the target.</summary>
    [Fact]
    public void A_bad_name_comes_after_the_action_bar_and_before_the_target()
    {
        AssertRefused(R, Scene(31, ""), Naming("dazed"), CommandError.FullHealth);
        AssertRefused(R, Pools.Spend(R, Scene(5, "dazed"), H, Pool, 1).Next, Naming("prone"), CommandError.NoUsesLeft);
        AssertRefused(R, Scene(5, "dazed"), Naming("frightened") with { Target = new UnitsTarget([F]) }, CommandError.InvalidOption);
    }

    /// <summary>
    /// Out of combat the tick's own damage comes before the heal, so at full HP the heal ends a named Bleeding and the talent
    /// leaves Dazed to its duration, one turn, which the same tick counts; a named Dazed ends beside it.
    /// </summary>
    [Theory]
    [InlineData("bleeding", "bleeding:Cured dazed:Expired")]
    [InlineData("dazed", "bleeding:Cured dazed:Cured")]
    public void Out_of_combat_a_name_is_met_after_the_ticks_damage(string named, string ended) =>
        Assert.Equal(ended, Ended(Ok(With(Calm(31), "bleeding dazed"), command: Naming(named))));

    /// <summary>
    /// pin: a tick checks its command again after its turn-start steps. A named condition whose window has ended there refuses
    /// the use, with nothing spent; unnamed and hurt, the use goes on. No M1 record gives such a window to one of the three.
    /// </summary>
    [Fact]
    public void A_named_condition_that_the_tick_itself_ends_refuses_the_use()
    {
        var s = Passing(5);
        AssertRefused(R, s, Naming("dazed"), CommandError.InvalidOption);
        Assert.Equal("", Held(Ok(s).State));
    }

    /// <summary>
    /// pin: likewise at full HP, unnamed: once the only condition has ended there, the talent has nothing to do. The preview does
    /// not run that step, so it says yes.
    /// </summary>
    [Fact]
    public void At_full_HP_a_condition_that_the_tick_itself_ends_refuses_the_use()
    {
        var s = Passing(31);
        AssertRefused(R, s, Use, CommandError.FullHealth);
        Assert.Equal(CommandError.None, AbilityUse.Preview(R, s, H, PatchUp, new SelfTarget()).Error);
    }

    // Out of combat, Dazed by a window that ends in the next tick's turn-start step.
    private static GameState Passing(int hp) => Conditions.Insert(
        R, Calm(hp), Catalogue.Dazed, H, new EffectSource(F), new ConditionInsert(Duration: [new DurationTerm.UntilSourceTurnStart()])).Next;
}
