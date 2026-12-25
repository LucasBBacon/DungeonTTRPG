using Dungeon.Core.AbilityModel;
using Dungeon.Core.ClassModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Content;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.ClassRecordKit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// M1-20a-1 Task 2: the Vanguard's ability records, the <c>ability</c> link from a feature or an option, and the pin that
/// Empower changes nothing in play until M1-20e grants it. The other four are granted: Onslaught and Patch Up since M1-20b
/// (<see cref="VanguardKitTests"/>, <see cref="PatchUpTests"/>), Hew and Press since M1-20d (<see cref="HewTests"/>,
/// <see cref="PressTests"/>).
/// </summary>
public class ClassLinkTests
{
    private const string Classes = ClassesKind.File;
    private const string Options = OptionsKind.File;
    private const string C = "$.classes[0].";
    private const string Onslaught = "ability.vanguard.onslaught";
    private const string Hew = TechniqueKit.Hew;
    private const string Press = TechniqueKit.Press;
    private const string PatchUp = "ability.vanguard.patch_up";
    private const string OwnLink = "\"ability\": \"ability.vanguard.patch_up\"";
    private const string LinkText = ", " + OwnLink;
    private const string LastGrant = "\"react.opportunity\"]}]";

    private static readonly UnitId H = new(1);
    private static readonly UnitId F = new(2);
    private static readonly RulesContext R = ClassFixtures.Rules;

    private static ClassDefinition Vanguard(ContentSet set) => set.Find<ClassDefinition>("class.vanguard")!;

    // --- The records ---

    [Fact]
    public void The_Vanguards_ability_records_load()
    {
        var second = new PoolUse("pool.second_wind", 1);
        var techniques = new PoolUse("pool.techniques", 1);

        var patch = R.Ability(PatchUp);
        Assert.Equal((AbilityKind.Limited, CostKind.Bonus, second, TargetShape.Self), (patch.Kind, patch.Cost.Kind, patch.Pool, patch.Target!.Shape));
        Assert.Equal(new HealSpec(HealKind.HealRecovery, 1000), patch.Heal);

        var surge = R.Ability(Onslaught);
        Assert.Equal(
            (AbilityKind.Limited, CostKind.None, new PoolUse("pool.surge", 1), TargetShape.Self, ActionHook.Onslaught, true),
            (surge.Kind, surge.Cost.Kind, surge.Pool, surge.Target!.Shape, surge.Hook, surge.CombatOnly));

        foreach (string id in new[] { "ability.vanguard.press", "ability.vanguard.hew", "ability.vanguard.empower" })
        {
            var a = R.Ability(id);
            Assert.Equal((AbilityKind.Limited, CostKind.OnHit, techniques), (a.Kind, a.Cost.Kind, a.Pool));
            Assert.Null(a.Heal);
            Assert.Empty(a.Effects);
        }

        Assert.Equal<ForcedPart>(
            [new ForcedPart(ForcedKind.Push, 1, false, TechniquePush: true)], R.Ability("ability.vanguard.press").ForcedMovement.ToArray());
        Assert.Equal<DamagePart>([new DamagePart(default, 1, 4, 0, FromWeapon: true)], R.Ability("ability.vanguard.hew").Damage.ToArray());
        Assert.True(R.Ability("ability.vanguard.empower") is { Damage.IsEmpty: true, ForcedMovement.IsEmpty: true });
    }

    [Fact]
    public void The_Vanguards_links_name_each_ability_with_its_level()
    {
        var set = ItemFixtures.Repository();
        Assert.Equal<ClassLink>(
            [
                new(PatchUp, 1, "feature.vanguard.patch_up", null),
                new("ability.vanguard.press", 1, "feature.vanguard.techniques", "option.vanguard.press"),
                new("ability.vanguard.hew", 1, "feature.vanguard.techniques", "option.vanguard.hew"),
                new("ability.vanguard.empower", 1, "feature.vanguard.techniques", "option.vanguard.empower"),
                new(Onslaught, 1, "feature.vanguard.onslaught", null),
            ],
            ClassLinks.Of(set, Vanguard(set)));
    }

