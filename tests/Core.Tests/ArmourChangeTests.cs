using System.Collections.Immutable;
using Dungeon.Core.Combat;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Xunit;
using static Dungeon.Core.Tests.RestFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// Armour at a rest (M1-18c; ITEMS 7.1, 18.1; AR 7.2, 16.3; owner answer OQ2 (a) of M1-18a): what
/// <see cref="MoveItemCommand"/> does with armour inside the window a completed short rest opens, its refusals and their
/// order, and what shuts the window.
/// </summary>
public class ArmourChangeTests
{
    private const string Mail = ItemFixtures.ChainMail;
    private const string Shirt = "item.armour.chain_shirt";
    private const string Leather = "item.armour.leather";
    private const string Sword = ItemFixtures.Longsword;
    private const string Dagger = ItemFixtures.Dagger;
    private const string Potion = ItemFixtures.HealingPotion;

    private static ItemLocation Worn(UnitId u) => new ArmourSlot(u);

    private static PackSlot Pack(UnitId u, int i) => new(u, i);

    private static MoveItemCommand On(int item, UnitId u) => new(item, new ItemPlace(PlaceKind.Armour, u));

    private static MoveItemCommand Off(int item, UnitId u) => new(item, new ItemPlace(PlaceKind.Pack, u));

    // The rest scene (hero and ally, Strength 0: pack 3, belt 2; the foe out of sight) with `items`, 2 supply and the window
    // open, as if a rest had just completed on tick 0.
    private static GameState Open(params (string Record, ItemLocation At, int Count)[] items) =>
        Shut(items) with { Rested = new RestMark(0, 0) };

    private static GameState Shut(params (string Record, ItemLocation At, int Count)[] items) =>
        ItemFixtures.Seed(Rules, Scene() with { Supply = 2 }, items).State;

    // An accepted armour change: exactly `expected`, no tick and no draw, and nothing changed but the items' locations.
    private static GameState Changes(GameState s, MoveItemCommand command, params GameEvent[] expected)
    {
        var r = Engine.Apply(s, command, Rules);

        Assert.Equal(CommandError.None, r.Error);
        Assert.Equal<GameEvent>(expected, r.Events);
        InventoryAssert.Holds(Rules, s, r.State);
        Assert.Equal(StateDigest.Of(InventoryFold.ApplyAll(s, expected)), StateDigest.Of(r.State));
        Assert.Equal(StateDigest.Of(s), StateDigest.Of(r.State with { Items = s.Items }));
        Assert.True(Inventory.ArmourChangeAllowed(r.State));
        return r.State;
    }

    private static void Refused(GameState s, Command command, CommandError error, RulesContext? rules = null)
    {
        var r = Engine.Apply(s, command, rules ?? Rules);

        Assert.Equal(error, r.Error);
        Assert.Same(s, r.State);
        Assert.Empty(r.Events);
    }

    private static GameState Do(GameState s, Command command)
    {
        var r = Engine.Apply(s, command, Rules);
        Assert.True(r.Ok, $"{command}: {r.Error}");
        return r.State;
    }

    // --- On, off and across ---

