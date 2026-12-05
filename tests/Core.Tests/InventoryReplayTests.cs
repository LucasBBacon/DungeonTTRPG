using System.Collections.Immutable;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Xunit;
using static Dungeon.Core.Tests.ContestKit;

namespace Dungeon.Core.Tests;

// The class shares its name with its namespace, so name it explicitly inside this namespace.
using Effects = Dungeon.Core.Effects.Effects;

/// <summary>
/// M1-15a Task 7 (plan call 7): replay rebuilds the inventory from events (owner ruling 2), no inventory command draws or
/// takes a tick, and ITEMS 19.2's invariants hold after every party-view step, scripted and randomised
/// (<see cref="InventoryAssert.Holds"/>).
/// </summary>
public class InventoryReplayTests
{
    private const string GearStrength = "gear.test.strength.plus1";

    private static readonly UnitId Hero = new(1);
    private static readonly UnitId Ally = new(2);
    private static readonly UnitId Foe = new(3);
    private static readonly RulesContext Rules = ItemFixtures.Rules(Def(GearStrength, "gear", Add("strength", 1)));

    private const string Sword = ItemFixtures.Longsword;
    private const string Dagger = ItemFixtures.Dagger;
    private const string Handaxe = ItemFixtures.Handaxe;
    private const string Greataxe = ItemFixtures.Greataxe;
    private const string Shield = ItemFixtures.Shield;
    private const string Mail = ItemFixtures.ChainMail;
    private const string Orb = ItemFixtures.Orb;
    private const string Potion = ItemFixtures.HealingPotion;
    private const string Key = ItemFixtures.FloorKey;

    // Two party units (Strength 0: pack 3, belt 2) and an enemy; a clock that is not at zero, so "unchanged" means something.
    private static GameState Empty() =>
        GameState.Create(
            GridMap.Parse("...."),
            [Fixtures.U(1, 0, 0), Fixtures.U(2, 1, 0), new Unit(Foe, new GridPos(3, 0), Faction.Enemy, [], Fixtures.EnemyStats, 12)],
            7) with { Tick = 5, NextEventSeq = 9 };

    private static PackSlot PackAt(UnitId u, int i) => new(u, i);

    private static BeltSlot BeltAt(UnitId u, int i) => new(u, i);

    private static WeaponSetSlot HandAt(UnitId u, WeaponSetId set, Hand hand) => new(u, set, hand);

    private static ItemPlace ToPack(UnitId u) => new(PlaceKind.Pack, u);

    private static ItemPlace ToBelt(UnitId u, int i) => new(PlaceKind.Belt, u, Index: i);

    private static ItemPlace ToHand(UnitId u, WeaponSetId set, Hand hand) => new(PlaceKind.WeaponSet, u, set, hand);

    private static MoveItemCommand Move(int item, ItemPlace to) => new(item, to);

    // An instance created with a stored stackMax other than the record's.
    private static ItemCreated Stack(GameState s, string record, ItemLocation at, int stackMax, int count) =>
        new(new ItemInstance(s.NextItemId, record, at, stackMax, stackMax - count, true, new ItemOrigin(ItemChannel.Container, 1)));

    // --- The scripted run ---

    /// <summary>One scripted command, its expected reason, and (when pinned) its expected events.</summary>
    private sealed record Step(MoveItemCommand Command, CommandError Error, GameEvent[]? Events = null);

