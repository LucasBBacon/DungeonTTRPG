using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Content;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Sim.Tools;
using Xunit;
using static Dungeon.Core.Tests.Fixtures;

namespace Dungeon.Core.Tests;

// The class shares its name with its namespace, so name it explicitly inside this namespace.
using Conditions = Dungeon.Core.Conditions.Conditions;

/// <summary>
/// M1-14b Task 3 (plan calls 3 and 4; W 8, owner rulings 4 and Q1): the threatened zone at reach 1, the O4 reader
/// <see cref="Conditions.FearExempt(RulesContext, GameState, UnitId)"/> and the pure provoker query
/// <see cref="Queries.Provokers"/>. Every unit holds the fixture opportunity attack unless a test says otherwise; the
/// mover is P1, at (2,2), on its turn.
/// </summary>
public class ThreatTests
{
    private static readonly UnitId P1 = new(1);
    private static readonly UnitId P2 = new(2);
    private static readonly UnitId E3 = new(3);
    private static readonly UnitId E4 = new(4);
    private static readonly UnitId E5 = new(5);

    private static readonly RulesContext R = AbilityFixtures.OpportunityRules;

    private const string Oa = AbilityFixtures.OpportunityAttack;

    private static readonly GridMap Open = GridMap.Parse(".......", ".......", ".......", ".......", ".......");

    private static GridPos P(int x, int y) => new(x, y);

    private static Unit Hero(int id, int x, int y) => U(id, x, y) with { Abilities = [Oa] };

    private static Unit Foe(int id, int x, int y) =>
        new(new UnitId(id), P(x, y), Faction.Enemy, [], EnemyStats, 12) { Abilities = [Oa] };

    // The units in a fight in id order, P1's turn.
    private static GameState Fight(GridMap map, params Unit[] units)
    {
        var s = GameState.Create(map, [.. units], 7, hero: P1);
        return s with { Combat = new CombatState([.. s.Units.Select(u => u.Id)], 0, 1), Step = ClockStep.Act, Phase = 5 };
    }

    private static GameState Fight(params Unit[] units) => Fight(Open, units);

    private static GameState Edit(GameState s, UnitId unit, Func<Unit, Unit> edit)
    {
        var u = s.FindUnit(unit)!;
        return s with { Units = s.Units.SetItem(s.Units.IndexOf(u), edit(u)) };
    }

    private static GameState Insert(GameState s, string id, UnitId holder, UnitId? source, RulesContext? rules = null) =>
        Conditions.Insert(rules ?? R, s, id, holder, new EffectSource(source), ConditionInsert.None).Next;

    // As an array, so Assert.Equal compares the elements.
    private static UnitId[] Provokers(GameState s, Direction dir, bool drag = false, RulesContext? rules = null) =>
        Queries.Provokers(rules ?? R, s, P1, dir, drag).ToArray();

    // --- The zone (W 8; plan call 3) ---

    [Fact]
    public void Leaving_an_adjacent_hostile_provokes_it()
    {
        var s = Fight(Hero(1, 2, 2), Foe(3, 3, 2));
        Assert.Equal([E3], Provokers(s, Direction.W));
        Assert.Equal([E3], Provokers(s, Direction.NW));
        Assert.Equal([E3], Provokers(s, Direction.SW));
        Assert.True(Threat.InZone(R, s, s.FindUnit(E3)!, P(2, 2)));
        Assert.False(Threat.InZone(R, s, s.FindUnit(E3)!, P(1, 2)));

        // A unit's own square is not in its zone (distance 1 up to the reach).
        Assert.False(Threat.InZone(R, s, s.FindUnit(E3)!, P(3, 2)));
    }

    [Fact]
    public void Entering_does_not()
    {
        var s = Fight(Hero(1, 1, 2), Foe(3, 3, 2));
        Assert.Empty(Provokers(s, Direction.E));
        Assert.Empty(Provokers(s, Direction.NE));
    }

    [Fact]
    public void An_orbiting_step_that_stays_adjacent_does_not()
    {
        var s = Fight(Hero(1, 2, 2), Foe(3, 3, 2));
        Assert.Empty(Provokers(s, Direction.N));
        Assert.Empty(Provokers(s, Direction.S));
        Assert.Empty(Provokers(s, Direction.NE));
    }

