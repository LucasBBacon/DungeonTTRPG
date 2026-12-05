using System.Collections.Immutable;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Xunit;

namespace Dungeon.Core.Tests;

// The class shares its name with its namespace, so name it explicitly inside this namespace.
using Conditions = Dungeon.Core.Conditions.Conditions;

/// <summary>
/// The holder-death drop (M1-15b Task 7, plan call 7; owner rulings 3 and 8; ENM 15.6; DH 20.3 step 7): a dying unit other
/// than the hero drops everything it holds to the ground in id order, between its <see cref="UnitDied"/> and the
/// removal's ends, in its square or the nearest walkable one (<see cref="Drops.Square"/>), with the current fight's id or
/// 0 out of combat. Review Focus 1.
/// </summary>
public class DeathDropTests
{
    private static readonly UnitId Hero = new(1);
    private static readonly UnitId Ally = new(2);
    private static readonly UnitId Foe = new(3);

    private const string Sword = ItemFixtures.Longsword;
    private const string Dagger = ItemFixtures.Dagger;
    private const string Shield = ItemFixtures.Shield;
    private const string Mail = ItemFixtures.ChainMail;
    private const string Potion = ItemFixtures.HealingPotion;
    private const string Key = ItemFixtures.FloorKey;
    private const string Frightened = "cond.frightened";

    private static readonly RulesContext Rules = ItemFixtures.Rules();

    // One part with no dice and a fixed raw amount: it draws nothing.
    private static readonly DamageRoll Lethal =
        new([new PartRoll(new DamagePart(DamageType.Slashing, 0, 0, 30), [], 30)], false);

    // The hero at (1, 1), the ally at (3, 1) and an enemy at (4, 2). Two fights have been fought, so the next fight's id
    // is 3.
    private static readonly GridPos HeroAt = new(1, 1);
    private static readonly GridPos AllyAt = new(3, 1);
    private static readonly GridPos FoeAt = new(4, 2);
    private const int FightId = 3;

    private static GameState Empty() =>
        GameState.Create(
            GridMap.Parse(".....", ".....", "....."),
            [
                new Unit(Hero, HeroAt, Faction.Party, [], Fixtures.Stats, Fixtures.FullHp),
                new Unit(Ally, AllyAt, Faction.Party, [], Fixtures.Stats, Fixtures.FullHp),
                new Unit(Foe, FoeAt, Faction.Enemy, [], Fixtures.EnemyStats, 12),
            ],
            7,
            hero: Hero) with { FightCount = 2 };

    // A fight (id 3) with the hero holding the turn, items seeded once it has begun.
    private static GameState InFight(params (string record, ItemLocation at, int count)[] items) =>
        ItemFixtures.Seed(Rules, ItemFixtures.Fight(Empty(), Hero, Ally, Foe), items).State;

    private static ItemDropped Drop(int item, UnitId unit, ItemLocation from, GridPos square, int fight = FightId) =>
        new(item, unit, from, new GroundSpot(square, fight), DropReason.Death);

    private static ItemLocation At(GameState s, int id) => Inventory.Find(s, id)!.Location;

    [Fact]
    public void A_killed_monster_drops_what_it_carries_in_id_order()
    {
        // Items 1 and 3 are the foe's; item 2, between them, is the hero's and stays.
        var s = InFight(
            (Sword, new CarriedBy(Foe), 1),
            (Dagger, new PackSlot(Hero, 0), 1),
            (Potion, new CarriedBy(Foe), 2));

        // A sourceTied condition the foe is the source of: its end follows the drops.
        s = Conditions.Insert(Rules, s, Frightened, Hero, new EffectSource(Foe), ConditionInsert.None).Next;
        var frightSeq = Assert.Single(s.Effects, e => e.EffectId == Frightened).Seq;
        var seq = s.NextEventSeq;

        var (result, next) = Harm.Deal(Rules, s, Foe, Lethal);

        Assert.Equal<GameEvent>(
            [
                new DamageDealt(seq, Foe, 30, 0),
                new UnitDied(Foe, FoeAt),
                Drop(1, Foe, new CarriedBy(Foe), FoeAt),
                Drop(3, Foe, new CarriedBy(Foe), FoeAt),
                new ConditionEnded(frightSeq, Frightened, Hero, ConditionEndReason.SourceGone),
            ],
            result.Events.ToArray());
        Assert.Equal(new GroundSpot(FoeAt, FightId), At(next, 1));
        Assert.Equal(new PackSlot(Hero, 0), At(next, 2));
        Assert.Equal(new GroundSpot(FoeAt, FightId), At(next, 3));
        Assert.Equal(2, Inventory.Find(next, 3)!.Count);
        Assert.Null(next.FindUnit(Foe));
        InventoryAssert.Holds(Rules, s, next);
    }

