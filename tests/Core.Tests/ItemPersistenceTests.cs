using System.Collections.Immutable;
using Dungeon.Core.Combat;
using Dungeon.Core.Items;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary>
/// M1-15a Task 3 (plan call 3; save version 14): the run's items, the next item id, the coin and each unit's active
/// weapon set save, load and digest, and a load refuses a malformed inventory (the DTO reader's shape checks and
/// <see cref="GameState.CheckItems"/>, each as a <see cref="SnapshotFormatException"/>). The scene: party units P1 at
/// (0,0) and P2 at (1,0), P2 on set B, an enemy E3 at (2,0), one item at every M1-15a location kind, a gap in the ids
/// (next id 12) and 37 coin. M1-15b Task 3 (plan call 3; save version 15) adds the ground, claimed and carried kinds
/// and the fight count (<c>CombatScene</c>).
/// </summary>
public class ItemPersistenceTests
{
    private static readonly UnitId P1 = new(1);
    private static readonly UnitId P2 = new(2);
    private static readonly UnitId E3 = new(3);

    private static ItemInstance Item(
        int id, string record, ItemLocation at, int stackMax = 1, int spent = 0, bool everHeld = true,
        ItemChannel channel = ItemChannel.Kit, int floor = 0) =>
        new(id, record, at, stackMax, spent, everHeld, new ItemOrigin(channel, floor));

    private static GameState Scene()
    {
        var foe = new Unit(E3, new(2, 0), Faction.Enemy, [], Fixtures.EnemyStats, 12);
        var s = GameState.Create(GridMap.Parse("...."), [Fixtures.U(1, 0, 0), Fixtures.U(2, 1, 0) with { ActiveSet = WeaponSetId.B }, foe], 7, hero: P1);
        return s with
        {
            Items =
            [
                Item(1, ItemFixtures.Longsword, new WeaponSetSlot(P1, WeaponSetId.A, Hand.Main)),
                Item(2, ItemFixtures.Dagger, new WeaponSetSlot(P1, WeaponSetId.A, Hand.Off), channel: ItemChannel.Vendor, floor: 2),
                Item(3, ItemFixtures.ChainMail, new ArmourSlot(P1), everHeld: false, channel: ItemChannel.Boss, floor: 1),
                Item(4, ItemFixtures.HealingPotion, new BeltSlot(P1, 0), stackMax: 3, spent: 1, channel: ItemChannel.Container, floor: 1),
                Item(5, ItemFixtures.Handaxe, new PackSlot(P1, 0)),
                Item(6, ItemFixtures.HealingPotion, new PackSlot(P2, 3), stackMax: 3, channel: ItemChannel.Camp, floor: 2),
                Item(9, ItemFixtures.FloorKey, PartyKeys.Instance, channel: ItemChannel.Carried, floor: 3),
            ],
            NextItemId = 12,
            Coin = 37,
        };
    }

    private static GameState WithItem(GameState s, int id, Func<ItemInstance, ItemInstance> change)
    {
        int at = s.Items.Select(i => i.Id).ToList().IndexOf(id);
        return s with { Items = s.Items.SetItem(at, change(s.Items[at])) };
    }

    private static GameState WithUnit(GameState s, UnitId id, Func<Unit, Unit> change)
    {
        var u = s.FindUnit(id)!;
        return s with { Units = s.Units.SetItem(s.Units.IndexOf(u), change(u)) };
    }

    // --- Round trip ---