    [Fact]
    public void Orbiting_past_a_wall_corner_stays_in_the_zone()
    {
        // H (E3) at (2,2) with a wall at (1,2): the mover steps from (1,1) to (2,1), both adjacent to H and seen (one wall
        // alone is no crack). At reach 1 a distance-1 square next to an in-zone square is always seen (plan call 3).
        var map = GridMap.Parse(".......", ".......", ".#.....", ".......", ".......");
        var s = Fight(map, Hero(1, 1, 1), Foe(3, 2, 2));
        Assert.True(Sight.CanSee(map, P(2, 2), P(1, 1)));
        Assert.True(Sight.CanSee(map, P(2, 2), P(2, 1)));
        Assert.Empty(Provokers(s, Direction.E));

        // Stepping away past the same corner does provoke.
        Assert.Equal([E3], Provokers(s, Direction.N));
    }

    [Fact]
    public void An_unseen_from_square_is_not_in_the_zone()
    {
        // H (E3) at (0,0), walls at (1,0) and (0,1): the diagonal (1,1) is sealed, so the mover there is not in H's zone.
        var map = GridMap.Parse(".#.....", "#......", ".......", ".......", ".......");
        var s = Fight(map, Hero(1, 1, 1), Foe(3, 0, 0));
        Assert.False(Sight.CanSee(map, P(0, 0), P(1, 1)));
        Assert.False(Threat.InZone(R, s, s.FindUnit(E3)!, P(1, 1)));
        Assert.Empty(Provokers(s, Direction.E));

        // Without the walls the same step provokes.
        Assert.Equal([E3], Provokers(Fight(Hero(1, 1, 1), Foe(3, 0, 0)), Direction.E));
    }

    // --- The per-holder zone (M1-16d-1 Task 3; lead's calls 5, 6 and 19; owner answers 9 and 15) ---

    private const string Pike = "item.weapon.pike";
    private const string DoorwardensPike = "item.weapon.doorwardens_pike";
    private const string Longsword = "item.weapon.longsword";
    private const string Longbow = "item.weapon.longbow";
    private const string MonsterPikeId = "test.monster.pike";

    // The OA test rules (Global Constraints): the weapon fixture rules with the fixture OA record, the pike soldier's
    // at-will attack and the natural bite.
    private static readonly AbilityDefinition MonsterPike = WeaponFixtures.MonsterStrike with { Id = MonsterPikeId };

    private static readonly RulesContext WR =
        WeaponFixtures.RulesWith([AbilityFixtures.Opportunity(), MonsterPike, WeaponFixtures.NaturalBite]);

    private static ItemDefinition Item(RulesContext rules, string id) =>
        rules.FindItem(id) ?? throw new ArgumentException($"No item {id}.", nameof(id));

    // P1 at (x,y), E3 at (2,2) holding `main` in its main hand.
    // `str` sets E3's Strength (M1-16e-1 Task 7: a Long Haft pike holder has Strength 1, so the heavy pike is not Strained).
    private static GameState Armed(
        RulesContext rules, string? main, int x = 4, int y = 2, GridMap? map = null, int str = 0, string? off = null) =>
        WeaponFixtures.Arm(rules, Fight(map ?? Open, Hero(1, x, y), Strong(Foe(3, 2, 2), str)), E3, main, off);

    private static Unit Strong(Unit unit, int str) =>
        unit with { Stats = unit.Stats with { Abilities = unit.Stats.Abilities.With(Stats.Ability.Strength, str) } };

    private static bool[] Zone(RulesContext rules, GameState s) =>
        [.. Enumerable.Range(1, 3).Select(d => Threat.InZone(rules, s, s.FindUnit(E3)!, P(2 + d, 2)))];

    [Fact]
    public void A_pike_threatens_1_and_2()
    {
        Assert.Equal([true, true, false], Zone(WR, Armed(WR, Pike)));
    }

    [Fact]
    public void A_Long_Haft_pike_threatens_1_2_and_3()
    {
        // M1-16e-1 Task 7 (lead's call 17): Doorwarden's Pike reaches 3 through Weapons.Reach(rules, item); the haft at 1.
        var s = Armed(WR, DoorwardensPike, str: 1);
        Assert.False(Weapons.IsStrained(WR, s, E3, Item(WR, DoorwardensPike)));
        Assert.Equal([true, true, true], Zone(WR, s));
    }