    // Owner ruling 3; Review Focus 1.
    [Fact]
    public void A_killed_ally_drops_its_sets_armour_belt_pack_and_claimed_items()
    {
        var empty = ItemFixtures.Fight(Empty(), Hero, Ally, Foe);
        var (s, seeded) = ItemFixtures.Seed(
            Rules,
            empty,
            (Sword, new WeaponSetSlot(Ally, WeaponSetId.A, Hand.Main), 1),
            (Mail, new ArmourSlot(Ally), 1),
            (Potion, new BeltSlot(Ally, 0), 2),
            (Dagger, new PackSlot(Ally, 0), 1),
            (Shield, new ClaimedBy(Ally, FightId), 1),
            (Key, PartyKeys.Instance, 1));

        var (result, next) = Harm.Deal(Rules, s, Ally, Lethal);

        Assert.Equal<GameEvent>(
            [
                new DamageDealt(s.NextEventSeq, Ally, 30, 0),
                new UnitDied(Ally, AllyAt),
                Drop(1, Ally, new WeaponSetSlot(Ally, WeaponSetId.A, Hand.Main), AllyAt),
                Drop(2, Ally, new ArmourSlot(Ally), AllyAt),
                Drop(3, Ally, new BeltSlot(Ally, 0), AllyAt),
                Drop(4, Ally, new PackSlot(Ally, 0), AllyAt),
                Drop(5, Ally, new ClaimedBy(Ally, FightId), AllyAt),
            ],
            result.Events.ToArray());
        for (var id = 1; id <= 5; id++)
        {
            Assert.Equal(new GroundSpot(AllyAt, FightId), At(next, id));
        }

        Assert.Equal(PartyKeys.Instance, At(next, 6));
        Assert.Equal(2, Inventory.Find(next, 3)!.Count);

        // A death drop is the one legal way for armour and a pack's items to leave in combat (plan call 8).
        InventoryAssert.Holds(Rules, s, next);

        // The state saves and loads.
        var loaded = Snapshot.Load(Snapshot.Save(next));
        Assert.Equal(StateDigest.Of(next), StateDigest.Of(loaded));
        Assert.True(next.Items.SequenceEqual(loaded.Items));

        // A later win folds: the foe dies and the fight ends, and folding the whole stream from the empty inventory
        // rebuilds the items.
        var (kill, killed) = Harm.Deal(Rules, next, Foe, Lethal);
        var (won, after) = CombatEnd.EndIfWon(Rules, killed);
        Assert.IsType<CombatEnded>(won[^1]);
        Assert.Null(after.Combat);
        var folded = InventoryFold.ApplyAll(empty, [.. seeded, .. result.Events, .. kill.Events, .. won]);
        Assert.True(after.Items.SequenceEqual(folded.Items));
        var reloaded = Snapshot.Load(Snapshot.Save(after));
        Assert.True(after.Items.SequenceEqual(reloaded.Items));
    }

    [Fact]
    public void The_hero_drops_nothing()
    {
        var s = InFight((Sword, new WeaponSetSlot(Hero, WeaponSetId.A, Hand.Main), 1), (Potion, new BeltSlot(Hero, 0), 1));

        var (result, next) = Harm.Deal(Rules, s, Hero, Lethal);

        Assert.IsType<RunEnded>(result.Events[^1]);
        Assert.DoesNotContain(result.Events, e => e is ItemDropped);
        Assert.True(s.Items.SequenceEqual(next.Items));
    }

    // Owner ruling 8. Out of combat a party unit's HP stops on 1 (DH 10.4), so the one that dies is a monster.
    [Fact]
    public void A_death_out_of_combat_drops_with_fight_id_0()
    {
        var s = ItemFixtures.Seed(Rules, Empty(), (Potion, new CarriedBy(Foe), 1), (Dagger, new CarriedBy(Foe), 1)).State;

        var (result, next) = Harm.Deal(Rules, s, Foe, Lethal);

        Assert.Equal<GameEvent>(
            [
                new DamageDealt(s.NextEventSeq, Foe, 30, 0),
                new UnitDied(Foe, FoeAt),
                Drop(1, Foe, new CarriedBy(Foe), FoeAt, 0),
                Drop(2, Foe, new CarriedBy(Foe), FoeAt, 0),
            ],
            result.Events.ToArray());
        Assert.Equal(new GroundSpot(FoeAt, 0), At(next, 1));
        Assert.Equal(new GroundSpot(FoeAt, 0), At(next, 2));
        var loaded = Snapshot.Load(Snapshot.Save(next));
        Assert.True(next.Items.SequenceEqual(loaded.Items));
    }