    [Fact]
    public void A_state_with_items_coin_and_active_set_B_round_trips()
    {
        var s = Scene();

        var json = Snapshot.Save(s);
        var loaded = Snapshot.Load(json);

        Assert.True(s.Items.SequenceEqual(loaded.Items));
        Assert.Equal(12, loaded.NextItemId);
        Assert.Equal(37, loaded.Coin);
        Assert.Equal(WeaponSetId.B, loaded.FindUnit(P2)!.ActiveSet);
        Assert.Equal(WeaponSetId.A, loaded.FindUnit(P1)!.ActiveSet);
        Assert.Equal(StateDigest.Of(s), StateDigest.Of(loaded));
        Assert.Equal(json, Snapshot.Save(loaded));

        // The layout: each location writes only the fields its kind uses.
        Assert.StartsWith("{" + SaveText.Version + ",", json);
        Assert.Contains(
            "\"items\":[{\"id\":1,\"record\":\"item.test.longsword\",\"location\":{\"kind\":\"weaponSet\",\"unit\":1,\"set\":\"A\",\"hand\":\"Main\"},"
            + "\"stackMax\":1,\"spent\":0,\"pools\":[],\"everHeld\":true,\"origin\":{\"channel\":\"Kit\",\"floor\":0}},", json);
        Assert.Contains("\"location\":{\"kind\":\"armour\",\"unit\":1}", json);
        Assert.Contains("\"location\":{\"kind\":\"belt\",\"unit\":1,\"index\":0}", json);
        Assert.Contains("\"location\":{\"kind\":\"pack\",\"unit\":2,\"index\":3}", json);
        Assert.Contains("\"location\":{\"kind\":\"partyKeys\"}", json);
        Assert.EndsWith(",\"nextItemId\":12,\"coin\":37,\"fightCount\":0,\"turnId\":0,\"supply\":0,\"rested\":null,\"experience\":0,\"banked\":[],\"antechamberCatchUpApplied\":false}", json);
        Assert.Contains("\"rallied\":[],\"activeSet\":\"B\",\"lastUsed\":[],\"roundMarks\":[],\"offTurnOnHit\":\"Never\",\"class\":null,\"empowerMarks\":[],\"momentum\":null,\"share\":null}", json);
    }

    [Fact]
    public void A_new_state_round_trips_with_no_items()
    {
        var s = GameState.Create(GridMap.Parse(".."), [Fixtures.U(1, 0, 0)], 7);

        var json = Snapshot.Save(s);
        var loaded = Snapshot.Load(json);

        Assert.Empty(loaded.Items);
        Assert.Contains(",\"items\":[],\"nextItemId\":1,\"coin\":0,\"fightCount\":0,\"turnId\":0,\"supply\":0,\"rested\":null,\"experience\":0,\"banked\":[],\"antechamberCatchUpApplied\":false}", json);
        Assert.Equal(json, Snapshot.Save(loaded));
        Assert.Equal(StateDigest.Of(s), StateDigest.Of(loaded));
    }

    // --- Digest reach ---

