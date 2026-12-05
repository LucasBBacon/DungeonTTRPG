using System.Collections.Immutable;
using Dungeon.Core.Combat;
using Dungeon.Core.Content;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Sim.Tools;

namespace Dungeon.Core.Tests;

/// <summary>
/// Fixture item records for the inventory tests (M1-15a Task 1): gear arrives as content with M1-16 and M1-17, so the
/// tests use these, merged into the rules context with <see cref="Rules"/>. Their families are not content families.
/// </summary>
internal static class ItemFixtures
{
    public const string File = "test/items";

    public const string Longsword = "item.test.longsword";
    public const string Dagger = "item.test.dagger";
    public const string Handaxe = "item.test.handaxe";
    public const string Greataxe = "item.test.greataxe";
    public const string Shield = "item.test.shield";
    public const string ChainMail = "item.test.chainmail";
    public const string Orb = "item.test.orb";

    /// <summary>The repository's own records: the Healing Potion and the floor key.</summary>
    public const string HealingPotion = "item.potion.healing";
    public const string FloorKey = "item.key.floor";

    /// <summary>Every fixture item.</summary>
    public static readonly ImmutableArray<ItemDefinition> All =
    [
        Gear(Longsword, ItemCategory.Weapon, EquipSlot.MainHand, 1),
        Gear(Dagger, ItemCategory.Weapon, EquipSlot.Either, 1, ItemRules.LightTag),
        Gear(Handaxe, ItemCategory.Weapon, EquipSlot.Either, 1, ItemRules.LightTag),
        Gear(Greataxe, ItemCategory.Weapon, EquipSlot.TwoHand, 2),
        Gear(Shield, ItemCategory.Shield, EquipSlot.OffHand, 2),
        Gear(ChainMail, ItemCategory.Armour, EquipSlot.Armour, 2),
        Gear(Orb, ItemCategory.Focus, EquipSlot.OffHand, 1),
    ];

    private static readonly ImmutableArray<ContentFile> RepositoryFiles =
        [.. ContentDirectory.Read(Path.Combine(RepoRoot.Find(), "content"))];

    /// <summary>
    /// The repository content with <paramref name="effects"/> (JSON effect records, such as <c>ContestKit.Def(...)</c>) as
    /// its effects file, and <see cref="All"/> as fixture items.
    /// </summary>
    public static RulesContext Rules(params string[] effects) =>
        RulesContext.Create(Repository(effects), items: All);

    /// <summary>The repository content with <paramref name="effects"/> as its effects file.</summary>
    public static ContentSet Repository(params string[] effects) =>
        ContentLoader.Load(RepositoryFiles.Select(f => effects.Length > 0 && f.Name == "effects/effects.json"
            ? f with { Text = "{\"effects\": [" + string.Join(", ", effects) + "]}" }
            : f));

    /// <summary>
    /// Seeds <paramref name="s"/> with <paramref name="items"/> (ruling P2): one <see cref="ItemCreated"/> per entry, ids from
    /// <see cref="GameState.NextItemId"/> upward, origin <c>{Container, 1}</c>, <see cref="ItemInstance.StackMax"/> read from
    /// the record and <see cref="ItemInstance.Spent"/> = StackMax − count, folded through <see cref="InventoryFold.Apply"/>.
    /// Returns the seeded state and the events.
    /// </summary>
    public static (GameState State, ImmutableArray<GameEvent> Events) Seed(
        RulesContext rules, GameState s, params (string record, ItemLocation at, int count)[] items)
    {
        var events = ImmutableArray.CreateBuilder<GameEvent>(items.Length);
        var state = s;
        foreach (var (record, at, count) in items)
        {
            var stackMax = ItemRules.StackMaxOf(
                rules.FindItem(record) ?? throw new ArgumentException($"Unknown item \"{record}\".", nameof(items)), rules.Inventory);
            var created = new ItemCreated(new ItemInstance(
                state.NextItemId, record, at, stackMax, stackMax - count, true, new ItemOrigin(ItemChannel.Container, 1)));
            events.Add(created);
            state = InventoryFold.Apply(state, created);
        }

        return (state, events.MoveToImmutable());
    }

    /// <summary>
    /// <paramref name="s"/> in a new fight with turn order <paramref name="order"/>, slot 0 holding the turn in round 1, and
    /// the fight count raised as <c>Turns.BeginCombat</c> raises it (M1-15b plan call 1), so the fight's id is the new
    /// <see cref="GameState.FightCount"/>. 15b's in-combat tests use this or <c>Turns.BeginCombat</c>, never a bare
    /// <see cref="CombatState"/>.
    /// </summary>
    public static GameState Fight(GameState s, params UnitId[] order) =>
        s with { Combat = new CombatState([.. order], 0, 1), FightCount = s.FightCount + 1 };

    /// <summary>A gear record (mundane, not beltable) of the given shape.</summary>
    public static ItemDefinition Gear(string id, ItemCategory category, EquipSlot slot, int size, params string[] tags) =>
        new(File, id, "family.test." + id.Split('.')[^1], category, null, [.. tags], Rarity.Mundane, size, slot, false);
}