    [Fact]
    public void Party_keys_stay_when_their_finder_dies()
    {
        // The ally found the key: it is in the party's key ring, which no unit holds.
        var s = InFight((Key, PartyKeys.Instance, 1));

        var (result, next) = Harm.Deal(Rules, s, Ally, Lethal);

        Assert.DoesNotContain(result.Events, e => e is ItemDropped);
        Assert.Equal(PartyKeys.Instance, At(next, 1));
        Assert.True(s.Items.SequenceEqual(next.Items));
    }

    public static TheoryData<string, string, int, int, int, int> SquareCases => new()
    {
        // A walkable square is itself.
        { "walkable", ".....|.....|.....", 2, 1, 2, 1 },

        // Ring 1 in direction order: N is a wall, so NE wins over NW although NW has the lower index.
        { "ring 1 direction", ".....|..#..|..#..|.....|.....", 2, 2, 3, 1 },

        // Ring 1 all wall: ring 2, whose one walkable square is SE.
        { "ring 2", "#####|#####|#####|#####|####.", 2, 2, 4, 4 },

        // Ring 2, same octant: (+1,-2) and (+2,-1) are both NE; (+1,-2) wins on the lower index.
        { "ring 2 same octant", "###.#|####.|#####|#####|#####", 2, 2, 3, 0 },

        // Ring 2, direction beats index: (0,-2) is N and beats (+1,-2) (NE) and (-2,-2) (NW), although NW has the
        // lowest index.
        { "ring 2 direction", ".#..#|#####|#####|#####|#####", 2, 2, 2, 0 },
    };

    [Theory]
    [MemberData(nameof(SquareCases))]
    public void Drops_Square(string name, string rows, int x, int y, int expectedX, int expectedY)
    {
        var map = GridMap.Parse(rows.Split('|'));

        Assert.True(Drops.Square(map, new GridPos(x, y)) == new GridPos(expectedX, expectedY), name);
    }

    [Fact]
    public void Drops_Square_throws_when_no_square_is_walkable()
    {
        Assert.Throws<InvalidOperationException>(() => Drops.Square(GridMap.Parse("###", "###"), new GridPos(1, 0)));
    }

    // ITEMS 18.4.
    [Fact]
    public void A_death_drop_draws_nothing()
    {
        var bare = InFight();
        var held = InFight((Sword, new CarriedBy(Foe), 1), (Potion, new CarriedBy(Foe), 1));

        var (_, bareNext) = Harm.Deal(Rules, bare, Foe, Lethal);
        var (result, heldNext) = Harm.Deal(Rules, held, Foe, Lethal);

        Assert.Equal(2, result.Events.Count(e => e is ItemDropped));
        Assert.Equal(bareNext.Rng.Combat.Counter, heldNext.Rng.Combat.Counter);
        Assert.Equal(bareNext.Rng.Shrine.Counter, heldNext.Rng.Shrine.Counter);
        Assert.Equal(held.Rng.Combat.Counter, heldNext.Rng.Combat.Counter);
    }

    // The drop happens while Combat is still set: the in-combat rows fold, and only then does the win end the fight.
    [Fact]
    public void The_drop_folds_while_combat_is_set()
    {
        var s = InFight((Sword, new CarriedBy(Foe), 1));

        var (result, killed) = Harm.Deal(Rules, s, Foe, Lethal);
        Assert.NotNull(killed.Combat);
        Assert.Equal(new GroundSpot(FoeAt, FightId), At(killed, 1));

        var (won, after) = CombatEnd.EndIfWon(Rules, killed);

        var stream = ImmutableArray.CreateRange(result.Events.Concat(won));
        var drop = stream.IndexOf(Drop(1, Foe, new CarriedBy(Foe), FoeAt));
        Assert.True(drop >= 0);
        Assert.True(drop < stream.IndexOf(new CombatEnded(CombatEndReason.Win)));
        Assert.Null(after.Combat);
        Assert.Equal(new GroundSpot(FoeAt, FightId), At(after, 1));
        Assert.True(after.Items.SequenceEqual(InventoryFold.ApplyAll(s, stream).Items));
    }
}