    [Fact]
    public void An_options_ability_arrives_at_the_later_of_its_feature_and_its_first_rank()
    {
        var later = ItemFixtures.RepositoryWith(Swap(Options, HewRank, HewRank.Replace("Level\": 1", "Level\": 3", StringComparison.Ordinal)), Ungranted(Hew));
        Assert.Equal(3, ClassLinks.Of(later, Vanguard(later))[2].Level);

        var feature = ItemFixtures.RepositoryWith(Swap(Classes, "\"level\": 1, \"pool\": \"pool.techniques\"", "\"level\": 2, \"pool\": \"pool.techniques\""), Ungranted(Hew), Ungranted(Press));
        Assert.Equal([1, 2, 2, 2, 1], ClassLinks.Of(feature, Vanguard(feature)).Select(l => l.Level));
    }

    private const string HewRank = "{\"rank\": 1, \"minClassLevel\": 1, \"effectKinds\": [\"damage.extraDice\"]}";

    // --- The link's refusals ---

    [Theory]
    [InlineData(OwnLink, "\"ability\": \"ability.vanguard.patch\"", "features[0].ability", "names no record of abilities/abilities.json")]
    [InlineData(OwnLink, "\"ability\": \"act.dash\"", "features[0].ability", "spends \"no pool\", not \"pool.second_wind\"")]
    [InlineData(OwnLink, "\"ability\": \"ability.vanguard.hew\"", "features[0].ability", "spends \"pool.techniques\", not \"pool.second_wind\"")]
    [InlineData("\"option.vanguard.empower\"]", "\"option.vanguard.empower\"]" + LinkText, "features[1].ability", "each option links one")]
    [InlineData("\"ability\": \"ability.vanguard.onslaught\"", OwnLink, "features[2].ability", "not \"pool.surge\"")]
    [InlineData("[\"momentum.load\", \"cost.free.momentum\"], \"subject\": \"self\"",
        "[\"momentum.load\"], \"pool\": \"pool.second_wind\", \"subject\": \"self\"" + LinkText, "features[3].ability", "is linked twice")]
    [InlineData("[\"momentum.load\", \"cost.free.momentum\"], \"subject\": \"self\"",
        "[\"momentum.load\"], \"pool\": \"pool.techniques\", \"subject\": \"self\", \"ability\": \"ability.vanguard.hew\"", "features[3].ability", "is an onHit ability")]
    public void Feature_link_refusals(string from, string to, string field, string says) =>
        RefusedSaying(Classes, C + field, says, Swap(Classes, from, to));

    [Fact]
    public void Two_options_may_not_link_one_ability() =>
        RefusedSaying(Classes, C + "features[1].options[2]", "is linked twice", Swap(Options, "\"ability.vanguard.empower\"", "\"ability.vanguard.hew\""));

    [Fact]
    public void An_option_without_an_ability_is_refused() =>
        Refused(Options, "$.options[1].ability", Swap(Options, "\"ability\": \"ability.vanguard.hew\", ", ""));

    // --- The grant rule, one way: a grant needs its link ---

    [Theory]
    [InlineData("ability.vanguard.hew")]
    [InlineData("ability.vanguard.press")]
    [InlineData("ability.vanguard.empower")]
    public void A_linked_ability_may_be_granted_at_its_level(string id) =>
        Assert.Contains(id, Vanguard(ItemFixtures.RepositoryWith(Granting(id))).Grants[0].Abilities);

    [Fact]
    public void A_linked_ability_is_granted_at_no_other_level() =>
        RefusedSaying(
            Classes, C + "grants[1].abilities[0]", "arrives at level 1, with \"option.vanguard.hew\"",
            Ungranted(Hew), Swap(Classes, LastGrant, "\"react.opportunity\"]}, {\"level\": 2, \"abilities\": [\"ability.vanguard.hew\"]}]"));

    [Fact]
    public void A_class_ability_without_a_link_is_not_granted() =>
        RefusedSaying(Classes, C + "grants[0].abilities[2]", "is linked by no feature or option", Swap(Classes, "\"bonusAction\"" + LinkText, "\"ownTurn\""));

