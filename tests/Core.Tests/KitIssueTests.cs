using Dungeon.Core.ClassModel;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.ClassRecordKit;
using static Dungeon.Core.Tests.KitFixtures;

namespace Dungeon.Core.Tests;

/// <summary>M1-19c Task 2: <see cref="Kits.Issue"/> (ITEMS 18.1; SK 4.1), on a created hero alone on one square.</summary>
public class KitIssueTests
{
    private static readonly UnitId H = new(1);
    private static readonly RulesContext R = ClassFixtures.Rules;

    private static GameState Bare(RulesContext rules, string classId = ClassFixtures.VanguardId, int id = 1, Abilities? array = null)
    {
        var inputs = HeroCreation.Defaults(rules, classId);
        var hero = HeroCreation.Build(rules, inputs with { Array = array ?? inputs.Array }, new UnitId(id), new GridPos(0, 0));
        return GameState.Create(GridMap.Parse("."), [hero], 7, hero: hero.Id);
    }

    private static (GameState Next, GameEvent[] Events) Issue(RulesContext rules, GameState s, string classId = ClassFixtures.VanguardId)
    {
        var (next, events) = Kits.Issue(rules, s, s.Units[0].Id, rules.FindKitOf(classId)!);
        return (next, [.. events]);
    }

    internal static ItemCreated Made(int id, string item, ItemLocation at, int stack = 1, int spent = 0) =>
        new(new ItemInstance(id, item, at, stack, spent, EverHeld: true, new ItemOrigin(ItemChannel.Kit, 0)));

    /// <summary>The Vanguard's kit as SK 4.1 orders it: set A, set B (no off hand, so no event and no id), armour, belt, coin.</summary>
    internal static GameEvent[] VanguardEvents(UnitId hero) =>
    [
        Made(1, "item.weapon.warhammer", new WeaponSetSlot(hero, WeaponSetId.A, Hand.Main)),
        Made(2, "item.shield.shield", new WeaponSetSlot(hero, WeaponSetId.A, Hand.Off)),
        Made(3, "item.weapon.greataxe", new WeaponSetSlot(hero, WeaponSetId.B, Hand.Main)),
        Made(4, "item.armour.chain_mail", new ArmourSlot(hero)),
        Made(5, "item.potion.healing", new BeltSlot(hero, 0), stack: 3, spent: 2),
        Made(6, "item.potion.healing", new BeltSlot(hero, 1), stack: 3, spent: 2),
        new ItemMerged(6, 5, 1),
        new CoinChanged(15, CoinSource.Kit),
    ];

    [Fact]
    public void The_Vanguard_kit_is_issued_as_eight_events_in_creation_order() =>
        Assert.Equal(VanguardEvents(H), Issue(R, Bare(R)).Events);

    /// <summary>M1-19 Done-when box 3 (SK-1): the 15 coin come from the kit, in one event, after its items.</summary>
    [Fact]
    public void Kit_issue_emits_CoinChanged_15_from_kit()
    {
        var before = Bare(R);
        var (after, events) = Issue(R, before);

        Assert.Equal(new CoinChanged(15, CoinSource.Kit), Assert.Single(events.OfType<CoinChanged>()));
        Assert.IsType<CoinChanged>(events[^1]);
        Assert.Equal((0, 15), (before.Coin, after.Coin));
        Assert.Equal(15, Kits.HeroCoinStart);
    }

    [Fact]
    public void Every_kit_instance_has_origin_kit_floor_0_and_is_ever_held()
    {
        var items = Issue(R, Bare(R)).Next.Items;

        Assert.Equal([1, 2, 3, 4, 5], items.Select(i => i.Id));
        Assert.All(items, i => Assert.Equal((new ItemOrigin(ItemChannel.Kit, 0), true), (i.Origin, i.EverHeld)));
        Assert.Equal((3, 1), (items[4].StackMax, items[4].Spent)); // two doses left of three
    }

    [Fact]
    public void The_events_alone_rebuild_the_issued_state()
    {
        var before = Bare(R);
        var (after, events) = Issue(R, before);
        Assert.Equal(Snapshot.Save(after), Snapshot.Save(events.Aggregate(before, InventoryFold.Apply)));
        Assert.Equal(7, after.NextItemId);
    }