    [Fact]
    public void A_Short_Grip_pike_threatens_1_and_2()
    {
        // M1-16e-2 Task 9: the thrust at 1 is the OA pick's source where the haft was, so the zone is the plain pike's.
        // Pin: passes at HEAD (the haft already threatened 1); the positive control is
        // OpportunityWeaponTests.Short_Grip_is_the_OA_pick_at_1.
        var rules = SignatureFixtures.RulesWith([AbilityFixtures.Opportunity(), MonsterPike, WeaponFixtures.NaturalBite]);
        var s = Armed(rules, SignatureFixtures.ShortGripPike, str: 1);
        Assert.False(Weapons.IsStrained(rules, s, E3, Item(rules, SignatureFixtures.ShortGripPike)));
        Assert.Equal([true, true, false], Zone(rules, s));
    }

    [Fact]
    public void A_haftless_pike_threatens_1_and_2()
    {
        var rules = WeaponFixtures.HaftlessPikeRules();
        Assert.Equal([true, true, false], Zone(rules, Armed(rules, Pike)));
    }

    [Fact]
    public void A_longbow_alone_threatens_only_1()
    {
        Assert.Equal([true, false, false], Zone(WR, Armed(WR, Longbow)));
    }

    [Fact]
    public void An_itemless_unit_threatens_only_1()
    {
        // Lead's call 19 (owner answer 9): the unarmed strike.
        Assert.Equal([true, false, false], Zone(WR, Armed(WR, null)));
    }

    [Fact]
    public void A_shield_bash_adds_no_threatened_square()
    {
        // M1-17d-2 (owner answer Q6 (b)): the bash strikes only at 1, which every unit already threatens.
        var s = Armed(WR, null, off: ItemFixtures.Shield);
        Assert.Equal([true, false, false], Zone(WR, s));

        // The positive control: the pick changed (the bash, not the unarmed strike) and the zone did not.
        Assert.Equal(AttackMode.Bash, WeaponAttack.OpportunityWeapon(WR, s, E3, 1)!.Value.Mode);
    }

    [Fact]
    public void A_set_swap_changes_the_zone()
    {
        var s = WeaponFixtures.Arm(WR, Armed(WR, Pike), E3, Longsword, set: WeaponSetId.B);
        Assert.Equal([true, true, false], Zone(WR, s));
        var swapped = Edit(s, E3, u => u with { ActiveSet = WeaponSetId.B });
        Assert.Equal([true, false, false], Zone(WR, swapped));
    }

    [Fact]
    public void Moving_2_to_1_next_to_a_pike_does_not_provoke()
    {
        var s = Armed(WR, Pike);
        var pike = s.FindUnit(E3)!;
        Assert.True(Threat.InZone(WR, s, pike, P(4, 2)));
        Assert.True(Threat.InZone(WR, s, pike, P(3, 2)));
        Assert.Empty(Provokers(s, Direction.W, rules: WR));
    }

    [Fact]
    public void Leaving_reach_2_provokes()
    {
        Assert.Equal([E3], Provokers(Armed(WR, Pike), Direction.E, rules: WR));
    }

    [Fact]
    public void An_unseen_square_at_reach_2_provokes()
    {
        // The pike at (2,2), a wall at (3,3): the mover steps E from (3,4) to (4,4), both at distance 2; (4,4) is behind
        // the wall's corner, so unseen and out of the zone (the M1-14b "Reach 2+" carry).
        var map = GridMap.Parse(".......", ".......", ".......", "...#...", ".......");
        var s = Armed(WR, Pike, 3, 4, map);
        Assert.True(Sight.CanSee(map, P(2, 2), P(3, 4)));
        Assert.False(Sight.CanSee(map, P(2, 2), P(4, 4)));
        Assert.Equal([E3], Provokers(s, Direction.E, rules: WR));

        // Without the wall the same step stays in the zone.
        Assert.Empty(Provokers(Armed(WR, Pike, 3, 4), Direction.E, rules: WR));
    }

    [Fact]
    public void Disengage_stops_a_reach_2_leave()
    {
        var s = Armed(WR, Pike);
        Assert.Equal([E3], Provokers(s, Direction.E, rules: WR));
        Assert.Empty(Provokers(Edit(s, P1, u => u with { Budget = u.Budget with { Disengaged = true } }), Direction.E, rules: WR));
    }