    // Hero: pack Sword(1), Potion×2(2), Potion×1(11) = 3/3; belt 0 Potion×1(3); set A Dagger(4) + Handaxe(5); armour
    // Mail(8). Ally: pack Greataxe(6) = 2/3; belt 0 Potion×3(7); set B off Shield(10). The key (9) on the ring. 15 coin.
    private static (GameState State, ImmutableArray<GameEvent> Events) ScriptSeed(GameState s)
    {
        var (seeded, events) = ItemFixtures.Seed(
            Rules,
            s,
            (Sword, PackAt(Hero, 0), 1),
            (Potion, PackAt(Hero, 1), 2),
            (Potion, BeltAt(Hero, 0), 1),
            (Dagger, HandAt(Hero, WeaponSetId.A, Hand.Main), 1),
            (Handaxe, HandAt(Hero, WeaponSetId.A, Hand.Off), 1),
            (Greataxe, PackAt(Ally, 0), 1),
            (Potion, BeltAt(Ally, 0), 3),
            (Mail, new ArmourSlot(Hero), 1),
            (Key, PartyKeys.Instance, 1),
            (Shield, HandAt(Ally, WeaponSetId.B, Hand.Off), 1),
            (Potion, PackAt(Hero, 2), 1));
        GameEvent[] coin = [new CoinChanged(12, CoinSource.Found), new CoinChanged(3, CoinSource.Salvage)];
        return (InventoryFold.ApplyAll(seeded, coin), [.. events, .. coin]);
    }

    // Before the save, then after it. Merges, an exchange, partial pack moves and the refusals in between.
    private static readonly Step[] BeforeSave =
    [
        // A pack stack merges whole into the belt stack, and the emptied source is deleted.
        new(Move(2, ToBelt(Hero, 0)), CommandError.None, [new ItemMerged(2, 3, 2)]),
        // Longsword main beside a light off hand.
        new(Move(1, ToHand(Hero, WeaponSetId.A, Hand.Main)), CommandError.HandBlocked),
        new(Move(1, ToHand(Hero, WeaponSetId.B, Hand.Main)), CommandError.None),
        // Into a pack: fill the matching stack (2 of 3 doses), and the remainder takes the next index.
        new(
            Move(7, ToPack(Hero)),
            CommandError.None,
            [new ItemMerged(7, 11, 2), new ItemMoved(7, BeltAt(Ally, 0), PackAt(Hero, 3))]),
        new(Move(3, ToBelt(Hero, 1)), CommandError.None),
        // A shield (2 slots) into a pack with 1 free.
        new(Move(10, ToPack(Hero)), CommandError.PackFull),
    ];

    private static readonly Step[] AfterSave =
    [
        // The light main leaves while the light off hand stays.
        new(Move(4, ToPack(Hero)), CommandError.HandBlocked),
        new(Move(8, ToPack(Hero)), CommandError.RestOnly),
        new(Move(9, ToPack(Hero)), CommandError.InvalidTarget),
        new(Move(5, ToPack(Ally)), CommandError.None),
        // An exchange: the greataxe from Ally's full pack into Hero's set A main; the dagger goes back in its place.
        new(
            Move(6, ToHand(Hero, WeaponSetId.A, Hand.Main)),
            CommandError.None,
            [new ItemMoved(4, HandAt(Hero, WeaponSetId.A, Hand.Main), PackAt(Ally, 0)), new ItemMoved(6, PackAt(Ally, 0), HandAt(Hero, WeaponSetId.A, Hand.Main))]),
        new(Move(1, ToPack(Hero)), CommandError.None),
        // Into a full pack: 2 doses merge, and the remainder stays at its source.
        new(Move(3, ToPack(Hero)), CommandError.None, [new ItemMerged(3, 7, 2)]),
        new(Move(3, ToBelt(Hero, 2)), CommandError.BeltFull),
        new(Move(10, ToHand(Hero, WeaponSetId.A, Hand.Off)), CommandError.HandBlocked),
        new(Move(10, ToHand(Hero, WeaponSetId.B, Hand.Off)), CommandError.None),
        new(Move(1, ToBelt(Hero, 1)), CommandError.NotBeltable),
        // A partial merge from the pack into the belt stack.
        new(Move(7, ToBelt(Hero, 1)), CommandError.None, [new ItemMerged(7, 3, 2)]),
        new(Move(99, ToPack(Hero)), CommandError.UnknownItem),
        new(Move(1, ToPack(new UnitId(42))), CommandError.UnknownUnit),
        new(Move(1, ToPack(Foe)), CommandError.InvalidTarget),
    ];

