using System.Collections.Immutable;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.RestFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// The short rest, <see cref="Rests"/> (M1-18b; AB 15; DH 11.3): why one is refused, in order, and which units the
/// awareness stand-in counts; what a completed one gives, to whom, and that the preview equals it.
/// </summary>
public class RestsTests
{
    // The fixture's scene, where a wall hides the foe, with 1 supply: a rest may start.
    private static GameState Ready() => Scene() with { Supply = 1 };

    // A corridor with 1 supply: a unit at x 0 behind a wall, a unit at x 2, and the foe at x 3, which sees only x 2.
    private static GameState Corridor(int heroX, int allyX) =>
        GameState.Create(
            GridMap.Parse(".#.."),
            [
                Fixtures.U(1, heroX, 0),
                Fixtures.U(2, allyX, 0),
                new Unit(Foe, new GridPos(3, 0), Faction.Enemy, [], Fixtures.EnemyStats, 9),
            ],
            7,
            hero: Hero) with { Supply = 1 };

    private static GameState Edit(GameState s, UnitId id, Func<Unit, Unit> edit)
    {
        var unit = s.FindUnit(id)!;
        return s with { Units = s.Units.Replace(unit, edit(unit)) };
    }

    private static GameState FoeInView(GameState s) => Edit(s, Foe, u => u with { Pos = new GridPos(3, 0) });

    [Theory]
    [InlineData(0, 2)] // the foe sees the ally
    [InlineData(2, 0)] // the foe sees the hero
    public void An_enemy_that_sees_only_one_member_blocks(int heroX, int allyX)
    {
        var s = Corridor(heroX, allyX);
        var foe = s.FindUnit(Foe)!.Pos;
        Assert.Equal(heroX == 2, Sight.CanSee(s.Map, foe, s.FindUnit(Hero)!.Pos));
        Assert.Equal(allyX == 2, Sight.CanSee(s.Map, foe, s.FindUnit(Ally)!.Pos));

        Assert.Equal(CommandError.HostileAware, Rests.Check(s));
    }

    [Fact]
    public void A_walled_off_or_dead_enemy_does_not_block()
    {
        Assert.Equal(CommandError.None, Rests.Check(Ready()));

        var seen = FoeInView(Ready());
        Assert.Equal(CommandError.HostileAware, Rests.Check(seen));
        Assert.Equal(CommandError.None, Rests.Check(Edit(seen, Foe, u => u with { Hp = 0 })));
    }

    [Theory]
    [InlineData(0, 2, 2)] // the ally is dead, in view
    [InlineData(2, 0, 1)] // the hero is dead, in view
    public void A_dead_member_in_view_does_not_block(int heroX, int allyX, int dead)
    {
        var s = Corridor(heroX, allyX);
        Assert.Equal(CommandError.HostileAware, Rests.Check(s));

        Assert.Equal(CommandError.None, Rests.Check(Edit(s, new UnitId(dead), u => u with { Hp = 0 })));
    }

    [Fact]
    public void A_hidden_member_in_view_still_blocks()
    {
        // The stand-in ignores Hidden until M1-35.
        var s = Hold(Corridor(0, 2), Ally, "cond.hidden");
        Assert.True(Dungeon.Core.Conditions.Conditions.HoldsHidden(s, Ally));

        Assert.Equal(CommandError.HostileAware, Rests.Check(s));
    }

    [Fact]
    public void Check_order()
    {
        // Every rule is broken, then fixed one at a time.
        var s = ItemFixtures.Fight(FoeInView(Scene()), Hero, Ally, Foe) with
        {
            Ended = new RunEnd(RunEndCause.Victory, null),
            Pending = new PendingDecision(new DecisionId(1), Hero, DecisionKind.ShrineBoon, [0, 1, 2], new GridPos(0, 0)),
        };
        Assert.Equal(CommandError.RunEnded, Rests.Check(s));

        s = s with { Ended = null };
        Assert.Equal(CommandError.DecisionPending, Rests.Check(s));

        s = s with { Pending = null };
        Assert.Equal(CommandError.InCombat, Rests.Check(s));

        s = s with { Combat = null };
        Assert.Equal(CommandError.HostileAware, Rests.Check(s));

        s = Edit(s, Foe, u => u with { Pos = new GridPos(1, 3) });
        Assert.Equal(CommandError.NoSupply, Rests.Check(s));

        s = s with { Supply = 1 };
        Assert.Equal(CommandError.None, Rests.Check(s));
    }

