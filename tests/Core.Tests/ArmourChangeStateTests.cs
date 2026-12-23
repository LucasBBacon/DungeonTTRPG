using System.Collections.Immutable;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.RestFixtures;

namespace Dungeon.Core.Tests;

// The classes share their names with their namespaces, so name them explicitly inside this namespace.
using Conditions = Dungeon.Core.Conditions.Conditions;
using Effects = Dungeon.Core.Effects.Effects;

/// <summary>
/// What an armour change at a rest does to everything read from armour (M1-18c): it is all derived from the slot, a charge
/// stays on its piece, and a fight is met in one armour (M1-17g-1 lead's call 6, re-confirmed; AR 16.3).
/// </summary>
public class ArmourChangeStateTests
{
    private const string Mail = ItemFixtures.ChainMail;
    private const string Shirt = "item.armour.chain_shirt";
    private const string Vest = "item.armour.ironwood_vest";
    private const string Jerkin = "item.armour.duskleather_jerkin";

    private static MoveItemCommand On(int item, UnitId u) => new(item, new ItemPlace(PlaceKind.Armour, u));

    private static MoveItemCommand Off(int item, UnitId u) => new(item, new ItemPlace(PlaceKind.Pack, u));

    private static GameState Do(GameState s, Command command)
    {
        var r = Engine.Apply(s, command, Rules);
        Assert.True(r.Ok, $"{command}: {r.Error}");
        return r.State;
    }

    private static CommandError ErrorOf(GameState s, Command command) => Engine.Apply(s, command, Rules).Error;

    // The rest scene with 2 supply; `worn` on `wearer` (item 1) and `packed` in its pack (item 2).
    private static GameState Scene2(UnitId wearer, string worn, string packed) =>
        ItemFixtures.Seed(Rules, Scene() with { Supply = 2 }, (worn, new ArmourSlot(wearer), 1), (packed, new PackSlot(wearer, 0), 1)).State;

    private static (long Ac, long Speed, int Clatter, bool Stiff, bool Heavy, bool Strained, string? Verb, string Grants) Read(GameState s, UnitId u) =>
        (Armour.VisibleAC(Rules, s, u), Effects.Number(Rules, s, u, "speed"), Armour.Clatter(Rules, s, u),
            Armour.IsStiff(Rules, s, u), Armour.CountsAsHeavy(Rules, s, u), Armour.IsStrained(Rules, s, u),
            Armour.VerbOf(Rules, s, u)?.Id, string.Join(",", ItemPools.GearGrants(Rules, s, u).Select(g => g.Ability)));

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void Everything_read_from_worn_armour_follows_the_change(int wearer)
    {
        var u = new UnitId(wearer);
        var other = u == Hero ? Ally : Hero;
        var s = Do(Scene2(u, Mail, Jerkin), new ShortRestCommand());
        var mailed = (16L, 3L, 5, true, true, true, (string?)null, "");
        Assert.Equal(mailed, Read(s, u));

        var swapped = Do(s, On(2, u));
        Assert.Equal((12L, 6L, 0, false, false, false, "averb.supple", "ability.item.shadowed"), Read(swapped, u));

        // The mail fills the wearer's pack, so the jerkin comes off into the other member's.
        var bare = Do(swapped, Off(2, other));
        Assert.Equal((10L, 6L, 0, false, false, false, null, ""), Read(bare, u));
        Assert.Equal(mailed, Read(Do(bare, On(1, u)), u));
    }

    [Fact]
    public void No_M1_armour_changes_HP_Recovery_Strength_or_room()
    {
        // So the order of a rest's heal and the change does not matter, a swap never needs room, and the Strength warning
        // reads the same before and after.
        var s = Do(Scene() with { Supply = 1 }, new ShortRestCommand());
        var records = ItemFixtures.Repository().All<ItemDefinition>().Where(i => i.Category == ItemCategory.Armour).ToArray();
        Assert.True(records.Length >= 11);
        Assert.All(records, record =>
        {
            Assert.Equal(2, ItemRules.PackCost(record));
            Assert.All(new[] { Hero, Ally }, u =>
            {
                var worn = ItemFixtures.Seed(Rules, s, (record.Id, new ArmourSlot(u), 1)).State;
                Assert.Equal(Numbers(s, u), Numbers(worn, u));
            });
        });

        static (long, long, long, int, int) Numbers(GameState s, UnitId u) =>
            (HitPoints.Max(Rules, s, u), HitPoints.Recovery(Rules, s, u), Effects.Number(Rules, s, u, "strength"),
                Inventory.PackCapacity(Rules, s, u), Inventory.BeltCapacity(Rules, s, u));
    }

