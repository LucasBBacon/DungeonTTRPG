using System.Collections.Immutable;
using Dungeon.Core.Combat;
using Dungeon.Core.Content;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Sim.Tools;
using Xunit;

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
        Weapon(Longsword, EquipSlot.MainHand, 1, Melee([new(1, 8)], new(1, 10), DamageType.Slashing, WeaponHands.Versatile, light: false, thrown: null, "verb.parry")),
        Weapon(Dagger, EquipSlot.MainHand, 1, Melee([new(1, 4)], null, DamageType.Piercing, WeaponHands.OneHanded, light: true, thrown: 5, "verb.nick")),
        Weapon(Handaxe, EquipSlot.MainHand, 1, Melee([new(1, 6)], null, DamageType.Slashing, WeaponHands.OneHanded, light: true, thrown: 5, "verb.cleave")),
        Weapon(Greataxe, EquipSlot.TwoHand, 2, Melee([new(1, 12)], null, DamageType.Slashing, WeaponHands.TwoHanded, light: false, thrown: null, "verb.cleave")),
        // M1-17a Task 4: interim sub-records (ItemRules rules 10 and 11) until Task 5 re-points these ids to the content.
        Gear(Shield, ItemCategory.Shield, EquipSlot.OffHand, 2) with
        {
            Shield = new ShieldItem(ShieldKind.Shield, new ShieldBash([new(1, 4)], DamageType.Bludgeoning, "verb.push")),
        },
        Gear(ChainMail, ItemCategory.Armour, EquipSlot.Armour, 2) with { Armour = new ArmourItem(ArmourCategory.Heavy, "averb.ringed") },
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
    /// The repository content with each named file's text replaced by its <c>Edit</c> (M1-16a Task 7a, the W 21.1 check
    /// fixtures). Asserts that every edit names a repository file and changes it, that the edited content loads, and
    /// that <see cref="RulesContext.Create"/> accepts it, so a check's failing fixture is never a load refusal.
    /// </summary>
    public static ContentSet RepositoryWith(params (string File, Func<string, string> Edit)[] edits)
    {
        var set = ContentLoader.Load(EditedRepository(edits));
        Assert.NotNull(RulesContext.Create(set));
        return set;
    }

    /// <summary>
    /// The repository files with each named file's text replaced by its <c>Edit</c>, not yet loaded; asserts that every
    /// edit names a repository file and changes it.
    /// </summary>
    public static ImmutableArray<ContentFile> EditedRepository(params (string File, Func<string, string> Edit)[] edits)
    {
        foreach (var (file, _) in edits)
        {
            Assert.Contains(RepositoryFiles, f => f.Name == file);
        }

        return [.. RepositoryFiles.Select(f =>
        {
            foreach (var (file, edit) in edits)
            {
                if (f.Name == file)
                {
                    string text = edit(f.Text);
                    Assert.NotEqual(f.Text, text);
                    f = f with { Text = text };
                }
            }

            return f;
        })];
    }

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

    // --- The random-walk scene (M1-15b plan call 8) ---

    /// <summary>A failsafe (ITEMS 7.1: "Never a failsafe in combat"): a beltable talisman.</summary>
    public const string Talisman = "item.test.talisman";

    /// <summary>A consumable that is not beltable (ItemRules rule 4), so a pickup claims it.</summary>
    public const string Remedy = "item.test.remedy";

    public static readonly ItemDefinition TalismanRecord =
        new(File, Talisman, "family.test.talisman", ItemCategory.Talisman, null, [], Rarity.Common, 1, EquipSlot.None, true);

    public static readonly ItemDefinition RemedyRecord =
        new(File, Remedy, "family.test.remedy", ItemCategory.Consumable, ConsumableKind.Remedy, [], Rarity.Common, 1, EquipSlot.None, false);

    /// <summary>The scene's units: the hero, the ally and two enemies.</summary>
    public static readonly UnitId SceneHero = new(1);
    public static readonly UnitId SceneAlly = new(2);
    public static readonly UnitId SceneFoe1 = new(3);
    public static readonly UnitId SceneFoe2 = new(4);

    /// <summary>The repository content with <see cref="All"/>, <see cref="TalismanRecord"/> and <see cref="RemedyRecord"/>.</summary>
    public static RulesContext SceneRules() =>
        RulesContext.Create(Repository(), items: [.. All, TalismanRecord, RemedyRecord]);

    /// <summary>
    /// The scene with an empty inventory, out of combat (plan call 8): the hero, the ally and two enemies on a 2×2 block of
    /// open squares, so every pair is at Chebyshev distance 1. The party units are on <see cref="Fixtures.Stats"/>
    /// (Strength 0: pack 3, belt 2).
    /// </summary>
    public static GameState SceneUnits() =>
        GameState.Create(
            GridMap.Parse("..", ".."),
            [
                new Unit(SceneHero, new GridPos(0, 0), Faction.Party, [], Fixtures.Stats, Fixtures.FullHp),
                new Unit(SceneAlly, new GridPos(1, 0), Faction.Party, [], Fixtures.Stats, Fixtures.FullHp),
                new Unit(SceneFoe1, new GridPos(0, 1), Faction.Enemy, [], Fixtures.EnemyStats, 12),
                new Unit(SceneFoe2, new GridPos(1, 1), Faction.Enemy, [], Fixtures.EnemyStats, 12),
            ],
            7,
            hero: SceneHero);

    /// <summary>
    /// The scene's items (plan call 8), seeded in this order by <see cref="Seed"/>: enemy 1 carries a 3-dose potion P (1)
    /// and a longsword (2); enemy 2 carries a shield (3) and a remedy (4); the hero's belt holds P with spent 1 (5), and
    /// its pack P×2 (6) and a talisman (7); the ally wields a dagger in set A (8), so its spare set B is empty, wears chain
    /// mail (9) and has P×1 in its pack (10).
    /// </summary>
    public static (string record, ItemLocation at, int count)[] SceneItems() =>
    [
        (HealingPotion, new CarriedBy(SceneFoe1), 3),
        (Longsword, new CarriedBy(SceneFoe1), 1),
        (Shield, new CarriedBy(SceneFoe2), 1),
        (Remedy, new CarriedBy(SceneFoe2), 1),
        (HealingPotion, new BeltSlot(SceneHero, 0), 2),
        (HealingPotion, new PackSlot(SceneHero, 0), 2),
        (Talisman, new PackSlot(SceneHero, 1), 1),
        (Dagger, new WeaponSetSlot(SceneAlly, WeaponSetId.A, Hand.Main), 1),
        (ChainMail, new ArmourSlot(SceneAlly), 1),
        (HealingPotion, new PackSlot(SceneAlly, 0), 1),
    ];

    /// <summary>A weapon record (mundane, not beltable, untagged) with the given slot, size and <c>weapon{}</c> block.</summary>
    public static ItemDefinition Weapon(string id, EquipSlot slot, int size, WeaponDefinition weapon) =>
        new(File, id, "family.test." + id.Split('.')[^1], ItemCategory.Weapon, null, [], Rarity.Mundane, size, slot, false, weapon);

    // A reach-1 melee weapon block with no other type, rider, finesse, loading or point blank.
    private static WeaponDefinition Melee(
        ImmutableArray<WeaponDice> dice, WeaponDice? versatile, DamageType type, WeaponHands hands, bool light, int? thrown, string verb) =>
        new(dice, versatile, type, null, false, hands, light, false, 1, 1, null, thrown, false, false, verb);

    /// <summary>A gear record (mundane, not beltable) of the given shape.</summary>
    public static ItemDefinition Gear(string id, ItemCategory category, EquipSlot slot, int size, params string[] tags) =>
        new(File, id, "family.test." + id.Split('.')[^1], category, null, [.. tags], Rarity.Mundane, size, slot, false);
}