    [Fact]
    public void A_party_at_full_health_may_rest()
    {
        var s = Edit(Edit(Ready(), Hero, u => u with { Hp = Fixtures.FullHp }), Ally, u => u with { Hp = Fixtures.FullHp });
        Assert.All([Hero, Ally], id => Assert.Equal(HitPoints.Max(Rules, s, id), s.FindUnit(id)!.Hp));

        Assert.Equal(CommandError.None, Rests.Check(s));
    }

    // --- What a completed rest gives ---

    // `id` at `hp` on `level`, with `wisdom` and `constitution`, trained in Medicine or in nothing.
    private static GameState Set(
        GameState s, UnitId id, int hp, bool medicine, int wisdom, int level = 1, int constitution = 0) =>
        Edit(s, id, u => u with
        {
            Hp = hp,
            Stats = u.Stats with
            {
                Level = level,
                Abilities = new Abilities(0, 0, constitution, 0, wisdom, 0),
                TrainedSkills = medicine ? [Skill.Medicine] : [],
            },
        });

    // Every unit has spent its rest pool and its fight pool.
    private static GameState AllSpent(GameState s)
    {
        foreach (var unit in new[] { Hero, Ally, Foe })
        {
            foreach (var pool in new[] { RestPool, FightPool })
            {
                var (ok, next) = Pools.Spend(Rules, s, unit, pool, 1);
                Assert.True(ok);
                s = next;
            }
        }

        return s;
    }

    private static HealApplied[] HealsOf(ImmutableArray<GameEvent> events) => [.. events.OfType<HealApplied>()];

    [Fact]
    public void Completion_events_in_order()
    {
        var (events, next) = Rests.Complete(Rules, Scene() with { Supply = 2 });

        Assert.Equal<GameEvent>(
            [
                new SupplyChanged(-1, SupplySource.Rest),
                new HealApplied(Hero, HealSource.Rest, 10, 10, 0, 15),
                new HealApplied(Ally, HealSource.Rest, 10, 10, 0, 14),
                new RestCompleted(new RestMark(0, 0)),
            ],
            events);
        Assert.Equal(1, next.Supply);
        Assert.Equal(15, next.FindUnit(Hero)!.Hp);
        Assert.Equal(14, next.FindUnit(Ally)!.Hp);
    }

    [Theory]
    [InlineData(1, 11, 7)]
    [InlineData(3, 15, 11)]
    [InlineData(5, 20, 15)]
    [InlineData(7, 24, 19)]
    [InlineData(10, 31, 25)]
    public void A_rest_heals_the_DH_8_column(int level, int withMedicine, int without)
    {
        foreach (var (medic, amount) in new[] { (Hero, withMedicine), (Ally, withMedicine), (Foe, without) })
        {
            // With the foe as the "medic", no party unit is trained.
            var s = Ready();
            foreach (var id in new[] { Hero, Ally })
            {
                s = Set(s, id, 1, id == medic, wisdom: 2, level, constitution: 1);
            }

            var (events, next) = Rests.Complete(Rules, s);

            Assert.Equal(
                [
                    new HealApplied(Hero, HealSource.Rest, amount, amount, 0, 1 + amount),
                    new HealApplied(Ally, HealSource.Rest, amount, amount, 0, 1 + amount),
                ],
                HealsOf(events));
            Assert.All([Hero, Ally], id => Assert.Equal(1 + amount, next.FindUnit(id)!.Hp));
        }
    }

