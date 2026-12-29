using Dungeon.Core.AbilityModel;
using Dungeon.Core.ClassModel;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.ClassRecordKit;
using static Dungeon.Core.Tests.KitFixtures;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

// The class shares its name with its namespace, so name it explicitly inside this namespace.
using Effects = Dungeon.Core.Effects.Effects;

/// <summary>
/// M1-19c Task 4: <see cref="RunStart.Begin"/>, and the started Vanguard in play on the shipped content (SK 4.1, 4.2; VG 5.5).
/// Unit 1 is the hero at (1, 1), unit 2 a foe on its east side.
/// </summary>
public class RunStartTests
{
    private static readonly UnitId H = RunStart.HeroId;
    private static readonly UnitId F = new(2);
    private static readonly RulesContext R = ClassFixtures.Rules;
    private static readonly HeroInputs Defaults = HeroCreation.Defaults(R, ClassFixtures.VanguardId);
    private static readonly Abilities Weak = new(-1, 3, 2, 0, 1, 1);

    private static long Number(GameState s, string id) => Effects.Number(R, s, H, id);

    private static (GameState State, GameEvent[] Events) Begin(RulesContext rules, HeroInputs? hero = null)
    {
        var (state, events) = RunStart.Begin(rules, GridMap.Parse(".."), new GridPos(1, 0), 7, hero ?? Defaults);
        return (state, [.. events]);
    }

    private static GameState Swapped(GameState s)
    {
        var r = Engine.Apply(s, new SwapWeaponSetsCommand(H), R);
        Assert.True(r.Ok, r.Error.ToString());
        return r.State;
    }

    [Fact]
    public void A_run_starts_with_the_kit_then_the_supply()
    {
        var (s, events) = Begin(R);
        Assert.Equal([.. KitIssueTests.VanguardEvents(H), new SupplyChanged(2, SupplySource.Start)], events);
        Assert.Equal((15, 2, 5, 7), (s.Coin, s.Supply, s.Items.Length, s.NextItemId));
        Assert.Equal((H, new GridPos(1, 0), 7UL), (s.Hero, s.FindUnit(H)!.Pos, s.RunSeed));
    }

    /// <summary>
    /// Folded over the bare hero, the events give the started state to the byte. So the start writes nothing outside them: no
    /// stream, tick, phase or counter moves but the fold's own.
    /// </summary>
    [Fact]
    public void The_events_alone_rebuild_the_started_state()
    {
        var hero = HeroCreation.Build(R, Defaults, H, new GridPos(0, 0));
        var bare = GameState.Create(GridMap.Parse(".."), [hero], 7, hero: H);
        var (started, events) = RunStart.Begin(R, GridMap.Parse(".."), new GridPos(0, 0), 7, Defaults);

        Assert.Equal(Snapshot.Save(started), Snapshot.Save(events.Aggregate(bare, InventoryFold.Apply)));
        Assert.Equal((bare.Tick, bare.Phase, bare.NextEventSeq), (started.Tick, started.Phase, started.NextEventSeq));
    }

    /// <summary>VG 5.5's level-1 row: HP 21, Recovery 8, AC 18, +5 to hit with either weapon, difficulty 13.</summary>
    [Fact]
    public void The_started_Vanguard_matches_VG_5_5_at_level_1()
    {
        var s = ClassFixtures.Started(others: ToughFoe(2, 2, 1));
        Assert.Equal((21, 21L), (s.FindUnit(H)!.Hp, HitPoints.Max(R, s, H)));
        Assert.Equal((8, 13, 18), (Number(s, "recovery"), Number(s, "abilityDifficulty"), Number(s, "armourClass")));

        var hammer = WeaponAttack.Plan(R, s, H, R.Ability(Attack), AttackMode.Melee, F);
        var axe = WeaponAttack.Plan(R, Swapped(s), H, R.Ability(Attack), AttackMode.Melee, F);
        Assert.Equal((5, "item.weapon.warhammer", "1d8"), (hammer.Setup.Bonus, hammer.Source.Item!.Id, hammer.Source.Die.ToString()));
        Assert.Equal((5, "item.weapon.greataxe", "1d12"), (axe.Setup.Bonus, axe.Source.Item!.Id, axe.Source.Die.ToString()));
    }

    /// <summary>The M1-17c carry, "speed 5 in the kit": chain mail takes 1 from 6, with either set in hand.</summary>
    [Fact]
    public void The_started_Vanguard_has_speed_five_and_AC_18_then_16()
    {
        var a = ClassFixtures.Started();
        var b = Swapped(a);
        Assert.Equal((5, 18), (Number(a, "speed"), Number(a, "armourClass")));
        Assert.Equal((5, 16), (Number(b, "speed"), Number(b, "armourClass")));
        Assert.False(Armour.IsStrained(R, a, H));
    }

    [Fact]
    public void A_kit_potion_heals_8_and_leaves_one()
    {
        var s = ClassFixtures.Started();
        s = s with { Units = [s.FindUnit(H)! with { Hp = 5 }] };
        var r = Engine.Apply(s, new DrinkCommand(H, 5), R);
        Assert.True(r.Ok, r.Error.ToString());
        Assert.Equal((13, 2), (r.State.FindUnit(H)!.Hp, r.State.Items[4].Spent));
    }