    // Bleeding on the hero, from the foe.
    private static (GameState Next, bool Stopped) Bleed(GameState s)
    {
        var (events, next, _, _) = Conditions.Run(
            Rules, s, new ConditionApplication(Bleeding, Hero, new EffectSource(Foe), ConditionEntry.TriggerAction));
        return (next, events.Any(e => e is ArmourVerbFired));
    }

    private static int[] Spent(GameState s, string pool) => [.. s.Items.Select(i => ItemPools.Spent(i, pool))];

    [Fact]
    public void Two_Ringed_mails_give_one_stop_in_a_fight()
    {
        // The first shirt's Ringed is spent out of combat; a rest does not refill a fight pool.
        var (s, stopped) = Bleed(Scene2(Hero, Shirt, Shirt));
        Assert.True(stopped);
        s = Do(s, new ShortRestCommand());
        Assert.Equal([1, 0], Spent(s, ArmourVerbIds.Ringed));

        // The spend stays on its piece, off and on again. Between fights the second shirt's own use is a second stop.
        s = Do(s, On(2, Hero));
        Assert.Equal([1, 0], Spent(s, ArmourVerbIds.Ringed));
        (var between, stopped) = Bleed(s);
        Assert.True(stopped);
        Assert.Equal([1, 1], Spent(between, ArmourVerbIds.Ringed));
        Assert.False(Bleed(Do(s, On(1, Hero))).Stopped);

        // A fight's start refills both, and the fight sees only the one worn.
        var fight = Turns.StartCombat(Rules, between).Next;
        Assert.Equal([0, 0], Spent(fight, ArmourVerbIds.Ringed));
        (fight, stopped) = Bleed(fight);
        Assert.True(stopped);
        Assert.Equal(CommandError.InCombat, ErrorOf(fight, On(1, Hero)));
        Assert.False(Bleed(fight).Stopped);
        Assert.Equal([0, 1], Spent(fight, ArmourVerbIds.Ringed));
    }

    [Fact]
    public void No_command_brings_in_a_second_armours_charges_during_a_fight()
    {
        // The hero wears a spent vest and carries a full one, in the window of a rest.
        var s = Do(Scene2(Hero, Vest, Vest), new ShortRestCommand());
        s = ChargeFixtures.Spend(s, Hero, 1, PropertyRules.AdamantId);
        Assert.True(Inventory.ArmourChangeAllowed(s));

        var fight = Turns.StartCombat(Rules, s).Next;
        fight = fight with { Combat = fight.Combat! with { Order = [Hero, Ally, Foe], Current = 0, TurnVacated = false, BeforeRound1 = false } };
        Assert.Equal([1, 0], Spent(fight, PropertyRules.AdamantId));

        Assert.Equal(CommandError.InCombat, ErrorOf(fight, On(2, Hero)));
        Assert.Equal(CommandError.InCombat, ErrorOf(fight, Off(1, Hero)));
        Assert.Equal(CommandError.InCombat, ErrorOf(fight, new ShortRestCommand()));
        Assert.Equal(CommandError.NotBeltable, ErrorOf(fight, new RetrieveCommand(2, new ItemPlace(PlaceKind.Belt, Hero))));
        Assert.Equal(
            CommandError.WrongHand, ErrorOf(fight, new RetrieveCommand(2, new ItemPlace(PlaceKind.WeaponSet, Hero, WeaponSetId.B, Hand.Main))));
        Assert.Equal(CommandError.InvalidTarget, ErrorOf(fight, new RetrieveCommand(2, new ItemPlace(PlaceKind.Armour, Hero))));

        // A rest refills both pieces, the carried one too, and then only one can be worn into the next fight.
        var both = ChargeFixtures.Spend(s, Hero, 2, PropertyRules.AdamantId);
        Assert.Equal([1, 1], Spent(both, PropertyRules.AdamantId));
        Assert.Equal([0, 0], Spent(Do(both, new ShortRestCommand()), PropertyRules.AdamantId));
    }
}