    /// <summary>SK 4.2: the pack is empty (half of V21 (c)'s <c>KitPackEmpty</c>), one belt slot is free, and no supply.</summary>
    [Fact]
    public void The_kit_leaves_the_pack_empty_and_one_belt_slot_free()
    {
        var after = Issue(R, Bare(R)).Next;
        Assert.DoesNotContain(after.Items, i => i.Location is PackSlot);
        Assert.Equal(new BeltSlot(H, 0), Assert.Single(after.Items, i => i.Location is BeltSlot).Location);
        Assert.Equal(0, after.Supply);
    }

    /// <summary>An empty off hand takes no id, and one dose is not merged.</summary>
    [Fact]
    public void A_kit_with_an_empty_off_hand_and_one_potion_skips_no_id()
    {
        var rules = Rules(OtherKit());
        Assert.Equal(
            [
                Made(1, "item.weapon.mace", new WeaponSetSlot(H, WeaponSetId.A, Hand.Main)),
                Made(2, "item.weapon.handaxe", new WeaponSetSlot(H, WeaponSetId.B, Hand.Main)),
                Made(3, "item.weapon.dagger", new WeaponSetSlot(H, WeaponSetId.B, Hand.Off)),
                Made(4, "item.armour.leather", new ArmourSlot(H)),
                Made(5, "item.potion.healing", new BeltSlot(H, 0), stack: 3, spent: 2),
                new CoinChanged(15, CoinSource.Kit),
            ],
            Issue(rules, Bare(rules, ClassFixtures.OtherId), ClassFixtures.OtherId).Events);
    }

    /// <summary>Two weapons of one record are two items, each in its own slot: in one set, and in both.</summary>
    [Fact]
    public void A_weapon_that_the_kit_holds_twice_is_made_twice()
    {
        var rules = Rules(OtherKit(
            setA: "{\"main\": \"item.weapon.handaxe\", \"off\": \"item.weapon.dagger\"}",
            setB: "{\"main\": \"item.weapon.handaxe\", \"off\": \"item.weapon.handaxe\"}"));
        Assert.Equal(
            [
                Made(1, "item.weapon.handaxe", new WeaponSetSlot(H, WeaponSetId.A, Hand.Main)),
                Made(2, "item.weapon.dagger", new WeaponSetSlot(H, WeaponSetId.A, Hand.Off)),
                Made(3, "item.weapon.handaxe", new WeaponSetSlot(H, WeaponSetId.B, Hand.Main)),
                Made(4, "item.weapon.handaxe", new WeaponSetSlot(H, WeaponSetId.B, Hand.Off)),
            ],
            Issue(rules, Bare(rules, ClassFixtures.OtherId), ClassFixtures.OtherId).Events[..4]);
    }

    /// <summary>Three doses: each later one passes through the same free slot.</summary>
    [Fact]
    public void Each_dose_after_the_first_is_merged_into_the_stack()
    {
        var rules = Rules(OtherKit(potions: 3));
        var (after, events) = Issue(rules, Bare(rules, ClassFixtures.OtherId), ClassFixtures.OtherId);
        Assert.Equal(
            [
                Made(5, "item.potion.healing", new BeltSlot(H, 0), stack: 3, spent: 2),
                Made(6, "item.potion.healing", new BeltSlot(H, 1), stack: 3, spent: 2), new ItemMerged(6, 5, 1),
                Made(7, "item.potion.healing", new BeltSlot(H, 1), stack: 3, spent: 2), new ItemMerged(7, 5, 1),
            ],
            events[4..^1]);
        Assert.Equal(0, after.Items[4].Spent);
    }

    [Theory]
    [InlineData("\"coinStart\": 15", "\"coinStart\": 0")]
    [InlineData("\"coinStart\": 15,", "")]
    public void A_kit_without_coin_emits_no_CoinChanged(string from, string to)
    {
        var rules = Rules(Kit(from, to));
        var (after, events) = Issue(rules, Bare(rules));
        Assert.Equal(VanguardEvents(H)[..^1], events);
        Assert.Equal(0, after.Coin);
    }