    // An onHit ability of any id needs its option, so a universal-looking id is no way round the rule.
    [Fact]
    public void An_onHit_ability_without_an_option_is_not_granted() =>
        RefusedSaying(
            Classes, C + "grants[0].abilities[18]", "is linked by no feature or option",
            Append("abilities/abilities.json", "  {\"id\": \"react.test\", \"kind\": \"limited\", \"cost\": \"onHit\", \"pool\": {\"id\": \"pool.techniques\", \"count\": 1}}"),
            Swap(Classes, LastGrant, "\"react.opportunity\", \"react.test\"]}]"));

    // --- What the class grants, and what it does not yet (M1-20e edits these) ---

    [Fact]
    public void The_class_grants_the_linked_abilities_that_act()
    {
        var set = ItemFixtures.Repository();
        string[] linked = [.. ClassLinks.Of(set, Vanguard(set)).Select(l => l.Ability)];
        string[] acting = [Hew, Onslaught, PatchUp, Press];
        Assert.Equal(acting, Vanguard(set).Grants.SelectMany(g => g.Abilities).Intersect(linked));
        Assert.Equal(acting, ClassFixtures.Created(1, 1, 1).Abilities.Intersect(linked));
        Assert.Equal(acting, ClassFixtures.Started().FindUnit(H)!.Abilities.Intersect(linked));
    }

    /// <summary>
    /// A Technique is taken on a hit and never used by a command (<see cref="CommandError.OnHitOnly"/>), in a fight and out of
    /// one. Empower is not held yet, so it is refused as unknown; M1-20e edits this.
    /// </summary>
    [Theory]
    [InlineData("ability.vanguard.press", CommandError.OnHitOnly)]
    [InlineData("ability.vanguard.hew", CommandError.OnHitOnly)]
    [InlineData("ability.vanguard.empower", CommandError.UnknownAbility)]
    public void A_started_Vanguard_cannot_use_a_Technique_by_a_command(string id, CommandError error)
    {
        var calm = ClassFixtures.Started(null, ToughFoe(2, 2, 1));
        foreach (var s in new[] { calm, InFight(calm, H, F) })
        {
            foreach (AbilityTarget target in new AbilityTarget[] { new SelfTarget(), new UnitsTarget([F]) })
            {
                AssertRefused(R, s, new UseAbilityCommand(H, id, target), error);
            }
        }
    }

    /// <summary>
    /// Empower's record is empty, and a charge with no damage, effect, save or push is never offered: a hero that holds it
    /// and no other Technique is never asked, pays nothing and plays as one that does not. M1-20e edits this.
    /// </summary>
    [Fact]
    public void A_held_Empower_does_nothing_yet()
    {
        const string Id = "ability.vanguard.empower";
        var hero = TechniqueKit.Vanguard();
        GameState Scene(ulong seed, Unit u) => InFight(GameState.Create(ClassFixtures.Field, [u, ToughFoe(2, 2, 1)], seed, hero: H), H, F);
        StepResult Hit(GameState s) => Use(R, s, H, F, AttackMode.Unarmed);
        ulong seed = SeedWhere(x => Scene(x, hero), Hit, PlainHit);

        var without = Hit(Scene(seed, hero));
        var with = Hit(Scene(seed, hero with { Abilities = [Id, .. hero.Abilities] }));
        Assert.Null(with.State.Pending);
        Assert.Equal(HeroReplayTests.Canon(without.Events), HeroReplayTests.Canon(with.Events));
        Assert.Empty(with.State.FindUnit(H)!.Spent);
    }

    // The grants with `id` as their one Technique, in ordinal order.
    private static (string File, Func<string, string> Edit) Granting(string id) =>
        Swap(
            Classes, $"\"{Hew}\", \"{Onslaught}\", \"{PatchUp}\", \"{Press}\", ",
            string.Concat(new[] { Onslaught, PatchUp, id }.Order(StringComparer.Ordinal).Select(a => $"\"{a}\", ")));
}