    [Theory]
    [InlineData("id")]
    [InlineData("record")]
    [InlineData("weaponSet unit")]
    [InlineData("weaponSet set")]
    [InlineData("weaponSet hand")]
    [InlineData("armour unit")]
    [InlineData("belt unit")]
    [InlineData("belt index")]
    [InlineData("pack unit")]
    [InlineData("pack index")]
    [InlineData("kind pack to belt")]
    [InlineData("kind keys to pack")]
    [InlineData("stackMax")]
    [InlineData("spent")]
    [InlineData("pools")]
    [InlineData("everHeld")]
    [InlineData("origin channel")]
    [InlineData("origin floor")]
    [InlineData("nextItemId")]
    [InlineData("coin")]
    [InlineData("supply")]
    [InlineData("activeSet")]
    public void Each_item_field_reaches_the_digest(string field)
    {
        var s = field == "weaponSet hand"
            ? WithItem(Scene(), 2, i => i with { Location = new WeaponSetSlot(P1, WeaponSetId.B, Hand.Off) })
            : Scene();
        var changed = field switch
        {
            "id" => WithItem(s, 9, i => i with { Id = 10 }),
            "record" => WithItem(s, 5, i => i with { Record = ItemFixtures.Dagger }),
            "weaponSet unit" => WithItem(s, 1, i => i with { Location = new WeaponSetSlot(P2, WeaponSetId.A, Hand.Main) }),
            "weaponSet set" => WithItem(s, 1, i => i with { Location = new WeaponSetSlot(P1, WeaponSetId.B, Hand.Main) }),
            // Only the hand differs: the dagger moves from set B's off hand (the baseline) to its main hand.
            "weaponSet hand" => WithItem(s, 2, i => i with { Location = new WeaponSetSlot(P1, WeaponSetId.B, Hand.Main) }),
            "armour unit" => WithItem(s, 3, i => i with { Location = new ArmourSlot(P2) }),
            "belt unit" => WithItem(s, 4, i => i with { Location = new BeltSlot(P2, 0) }),
            "belt index" => WithItem(s, 4, i => i with { Location = new BeltSlot(P1, 1) }),
            "pack unit" => WithItem(s, 5, i => i with { Location = new PackSlot(P2, 0) }),
            "pack index" => WithItem(s, 5, i => i with { Location = new PackSlot(P1, 1) }),
            "kind pack to belt" => WithItem(s, 6, i => i with { Location = new BeltSlot(P2, 3) }),
            "kind keys to pack" => WithItem(s, 9, i => i with { Location = new PackSlot(P2, 0) }),
            "stackMax" => WithItem(s, 6, i => i with { StackMax = 2 }),
            "spent" => WithItem(s, 6, i => i with { Spent = 2 }),
            "pools" => WithItem(s, 1, i => i with { Pools = [new PoolSpend("prop.forestroke", 1)] }),
            "everHeld" => WithItem(s, 1, i => i with { EverHeld = false }),
            "origin channel" => WithItem(s, 1, i => i with { Origin = i.Origin with { Channel = ItemChannel.Boon } }),
            "origin floor" => WithItem(s, 1, i => i with { Origin = i.Origin with { Floor = 4 } }),
            "nextItemId" => s with { NextItemId = 13 },
            "coin" => s with { Coin = 38 },
            "supply" => s with { Supply = 1 },
            "activeSet" => WithUnit(s, P1, u => u with { ActiveSet = WeaponSetId.B }),
            _ => throw new ArgumentException(field, nameof(field)),
        };

        Assert.NotEqual(StateDigest.Of(s), StateDigest.Of(changed));

        // The variant is a legal state, so the save carries the field too.
        var loaded = Snapshot.Load(Snapshot.Save(changed));
        Assert.Equal(StateDigest.Of(changed), StateDigest.Of(loaded));
        Assert.True(changed.Items.SequenceEqual(loaded.Items));
    }

    // --- Malformed inventories ---

    // The text of the save from `from` up to and including the matching close of the value that follows it.
    private static string Value(string json, string from)
    {
        int start = json.IndexOf(from, StringComparison.Ordinal);
        Assert.True(start >= 0, from);
        int depth = 0;
        for (int i = start + from.Length; i < json.Length; i++)
        {
            char c = json[i];
            if (c is '[' or '{')
            {
                depth++;
            }
            else if (c is ']' or '}')
            {
                depth--;
                if (depth == 0)
                {
                    return json[start..(i + 1)];
                }
            }
        }

        throw new InvalidOperationException(from);
    }

    private static string ReplaceFirst(string json, string find, string replace)
    {
        int at = json.IndexOf(find, StringComparison.Ordinal);
        Assert.True(at >= 0, find);
        return string.Concat(json.AsSpan(0, at), replace, json.AsSpan(at + find.Length));
    }