    /// <summary>
    /// SK 4.6: a rearranged array that the kit strains is a warning at creation and never a refusal, so <see cref="Kits.Issue"/>
    /// asks <see cref="Kits.Problems"/> at the class's suggested array and not at the hero's.
    /// </summary>
    [Fact]
    public void A_Strained_arrangement_is_still_issued_whole()
    {
        var (after, events) = Issue(R, Bare(R, array: new Abilities(-1, 3, 2, 0, 1, 1)));
        Assert.Equal(VanguardEvents(H), events);
        Assert.True(Armour.IsStrained(R, after, H));
    }

    /// <summary>Every problem is in the text, so the writer of a kit sees them together.</summary>
    [Fact]
    public void A_kit_with_problems_is_refused_with_each_text()
    {
        var rules = Rules(Kit("\"acFloor\": 16", "\"acFloor\": 19"), Kit(SetB, "\"B\": {\"main\": \"item.weapon.dagger\"}"));
        var ex = Assert.Throws<InvalidOperationException>(() => Issue(rules, Bare(rules)));
        Assert.Equal(
            "\"kit.vanguard\" cannot be issued: sets.B: no weapon of the set has a verb that works in its hand. "
            + "acFloor: the better set has AC 18, below the kit's 19.",
            ex.Message);
    }

    [Fact]
    public void A_kit_its_class_cannot_wear_is_refused_at_issue()
    {
        var rules = Rules(OtherKit("item.armour.chain_mail"));
        var ex = Assert.Throws<InvalidOperationException>(
            () => Issue(rules, Bare(rules, ClassFixtures.OtherId), ClassFixtures.OtherId));
        Assert.StartsWith(
            "\"kit.other\" cannot be issued: armour: \"class.other\" is not trained in \"item.armour.chain_mail\".", ex.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// The M1-17b carry: issue asserts <see cref="Armour.CanWear"/> on the unit itself. Its training can differ from its class's
    /// only through the training seam, and the stand-in of <see cref="Kits.Problems"/> is unit 1, so the unit here is 2.
    /// </summary>
    [Theory]
    [InlineData(ArmourTraining.Medium, true, "\"item.armour.chain_mail\" (armour of \"kit.vanguard\")")]
    [InlineData(ArmourTraining.Heavy, false, "\"item.shield.shield\" (sets.A.off of \"kit.vanguard\")")]
    public void CanWear_is_asserted_on_the_unit_itself(ArmourTraining armour, bool shields, string piece)
    {
        var rules = R.WithArmourTraining([new UnitArmourTraining(new UnitId(2), armour, shields)]);
        var ex = Assert.Throws<InvalidOperationException>(() => Issue(rules, Bare(rules, id: 2)));
        Assert.Equal($"Unit 2 may not wear {piece}.", ex.Message);
        Assert.Equal(VanguardEvents(new UnitId(2)), Issue(R, Bare(R, id: 2)).Events);
    }

    [Fact]
    public void Only_a_party_unit_of_the_kits_class_is_issued_it()
    {
        var kit = R.FindKitOf(ClassFixtures.VanguardId)!;
        var s = Bare(R);
        void Refused(GameState state, UnitId unit) => Assert.StartsWith(
            $"Unit {unit.Value} is not a party unit of \"class.vanguard\", which \"kit.vanguard\" is for.",
            Assert.Throws<ArgumentException>(() => Kits.Issue(R, state, unit, kit)).Message, StringComparison.Ordinal);

        Refused(s, new UnitId(9));
        Refused(GameState.Create(GridMap.Parse("."), [Fixtures.U(1, 0, 0)], 7, hero: H), H); // no class
        var rules = Rules(OtherKit());
        var other = Bare(rules, ClassFixtures.OtherId);
        Assert.Throws<ArgumentException>(() => Kits.Issue(rules, other, H, rules.FindKitOf(ClassFixtures.VanguardId)!));
    }

    [Fact]
    public void A_kit_is_issued_once_and_never_in_a_fight()
    {
        var once = Issue(R, Bare(R)).Next;
        Assert.Throws<InvalidOperationException>(() => Issue(R, once));

        var ex = Assert.Throws<InvalidOperationException>(() => Issue(R, ItemFixtures.Fight(Bare(R), H)));
        Assert.Equal("\"kit.vanguard\" is issued at a run's start, never in a fight.", ex.Message);
    }
}