    /// <summary>The M1-18b carry: a run has supply, so its first short rest is no longer refused.</summary>
    [Fact]
    public void A_short_rest_is_no_longer_refused_for_supply_after_run_start()
    {
        var bare = GameState.Create(GridMap.Parse("."), [HeroCreation.Build(R, Defaults, H, new GridPos(0, 0)) with { Hp = 5 }], 7, hero: H);
        Assert.Equal(CommandError.NoSupply, Engine.Apply(bare, new ShortRestCommand(), R).Error);

        var s = ClassFixtures.Started();
        var r = Engine.Apply(s with { Units = [s.FindUnit(H)! with { Hp = 5 }] }, new ShortRestCommand(), R);
        Assert.True(r.Ok, r.Error.ToString());
        Assert.Equal((16, 1), (r.State.FindUnit(H)!.Hp, r.State.Supply));
    }

    /// <summary>
    /// SK 4.6 and lead's call: a Strength of 0 or -1 is a legal hero, gets the whole kit and starts Strained: speed 3, its AC
    /// unchanged (AR 7.1).
    /// </summary>
    [Fact]
    public void A_Strained_arrangement_still_starts()
    {
        var (s, events) = Begin(R, Defaults with { Array = Weak });
        Assert.Equal(Begin(R).Events, events);
        Assert.True(Armour.IsStrained(R, s, H));
        Assert.Equal((3, 18), (Number(s, "speed"), Number(s, "armourClass")));
        Assert.Equal((3, 16), (Number(Swapped(s), "speed"), Number(Swapped(s), "armourClass")));
    }

    [Fact]
    public void Every_arrangement_starts_at_full_HP_and_120_start_Strained()
    {
        int strained = 0;
        foreach (var array in HeroCreation.Arrangements(R.FindClass(ClassFixtures.VanguardId)!))
        {
            var s = Begin(R, Defaults with { Array = array }).State;
            Assert.Equal(HitPoints.Max(R, s, H), s.FindUnit(H)!.Hp);
            bool weak = array.Strength < 1;
            Assert.Equal((weak, weak ? 3L : 5L), (Armour.IsStrained(R, s, H), Number(s, "speed")));
            strained += weak ? 1 : 0;
        }

        Assert.Equal(120, strained);
    }

    [Fact]
    public void Inputs_that_creation_refuses_throw_with_its_text()
    {
        var bad = Defaults with { Array = new Abilities(5, 5, 5, 5, 5, 5), StanceId = "stance.nobody" };
        string text = Assert.Throws<ArgumentException>(() => HeroCreation.Build(R, bad, H, new GridPos(0, 0))).Message;
        Assert.Equal(text, Assert.Throws<ArgumentException>(() => Begin(R, bad)).Message);
        Assert.Throws<ArgumentException>(() => Begin(RulesContext.Empty));
    }

    [Fact]
    public void A_class_without_a_kit_is_refused_by_name()
    {
        var rules = Rules(ClassFixtures.OtherClass());
        var ex = Assert.Throws<InvalidOperationException>(() => Begin(rules, HeroCreation.Defaults(rules, ClassFixtures.OtherId)));
        Assert.Equal("\"class.other\" has no kit in classes/kits.json, so no run can start with it.", ex.Message);
    }

    [Fact]
    public void Another_class_starts_with_its_own_kit()
    {
        var rules = Rules(OtherKit());
        var s = Begin(rules, HeroCreation.Defaults(rules, ClassFixtures.OtherId)).State;
        Assert.Equal(["item.weapon.mace", "item.weapon.handaxe", "item.weapon.dagger", "item.armour.leather", "item.potion.healing"], s.Items.Select(i => i.Record));
    }

    [Fact]
    public void Other_units_config_and_unlocks_pass_through_and_a_bad_square_or_id_is_refused()
    {
        var foe = ToughFoe(2, 0, 0);
        var unlocks = new UnlockSnapshot(["unlock.x"]);
        var config = RunConfig.M1 with { RouteFloorCount = 3 };
        var s = RunStart.Begin(R, GridMap.Parse(".."), new GridPos(1, 0), 7, Defaults, config, unlocks, [foe]).State;
        Assert.Equal(foe, s.FindUnit(F));
        Assert.Equal(unlocks, s.Unlocks);
        Assert.Equal(config, s.Config);
        Assert.Throws<ArgumentException>(() => RunStart.Begin(R, GridMap.Parse(".."), new GridPos(1, 0), 7, Defaults, others: [ToughFoe(1, 0, 0)]));

        string Refused(Action start) => Assert.Throws<ArgumentException>(start).Message;
        Assert.StartsWith(
            "Invalid units: unit 1 is on non-walkable square (1, 0).",
            Refused(() => RunStart.Begin(R, GridMap.Parse(".#"), new GridPos(1, 0), 7, Defaults)), StringComparison.Ordinal);
        Assert.StartsWith(
            "Invalid units: units 1 and 2 share square (1, 0).",
            Refused(() => RunStart.Begin(R, GridMap.Parse(".."), new GridPos(1, 0), 7, Defaults, others: [ToughFoe(2, 1, 0)])), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    public void The_starting_supply_is_the_tunings(int start)
    {
        var (s, events) = Begin(Rules(Swap(InventoryKind.File, "\"supplyStart\": 2", $"\"supplyStart\": {start}")));
        Assert.Equal(start, s.Supply);
        Assert.Equal(start == 0 ? [] : [new SupplyChanged(start, SupplySource.Start)], events[8..]);
    }
}
