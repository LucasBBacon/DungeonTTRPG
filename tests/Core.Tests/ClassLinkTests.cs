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
/// M1-20a-1 Task 2: the Vanguard's ability records, the <c>ability</c> link from a feature or an option, and the pins that
/// the records change nothing in play until their steps grant them (Patch Up 20b; Press and Hew 20d; Empower 20e). What keeps
/// them out of play is that no unit holds one. A hand-built unit that does is another matter: a held Hew or Empower does
/// nothing, a held Patch Up pays and heals nothing, and a held Press acts, since it is offered, paid and pushes
/// (<see cref="A_held_Press_pushes_already_without_its_size_limit"/>).
/// </summary>
public class ClassLinkTests
{
    private const string Classes = ClassesKind.File;
    private const string Options = OptionsKind.File;
    private const string C = "$.classes[0].";
    private const string PatchUp = "ability.vanguard.patch_up";
    private const string LinkText = ", \"ability\": \"ability.vanguard.patch_up\"";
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
            ],
            ClassLinks.Of(set, Vanguard(set)));
    }

    [Fact]
    public void An_options_ability_arrives_at_the_later_of_its_feature_and_its_first_rank()
    {
        var later = ItemFixtures.RepositoryWith(Swap(Options, HewRank, HewRank.Replace("Level\": 1", "Level\": 3", StringComparison.Ordinal)));
        Assert.Equal(3, ClassLinks.Of(later, Vanguard(later))[2].Level);

        var feature = ItemFixtures.RepositoryWith(Swap(Classes, "\"level\": 1, \"pool\": \"pool.techniques\"", "\"level\": 2, \"pool\": \"pool.techniques\""));
        Assert.Equal([1, 2, 2, 2], ClassLinks.Of(feature, Vanguard(feature)).Select(l => l.Level));
    }

    private const string HewRank = "{\"rank\": 1, \"minClassLevel\": 1, \"effectKinds\": [\"damage.extraDice\"]}";

    // --- The link's refusals ---

    [Theory]
    [InlineData(PatchUp, "ability.vanguard.patch", "features[0].ability", "names no record of abilities/abilities.json")]
    [InlineData(PatchUp, "act.dash", "features[0].ability", "spends \"no pool\", not \"pool.second_wind\"")]
    [InlineData(PatchUp, "ability.vanguard.hew", "features[0].ability", "spends \"pool.techniques\", not \"pool.second_wind\"")]
    [InlineData("\"option.vanguard.empower\"]", "\"option.vanguard.empower\"]" + LinkText, "features[1].ability", "each option links one")]
    [InlineData("[\"action.extra\"], \"subject\": \"self\"", "[\"action.extra\"], \"subject\": \"self\"" + LinkText, "features[2].ability", "not \"pool.surge\"")]
    [InlineData("[\"momentum.load\", \"cost.free.momentum\"], \"subject\": \"self\"",
        "[\"momentum.load\"], \"pool\": \"pool.second_wind\", \"subject\": \"self\"" + LinkText, "features[3].ability", "is linked twice")]
    [InlineData("[\"momentum.load\", \"cost.free.momentum\"], \"subject\": \"self\"",
        "[\"momentum.load\"], \"pool\": \"pool.techniques\", \"subject\": \"self\", \"ability\": \"ability.vanguard.hew\"", "features[3].ability", "is an onHit ability")]
    public void Feature_link_refusals(string from, string to, string field, string says) =>
        RefusedSaying(Classes, C + field, says, Swap(Classes, from, to));

    // No shipped record costs nothing until Onslaught's (M1-20b), so a fixture holds that pair of the trigger rule.
    [Fact]
    public void An_ability_without_a_cost_has_the_trigger_ownTurn()
    {
        var free = Append(
            "abilities/abilities.json",
            "  {\"id\": \"ability.vanguard.test\", \"kind\": \"limited\", \"cost\": \"none\", \"pool\": {\"id\": \"pool.surge\", \"count\": 1}, \"target\": {\"shape\": \"self\"}}");
        const string own = "\"trigger\": \"ownTurn\"";
        const string link = ", \"ability\": \"ability.vanguard.test\"";
        Assert.Equal("ability.vanguard.test", Vanguard(ItemFixtures.RepositoryWith(free, Swap(Classes, own, own + link))).Features[2].Ability);
        RefusedSaying(
            Classes, C + "features[2].trigger", "costs none, which is not the trigger bonusAction",
            free, Swap(Classes, own, "\"trigger\": \"bonusAction\"" + link));
    }

    [Fact]
    public void Two_options_may_not_link_one_ability() =>
        RefusedSaying(Classes, C + "features[1].options[2]", "is linked twice", Swap(Options, "\"ability.vanguard.empower\"", "\"ability.vanguard.hew\""));

    [Fact]
    public void An_option_without_an_ability_is_refused() =>
        Refused(Options, "$.options[1].ability", Swap(Options, "\"ability\": \"ability.vanguard.hew\", ", ""));

    // --- The grant rule, one way: a grant needs its link ---

    [Theory]
    [InlineData("ability.vanguard.patch_up")]
    [InlineData("ability.vanguard.hew")]
    [InlineData("ability.vanguard.press")]
    [InlineData("ability.vanguard.empower")]
    public void A_linked_ability_may_be_granted_at_its_level(string id) =>
        Assert.Contains(id, Vanguard(ItemFixtures.RepositoryWith(Granting(id, 1))).Grants[0].Abilities);

    [Fact]
    public void A_linked_ability_is_granted_at_no_other_level() =>
        RefusedSaying(
            Classes, C + "grants[1].abilities[0]", "arrives at level 1, with \"option.vanguard.hew\"",
            Swap(Classes, LastGrant, "\"react.opportunity\"]}, {\"level\": 2, \"abilities\": [\"ability.vanguard.hew\"]}]"));

    [Fact]
    public void A_class_ability_without_a_link_is_not_granted() =>
        RefusedSaying(Classes, C + "grants[0].abilities[0]", "is linked by no feature or option", Swap(Classes, "\"bonusAction\"" + LinkText, "\"ownTurn\""), Granting(PatchUp, 1));

    // An onHit ability of any id needs its option, so a universal-looking id is no way round the rule.
    [Fact]
    public void An_onHit_ability_without_an_option_is_not_granted() =>
        RefusedSaying(
            Classes, C + "grants[0].abilities[14]", "is linked by no feature or option",
            Append("abilities/abilities.json", "  {\"id\": \"react.test\", \"kind\": \"limited\", \"cost\": \"onHit\", \"pool\": {\"id\": \"pool.techniques\", \"count\": 1}}"),
            Swap(Classes, LastGrant, "\"react.opportunity\", \"react.test\"]}]"));

    // --- Nothing in play changes (M1-20b, 20d and 20e edit these) ---

    [Fact]
    public void No_class_grants_a_linked_ability_yet()
    {
        var set = ItemFixtures.Repository();
        string[] linked = [.. ClassLinks.Of(set, Vanguard(set)).Select(l => l.Ability)];
        Assert.Empty(Vanguard(set).Grants.SelectMany(g => g.Abilities).Intersect(linked));
        Assert.Empty(ClassFixtures.Created(1, 1, 1).Abilities.Intersect(linked));
        Assert.Empty(ClassFixtures.Started().FindUnit(H)!.Abilities.Intersect(linked));
    }

    /// <summary>
    /// A Vanguard that a run starts holds none of the four, so a command that names one is refused and changes nothing, in a
    /// fight and out of one. M1-20b edits this for Patch Up. The other three stay refused when they are granted, but as
    /// <see cref="CommandError.OnHitOnly"/>: M1-20d and 20e edit this for them.
    /// </summary>
    [Theory]
    [InlineData(PatchUp)]
    [InlineData("ability.vanguard.press")]
    [InlineData("ability.vanguard.hew")]
    [InlineData("ability.vanguard.empower")]
    public void A_started_Vanguard_cannot_use_a_class_ability_yet(string id)
    {
        var calm = ClassFixtures.Started(null, ToughFoe(2, 2, 1));
        foreach (var s in new[] { calm, InFight(calm, H, F) })
        {
            foreach (AbilityTarget target in new AbilityTarget[] { new SelfTarget(), new UnitsTarget([F]) })
            {
                AssertRefused(R, s, new UseAbilityCommand(H, id, target), CommandError.UnknownAbility);
            }
        }
    }

    /// <summary>
    /// Press is the one record of the four that acts if a unit holds it, which only a unit built by hand does: the push of
    /// M1-16e-3 offers it on a hit, takes a Technique for it and pushes 1. Nothing reads its <c>techniquePush</c> mark, so it
    /// also moves a target over the normal size limit (VG 6.5). M1-20d grants Press, applies the limit, and edits this.
    /// </summary>
    [Theory]
    [InlineData(UnitSize.Medium)]
    [InlineData(UnitSize.Huge)]
    public void A_held_Press_pushes_already_without_its_size_limit(UnitSize size)
    {
        var made = ClassFixtures.Created(1, 1, 1);
        var hero = made with { Abilities = ["ability.vanguard.press", .. made.Abilities] };
        GameState Scene(ulong seed) =>
            InFight(GameState.Create(ClassFixtures.Field, [hero, ToughFoe(2, 2, 1) with { Size = size }], seed, hero: H), H, F);
        StepResult Hit(GameState s) => Use(R, s, H, F, AttackMode.Unarmed);
        var asked = Hit(Scene(SeedWhere(Scene, Hit, PlainHit))).State;
        Assert.Equal(DecisionKind.OnHit, asked.Pending!.Kind);
        Assert.Equal("ability.vanguard.press", asked.Resolution!.Candidate);
        long held = Pools.Current(R, asked, H, "pool.techniques");

        var r = Engine.Apply(asked, new AnswerDecisionCommand(asked.Pending.Id, Resolution.Take), R);

        Assert.Equal(CommandError.None, r.Error);
        Assert.Equal(held - 1, Pools.Current(R, r.State, H, "pool.techniques"));
        Assert.Equal((ForcedKind.Push, 1), r.Events.OfType<ForcedMoved>().Select(e => (e.Kind, e.Squares)).Single());
        Assert.Equal(new GridPos(3, 1), r.State.FindUnit(F)!.Pos);
    }

    /// <summary>
    /// Hew has damage alone and Empower has nothing, and a charge with neither effect, save nor push is never offered: a hero
    /// that holds them is never asked, pays nothing and plays as one that does not. M1-20d and 20e edit this.
    /// </summary>
    [Theory]
    [InlineData("ability.vanguard.hew")]
    [InlineData("ability.vanguard.empower")]
    public void A_held_Hew_or_Empower_does_nothing_yet(string id)
    {
        var hero = ClassFixtures.Created(1, 1, 1);
        GameState Scene(ulong seed, Unit u) => InFight(GameState.Create(ClassFixtures.Field, [u, ToughFoe(2, 2, 1)], seed, hero: H), H, F);
        StepResult Hit(GameState s) => Use(R, s, H, F, AttackMode.Unarmed);
        ulong seed = SeedWhere(x => Scene(x, hero), Hit, PlainHit);

        var without = Hit(Scene(seed, hero));
        var with = Hit(Scene(seed, hero with { Abilities = [id, .. hero.Abilities] }));
        Assert.Null(with.State.Pending);
        Assert.Equal(HeroReplayTests.Canon(without.Events), HeroReplayTests.Canon(with.Events));
        Assert.Empty(with.State.FindUnit(H)!.Spent);
    }

    /// <summary>The <c>heal</c> block is read by no use: a held Patch Up pays and heals nothing. M1-20b edits this.</summary>
    [Fact]
    public void A_held_Patch_Up_heals_nothing_yet()
    {
        var hero = ClassFixtures.Created(1, 1, 1);
        var s = InFight(
            GameState.Create(
                ClassFixtures.Field, [hero with { Hp = 5, Abilities = [PatchUp, .. hero.Abilities] }, ToughFoe(2, 2, 1)], ClassFixtures.FieldSeed, hero: H),
            H, F);
        var r = Engine.Apply(s, new UseAbilityCommand(H, PatchUp, new SelfTarget()), R);

        Assert.Equal(CommandError.None, r.Error);
        Assert.Equal(5, r.State.FindUnit(H)!.Hp);
        Assert.Equal((0L, 1), (Pools.Current(R, r.State, H, "pool.second_wind"), r.State.FindUnit(H)!.Budget.BonusUsed ? 1 : 0));
    }

    private static (string File, Func<string, string> Edit) Granting(string id, int level) =>
        Swap(Classes, $"{{\"level\": {level}, \"abilities\": [", $"{{\"level\": {level}, \"abilities\": [\"{id}\", ");
}