    /// <summary>
    /// Runs the script from <see cref="Empty"/>: seeds it, plays <see cref="BeforeSave"/>, saves and loads, and plays
    /// <see cref="AfterSave"/>, checking each step's reason, pinned events and <see cref="InventoryAssert.Holds"/>, and
    /// calling <paramref name="onStep"/> with the state before and the result. Returns the initial state, every event
    /// (the seed's included) and the final state.
    /// </summary>
    private static (GameState Initial, ImmutableArray<GameEvent> Events, GameState Final) RunScript(Action<GameState, StepResult>? onStep = null)
    {
        var initial = Empty();
        var (s, seedEvents) = ScriptSeed(initial);
        var events = ImmutableArray.CreateBuilder<GameEvent>();
        events.AddRange(seedEvents);

        s = Play(s, BeforeSave, events, onStep);

        var loaded = Snapshot.Load(Snapshot.Save(s));
        Assert.True(s.Items.SequenceEqual(loaded.Items));
        Assert.Equal(StateDigest.Of(s), StateDigest.Of(loaded));

        s = Play(loaded, AfterSave, events, onStep);
        return (initial, events.ToImmutable(), s);
    }

    private static GameState Play(GameState s, Step[] steps, ImmutableArray<GameEvent>.Builder events, Action<GameState, StepResult>? onStep)
    {
        foreach (var step in steps)
        {
            var r = Engine.Apply(s, step.Command, Rules);
            Assert.True(step.Error == r.Error, $"{step.Command}: expected {step.Error}, got {r.Error}.");
            if (step.Events is not null)
            {
                Assert.Equal<GameEvent>(step.Events, r.Events);
            }

            InventoryAssert.Holds(Rules, s, r.State);
            onStep?.Invoke(s, r);
            events.AddRange(r.Events);
            s = r.State;
        }

        return s;
    }

    [Fact]
    public void Folding_every_event_from_an_empty_inventory_rebuilds_the_final_state()
    {
        var (initial, events, final) = RunScript();
        Assert.True(initial.Items.IsEmpty);
        Assert.Equal(1, initial.NextItemId);
        Assert.Equal(0, initial.Coin);

        var rebuilt = InventoryFold.ApplyAll(initial, events);

        Assert.True(final.Items.SequenceEqual(rebuilt.Items));
        Assert.Equal(final.NextItemId, rebuilt.NextItemId);
        Assert.Equal(final.Coin, rebuilt.Coin);

        // The script did what it says: item 2 merged away, the doses conserved, and stacks left where the script put them.
        Assert.Null(Inventory.Find(final, 2));
        Assert.Equal(12, final.NextItemId);
        Assert.Equal(15, final.Coin);
        Assert.Equal(7, final.Items.Where(i => i.Record == Potion).Sum(i => i.Count));
        Assert.Equal((BeltAt(Hero, 1), 3), (Inventory.Find(final, 3)!.Location, Inventory.Find(final, 3)!.Count));
        Assert.Equal((PackAt(Hero, 3), 1), (Inventory.Find(final, 7)!.Location, Inventory.Find(final, 7)!.Count));
        Assert.Equal(HandAt(Hero, WeaponSetId.A, Hand.Main), Inventory.Find(final, 6)!.Location);
        Assert.Equal(PackAt(Ally, 0), Inventory.Find(final, 4)!.Location);
    }

    [Fact]
    public void Every_step_of_the_script_draws_nothing_and_takes_no_tick()
    {
        int steps = 0;
        RunScript((before, r) =>
        {
            steps++;
            Assert.Equal(before.Rng.Combat.Counter, r.State.Rng.Combat.Counter);
            Assert.Equal(before.Rng.Shrine.Counter, r.State.Rng.Shrine.Counter);
            Assert.Equal(before.Tick, r.State.Tick);
            Assert.Equal(before.Phase, r.State.Phase);
            Assert.Equal(before.NextEventSeq, r.State.NextEventSeq);
        });

        Assert.Equal(BeforeSave.Length + AfterSave.Length, steps);
    }