    [Theory]
    [InlineData("items missing")]
    [InlineData("nextItemId missing")]
    [InlineData("coin missing")]
    [InlineData("activeSet missing")]
    [InlineData("activeSet unknown")]
    [InlineData("item field missing")]
    [InlineData("item null")]
    [InlineData("location kind unknown")]
    [InlineData("location kind missing")]
    [InlineData("belt with set")]
    [InlineData("pack without index")]
    [InlineData("weaponSet without hand")]
    [InlineData("weaponSet hand unknown")]
    [InlineData("armour with index")]
    [InlineData("partyKeys with unit")]
    [InlineData("origin channel unknown")]
    [InlineData("shared slot")]
    [InlineData("spent equals stackMax")]
    [InlineData("id not below nextItemId")]
    [InlineData("held by an enemy")]
    [InlineData("held by an unknown unit")]
    [InlineData("negative coin")]
    [InlineData("supply missing")]
    [InlineData("negative supply")]
    [InlineData("pools missing")]
    [InlineData("pools null entry")]
    [InlineData("pool id null")]
    [InlineData("pool id not a content id")]
    [InlineData("pool spent 0")]
    [InlineData("pools unsorted")]
    [InlineData("pools repeated")]
    public void Load_refuses_a_malformed_inventory(string name)
    {
        var s = Scene();
        var json = Snapshot.Save(s);
        string bad = name switch
        {
            "items missing" => json.Replace("," + Value(json, "\"items\":"), string.Empty),
            "nextItemId missing" => json.Replace(",\"nextItemId\":12", string.Empty),
            "coin missing" => json.Replace(",\"coin\":37", string.Empty),
            "activeSet missing" => ReplaceFirst(json, ",\"activeSet\":\"A\"", string.Empty),
            "activeSet unknown" => ReplaceFirst(json, "\"activeSet\":\"A\"", "\"activeSet\":\"C\""),
            "item field missing" => ReplaceFirst(json, ",\"everHeld\":true", string.Empty),
            "item null" => json.Replace("\"items\":[{", "\"items\":[null,{"),
            "location kind unknown" => json.Replace("\"kind\":\"belt\"", "\"kind\":\"floor\""),
            "location kind missing" => json.Replace("{\"kind\":\"belt\",", "{"),
            "belt with set" => json.Replace("{\"kind\":\"belt\",\"unit\":1,\"index\":0}", "{\"kind\":\"belt\",\"unit\":1,\"set\":\"A\",\"index\":0}"),
            "pack without index" => json.Replace("{\"kind\":\"pack\",\"unit\":1,\"index\":0}", "{\"kind\":\"pack\",\"unit\":1}"),
            "weaponSet without hand" => json.Replace(",\"set\":\"A\",\"hand\":\"Main\"}", ",\"set\":\"A\"}"),
            "weaponSet hand unknown" => json.Replace("\"hand\":\"Main\"", "\"hand\":\"Both\""),
            "armour with index" => json.Replace("{\"kind\":\"armour\",\"unit\":1}", "{\"kind\":\"armour\",\"unit\":1,\"index\":0}"),
            "partyKeys with unit" => json.Replace("{\"kind\":\"partyKeys\"}", "{\"kind\":\"partyKeys\",\"unit\":1}"),
            "origin channel unknown" => json.Replace("\"channel\":\"Boss\"", "\"channel\":\"Stolen\""),
            "shared slot" => Snapshot.Save(WithItem(s, 6, i => i with { Location = new PackSlot(P1, 0) })),
            "spent equals stackMax" => Snapshot.Save(WithItem(s, 4, i => i with { Spent = 3 })),
            "id not below nextItemId" => Snapshot.Save(s with { NextItemId = 9 }),
            "held by an enemy" => Snapshot.Save(WithItem(s, 5, i => i with { Location = new PackSlot(E3, 0) })),
            "held by an unknown unit" => Snapshot.Save(WithItem(s, 5, i => i with { Location = new PackSlot(new UnitId(99), 0) })),
            "negative coin" => Snapshot.Save(s with { Coin = -1 }),
            "supply missing" => json.Replace(",\"supply\":0", string.Empty),
            "negative supply" => Snapshot.Save(s with { Supply = -1 }),
            "pools missing" => ReplaceFirst(json, ",\"pools\":[]", string.Empty),
            "pools null entry" => ReplaceFirst(json, "\"pools\":[]", "\"pools\":[null]"),
            "pool id null" => ReplaceFirst(json, "\"pools\":[]", "\"pools\":[{\"pool\":null,\"spent\":1}]"),
            "pool id not a content id" => Snapshot.Save(WithItem(s, 1, i => i with { Pools = [new PoolSpend("Prop Forestroke", 1)] })),
            "pool spent 0" => Snapshot.Save(WithItem(s, 1, i => i with { Pools = [new PoolSpend("prop.forestroke", 0)] })),
            "pools unsorted" => Snapshot.Save(WithItem(s, 1, i => i with
            {
                Pools = [new PoolSpend("prop.thunderous", 1), new PoolSpend("prop.forestroke", 1)],
            })),
            "pools repeated" => Snapshot.Save(WithItem(s, 1, i => i with
            {
                Pools = [new PoolSpend("prop.forestroke", 1), new PoolSpend("prop.forestroke", 1)],
            })),
            _ => throw new ArgumentException(name, nameof(name)),
        };

        Assert.NotEqual(json, bad);
        Assert.Throws<SnapshotFormatException>(() => Snapshot.Load(bad));
    }