    [Theory]
    [InlineData(1, 3)]
    [InlineData(3, 1)]
    public void The_best_Medic_counts_once(int heroWisdom, int allyWisdom)
    {
        // Bonuses 3 and 5, whichever unit holds the better: Recovery 6 + 5.
        var s = Set(Set(Ready(), Hero, 1, true, heroWisdom), Ally, 1, true, allyWisdom);

        Assert.Equal([11L, 11L], HealsOf(Rests.Complete(Rules, s).Events).Select(h => h.Amount));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void An_untrained_member_adds_nothing(bool heroTrained)
    {
        // The trained member's bonus is 1 + 2; the other has Wisdom +4, and an effect gives it a bonus all the same.
        var s = Set(Set(Ready(), Hero, 1, heroTrained, heroTrained ? 1 : 4), Ally, 1, !heroTrained, heroTrained ? 4 : 1);
        var untrained = heroTrained ? Ally : Hero;
        Assert.Equal([9L, 9L], HealsOf(Rests.Complete(Rules, s).Events).Select(h => h.Amount));

        s = Give(s, untrained, Healer);
        Assert.Equal(5, Dungeon.Core.Effects.Effects.Number(Rules, s, untrained, "medicineRestBonus"));
        Assert.Equal([9L, 9L], HealsOf(Rests.Complete(Rules, s).Events).Select(h => h.Amount));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void A_negative_bonus_counts_as_zero(int medic)
    {
        var s = Set(Set(Ready(), Hero, 1, medic == 1, wisdom: -3), Ally, 1, medic == 2, wisdom: -3);
        Assert.Equal(-1, Dungeon.Core.Effects.Effects.Number(Rules, s, new UnitId(medic), "medicineRestBonus"));

        Assert.Equal([6L, 6L], HealsOf(Rests.Complete(Rules, s).Events).Select(h => h.Amount));
    }

    [Theory]
    [InlineData(1)] // the hero, healed by the ally's Medicine
    [InlineData(2)] // the ally, the Medic itself
    public void A_potion_and_a_rest_differ_by_exactly_the_bonus(int unit)
    {
        var id = new UnitId(unit);
        var s = ItemFixtures.Seed(Rules, Ready(), (ItemFixtures.HealingPotion, new BeltSlot(id, 0), 1)).State;
        long bonus = Dungeon.Core.Effects.Effects.Number(Rules, s, Ally, "medicineRestBonus");
        Assert.Equal(4, bonus);

        var potion = Assert.Single(HealsOf(Drinking.Resolve(Rules, s, id, 1).Events));
        var rest = Assert.Single(HealsOf(Rests.Complete(Rules, s).Events), h => h.Unit == id);

        Assert.Equal(6, potion.Amount);
        Assert.Equal(potion.Amount + bonus, rest.Amount);
    }

    [Fact]
    public void Both_members_heal_and_refill()
    {
        var s = AllSpent(Ready());

        var (events, next) = Rests.Complete(Rules, s);

        Assert.Equal([Hero, Ally], HealsOf(events).Select(h => h.Unit));
        Assert.Equal(15, next.FindUnit(Hero)!.Hp);
        Assert.Equal(14, next.FindUnit(Ally)!.Hp);
        Assert.Equal(9, next.FindUnit(Foe)!.Hp);
        Assert.Equal(1, Pools.Current(Rules, next, Hero, RestPool));
        Assert.Equal(1, Pools.Current(Rules, next, Ally, RestPool));
        Assert.Equal(0, Pools.Current(Rules, next, Foe, RestPool));
        Assert.All([Hero, Ally, Foe], id => Assert.Equal(1, Pools.Spent(next, id, FightPool)));
    }

    [Fact]
    public void Only_living_party_units_count()
    {
        // The dead ally and the foe are both better Medics than the hero, who is none.
        var s = AllSpent(Set(Set(Ready(), Ally, 0, true, wisdom: 4), Foe, 9, true, wisdom: 4));

        var (events, next) = Rests.Complete(Rules, s);

        Assert.Equal([new HealApplied(Hero, HealSource.Rest, 6, 6, 0, 11)], HealsOf(events));
        Assert.Equal(0, next.FindUnit(Ally)!.Hp);
        Assert.Equal(9, next.FindUnit(Foe)!.Hp);
        Assert.Equal(0, Pools.Spent(next, Hero, RestPool));
        Assert.Equal(1, Pools.Spent(next, Ally, RestPool));
        Assert.Equal<RestHeal>([new RestHeal(Hero, 6, 6, 0, 11)], Rests.Preview(Rules, s).Heals);
    }

    [Fact]
    public void Every_rest_property_refills_and_no_fight_pool_does()
    {
        (string Pool, string Item)[] rows =
        [
            ("prop.adamant", "item.armour.ironwood_vest"),
            ("prop.hailguard", "item.shield.hailstruck_shield"),
            ("prop.keep_back", ChargeFixtures.KeepBackPike),
            ("prop.kiters_step", ChargeFixtures.KitersCrossbow),
            ("prop.lunging", ChargeFixtures.LungingDagger),
            ("prop.raise", "item.shield.toll_takers_shield"),
            ("prop.thunderous", ChargeFixtures.ThunderousWarhammer),
            ("prop.unbowed", "item.armour.kneeguard_mail"),
            (ChargeFixtures.MarkProperty, ChargeFixtures.MarkDagger), // the refill follows the tag, not a list of ids
            ("prop.forestroke", ChargeFixtures.ForestrokeDagger),
        ];
        var shipped = ItemFixtures.Repository().All<PropertyDefinition>()
            .Where(p => p.Pool?.Refill == RefillTag.Rest)
            .Select(p => p.Id)
            .Order(StringComparer.Ordinal);
        Assert.Equal(rows.Take(8).Select(r => r.Pool), shipped);

        var rules = ChargeFixtures.Rules();
        var s = Ready();
        for (int i = 0; i < rows.Length; i++)
        {
            var holder = i % 2 == 0 ? Hero : Ally;
            s = ItemFixtures.Seed(rules, s, (rows[i].Item, new PackSlot(holder, i / 2), 1)).State;
            Assert.NotNull(ItemPools.Declared(rules, s.Items[i], rows[i].Pool));
            s = ChargeFixtures.Spend(s, holder, s.Items[i].Id, rows[i].Pool);
        }

        // A spent item on the ground refills too. An enemy-held one is not pinned: M1-23 excludes those.
        s = ItemFixtures.Seed(rules, s, (ChargeFixtures.ThunderousWarhammer, new GroundSpot(new GridPos(0, 0), 0), 1)).State;
        s = s with { Items = s.Items.SetItem(10, s.Items[10] with { Pools = [new PoolSpend("prop.thunderous", 1)] }) };
        string[] pools = [.. rows.Select(r => r.Pool), "prop.thunderous"];

        Assert.Equal(Enumerable.Repeat(1, 11), s.Items.Select((item, i) => ItemPools.Spent(item, pools[i])));

        var next = Rests.Complete(rules, s).Next;

        Assert.Equal([.. Enumerable.Repeat(0, 9), 1, 0], next.Items.Select((item, i) => ItemPools.Spent(item, pools[i])));
    }

    [Fact]
    public void A_heal_cure_ends_at_a_rest()
    {
        var s = Hold(Ready(), Ally, Sore);
        long seq = Assert.Single(s.Effects).Seq;

        var (events, next) = Rests.Complete(Rules, s);

        Assert.Equal<GameEvent>(
            [
                new SupplyChanged(-1, SupplySource.Rest),
                new HealApplied(Hero, HealSource.Rest, 10, 10, 0, 15),
                new HealApplied(Ally, HealSource.Rest, 10, 10, 0, 14),
                new ConditionEnded(seq, Sore, Ally, ConditionEndReason.Cured),
                new RestCompleted(new RestMark(0, 0)),
            ],
            events);
        Assert.Empty(next.Effects);
    }

    [Fact]
    public void Completion_marks_the_tick_and_the_fight_count()
    {
        // An older mark is replaced.
        var s = Scene() with { Supply = 1, Tick = 40, FightCount = 3, Rested = new RestMark(12, 1) };

        var (events, next) = Rests.Complete(Rules, s);

        Assert.Equal(new RestMark(40, 3), next.Rested);
        Assert.Equal(new RestCompleted(new RestMark(40, 3)), events[^1]);
    }

    // --- The preview ---

    [Theory]
    [InlineData(1, 1)]
    [InlineData(1, 2)]
    [InlineData(5, 1)]
    [InlineData(5, 2)]
    [InlineData(10, 1)]
    [InlineData(10, 2)]
    public void Preview_equals_the_resolution(int level, int nearFull)
    {
        // The ally is the Medic; the unit `nearFull` lacks 1 HP, so the rest of its heal is overheal.
        var s = Set(Set(Scene() with { Supply = 3 }, Hero, 1, false, 0, level), Ally, 1, true, 2, level);
        var near = new UnitId(nearFull);
        s = Edit(s, near, u => u with { Hp = (int)HitPoints.Max(Rules, s, near) - 1 });

        var preview = Rests.Preview(Rules, s);
        var (events, next) = Rests.Complete(Rules, s);

        Assert.Equal(CommandError.None, preview.Error);
        Assert.Equal(2, preview.SupplyAfter);
        Assert.Equal(next.Supply, preview.SupplyAfter);
        Assert.Equal([Hero, Ally], preview.Heals.Select(h => h.Unit));
        Assert.Equal(
            HealsOf(events).Select(h => new RestHeal(h.Unit, h.Amount, h.Healed, h.Overheal, h.HpAfter)), preview.Heals);
        Assert.Equal(1, preview.Heals[nearFull - 1].Healed);
        Assert.True(preview.Heals[nearFull - 1].Overheal > 0);
        Assert.All(preview.Heals, h => Assert.Equal(next.FindUnit(h.Unit)!.Hp, h.HpAfter));
    }

    public static TheoryData<CommandError> Refusals =>
        [CommandError.RunEnded, CommandError.DecisionPending, CommandError.InCombat, CommandError.HostileAware, CommandError.NoSupply];

    [Theory]
    [MemberData(nameof(Refusals))]
    public void A_refused_preview_reports_the_error_and_the_supply_as_it_is(CommandError error)
    {
        var ready = Scene() with { Supply = 3 };
        var s = error switch
        {
            CommandError.RunEnded => ready with { Ended = new RunEnd(RunEndCause.Victory, null) },
            CommandError.DecisionPending => ready with
            {
                Pending = new PendingDecision(new DecisionId(1), Hero, DecisionKind.ShrineBoon, [0, 1, 2], new GridPos(0, 0)),
            },
            CommandError.InCombat => ItemFixtures.Fight(ready, Hero, Ally, Foe),
            CommandError.HostileAware => FoeInView(ready),
            _ => ready with { Supply = 0 },
        };

        var preview = Rests.Preview(Rules, s);

        Assert.Equal(error, preview.Error);
        Assert.Equal(error == CommandError.NoSupply ? 0 : 3, preview.SupplyAfter);
        Assert.Empty(preview.Heals);
    }

    // --- What a rest does not reach yet ---

    [Fact]
    public void No_M1_content_lasts_until_a_rest_or_camp()
    {
        var files = Directory.GetFiles(Path.Combine(RepoRoot.Find(), "content"), "*", SearchOption.AllDirectories);
        Assert.NotEmpty(files);

        var lasting = files
            .Where(f => File.ReadAllText(f) is var text
                && (text.Contains("untilRest", StringComparison.Ordinal) || text.Contains("untilCamp", StringComparison.Ordinal)))
            .ToArray();

        Assert.True(
            lasting.Length == 0,
            "A completed rest ends no untilRest condition yet: M2-02 must end untilRest at a rest. Found in "
            + string.Join(", ", lasting));
    }

    [Fact]
    public void Rest_events_are_not_rule_events() =>
        Assert.DoesNotContain(
            RuleEvents.Core, e => e.EventType == typeof(RestCompleted) || e.EventType == typeof(RestInterrupted));
}
