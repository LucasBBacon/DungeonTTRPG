using System.Collections.Immutable;
using Dungeon.Core.Combat;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Xunit;
using static Dungeon.Core.Tests.ContestKit;

namespace Dungeon.Core.Tests;

// The class shares its name with its namespace, so name it explicitly inside this namespace.
using Effects = Dungeon.Core.Effects.Effects;

/// <summary>
/// M1-15a Task 7 (plan call 7): replay rebuilds the inventory from events (owner ruling 2), no inventory command draws or
/// takes a tick but an out-of-combat drink, which takes one (M1-18a), and a short rest, which takes 20 (M1-18b), and
/// ITEMS 19.2's invariants hold after every party-view step, scripted and randomised (<see cref="InventoryAssert.Holds"/>).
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
    private const string Leather = "item.armour.leather";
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
    // The ally's armour Leather(17).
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
        s = ItemFixtures.Seed(
            Rules, s, (Potion, BeltAt(Ally, 1), 3), (Key, PartyKeys.Instance, 1), (Leather, new ArmourSlot(Ally), 1)).State;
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
        // Half the seeds of each kind are in the window of a completed rest, which no party-view command shuts; there one
        // pick in four is an armour change.
        int on = 0, off = 0, armourSwaps = 0;
        int accepted = 0, merges = 0, exchanges = 0, overCapacity = 0, outOfOverPack = 0;
        var reasons = new SortedSet<CommandError>();
        for (int seed = 1; seed <= 40; seed++)
        {
            var s = RandomStart(overCapacity: seed % 4 == 0);
            bool rested = seed % 8 < 4;
            s = rested ? s with { Rested = new RestMark(s.Tick, s.FightCount) } : s;
            for (int step = 0; step < 60; step++)
            {
                var command = Inventory.ArmourChangeAllowed(s) && Pick(seed, step, 25, 4) == 0
                    ? ArmourCommand(Rules, s, seed, step, Pick(seed, step, 26, 2) == 0 ? Hero : Ally, off: Pick(seed, step, 27, 3) == 0)
                    : RandomCommand(s, seed, step);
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
                var equipped = r.Events.OfType<ItemEquipped>().ToArray();
                Assert.True(rested || equipped.Length == 0, at);
                on += equipped is [{ To: ArmourSlot }] ? 1 : 0;
                off += equipped is [{ To: PackSlot }] ? 1 : 0;
                armourSwaps += equipped.Length == 2 ? 1 : 0;
                outOfOverPack += Inventory.PackOver(Rules, s, Hero) && Inventory.Find(s, command.Item)!.Location is PackSlot p && p.Unit == Hero ? 1 : 0;
                s = r.State;
            }
        }

        // The generator reaches every branch worth reaching: moves, merges, exchanges, the over-capacity refusal and a
        // move out of an over-capacity pack.
        Assert.True(accepted > 100, $"Only {accepted} accepted.");
        Assert.True(on > 0 && off > 0 && armourSwaps > 0, $"armour on {on}, off {off}, exchanged {armourSwaps}.");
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

    // --- M1-15b (plan call 8): every item command, fights, death drops, and replay across a fight ---

    private static readonly RulesContext Scene = ItemFixtures.SceneRules();
    private static readonly UnitId SceneHero = ItemFixtures.SceneHero;
    private static readonly UnitId SceneAlly = ItemFixtures.SceneAlly;
    private static readonly UnitId Foe1 = ItemFixtures.SceneFoe1;
    private static readonly UnitId Foe2 = ItemFixtures.SceneFoe2;

    // One part with no dice and a fixed raw amount: it draws nothing, and kills any unit of the scene.
    private static readonly DamageRoll Lethal =
        new([new PartRoll(new DamagePart(DamageType.Slashing, 0, 0, 30), [], 30)], false);

    // The scene of ItemFixtures, seeded, out of combat.
    private static GameState SceneStart() => ItemFixtures.Seed(Scene, ItemFixtures.SceneUnits(), ItemFixtures.SceneItems()).State;

    // A fight started as the engine's combat fixtures start one: Turns.StartCombat (FightCount + 1), then
    // ResumeIfVacated, so a unit holds the turn.
    private static (ImmutableArray<GameEvent> Events, GameState Next) StartFight(GameState s)
    {
        var (begun, next) = Turns.StartCombat(Scene, s);
        var (resumed, after) = Turns.ResumeIfVacated(Scene, next);
        return ([.. begun, .. resumed], after);
    }

    // A fixture kill (never the hero), followed at once by CombatEnd.EndIfWon and Turns.ResumeIfVacated, as Harm.Deal's
    // contract requires: a won fight is never left for a later command to settle.
    private static (ImmutableArray<GameEvent> Events, GameState Next) Kill(GameState s, UnitId target)
    {
        Assert.NotEqual(s.Hero, target);
        var (harm, next) = Harm.Deal(Scene, s, target, Lethal);
        var (won, afterWin) = CombatEnd.EndIfWon(Scene, next);
        var (resumed, after) = Turns.ResumeIfVacated(Scene, afterWin);
        return ([.. harm.Events, .. won, .. resumed], after);
    }

    // The unit holding a live turn, or null.
    private static UnitId? Holder(GameState s) =>
        s.Combat is { TurnVacated: false, BeforeRound1: false } c && c.Current < c.Order.Length ? c.CurrentUnit : null;

    // The fold is the only writer: folding the step's events over the state before it gives the state after it, in items,
    // the next id, coin, supply and every surviving unit's active set. A completed rest's item refill is the one silent
    // change: the caller folds it in.
    private static void FoldsTo(GameState expected, GameState folded, string at)
    {
        Assert.True(expected.Items.SequenceEqual(folded.Items), $"{at}: the items differ from the fold.");
        Assert.True(expected.NextItemId == folded.NextItemId, $"{at}: the next item id differs from the fold.");
        Assert.True(expected.Coin == folded.Coin, $"{at}: the coin differs from the fold.");
        Assert.True(expected.Supply == folded.Supply, $"{at}: the supply differs from the fold.");
        foreach (var unit in expected.Units)
        {
            Assert.True(
                unit.ActiveSet == folded.FindUnit(unit.Id)!.ActiveSet,
                $"{at}: unit {unit.Id.Value}'s active set differs from the fold.");
        }
    }

    private static void Unchanged(GameState before, GameState after, string at)
    {
        Assert.True(before.Rng.Combat.Counter == after.Rng.Combat.Counter, $"{at}: the combat stream moved.");
        Assert.True(before.Rng.Shrine.Counter == after.Rng.Shrine.Counter, $"{at}: the shrine stream moved.");
        Assert.True(before.Tick == after.Tick && before.Phase == after.Phase, $"{at}: the clock moved.");
        Assert.True(before.NextEventSeq == after.NextEventSeq, $"{at}: the event sequence moved.");
    }

    // A unit for an item command: mostly the turn's holder (or the hero out of combat), sometimes another unit of the
    // scene, an enemy, or one that does not exist.
    private static UnitId Actor(GameState s, int seed, int step)
    {
        int r = Pick(seed, step, 11, 16);
        if (r < 9)
        {
            return Holder(s) ?? SceneHero;
        }

        return r < 15 ? s.Units[Pick(seed, step, 12, s.Units.Length)].Id : new UnitId(9);
    }

    // An item id: mostly one of those the filter keeps, else any item, else an unknown id.
    private static int ItemOf(GameState s, int seed, int step, Func<ItemInstance, bool> keep)
    {
        var kept = s.Items.Where(keep).ToArray();
        int r = Pick(seed, step, 13, 8);
        if (r < 6 && kept.Length > 0)
        {
            return kept[Pick(seed, step, 14, kept.Length)].Id;
        }

        return r < 7 && s.Items.Length > 0 ? s.Items[Pick(seed, step, 15, s.Items.Length)].Id : s.NextItemId + 3;
    }

    // Mostly a piece of armour, to member's body or, when off, its pack.
    private static MoveItemCommand ArmourCommand(RulesContext rules, GameState s, int seed, int step, UnitId member, bool off) =>
        new(ItemOf(s, seed, step, i => rules.FindItem(i.Record)!.Category == ItemCategory.Armour),
            new ItemPlace(off ? PlaceKind.Pack : PlaceKind.Armour, member));

    // One item command over the current state: in a rest's window an armour change; else MoveItem (the party view's
    // generator), swap, Retrieve, pickup, a drink or a short rest.
    private static Command RandomItemCommand(GameState s, int seed, int step)
    {
        var unit = Actor(s, seed, step);
        if (Inventory.ArmourChangeAllowed(s) && Pick(seed, step, 22, 2) == 0)
        {
            // The window of a rest is short: half its picks are armour changes, on or off, of either member.
            var member = Pick(seed, step, 23, 2) == 0 ? SceneHero : SceneAlly;
            return ArmourCommand(Scene, s, seed, step, member, off: Pick(seed, step, 24, 3) == 0);
        }

        switch (Pick(seed, step, 10, 9))
        {
            case 0:
                return RandomCommand(s, seed, step);
            case 1:
                return new SwapWeaponSetsCommand(unit);
            case < 5:
            {
                int item = ItemOf(s, seed, step, i => i.Location is PackSlot p && p.Unit == unit);
                bool spare = s.FindUnit(unit) is not null && Pick(seed, step, 16, 4) > 0;
                var set = spare ? Inventory.Spare(s, unit) : (WeaponSetId)Pick(seed, step, 17, 2);
                var to = Pick(seed, step, 18, 5) switch
                {
                    < 3 and var i => new ItemPlace(PlaceKind.Belt, unit, Index: i),
                    3 => new ItemPlace(PlaceKind.WeaponSet, unit, set, Hand.Main),
                    _ => new ItemPlace(PlaceKind.WeaponSet, unit, set, Hand.Off),
                };
                return new RetrieveCommand(item, to);
            }

            case < 7:
                return new PickUpCommand(unit, ItemOf(s, seed, step, i => i.Location is GroundSpot));
            case 8:
                return new ShortRestCommand();
            default:
            {
                // At least half the picks are the ally, and half prefer a potion on the drinker's own belt.
                var drinker = Pick(seed, step, 20, 2) == 0 ? SceneAlly : unit;
                bool ownBelt = Pick(seed, step, 21, 2) == 0;
                return new DrinkCommand(drinker, ItemOf(s, seed, step, i => i.Record == Potion
                    && (ownBelt ? i.Location is BeltSlot b && b.Unit == drinker : i.Location.Holder is not null)));
            }
        }
    }

    // Whether any item in the state has a spent prop.adamant use.
    private static bool AdamantSpent(GameState s) => s.Items.Any(i => ItemPools.Spent(i, PropertyRules.AdamantId) > 0);

    // Every potion dose in the state, wherever it lies.
    private static int PotionDoses(GameState s) => s.Items.Where(i => i.Record == Potion).Sum(i => i.Count);

    /// <summary>
    /// Every item command in random order, with fights and deaths between them: a refusal costs nothing, an accepted
    /// command draws nothing, and only two commands move the clock: an out-of-combat drink, by one tick, and a short rest,
    /// by 20. A potion dose goes only with an <see cref="ItemUsed"/>. The party has 2 supply, and the hero wears a vest with
    /// its <c>prop.adamant</c> use spent, so a rest's silent refill has something to do. Worn armour changes only through a
    /// <see cref="MoveItemCommand"/> in a rest's window (M1-18c).
    /// </summary>
    [Fact]
    public void Random_sequences_over_every_item_command_keep_the_invariants()
    {
        int pickupMerge = 0, pickupClaim = 0, weaponToSpare = 0, retrieveMerge = 0, retrieveMove = 0, talismanRefused = 0;
        int combatSwap = 0, deathDrop = 0, swapRefused = 0, retrieveRefused = 0, pickupRefused = 0, fights = 0, wins = 0;
        int outOfCombatRetrieve = 0, outOfCombatSwap = 0;
        int combatDrink = 0, outOfCombatDrink = 0, allyDrink = 0, drinkNotOnBelt = 0, drinkFullHealth = 0;
        int armourOn = 0, armourOff = 0, armourSwap = 0, armourRestOnly = 0;
        int rests = 0, restInCombat = 0, restHostileAware = 0, restNoSupply = 0, restRefills = 0;
        for (int seed = 1; seed <= 24; seed++)
        {
            // The party starts hurt, so a drink can be accepted.
            var s = SceneStart();
            s = s with { Units = [.. s.Units.Select(u => u.Faction == Faction.Party ? u with { Hp = 5 } : u)], Supply = 2 };
            s = ItemFixtures.Seed(Scene, s, (ForewarnedTests.IronwoodVest, new ArmourSlot(SceneHero), 1)).State;
            var vest = Inventory.At(s, new ArmourSlot(SceneHero))!;
            s = s with { Items = s.Items.Replace(vest, vest with { Pools = [new PoolSpend(PropertyRules.AdamantId, 1)] }) };
            for (int step = 0; step < 80; step++)
            {
                var before = s;
                var digest = StateDigest.Of(before);
                var holder = Holder(s);
                var holderUnit = holder is { } h ? s.FindUnit(h) : null;
                int roll = Pick(seed, step, 9, 20);
                bool enemies = s.Units.Any(u => u.Faction == Faction.Enemy);
                ImmutableArray<GameEvent> events;
                GameState after;
                Command? command = null;
                string what;

                if (s.Combat is null && enemies && roll < 3)
                {
                    what = "start";
                    (events, after) = StartFight(s);
                    fights++;
                }
                else if (s.Combat is not null && roll == 0)
                {
                    var targets = s.Units.Where(u => u.Id != s.Hero).ToArray();
                    var target = targets[Pick(seed, step, 19, targets.Length)].Id;
                    what = $"kill {target.Value}";
                    (events, after) = Kill(s, target);
                    deathDrop += events.Any(e => e is ItemDropped) ? 1 : 0;
                    wins += events.Any(e => e is CombatEnded) ? 1 : 0;
                }
                else if (holderUnit is not null && (holderUnit.Faction == Faction.Enemy ? roll < 17 : roll < 4))
                {
                    command = new EndTurnCommand(holderUnit.Id);
                    what = command.ToString();
                    var r = Engine.Apply(s, command, Scene);
                    Assert.True(r.Error == CommandError.None, $"seed {seed}, step {step}, {what}: {r.Error}");
                    (events, after) = (r.Events, r.State);
                }
                else
                {
                    command = RandomItemCommand(s, seed, step);
                    var r = Engine.Apply(s, command, Scene);
                    what = $"{command} ({r.Error})";
                    (events, after) = (r.Events, r.State);
                    string here = $"seed {seed}, step {step}, {what}";
                    int ticks = command switch
                    {
                        DrinkCommand when r.Ok && before.Combat is null => 1,
                        ShortRestCommand when r.Ok => 20,
                        _ => 0,
                    };
                    if (ticks > 0)
                    {
                        // The two commands that take ticks: three clock steps each tick, and no draw.
                        Assert.True(
                            after.Tick == before.Tick + ticks && after.Phase == before.Phase + (3 * ticks), $"{here}: not {ticks} ticks.");
                        Assert.True(before.Rng.Combat.Counter == after.Rng.Combat.Counter, $"{here}: the combat stream moved.");
                        Assert.True(before.Rng.Shrine.Counter == after.Rng.Shrine.Counter, $"{here}: the shrine stream moved.");
                    }
                    else
                    {
                        Unchanged(before, after, here);
                    }

                    if (r.Error != CommandError.None)
                    {
                        // A refusal costs nothing.
                        Assert.Same(before, after);
                        Assert.Empty(events);
                        Assert.Equal(digest, StateDigest.Of(after));
                        swapRefused += command is SwapWeaponSetsCommand ? 1 : 0;
                        retrieveRefused += command is RetrieveCommand ? 1 : 0;
                        pickupRefused += command is PickUpCommand ? 1 : 0;
                        talismanRefused += command is RetrieveCommand && r.Error == CommandError.InCombat
                            && Inventory.Find(before, ((RetrieveCommand)command).Item)!.Record == ItemFixtures.Talisman ? 1 : 0;
                        drinkNotOnBelt += command is DrinkCommand && r.Error == CommandError.NotOnBelt ? 1 : 0;
                        drinkFullHealth += command is DrinkCommand && r.Error == CommandError.FullHealth ? 1 : 0;
                        armourRestOnly += r.Error == CommandError.RestOnly ? 1 : 0;
                        restInCombat += command is ShortRestCommand && r.Error == CommandError.InCombat ? 1 : 0;
                        restHostileAware += command is ShortRestCommand && r.Error == CommandError.HostileAware ? 1 : 0;
                        restNoSupply += command is ShortRestCommand && r.Error == CommandError.NoSupply ? 1 : 0;
                    }
                    else
                    {
                        switch (command)
                        {
                            case PickUpCommand:
                                pickupMerge += events.Any(e => e is ItemMerged) ? 1 : 0;
                                pickupClaim += events.Any(e => e is ItemClaimed) ? 1 : 0;
                                weaponToSpare += events.Any(e => e is ItemMoved { To: WeaponSetSlot }) ? 1 : 0;
                                break;
                            case RetrieveCommand:
                                retrieveMerge += events.Any(e => e is ItemMerged) ? 1 : 0;
                                retrieveMove += events.Any(e => e is ItemMoved) ? 1 : 0;
                                outOfCombatRetrieve += before.CombatActive ? 0 : 1;
                                break;
                            case SwapWeaponSetsCommand:
                                combatSwap += before.CombatActive ? 1 : 0;
                                outOfCombatSwap += before.CombatActive ? 0 : 1;
                                break;
                            case DrinkCommand:
                                combatDrink += before.CombatActive ? 1 : 0;
                                outOfCombatDrink += before.CombatActive ? 0 : 1;
                                allyDrink += ((DrinkCommand)command).Unit == SceneAlly ? 1 : 0;
                                break;
                            case MoveItemCommand:
                                var equipped = events.OfType<ItemEquipped>().ToArray();
                                armourOn += equipped is [{ To: ArmourSlot }] ? 1 : 0;
                                armourOff += equipped is [{ To: PackSlot }] ? 1 : 0;
                                armourSwap += equipped.Length == 2 ? 1 : 0;
                                break;
                            case ShortRestCommand:
                                Assert.True(Inventory.ArmourChangeAllowed(after), here);
                                rests++;
                                restRefills += AdamantSpent(before) && !AdamantSpent(after) ? 1 : 0;
                                break;
                        }
                    }
                }

                string at = $"seed {seed}, step {step}, {what}";
                InventoryAssert.Holds(Scene, before, after, retrieve: command is RetrieveCommand);
                // Holds lets worn armour move in the window; only a MoveItem may be what moves it.
                Assert.True(
                    !events.Any(e => e is ItemEquipped) || (command is MoveItemCommand && Inventory.ArmourChangeAllowed(before)),
                    $"{at}: armour changed.");
                // Only a completed rest writes the mark.
                Assert.True(events.Any(e => e is RestCompleted) || after.Rested == before.Rested, $"{at}: the rest mark changed.");
                var folded = InventoryFold.ApplyAll(before, events);
                if (events.Any(e => e is RestCompleted))
                {
                    // The refill is silent: no event carries it.
                    folded = ItemPools.Refilled(Scene, folded, RefillTag.Rest);
                }

                FoldsTo(after, folded, at);
                int used = events.Count(e => e is ItemUsed);
                Assert.True(PotionDoses(after) == PotionDoses(before) - used, $"{at}: the potion doses do not match {used} used.");
                Assert.True(after.Ended is null, $"{at}: the run ended.");
                Assert.False(CombatEnd.IsWon(after), $"{at}: a won fight was left unsettled.");
                s = after;
            }
        }

        (string Name, int Count)[] reached =
        [
            ("pickup merge", pickupMerge), ("pickup claim", pickupClaim), ("weapon to the spare set", weaponToSpare),
            ("Retrieve merge", retrieveMerge), ("Retrieve move", retrieveMove), ("in-combat talisman Retrieve refused", talismanRefused),
            ("in-combat swap", combatSwap), ("death drop", deathDrop), ("swap refused", swapRefused),
            ("Retrieve refused", retrieveRefused), ("pickup refused", pickupRefused), ("fight started", fights), ("fight won", wins),
            ("out-of-combat Retrieve", outOfCombatRetrieve), ("out-of-combat swap", outOfCombatSwap),
            ("in-combat drink", combatDrink), ("out-of-combat drink", outOfCombatDrink),
            ("drink by the ally", allyDrink),
            ("drink refused NotOnBelt", drinkNotOnBelt), ("drink refused FullHealth", drinkFullHealth),
            ("rest", rests), ("rest refused InCombat", restInCombat), ("rest refused HostileAware", restHostileAware),
            ("rest refused NoSupply", restNoSupply), ("rest that refills a spent pool", restRefills),
            ("armour on", armourOn), ("armour off", armourOff), ("armour exchanged", armourSwap), ("armour refused RestOnly", armourRestOnly),
        ];
        var missed = reached.Where(c => c.Count == 0).Select(c => c.Name).ToArray();
        Assert.True(missed.Length == 0, $"Never reached: {string.Join(", ", missed)}.");
    }

    // --- The scripted fight ---

    private sealed record FightScript(
        GameState Initial, ImmutableArray<GameEvent> Events, GameState Saved, int SavedAt, GameState Final);

    // Ends turns through the engine until unit holds the turn.
    private static GameState TurnTo(GameState s, UnitId unit, ImmutableArray<GameEvent>.Builder events)
    {
        for (int guard = 0; Holder(s) != unit; guard++)
        {
            Assert.True(guard < 12, $"Unit {unit.Value} never got the turn.");
            var r = Engine.Apply(s, new EndTurnCommand(Holder(s)!.Value), Scene);
            Assert.Equal(CommandError.None, r.Error);
            InventoryAssert.Holds(Scene, s, r.State);
            events.AddRange(r.Events);
            s = r.State;
        }

        return s;
    }

    private static GameState Do(GameState s, Command command, ImmutableArray<GameEvent>.Builder events, params Type[] expected)
    {
        var r = Engine.Apply(s, command, Scene);
        Assert.True(r.Error == CommandError.None, $"{command}: {r.Error}");
        Assert.Equal(expected, r.Events.Select(e => e.GetType()));
        InventoryAssert.Holds(Scene, s, r.State, retrieve: command is RetrieveCommand);
        events.AddRange(r.Events);
        return r.State;
    }

    private static GameState Did(GameState s, (ImmutableArray<GameEvent> Events, GameState Next) step, ImmutableArray<GameEvent>.Builder events)
    {
        InventoryAssert.Holds(Scene, s, step.Next);
        events.AddRange(step.Events);
        return step.Next;
    }

    // From the scene's units with an empty inventory: the scene's items and a shield on enemy 1 (11) are created, with 10
    // coin; a fight starts; enemy 1 dies and drops P (1), the longsword (2) and the shield; the hero picks up P (a merge into
    // its belt stack, the rest to belt 1), Retrieves its pack P into belt 1 (a merge) and swaps; the ally picks up the
    // longsword (to its empty spare set) and swaps; the hero picks up the shield (claimed). Saved and loaded there; then the
    // ally dies holding items, enemy 2 dies and the fight is won, and an out-of-combat move follows.
    private static FightScript RunFight()
    {
        var initial = ItemFixtures.SceneUnits();
        var events = ImmutableArray.CreateBuilder<GameEvent>();
        var (s, seeded) = ItemFixtures.Seed(Scene, initial, [.. ItemFixtures.SceneItems(), (Shield, new CarriedBy(Foe1), 1)]);
        events.AddRange(seeded);
        GameEvent[] coin = [new CoinChanged(10, CoinSource.Found)];
        s = InventoryFold.ApplyAll(s, coin);
        events.AddRange(coin);

        s = Did(s, StartFight(s), events);
        Assert.Equal(1, s.FightCount);
        s = Did(s, Kill(s, Foe1), events);
        Assert.Equal(new GroundSpot(new GridPos(0, 1), 1), Inventory.Find(s, 11)!.Location);

        s = TurnTo(s, SceneHero, events);
        s = Do(s, new PickUpCommand(SceneHero, 1), events, typeof(ItemMerged), typeof(ItemMoved));
        s = Do(s, new RetrieveCommand(6, new ItemPlace(PlaceKind.Belt, SceneHero, Index: 1)), events, typeof(ItemMerged));
        s = Do(s, new SwapWeaponSetsCommand(SceneHero), events, typeof(WeaponSetsSwapped));

        s = TurnTo(s, SceneAlly, events);
        s = Do(s, new PickUpCommand(SceneAlly, 2), events, typeof(ItemMoved));
        Assert.Equal(new WeaponSetSlot(SceneAlly, WeaponSetId.B, Hand.Main), Inventory.Find(s, 2)!.Location);
        s = Do(s, new SwapWeaponSetsCommand(SceneAlly), events, typeof(WeaponSetsSwapped));

        s = TurnTo(s, SceneHero, events);
        s = Do(s, new PickUpCommand(SceneHero, 11), events, typeof(ItemClaimed));

        // The save and load, mid-fight.
        var saved = Snapshot.Load(Snapshot.Save(s));
        Assert.Equal(StateDigest.Of(s), StateDigest.Of(saved));
        int savedAt = events.Count;
        s = saved;

        s = Did(s, Kill(s, SceneAlly), events);
        s = Did(s, Kill(s, Foe2), events);
        Assert.Null(s.Combat);
        Assert.IsType<CombatEnded>(events[^1]);

        s = Do(s, Move(5, ToPack(SceneHero)), events, typeof(ItemMerged), typeof(ItemMoved));
        return new FightScript(initial, events.ToImmutable(), saved, savedAt, s);
    }

    [Fact]
    public void Folding_a_whole_fight_from_an_empty_inventory_rebuilds_items_and_active_sets()
    {
        var script = RunFight();
        Assert.True(script.Initial.Items.IsEmpty);
        Assert.Equal(0, script.Initial.Coin);

        FoldsTo(script.Final, InventoryFold.ApplyAll(script.Initial, script.Events), "the whole fight");

        // The script did what it says: the hero's swap survives, the ally's items lie where it died, and the claimed
        // shield is still the hero's for fight 1.
        var final = script.Final;
        Assert.Equal(WeaponSetId.B, final.FindUnit(SceneHero)!.ActiveSet);
        Assert.Null(final.FindUnit(SceneAlly));
        Assert.Equal(new ClaimedBy(SceneHero, 1), Inventory.Find(final, 11)!.Location);
        foreach (var id in new[] { 2, 8, 9, 10 })
        {
            Assert.Equal(new GroundSpot(new GridPos(1, 0), 1), Inventory.Find(final, id)!.Location);
        }

        Assert.Equal(10, final.Coin);
        Assert.Contains(script.Events, e => e is ItemDropped { Reason: DropReason.Death, Unit.Value: 2 });
    }

    [Fact]
    public void Folding_from_a_state_saved_mid_fight_rebuilds_the_rest()
    {
        var script = RunFight();
        Assert.NotNull(script.Saved.Combat);

        var rest = script.Events.Skip(script.SavedAt).ToArray();
        Assert.Contains(rest, e => e is ItemDropped);
        Assert.Contains(rest, e => e is CombatEnded);
        FoldsTo(script.Final, InventoryFold.ApplyAll(script.Saved, rest), "from the save");
    }

    // ITEMS 7.2 and 18.4; Review Focus 3: no item command draws, and only two take ticks: an out-of-combat drink, 1
    // (`DrinkCommandTests`), and a short rest, 20 (`ShortRestCommandTests`). The rows here are three that take none; a
    // refusal costs nothing, budget included.
    [Fact]
    public void Every_item_command_draws_nothing_and_takes_no_tick()
    {
        var scrap = ImmutableArray.CreateBuilder<GameEvent>();
        var inFight = StartFight(SceneStart()).Next;
        inFight = Kill(inFight, Foe1).Next;
        inFight = TurnTo(inFight, SceneHero, scrap);

        var talisman = new ItemPlace(PlaceKind.Belt, SceneHero, Index: 1);
        (Command Command, CommandError Error)[] fight =
        [
            (new SwapWeaponSetsCommand(Foe2), CommandError.InvalidTarget),
            (new RetrieveCommand(7, talisman), CommandError.InCombat),
            (new PickUpCommand(SceneAlly, 1), CommandError.NotYourTurn),
            (new PickUpCommand(SceneHero, 5), CommandError.InvalidTarget),
            (new PickUpCommand(SceneHero, 1), CommandError.None),
            (new PickUpCommand(SceneHero, 2), CommandError.NoFreeInteraction),
            (new RetrieveCommand(6, new ItemPlace(PlaceKind.Belt, SceneHero, Index: 1)), CommandError.None),
            (new RetrieveCommand(6, new ItemPlace(PlaceKind.Belt, SceneHero, Index: 1)), CommandError.NoActionLeft),
            (new SwapWeaponSetsCommand(SceneHero), CommandError.None),
            (new SwapWeaponSetsCommand(SceneHero), CommandError.NoBonusActionLeft),
        ];
        (Command Command, CommandError Error)[] outside =
        [
            (new PickUpCommand(SceneHero, 1), CommandError.NotInCombat),
            (new RetrieveCommand(7, talisman), CommandError.None),
            (new SwapWeaponSetsCommand(SceneHero), CommandError.None),
            (new SwapWeaponSetsCommand(Foe1), CommandError.InvalidTarget),
            (new RetrieveCommand(99, talisman), CommandError.UnknownItem),
        ];

        var refused = new SortedSet<string>(StringComparer.Ordinal);
        var accepted = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var (start, steps) in new[] { (inFight, fight), (SceneStart(), outside) })
        {
            var s = start;
            foreach (var (command, error) in steps)
            {
                var r = Engine.Apply(s, command, Scene);
                string at = $"{command}";
                Assert.True(error == r.Error, $"{at}: expected {error}, got {r.Error}.");
                Unchanged(s, r.State, at);
                InventoryAssert.Holds(Scene, s, r.State, retrieve: command is RetrieveCommand);
                if (r.Error != CommandError.None)
                {
                    Assert.Same(s, r.State);
                    Assert.Empty(r.Events);
                    refused.Add(command.GetType().Name);
                }
                else
                {
                    Assert.NotEmpty(r.Events);
                    accepted.Add(command.GetType().Name);
                }

                s = r.State;
            }
        }

        string[] all = [nameof(PickUpCommand), nameof(RetrieveCommand), nameof(SwapWeaponSetsCommand)];
        Assert.Equal(all, refused);
        Assert.Equal(all, accepted);
    }
}