    /// <summary>The cap is tuning, which a save does not hold: a supply above it loads as it is (M1-18b).</summary>
    [Fact]
    public void A_save_above_the_cap_loads()
    {
        var s = Scene() with { Supply = 9 };
        Assert.True(s.Supply > InventoryTuning.Default.SupplyCap);

        var json = Snapshot.Save(s);
        var loaded = Snapshot.Load(json);

        Assert.Equal(9, loaded.Supply);
        Assert.Equal(StateDigest.Of(s), StateDigest.Of(loaded));
        Assert.Equal(json, Snapshot.Save(loaded));
    }

    // --- The rest mark (M1-18c; save version 24) ---

    // The combat scene, two fights in, on tick 5, where a rest has just completed.
    private static GameState RestedScene() => CombatScene() with { Tick = 5, Rested = new RestMark(5, 2) };

    [Theory]
    [InlineData("none")]
    [InlineData("tick")]
    [InlineData("fight count")]
    [InlineData("zeros")]
    public void Each_field_of_the_rest_mark_reaches_the_digest_and_the_save(string field)
    {
        var s = RestedScene();
        var changed = s with
        {
            Rested = field switch
            {
                "none" => null,
                "tick" => new RestMark(4, 2),
                "fight count" => new RestMark(5, 1),
                "zeros" => new RestMark(0, 0),
                _ => throw new ArgumentException(field, nameof(field)),
            },
        };

        Assert.NotEqual(StateDigest.Of(s), StateDigest.Of(changed));
        Assert.NotEqual(StateDigest.Of(s with { Rested = null }), StateDigest.Of(s with { Rested = new RestMark(0, 0) }));

        Assert.EndsWith(",\"supply\":0,\"rested\":{\"tick\":5,\"fightCount\":2},\"experience\":0,\"banked\":[],\"antechamberCatchUpApplied\":false}", Snapshot.Save(s));
        foreach (var state in new[] { s, changed })
        {
            var json = Snapshot.Save(state);
            var loaded = Snapshot.Load(json);
            Assert.Equal(state.Rested, loaded.Rested);
            Assert.Equal(StateDigest.Of(state), StateDigest.Of(loaded));
            Assert.Equal(json, Snapshot.Save(loaded));
        }
    }

    [Theory]
    [InlineData("rested missing")]
    [InlineData("tick missing")]
    [InlineData("fightCount missing")]
    [InlineData("negative tick")]
    [InlineData("tick after the state's")]
    [InlineData("negative fightCount")]
    [InlineData("fightCount above the state's")]
    public void Load_refuses_a_malformed_rest_mark(string name)
    {
        const string Mark = ",\"rested\":{\"tick\":5,\"fightCount\":2}";
        var json = Snapshot.Save(RestedScene());
        Snapshot.Load(json); // the control: only the mark is wrong below

        string bad = ReplaceFirst(json, Mark, name switch
        {
            "rested missing" => string.Empty,
            "tick missing" => ",\"rested\":{\"fightCount\":2}",
            "fightCount missing" => ",\"rested\":{\"tick\":5}",
            "negative tick" => ",\"rested\":{\"tick\":-1,\"fightCount\":2}",
            "tick after the state's" => ",\"rested\":{\"tick\":6,\"fightCount\":2}",
            "negative fightCount" => ",\"rested\":{\"tick\":5,\"fightCount\":-1}",
            "fightCount above the state's" => ",\"rested\":{\"tick\":5,\"fightCount\":3}",
            _ => throw new ArgumentException(name, nameof(name)),
        });

        Assert.Throws<SnapshotFormatException>(() => Snapshot.Load(bad));
    }