    [Fact]
    public void Armour_goes_on_from_any_pack_and_off_to_any_pack()
    {
        var s = Open((Mail, Pack(Ally, 0), 1), (Dagger, Pack(Hero, 0), 1));

        s = Changes(s, On(1, Hero), new ItemEquipped(1, Pack(Ally, 0), Worn(Hero)));
        s = Changes(s, Off(1, Hero), new ItemEquipped(1, Worn(Hero), Pack(Hero, 1)));
        s = Changes(s, On(1, Ally), new ItemEquipped(1, Pack(Hero, 1), Worn(Ally)));
        s = Changes(s, Off(1, Ally), new ItemEquipped(1, Worn(Ally), Pack(Ally, 0)));

        // A party unit at 0 HP is not special (only a fixture has one in M1; M2-02 decides for Downed).
        var ally = s.FindUnit(Ally)!;
        s = s with { Units = s.Units.Replace(ally, ally with { Hp = 0 }) };
        s = Changes(s, On(1, Ally), new ItemEquipped(1, Pack(Ally, 0), Worn(Ally)));
        Changes(s, Off(1, Ally), new ItemEquipped(1, Worn(Ally), Pack(Ally, 0)));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void A_swap_puts_the_displaced_piece_first_in_the_new_ones_place(int packOwner)
    {
        // The pack is full (3 of 3): a swap needs no room.
        var owner = new UnitId(packOwner);
        var s = Open((Mail, Worn(Hero), 1), (Dagger, Pack(owner, 0), 1), (Leather, Pack(owner, 1), 1));

        Changes(
            s,
            On(3, Hero),
            new ItemEquipped(1, Worn(Hero), Pack(owner, 1)),
            new ItemEquipped(3, Pack(owner, 1), Worn(Hero)));
    }

    [Fact]
    public void Two_units_exchange_what_they_wear_or_one_takes_it()
    {
        var s = Open((Mail, Worn(Hero), 1), (Leather, Worn(Ally), 1));

        s = Changes(
            s, On(1, Ally), new ItemEquipped(2, Worn(Ally), Worn(Hero)), new ItemEquipped(1, Worn(Hero), Worn(Ally)));
        s = Changes(s, Off(2, Hero), new ItemEquipped(2, Worn(Hero), Pack(Hero, 0)));
        Changes(s, On(1, Hero), new ItemEquipped(1, Worn(Ally), Worn(Hero)));
    }

    [Fact]
    public void Taking_armour_off_needs_room_in_the_pack()
    {
        var s = Open((Mail, Worn(Hero), 1), (Dagger, Pack(Hero, 0), 1), (Dagger, Pack(Hero, 1), 1));
        Refused(s, Off(1, Hero), CommandError.PackFull);
        Changes(s, Off(1, Ally), new ItemEquipped(1, Worn(Hero), Pack(Ally, 0)));

        // Over capacity (4 of 3), the wearer's own pack or the other member's: nothing more goes in, but a swap does not
        // grow it.
        foreach (var owner in new[] { Hero, Ally })
        {
            var over = Open((Mail, Worn(Hero), 1), (Shirt, Pack(owner, 0), 1), (Leather, Pack(owner, 1), 1));
            Refused(over, Off(1, owner), CommandError.OverCapacity);
            Changes(
                over,
                On(3, Hero),
                new ItemEquipped(1, Worn(Hero), Pack(owner, 1)),
                new ItemEquipped(3, Pack(owner, 1), Worn(Hero)));
        }
    }

    // --- Refusals ---

    [Fact]
    public void Worn_armour_goes_to_no_belt_and_no_hand()
    {
        var s = Open((Mail, Worn(Hero), 1), (Sword, new WeaponSetSlot(Hero, WeaponSetId.A, Hand.Main), 1), (Potion, new BeltSlot(Hero, 0), 1));

        Refused(s, new MoveItemCommand(1, new ItemPlace(PlaceKind.Belt, Hero, Index: 0)), CommandError.NotBeltable);
        Refused(s, new MoveItemCommand(1, new ItemPlace(PlaceKind.Belt, Hero, Index: 1)), CommandError.NotBeltable);
        foreach (var set in new[] { WeaponSetId.A, WeaponSetId.B })
        {
            Refused(s, new MoveItemCommand(1, new ItemPlace(PlaceKind.WeaponSet, Hero, set, Hand.Main)), CommandError.WrongHand);
            Refused(s, new MoveItemCommand(1, new ItemPlace(PlaceKind.WeaponSet, Hero, set, Hand.Off)), CommandError.WrongHand);
        }
    }

    [Fact]
    public void Only_armour_from_a_pack_or_a_body_goes_onto_a_body()
    {
        var s = Open(
            (Mail, Worn(Hero), 1),
            (Sword, new WeaponSetSlot(Hero, WeaponSetId.A, Hand.Main), 1),
            (Potion, new BeltSlot(Hero, 0), 1),
            (ItemFixtures.Shield, Pack(Ally, 0), 1),
            (Leather, new BeltSlot(Ally, 0), 1),
            (Leather, new WeaponSetSlot(Ally, WeaponSetId.A, Hand.Main), 1),
            (Leather, new GroundSpot(new GridPos(1, 1), 0), 1));

        // The same place; other items, over worn armour and into an empty slot; armour a save put on a belt or in a hand, and
        // armour on the ground.
        Refused(s, On(1, Hero), CommandError.InvalidTarget);
        foreach (int item in new[] { 2, 3, 4, 5, 6, 7 })
        {
            Refused(s, On(item, Hero), CommandError.InvalidTarget);
            Refused(s, On(item, Ally), CommandError.InvalidTarget);
        }

        Refused(s, On(1, Foe), CommandError.InvalidTarget);

        // The way back for the belt's: to a pack, as any item.
        Assert.Equal(new ItemMoved(5, new BeltSlot(Ally, 0), Pack(Hero, 0)), Assert.Single(Engine.Apply(s, Off(5, Hero), Rules).Events));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Untrained_comes_after_InvalidTarget_and_before_RestOnly_for_every_piece_that_goes_on(bool open)
    {
        // The ally is trained in light armour only; the hero in all.
        var rules = Rules.WithArmourTraining([new UnitArmourTraining(Ally, ArmourTraining.Light, true)]);
        var s = Open((Mail, Worn(Hero), 1), (Leather, Worn(Ally), 1), (Shirt, Pack(Ally, 0), 1), (Leather, Pack(Hero, 0), 1));
        s = open ? s : s with { Rested = null };

        // A place's stray hand, set or index is InvalidTarget even for a piece the unit is not trained in.
        foreach (var stray in new[]
        {
            new ItemPlace(PlaceKind.Armour, Ally, Hand: Hand.Off),
            new ItemPlace(PlaceKind.Armour, Ally, WeaponSetId.B),
            new ItemPlace(PlaceKind.Armour, Ally, Index: 1),
        })
        {
            Refused(s, new MoveItemCommand(3, stray), CommandError.InvalidTarget, rules);
        }

        // The piece itself, and in an exchange the piece it displaces.
        Refused(s, On(3, Ally), CommandError.Untrained, rules);
        Refused(s, On(1, Ally), CommandError.Untrained, rules);
        Refused(s, On(2, Hero), CommandError.Untrained, rules);

        // Not a piece its wearer is trained in, nor a piece that comes off a unit that is not: alone, in a swap with the
        // pack, or onto the other member.
        var untrainedWearer = Open((Mail, Worn(Ally), 1), (Leather, Pack(Hero, 0), 1));
        untrainedWearer = open ? untrainedWearer : untrainedWearer with { Rested = null };
        foreach (var (state, command) in new[]
        {
            (s, On(3, Hero)),
            (s, On(4, Ally)),
            (untrainedWearer, Off(1, Ally)),
            (untrainedWearer, On(2, Ally)),
            (untrainedWearer, On(1, Hero)),
        })
        {
            if (open)
            {
                Assert.Equal(CommandError.None, Engine.Apply(state, command, rules).Error);
            }
            else
            {
                Refused(state, command, CommandError.RestOnly, rules);
            }
        }
    }

    // --- The preview ---

    private static GameState WithStrength(GameState s, UnitId id, int strength)
    {
        var unit = s.FindUnit(id)!;
        var stats = unit.Stats with { Abilities = unit.Stats.Abilities with { Strength = strength } };
        return s with { Units = s.Units.Replace(unit, unit with { Stats = stats }) };
    }

    [Fact]
    public void The_preview_warns_each_strained_wearer_and_the_command_is_accepted()
    {
        // Chain mail needs Strength +1; leather needs none. Item 3 is a second mail in the ally's pack.
        var s = Open((Mail, Worn(Hero), 1), (Leather, Worn(Ally), 1), (Mail, Pack(Ally, 0), 1));
        MoveWarning Strained(UnitId u, int item) => new(u, item, Weapons.StrainedReason);

        void Warns(GameState from, MoveItemCommand command, params MoveWarning[] expected)
        {
            var preview = PartyView.PreviewMove(Rules, from, command);
            Assert.Equal(CommandError.None, preview.Error);
            Assert.Equal<MoveWarning>(expected, preview.Warnings);
            Assert.True(Engine.Apply(from, command, Rules).Ok);
        }

        Warns(s, On(3, Hero), Strained(Hero, 3));
        Warns(s, On(1, Ally), Strained(Ally, 1));
        Warns(s, On(2, Hero), Strained(Ally, 1));
        Warns(s, Off(1, Hero));
        Warns(WithStrength(s, Hero, 1), On(3, Hero));
        Warns(WithStrength(s, Hero, 1), On(2, Hero), Strained(Ally, 1));

        // Two mails change bodies: the displaced piece first.
        var both = Open((Mail, Worn(Hero), 1), (Mail, Worn(Ally), 1));
        Warns(both, On(1, Ally), Strained(Hero, 2), Strained(Ally, 1));
    }

    [Fact]
    public void The_previews_error_is_the_commands()
    {
        var s = Open((Mail, Worn(Hero), 1), (Leather, Pack(Ally, 0), 1), (Dagger, Pack(Hero, 0), 1), (Dagger, Pack(Hero, 1), 1));
        var shut = s with { Rested = null };
        var ended = s with { Ended = new RunEnd(RunEndCause.Victory, null) };
        var decision = new PendingDecision(new DecisionId(1), Hero, DecisionKind.ShrineBoon, [0, 1, 2], new GridPos(0, 0));
        (GameState State, MoveItemCommand Command, CommandError Error)[] rows =
        [
            (ended, On(2, Hero), CommandError.RunEnded),
            (ended with { Pending = decision }, On(2, Hero), CommandError.RunEnded),
            (s with { Pending = decision }, On(2, Hero), CommandError.DecisionPending),
            (s, On(9, Hero), CommandError.UnknownItem),
            (s, On(2, new UnitId(9)), CommandError.UnknownUnit),
            (ItemFixtures.Fight(s, Hero, Ally, Foe), On(2, Hero), CommandError.InCombat),
            (s, On(3, Hero), CommandError.InvalidTarget),
            (shut, On(1, Ally), CommandError.RestOnly),
            (s, Off(1, Hero), CommandError.PackFull),
            (shut, Off(3, Ally), CommandError.None),
        ];

        foreach (var (state, command, error) in rows)
        {
            var preview = PartyView.PreviewMove(Rules, state, command);
            Assert.Equal((error, error), (preview.Error, Engine.Apply(state, command, Rules).Error));
            Assert.Empty(preview.Warnings);
        }

        Assert.Throws<ArgumentOutOfRangeException>(
            () => PartyView.PreviewMove(Rules, s, new MoveItemCommand(1, new ItemPlace((PlaceKind)9, Hero))));
    }

    // --- The window ---

    // The four armour changes, each legal while the window is open.
    private static GameState Dressed(GameState s) =>
        ItemFixtures.Seed(Rules, s, (Mail, Worn(Hero), 1), (Leather, Pack(Ally, 0), 1)).State;

    private static void AssertShut(GameState s)
    {
        Assert.False(Inventory.ArmourChangeAllowed(s));
        Refused(s, On(2, Hero), CommandError.RestOnly);
        Refused(s, On(2, Ally), CommandError.RestOnly);
        Refused(s, On(1, Ally), CommandError.RestOnly);
        Refused(s, Off(1, Hero), CommandError.RestOnly);
    }

    private static void AssertOpen(GameState s)
    {
        Assert.True(Inventory.ArmourChangeAllowed(s));
        Assert.True(Engine.Apply(s, On(2, Hero), Rules).Ok);
    }

    private static GameState Rested(GameState? from = null) => Do(from ?? Dressed(Scene() with { Supply = 3 }), new ShortRestCommand());

    [Fact]
    public void A_completed_rest_opens_the_window_and_free_commands_leave_it_open()
    {
        var before = Dressed(Scene() with { Supply = 3 });
        AssertShut(before);

        var s = Rested(before);
        Assert.Equal(new RestMark(20, 0), s.Rested);
        AssertOpen(s);

        s = ItemFixtures.Seed(
            Rules,
            s,
            (Dagger, Pack(Hero, 0), 1),
            (Dagger, new WeaponSetSlot(Hero, WeaponSetId.A, Hand.Off), 1),
            (Potion, Pack(Hero, 1), 1)).State;
        foreach (var command in new Command[]
        {
            new MoveItemCommand(3, new ItemPlace(PlaceKind.WeaponSet, Hero, WeaponSetId.A, Hand.Main)),
            new SwapHandsCommand(Hero),
            new SwapWeaponSetsCommand(Hero),
            new RetrieveCommand(5, new ItemPlace(PlaceKind.Belt, Hero)),
            new SetOnHitPolicyCommand(Hero, Dungeon.Core.AbilityModel.OnHitPolicy.Always),
            new SetReactionPolicyCommand(Hero, PropertyRules.UnbowedId, Dungeon.Core.AbilityModel.ReactionMode.Never),
            On(2, Hero),
            On(1, Hero),
        })
        {
            s = Do(s, command);
            Assert.True(Inventory.ArmourChangeAllowed(s), $"{command} shut the window.");
        }

        // A refused step and a refused rest cost nothing, the window included.
        Refused(s, new MoveCommand(Hero, Direction.N), CommandError.OutOfBounds);
        s = s with { Supply = 0 };
        Refused(s, new ShortRestCommand(), CommandError.NoSupply);
        AssertOpen(s);
        AssertOpen(Snapshot.Load(Snapshot.Save(s)));
    }

    [Theory]
    [InlineData("step")]
    [InlineData("wait")]
    [InlineData("drink")]
    public void A_tick_shuts_the_window(string tick)
    {
        var s = Rested();
        s = tick switch
        {
            "step" => Do(s, new MoveCommand(Ally, Direction.S)),
            "wait" => Do(Hold(s, Hero, Held), new MoveCommand(Hero, Direction.S)),
            _ => Do(ItemFixtures.Seed(Rules, s, (Potion, new BeltSlot(Ally, 0), 1)).State, new DrinkCommand(Ally, 3)),
        };

        Assert.Equal((21L, new RestMark(20, 0)), (s.Tick, s.Rested));
        AssertShut(s);
        AssertShut(Snapshot.Load(Snapshot.Save(s)));
    }

    [Fact]
    public void A_fight_won_without_a_tick_shuts_the_window()
    {
        var s = Rested();
        var (_, fighting) = Turns.StartCombat(Rules, s);
        Refused(fighting, On(2, Hero), CommandError.InCombat);

        var lethal = new DamageRoll([new PartRoll(new DamagePart(DamageType.Slashing, 0, 0, 1000), [], 1000)], false);
        var won = CombatEnd.EndIfWon(Rules, Harm.Deal(Rules, fighting, Foe, lethal).Next).Next;

        Assert.Null(won.Combat);
        Assert.Equal((s.Tick, s.Rested), (won.Tick, won.Rested));
        AssertShut(won);
    }

    [Fact]
    public void An_interrupted_rest_shuts_it_and_the_next_completed_one_opens_it()
    {
        // The foe comes into view on tick 3 of the second rest.
        var s = Give(Hold(Rested(), Hero, Three), Hero, Reveal3);
        var r = Engine.Apply(s, new ShortRestCommand(), Rules);
        Assert.Equal(new RestInterrupted(3), r.Events[^1]);
        Assert.Equal(new RestMark(20, 0), r.State.Rested);
        AssertShut(r.State);

        var foe = r.State.FindUnit(Foe)!;
        var hidden = r.State with { Units = r.State.Units.Replace(foe, foe with { Pos = new GridPos(1, 3) }) };
        var again = Rested(hidden);
        Assert.Equal(new RestMark(43, 0), again.Rested);
        AssertOpen(again);
    }

    [Fact]
    public void The_completions_triggers_see_the_window_open_and_a_fight_they_start_shuts_it()
    {
        var s = Dressed(Scene() with { Supply = 3 });
        Assert.Equal(1, Rested(Give(s, Hero, DoneOpen)).Coin);

        // The fight, still going; then with no foe on the map, so it is won as it starts.
        var fighting = Rested(Give(s, Hero, DoneFight));
        Assert.True(fighting.CombatActive);
        Assert.Equal((new RestMark(20, 0), 1), (fighting.Rested, fighting.FightCount));

        var alone = s with { Units = s.Units.RemoveAll(u => u.Id == Foe) };
        var won = Rested(Give(alone, Hero, DoneFight));
        Assert.Equal((20L, false, 1), (won.Tick, won.CombatActive, won.FightCount));
        AssertShut(won);
    }
}