    // --- Randomised party-view sequences ---

    // Hero (gear Strength +1: pack 4): set A Handaxe(1) + Dagger(2), set B Longsword(3); pack Shield(4), Potion×2(5),
    // Orb(6) = 4/4; belt 0 Potion×1(7); armour Mail(8). Ally (pack 3): set A Greataxe(9), set B Longsword(10) + Shield(11);
    // pack Potion×3(12), Dagger(13), Potion×1 of a stored stack of 2 (14) = 3/3; belt 1 Potion×3(15). The key (16).
    // With <paramref name="overCapacity"/> the gear effect is then removed: Hero's pack is 4/3.
    private static GameState RandomStart(bool overCapacity)
    {
        var s = Effects.Apply(Empty(), GearStrength, Hero, new EffectSource(Hero));
        s = ItemFixtures.Seed(
            Rules,
            s,
            (Handaxe, HandAt(Hero, WeaponSetId.A, Hand.Main), 1),
            (Dagger, HandAt(Hero, WeaponSetId.A, Hand.Off), 1),
            (Sword, HandAt(Hero, WeaponSetId.B, Hand.Main), 1),
            (Shield, PackAt(Hero, 0), 1),
            (Potion, PackAt(Hero, 1), 2),
            (Orb, PackAt(Hero, 2), 1),
            (Potion, BeltAt(Hero, 0), 1),
            (Mail, new ArmourSlot(Hero), 1),
            (Greataxe, HandAt(Ally, WeaponSetId.A, Hand.Main), 1),
            (Sword, HandAt(Ally, WeaponSetId.B, Hand.Main), 1),
            (Shield, HandAt(Ally, WeaponSetId.B, Hand.Off), 1),
            (Potion, PackAt(Ally, 0), 3),
            (Dagger, PackAt(Ally, 1), 1)).State;
        s = InventoryFold.Apply(s, Stack(s, Potion, PackAt(Ally, 2), 2, 1));
        s = ItemFixtures.Seed(Rules, s, (Potion, BeltAt(Ally, 1), 3), (Key, PartyKeys.Instance, 1)).State;
        Assert.Equal(4, Inventory.PackUsed(Rules, s, Hero));
        Assert.False(Inventory.PackOver(Rules, s, Hero));
        Assert.False(Inventory.PackOver(Rules, s, Ally));
        if (overCapacity)
        {
            s = Effects.Remove(s, s.Effects.Single(e => e.EffectId == GearStrength).Seq);
            Assert.True(Inventory.PackOver(Rules, s, Hero));
        }

        return s;
    }

    // The test-side generator: an integer hash of seed, step and a salt (never System.Random, never the game's streams).
    private static int Pick(int seed, int step, int salt, int range)
    {
        unchecked
        {
            uint x = ((uint)seed * 0x9E3779B1u) ^ ((uint)step * 0x85EBCA77u) ^ ((uint)salt * 0xC2B2AE3Du);
            x ^= x >> 16;
            x *= 0x7FEB352Du;
            x ^= x >> 15;
            x *= 0x846CA68Bu;
            x ^= x >> 16;
            return (int)(x % (uint)range);
        }
    }

    // A command over the current state: mostly an existing item (sometimes an unknown id), to a place of a random kind on
    // a random unit (mostly the party), with the place's own fields random and, now and then, a field the kind does not use.
    private static MoveItemCommand RandomCommand(GameState s, int seed, int step)
    {
        int pick = Pick(seed, step, 1, s.Items.Length + 1);
        int item = pick < s.Items.Length ? s.Items[pick].Id : s.NextItemId + 5;
        var owner = Pick(seed, step, 2, 8) switch
        {
            < 4 => Hero,
            < 7 => Ally,
            _ => Foe,
        };
        var kind = (PlaceKind)Pick(seed, step, 3, 4);
        var set = (WeaponSetId)Pick(seed, step, 4, 2);
        var hand = (Hand)Pick(seed, step, 5, 2);
        int index = Pick(seed, step, 6, 4);
        bool stray = Pick(seed, step, 7, 16) == 0;
        var to = kind switch
        {
            PlaceKind.WeaponSet => new ItemPlace(kind, owner, set, hand, stray ? 1 : 0),
            PlaceKind.Belt => stray ? new ItemPlace(kind, owner, set, Hand.Off, index) : new ItemPlace(kind, owner, Index: index),
            _ => stray ? new ItemPlace(kind, owner, WeaponSetId.B, Index: index) : new ItemPlace(kind, owner),
        };
        return new MoveItemCommand(item, to);
    }