    [Fact]
    public void A_v13_save_is_refused()
    {
        var json = Snapshot.Save(Scene());
        Assert.StartsWith("{" + SaveText.Version + ",", json);

        var v13 = json.Replace("{" + SaveText.Version + ",", "{\"version\":13,");

        Assert.Equal(13, Assert.Throws<SnapshotVersionException>(() => Snapshot.Load(v13)).Found);
    }

    // --- M1-15b Task 3 (plan call 3; save version 15): ground, claimed and carried items, and the fight count ---

    // The scene on a two-row map, two fights in: an out-of-combat ground item (fight 0) and one from fight 2 on (3,1),
    // an item P2 claimed in fight 1, and one E3 carries.
    private static GameState CombatScene()
    {
        var s = Scene();
        return s with
        {
            Map = GridMap.Parse("....", "...."),
            Items =
            [
                .. s.Items,
                Item(10, ItemFixtures.Handaxe, new GroundSpot(new GridPos(3, 1), 0)),
                Item(11, ItemFixtures.HealingPotion, new GroundSpot(new GridPos(3, 1), 2), stackMax: 3, spent: 2),
                Item(12, ItemFixtures.Longsword, new ClaimedBy(P2, 1), channel: ItemChannel.Carried, floor: 1),
                Item(13, ItemFixtures.Dagger, new CarriedBy(E3), everHeld: false, channel: ItemChannel.Carried, floor: 1),
            ],
            NextItemId = 14,
            FightCount = 2,
        };
    }

    [Fact]
    public void Ground_claimed_and_carried_items_round_trip()
    {
        var s = CombatScene();

        var json = Snapshot.Save(s);
        var loaded = Snapshot.Load(json);

        Assert.True(s.Items.SequenceEqual(loaded.Items));
        Assert.Equal(2, loaded.FightCount);
        Assert.Equal(StateDigest.Of(s), StateDigest.Of(loaded));
        Assert.Equal(json, Snapshot.Save(loaded));

        // Each new kind writes only the fields it uses; an out-of-combat ground item writes fight id 0.
        Assert.StartsWith("{" + SaveText.Version + ",", json);
        Assert.Contains("{\"id\":10,\"record\":\"item.test.handaxe\",\"location\":{\"kind\":\"ground\",\"x\":3,\"y\":1,\"fightId\":0},", json);
        Assert.Contains("\"location\":{\"kind\":\"ground\",\"x\":3,\"y\":1,\"fightId\":2}", json);
        Assert.Contains("\"location\":{\"kind\":\"claimed\",\"unit\":2,\"fightId\":1}", json);
        Assert.Contains("\"location\":{\"kind\":\"carried\",\"unit\":3}", json);
        Assert.EndsWith(",\"nextItemId\":14,\"coin\":37,\"fightCount\":2,\"turnId\":0,\"supply\":0,\"rested\":null,\"experience\":0,\"banked\":[],\"antechamberCatchUpApplied\":false}", json);
    }

    [Fact]
    public void FightCount_round_trips_and_reaches_the_digest()
    {
        var s = CombatScene();
        var changed = s with { FightCount = 3 };

        Assert.NotEqual(StateDigest.Of(s), StateDigest.Of(changed));

        var loaded = Snapshot.Load(Snapshot.Save(changed));
        Assert.Equal(3, loaded.FightCount);
        Assert.Equal(StateDigest.Of(changed), StateDigest.Of(loaded));
    }

