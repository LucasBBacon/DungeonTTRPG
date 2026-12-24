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

    /// <summary>Rules on the repository's content with <paramref name="edits"/>.</summary>
    public static RulesContext Rules(params (string File, Func<string, string> Edit)[] edits) =>
        RulesContext.Create(ItemFixtures.RepositoryWith(edits));
}