    private static (string Record, int Count)[] Doses(GameState s) =>
        [.. s.Items.GroupBy(i => i.Record, StringComparer.Ordinal).Select(g => (g.Key, g.Sum(i => i.Count))).OrderBy(x => x.Key, StringComparer.Ordinal)];

    [Fact]
    public void Random_party_view_sequences_keep_the_invariants()
    {
        int accepted = 0, merges = 0, exchanges = 0, overCapacity = 0, outOfOverPack = 0;
        var reasons = new SortedSet<CommandError>();
        for (int seed = 1; seed <= 20; seed++)
        {
            var s = RandomStart(overCapacity: seed % 4 == 0);
            for (int step = 0; step < 60; step++)
            {
                var command = RandomCommand(s, seed, step);
                var digest = StateDigest.Of(s);
                var r = Engine.Apply(s, command, Rules);
                string at = $"seed {seed}, step {step}, {command} ({r.Error})";

                InventoryAssert.Holds(Rules, s, r.State);
                Assert.True(s.Rng.Combat.Counter == r.State.Rng.Combat.Counter, at);
                Assert.True(s.Rng.Shrine.Counter == r.State.Rng.Shrine.Counter, at);
                Assert.True(s.Tick == r.State.Tick && s.Phase == r.State.Phase && s.NextEventSeq == r.State.NextEventSeq, at);
                reasons.Add(r.Error);

                if (r.Error != CommandError.None)
                {
                    // A refusal costs nothing.
                    Assert.Same(s, r.State);
                    Assert.Empty(r.Events);
                    Assert.Equal(digest, StateDigest.Of(r.State));
                    overCapacity += r.Error == CommandError.OverCapacity ? 1 : 0;
                    continue;
                }

                // The fold is the only writer, nothing else changed, and doses are conserved per record.
                accepted++;
                Assert.True(InventoryFold.ApplyAll(s, r.Events).Items.SequenceEqual(r.State.Items), at);
                Assert.Equal(digest, StateDigest.Of(r.State with { Items = s.Items }));
                Assert.Equal(Doses(s), Doses(r.State));
                merges += r.Events.Count(e => e is ItemMerged);
                exchanges += r.Events.Length == 2 && r.Events.All(e => e is ItemMoved) ? 1 : 0;
                outOfOverPack += Inventory.PackOver(Rules, s, Hero) && Inventory.Find(s, command.Item)!.Location is PackSlot p && p.Unit == Hero ? 1 : 0;
                s = r.State;
            }
        }

        // The generator reaches every branch worth reaching: moves, merges, exchanges, the over-capacity refusal and a
        // move out of an over-capacity pack.
        Assert.True(accepted > 100, $"Only {accepted} accepted.");
        Assert.True(merges > 0 && exchanges > 0 && overCapacity > 0 && outOfOverPack > 0, $"merges {merges}, exchanges {exchanges}, over {overCapacity}, out of over {outOfOverPack}.");
        Assert.Superset(
            new SortedSet<CommandError>
            {
                CommandError.None, CommandError.UnknownItem, CommandError.InvalidTarget, CommandError.RestOnly,
                CommandError.NotBeltable, CommandError.WrongHand, CommandError.HandBlocked, CommandError.OverCapacity,
                CommandError.BeltFull, CommandError.PackFull,
            },
            reasons);
    }
}