    [Theory]
    [InlineData("ground x")]
    [InlineData("ground y")]
    [InlineData("ground fightId")]
    [InlineData("claimed fightId")]
    [InlineData("carried unit")]
    [InlineData("kind ground to claimed")]
    public void Location_fields_reach_the_digest(string field)
    {
        // A fourth unit, an enemy E4, gives the carried item another holder.
        var s = CombatScene() is var scene && field == "carried unit"
            ? scene with { Units = scene.Units.Add(new Unit(new UnitId(4), new(3, 0), Faction.Enemy, [], Fixtures.EnemyStats, 12)) }
            : scene;
        var changed = field switch
        {
            "ground x" => WithItem(s, 10, i => i with { Location = new GroundSpot(new GridPos(2, 1), 0) }),
            "ground y" => WithItem(s, 10, i => i with { Location = new GroundSpot(new GridPos(3, 0), 0) }),
            "ground fightId" => WithItem(s, 10, i => i with { Location = new GroundSpot(new GridPos(3, 1), 1) }),
            "claimed fightId" => WithItem(s, 12, i => i with { Location = new ClaimedBy(P2, 2) }),
            "carried unit" => WithItem(s, 13, i => i with { Location = new CarriedBy(new UnitId(4)) }),
            "kind ground to claimed" => WithItem(s, 11, i => i with { Location = new ClaimedBy(P1, 2) }),
            _ => throw new ArgumentException(field, nameof(field)),
        };

        Assert.NotEqual(StateDigest.Of(s), StateDigest.Of(changed));

        // The variant is a legal state, so the save carries the field too.
        var loaded = Snapshot.Load(Snapshot.Save(changed));
        Assert.Equal(StateDigest.Of(changed), StateDigest.Of(loaded));
        Assert.True(changed.Items.SequenceEqual(loaded.Items));
    }

    [Theory]
    [InlineData("ground without x")]
    [InlineData("ground with unit")]
    [InlineData("claimed without fightId")]
    [InlineData("carried with fightId")]
    [InlineData("pack with x")]
    [InlineData("belt with fightId")]
    [InlineData("unknown kind")]
    public void LocationDto_refusals(string name)
    {
        var json = Snapshot.Save(CombatScene());
        const string Ground = "{\"kind\":\"ground\",\"x\":3,\"y\":1,\"fightId\":0}";
        const string Claimed = "{\"kind\":\"claimed\",\"unit\":2,\"fightId\":1}";
        const string Carried = "{\"kind\":\"carried\",\"unit\":3}";
        const string Pack = "{\"kind\":\"pack\",\"unit\":1,\"index\":0}";
        const string Belt = "{\"kind\":\"belt\",\"unit\":1,\"index\":0}";
        string bad = name switch
        {
            "ground without x" => ReplaceFirst(json, Ground, "{\"kind\":\"ground\",\"y\":1,\"fightId\":0}"),
            "ground with unit" => ReplaceFirst(json, Ground, "{\"kind\":\"ground\",\"unit\":1,\"x\":3,\"y\":1,\"fightId\":0}"),
            "claimed without fightId" => ReplaceFirst(json, Claimed, "{\"kind\":\"claimed\",\"unit\":2}"),
            "carried with fightId" => ReplaceFirst(json, Carried, "{\"kind\":\"carried\",\"unit\":3,\"fightId\":1}"),
            "pack with x" => ReplaceFirst(json, Pack, "{\"kind\":\"pack\",\"unit\":1,\"index\":0,\"x\":0}"),
            "belt with fightId" => ReplaceFirst(json, Belt, "{\"kind\":\"belt\",\"unit\":1,\"index\":0,\"fightId\":0}"),
            "unknown kind" => ReplaceFirst(json, Carried, "{\"kind\":\"stash\",\"unit\":3}"),
            _ => throw new ArgumentException(name, nameof(name)),
        };

        Assert.NotEqual(json, bad);
        Assert.Throws<SnapshotFormatException>(() => Snapshot.Load(bad));
    }

    [Fact]
    public void A_save_without_fightCount_is_a_format_error()
    {
        var json = Snapshot.Save(CombatScene());

        var bad = json.Replace(",\"fightCount\":2", string.Empty);

        Assert.NotEqual(json, bad);
        Assert.Throws<SnapshotFormatException>(() => Snapshot.Load(bad));
    }

    [Fact]
    public void A_version_14_save_is_refused()
    {
        var json = Snapshot.Save(Scene());
        Assert.StartsWith("{" + SaveText.Version + ",", json);

        var v14 = json.Replace("{" + SaveText.Version + ",", "{\"version\":14,");

        Assert.Equal(14, Assert.Throws<SnapshotVersionException>(() => Snapshot.Load(v14)).Found);
    }
}