    // E3 at (2,2) as a monster holding `ability` and the OA, with `profile`; P1 at (x, 2).
    private static (RulesContext Rules, GameState State) MonsterScene(MonsterAttackProfile profile, int x = 4)
    {
        var rules = WR.WithMonsterProfiles([profile]);
        var s = Fight(Hero(1, x, 2), Foe(3, 2, 2) with { Abilities = [.. new[] { profile.AbilityId, Oa }.Order(StringComparer.Ordinal)] });
        return (rules, s);
    }

    [Fact]
    public void A_natural_reach_2_profile_threatens_1_and_2()
    {
        var (rules, s) = MonsterScene(new MonsterAttackProfile(E3, WeaponFixtures.NaturalBite.Id, 0, null, false, new NaturalAttack(DamageType.Piercing, 2)));
        Assert.Equal([true, true, false], Zone(rules, s));
        Assert.Equal([E3], Provokers(s, Direction.E, rules: rules));
    }

    [Fact]
    public void A_monster_pike_profile_threatens_1_and_2()
    {
        // Owner answer 15: the pike soldier threatens 1 with the haft.
        var (rules, s) = MonsterScene(new MonsterAttackProfile(E3, MonsterPikeId, 0, Item(WR, Pike), false, null));
        Assert.Equal([true, true, false], Zone(rules, s));
        Assert.Equal([E3], Provokers(s, Direction.E, rules: rules));
    }

    [Fact]
    public void Moving_2_to_1_next_to_a_monster_pike_does_not_provoke()
    {
        var (rules, s) = MonsterScene(new MonsterAttackProfile(E3, MonsterPikeId, 0, Item(WR, Pike), false, null));
        var pike = s.FindUnit(E3)!;
        Assert.True(Threat.InZone(rules, s, pike, P(4, 2)));
        Assert.True(Threat.InZone(rules, s, pike, P(3, 2)));
        Assert.Empty(Provokers(s, Direction.W, rules: rules));
    }

    // --- Who can provoke (plan call 3) ---

    [Fact]
    public void Allies_units_without_the_record_and_dead_units_never_provoke()
    {
        // Mover (2,2) steps W to (1,2), leaving (3,1), (3,2) and (3,3): an ally with the OA, a foe holding every fixture
        // ability but no leaveZone record (a ward is not an OA), and a dead foe with the OA.
        var s = Fight(
            Hero(1, 2, 2),
            Hero(2, 3, 1),
            Foe(3, 3, 2) with { Abilities = AbilityFixtures.AllIds },
            Foe(4, 3, 3) with { Hp = 0 });
        Assert.Empty(Provokers(s, Direction.W));

        // The same foes with the record and alive do provoke.
        var armed = Edit(Edit(s, E3, u => u with { Abilities = [Oa] }), E4, u => u with { Hp = 12 });
        Assert.Equal([E3, E4], Provokers(armed, Direction.W));
    }

    [Theory]
    [InlineData(Catalogue.Dazed)]
    [InlineData(Catalogue.Stunned)]
    [InlineData(Catalogue.Surprised)]
    public void A_noReaction_holder_never_provokes(string condition)
    {
        var s = Fight(Hero(1, 2, 2), Foe(3, 3, 2), Foe(4, 3, 3));
        var denied = Insert(s, condition, E3, P1);
        Assert.True(Conditions.HasFlag(R, denied, E3, Conditions.NoReactionFlag));
        Assert.Equal([E4], Provokers(denied, Direction.W));
    }

    [Fact]
    public void A_holder_whose_reaction_is_used_never_provokes()
    {
        var s = Fight(Hero(1, 2, 2), Foe(3, 3, 2), Foe(4, 3, 3));
        var used = Edit(s, E3, u => u with { Budget = u.Budget with { ReactionUsed = true } });
        Assert.Equal([E4], Provokers(used, Direction.W));
    }

