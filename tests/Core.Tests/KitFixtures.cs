using System.Collections.Immutable;
using Dungeon.Core.ClassModel;
using Dungeon.Core.Content;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using static Dungeon.Core.Tests.ClassRecordKit;

namespace Dungeon.Core.Tests;

/// <summary>Edits of <c>content/classes/kits.json</c> for the kit tests (M1-19c).</summary>
internal static class KitFixtures
{
    public const string KitsFile = KitsKind.File;

    /// <summary>The shipped kit's lines, as the edits below replace them.</summary>
    public const string SetA = "\"A\": {\"main\": \"item.weapon.warhammer\", \"off\": \"item.shield.shield\"}";
    public const string SetB = "\"B\": {\"main\": \"item.weapon.greataxe\"}";
    public const string BeltLine = "\"belt\": [{\"item\": \"item.potion.healing\", \"count\": 2}]";
    public const string ArmourLine = "\"armour\": \"item.armour.chain_mail\"";

    public static (string File, Func<string, string> Edit) Kit(string from, string to) => Swap(KitsFile, from, to);

    /// <summary>
    /// A kit for <see cref="ClassFixtures.OtherClass"/>, which wears light armour, bears no shield and wields simple weapons:
    /// <paramref name="armour"/>, a mace and a handaxe beside a dagger, one potion. AC 15 in leather at the suggested array (Dexterity +3).
    /// </summary>
    public static (string File, Func<string, string> Edit)[] OtherKit(
        string armour = "item.armour.leather",
        string setA = "{\"main\": \"item.weapon.mace\"}",
        string setB = "{\"main\": \"item.weapon.handaxe\", \"off\": \"item.weapon.dagger\"}",
        int potions = 1,
        int acFloor = 12) =>
    [
        .. ClassFixtures.OtherClass(),
        Append(KitsFile, $$"""
              {"id": "kit.other", "ownerKind": "class", "classId": "class.other",
               "sets": {"A": {{setA}}, "B": {{setB}}},
               "armour": "{{armour}}", "belt": [{"item": "item.potion.healing", "count": {{potions}}}],
               "coinStart": 15, "acFloor": {{acFloor}}}
            """),
    ];

    /// <summary>Rules on the repository's content with <paramref name="edits"/>.</summary>
    public static RulesContext Rules(params (string File, Func<string, string> Edit)[] edits) =>
        RulesContext.Create(ItemFixtures.RepositoryWith(edits));
}