    [Fact]
    public void A_holder_whose_only_OA_is_whilePoolAtLeastHalf_with_a_below_half_pool_is_still_a_provoker()
    {
        // A pool OA at whilePoolAtLeastHalf, its camp pool (3) down to 1: below half, so the policy would not fire, but
        // the pool is still spendable, so the reaction is legal. The query reads no policy.
        const string poolOa = "test.oa_pool";
        var record = AbilityFixtures.Opportunity(poolOa, ReactionMode.WhilePoolAtLeastHalf) with
        {
            Pool = new PoolUse(AbilityFixtures.CampPool, 1),
        };
        var rules = RulesContext.Create(
            ContentLoader.Load(ContentDirectory.Read(Path.Combine(RepoRoot.Find(), "content"))),
            pools: AbilityFixtures.PoolTable,
            abilities: [.. AbilityFixtures.Definitions, .. AbilityFixtures.Wards, AbilityFixtures.Opportunity(), record]);
        var s = Fight(Hero(1, 2, 2), Foe(3, 3, 2) with { Abilities = [poolOa], Spent = [new PoolSpend(AbilityFixtures.CampPool, 2)] });

        var holder = s.FindUnit(E3)!;
        var ability = rules.FindAbility(poolOa)!;
        Assert.False(Reactions.PoolAtLeastHalf(rules, s, holder, ability));
        Assert.True(Reactions.Legal(rules, s, holder, ability));
        Assert.Equal([E3], Provokers(s, Direction.W, rules: rules));

        // Spent out, the pool is not spendable: no legal OA.
        var empty = Edit(s, E3, u => u with { Spent = [new PoolSpend(AbilityFixtures.CampPool, 3)] });
        Assert.Empty(Provokers(empty, Direction.W, rules: rules));
    }

    // --- Exempt movers (plan call 3) ---

    [Fact]
    public void A_Hidden_mover_provokes_nobody()
    {
        var s = Fight(Hero(1, 2, 2), Foe(3, 3, 2), Foe(4, 3, 3));
        Assert.Equal([E3, E4], Provokers(s, Direction.W));
        Assert.Empty(Provokers(Insert(s, Catalogue.Hidden, P1, P1), Direction.W));
    }

    [Fact]
    public void A_Disengaged_mover_provokes_nobody()
    {
        var s = Fight(Hero(1, 2, 2), Foe(3, 3, 2), Foe(4, 3, 3));
        Assert.Empty(Provokers(Edit(s, P1, u => u with { Budget = u.Budget with { Disengaged = true } }), Direction.W));
    }

    // --- O4 (plan call 4; owner ruling 4, D-24) ---

    [Fact]
    public void O4_a_Frightened_mover_with_its_source_in_sight_provokes_nobody()
    {
        // P1 (2,2) frightened by E3 (3,2), which it sees; E4 (3,3) is a third hostile. Neither provokes.
        var s = Insert(Fight(Hero(1, 2, 2), Foe(3, 3, 2), Foe(4, 3, 3)), Catalogue.Frightened, P1, E3);
        Assert.True(Conditions.FearExempt(R, s, P1));
        Assert.Empty(Provokers(s, Direction.W));

        // A distant source in sight exempts as well: O4 has no distance test.
        var far = Insert(Fight(Hero(1, 2, 2), Foe(3, 3, 2), Foe(5, 6, 4)), Catalogue.Frightened, P1, E5);
        Assert.True(Conditions.FearExempt(R, far, P1));
        Assert.Empty(Provokers(far, Direction.W));
    }

    [Fact]
    public void O4_with_the_source_out_of_sight_suppressed_or_gone_the_mover_provokes()
    {
        // Out of sight: E5 (6,2) behind a wall column at x = 4.
        var walled = GridMap.Parse("....#..", "....#..", "....#..", "....#..", "....#..");
        var unseen = Insert(Fight(walled, Hero(1, 2, 2), Foe(3, 3, 2), Foe(5, 6, 2)), Catalogue.Frightened, P1, E5);
        Assert.False(Conditions.FearExempt(R, unseen, P1));
        Assert.Equal([E3], Provokers(unseen, Direction.W));

        // Gone: the source is no longer in the state.
        var scared = Insert(Fight(Hero(1, 2, 2), Foe(3, 3, 2), Foe(5, 6, 2)), Catalogue.Frightened, P1, E5);
        Assert.True(Conditions.FearExempt(R, scared, P1));
        var gone = scared with { Units = scared.Units.RemoveAll(u => u.Id == E5) };
        Assert.False(Conditions.FearExempt(R, gone, P1));
        Assert.Equal([E3], Provokers(gone, Direction.W));

        // An environment source exempts nothing.
        var environment = Insert(Fight(Hero(1, 2, 2), Foe(3, 3, 2)), Catalogue.Frightened, P1, null);
        Assert.False(Conditions.FearExempt(R, environment, P1));
        Assert.Equal([E3], Provokers(environment, Direction.W));

        // Suppressed: the denial fixtures' fear (fearMovement), under Stone (suppress all), on the mover. The denial
        // fixture content holds no act.attack, so it is added: from M1-16d-1 an itemless holder threatens through the
        // unarmed strike of the rules' act.attack (owner answer 9; lead's call 19), and with none it threatens nothing.
        var rules = DenialFixtures.Create(
            [], [.. ConditionFixtures.Records, .. DenialFixtures.Extra], AbilityFixtures.Opportunity(), WR.Ability(WeaponFixtures.Attack));
        var feared = Insert(Fight(Hero(1, 2, 2), Foe(3, 3, 2), Foe(5, 6, 2)), DenialFixtures.Fear, P1, E5, rules);
        Assert.True(Conditions.FearExempt(rules, feared, P1));
        Assert.Empty(Provokers(feared, Direction.W, rules: rules));
        var stoned = Insert(feared, ConditionFixtures.Stone, P1, E5, rules);
        Assert.True(Relations.Suppressed(rules, stoned, stoned.Effects.Single(e => e.EffectId == DenialFixtures.Fear), SuppressPart.Modifiers));
        Assert.False(Conditions.FearExempt(rules, stoned, P1));
        Assert.Equal([E3], Provokers(stoned, Direction.W, rules: rules));
    }

    [Fact]
    public void A_Frightened_holder_still_provokes()
    {
        // E3 frightened by P1, its source in sight: O4 exempts a frightened mover, not a frightened holder.
        var s = Insert(Fight(Hero(1, 2, 2), Foe(3, 3, 2)), Catalogue.Frightened, E3, P1);
        Assert.True(Conditions.FearExempt(R, s, E3));
        Assert.Equal([E3], Provokers(s, Direction.W));
    }

    // --- The drag (owner Q1) ---

    // P1 (2,2) grapples E3 (3,2); E4 (3,3) is another hostile.
    private static GameState Holding()
    {
        var s = Fight(Hero(1, 2, 2), Foe(3, 3, 2), Foe(4, 3, 3));
        var (_, next, outcome, _) = Conditions.Run(
            R, s, new ConditionApplication(Catalogue.Grappled, E3, new EffectSource(P1), ConditionEntry.SkillAction));
        Assert.Equal(ConditionOutcomeKind.Applied, outcome.Kind);
        return next;
    }

    [Fact]
    public void A_drag_step_does_not_provoke_the_dragged_unit_but_does_provoke_other_hostiles()
    {
        var s = Holding();
        Assert.Equal(E3, ForcedMovement.Dragged(s, P1)!.Id);
        Assert.Equal([E4], Provokers(s, Direction.W, drag: true));
    }

    [Fact]
    public void A_plain_step_away_from_the_unit_it_holds_provokes_it()
    {
        Assert.Equal([E3, E4], Provokers(Holding(), Direction.W));

        // A drag flag with nothing held excludes no one.
        var s = Fight(Hero(1, 2, 2), Foe(3, 3, 2), Foe(4, 3, 3));
        Assert.Equal([E3, E4], Provokers(s, Direction.W, drag: true));
    }

    // --- Determinism ---

    [Fact]
    public void Provokers_are_in_unit_id_order_and_the_query_draws_nothing()
    {
        // Given out of id order; all three are left by the step W.
        var s = Fight(Foe(5, 3, 1), Hero(1, 2, 2), Foe(4, 3, 3), Foe(3, 3, 2));
        var rng = s.Rng;
        var units = s.Units;
        var effects = s.Effects;
        var digest = Dungeon.Core.StateDigest.Of(s);

        Assert.Equal([E3, E4, E5], Provokers(s, Direction.W));

        Assert.Same(rng, s.Rng);
        Assert.Equal(units, s.Units);
        Assert.Equal(effects, s.Effects);
        Assert.Equal(digest, Dungeon.Core.StateDigest.Of(s));
    }
}
