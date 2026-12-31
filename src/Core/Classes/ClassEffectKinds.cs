using System;
using System.Collections.Immutable;
using System.Globalization;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Content;
using Dungeon.Core.Items;
using Dungeon.Core.Validation;
using static Dungeon.Core.Content.ContentJson;

namespace Dungeon.Core.ClassModel;

/// <summary>
/// The closed vocabulary of effect kinds (VG 7.13, 9.2; CL 6.3), in three lists that share no kind. A kind in none of them is
/// a load refusal. In a class record an <see cref="Allowed"/> kind loads; a <see cref="Forbidden"/> one loads, so that a static
/// check reports it; and one of <see cref="Conditions"/> loads only beside a <c>flag</c> block, for the same reason. The
/// condition equivalence table may name any of them but <see cref="EndCondition"/>, which only a talent names.
/// </summary>
public static class ClassEffectKinds
{
    /// <summary>The weapon's verb line (VG 6.6): the kind of the one option whose subject is <c>perLine</c>.</summary>
    public const string Empower = "verb.empower";

    /// <summary>Extra damage dice: the kind of the option a class's <c>hewUseCap</c> limits (VG 6.4 rule 7).</summary>
    public const string ExtraDice = "damage.extraDice";

    /// <summary>The target is pushed: a kind of Press, and of the Empower lines that push (VG 6.5, 6.6).</summary>
    public const string Push = "forcedMovement.push";

    /// <summary>The target may be pulled in place of a push: a kind of the talent that lets it be (VG 7.6, Pivot).</summary>
    public const string Pull = "forcedMovement.pull";

    /// <summary>The target may be shifted around the user in place of a push: a kind of the same talent (VG 7.6).</summary>
    public const string Shift = "forcedMovement.shift";

    /// <summary>A Technique paid for on Press or Empower gives Momentum (VG 6.7): the kind of the feature that does.</summary>
    public const string MomentumLoad = "momentum.load";

    /// <summary>Momentum may be cashed in for a free Press or Empower (VG 6.7): the kind of the feature that lets it.</summary>
    public const string MomentumFree = "cost.free.momentum";

    /// <summary>An Empower line is applied without a Technique (VG 8.1): the kind of Practised Hand.</summary>
    public const string EmpowerFree = "cost.free.empower";

    /// <summary>The mover loses its movement left this turn (VG 7.13): the kind of the stance that stops, Bar the Way.</summary>
    public const string StopsMovement = "movement.remainingZero";

    /// <summary>
    /// A condition on the subject ends: a kind of the talent that lists which in its <c>ends</c> (VG 7.6). No other record has
    /// that list, so none may name the kind.
    /// </summary>
    public const string EndCondition = "condition.end";

    /// <summary>
    /// The subject stands up from Prone at no movement (VG 7.6): a kind of a talent on a healing ability, which acts after
    /// the heal.
    /// </summary>
    public const string StandFree = "stand.free";

    /// <summary>
    /// A hit that pushes may also Shove its target, before the push (VG 7.6): a kind of the talent that spends a turn allowance
    /// on it.
    /// </summary>
    public const string ShoveFree = "shove.free";

    /// <summary>What no class may grant (CL 6.3), ordinal.</summary>
    public static ImmutableArray<string> Forbidden { get; } =
        [
            "ai.targeting",
            "ally.action",
            "campSpend.override",
            "coin.grant",
            "liftsDowned",
            "loot.grant",
            "movement.teleport",
            "potion.value",
            "rally.extra",
            "reaction.second",
            "refill.override",
            "rest.generate",
            "speed.change",
            "stealth.party",
            "supply.generate",
            "unit.extra",
        ];

    /// <summary>What the Vanguard's records grant (VG 7.13), and its Empower lines (VG 6.6), ordinal.</summary>
    public static ImmutableArray<string> Allowed { get; } =
        [
            "action.extra",
            "attack.noAdjacentDisadvantage",
            "cleave.anyAdjacent",
            "collision.enable",
            EndCondition,
            EmpowerFree,
            MomentumFree,
            ExtraDice,
            Pull,
            Push,
            Shift,
            "heal.recovery",
            MomentumLoad,
            StopsMovement,
            "opportunityAttack.deny",
            "reactionAc.ally",
            "save.disadvantage",
            ShoveFree,
            "skewer.pastAlly",
            StandFree,
            Empower,
            "verb.pry.turn",
        ];

    /// <summary>
    /// What the conditions do (VG 9.2, VG-11), ordinal: the kinds of the condition equivalence table, and the <c>control.*</c>
    /// kinds of the rows in code, <see cref="Dungeon.Core.Conditions.ConditionEquivalence.Core"/>.
    /// </summary>
    public static ImmutableArray<string> Conditions { get; } =
        [
            "action.deny",
            "action.denyOneOf",
            "attack.advantage",
            "attack.disadvantage",
            "attack.disadvantageVsOthers",
            "attacksAgainst.advantage",
            "attacksAgainst.byDistance",
            "attacksAgainst.disadvantage",
            "control.hardDowngrade",
            "control.hardImmune",
            "control.lockoutImmune",
            "control.turnPartImmune",
            "control.turnPartLimit",
            "damage.overTime",
            "grapple.hold",
            "movement.crawl",
            "movement.deny",
            "movement.fear",
            "movement.speedZero",
            "reaction.deny",
            "save.reflex.advantage",
            "save.reflex.autoFail",
            "skill.disadvantage",
        ];

    /// <summary>True if no class may grant <paramref name="kind"/>.</summary>
    public static bool IsForbidden(string kind) => Contains(Forbidden, kind);

    /// <summary>
    /// True if <paramref name="kind"/> is in <see cref="Allowed"/> or <see cref="Forbidden"/>, so any class record that names
    /// it loads; <see cref="EndCondition"/> on a talent alone.
    /// </summary>
    public static bool IsKnown(string kind) => Contains(Allowed, kind) || Contains(Forbidden, kind);

    /// <summary>True if <paramref name="kind"/> is what a condition does.</summary>
    public static bool IsCondition(string kind) => Contains(Conditions, kind);

    /// <summary>
    /// A required list of known, distinct effect kinds; it may be empty. A kind of <see cref="Conditions"/> is refused unless
    /// <paramref name="conditions"/> is true, and <see cref="EndCondition"/> unless <paramref name="talent"/> is.
    /// </summary>
    internal static ImmutableArray<string> Read(
        ContentFile file, string field, string?[]? items, bool conditions = false, bool talent = false)
    {
        var kinds = RuleStrings(file, field, items);
        for (int i = 0; i < kinds.Length; i++)
        {
            if (IsCondition(kinds[i]))
            {
                if (!conditions)
                {
                    throw new ContentLoadException(
                        file.Name,
                        Item(field, i),
                        $"\"{kinds[i]}\" is what a condition does; a {(talent ? "talent names none" : "class record names it only beside a flag block")} (VG 9.2).");
                }
            }
            else if (!talent && string.Equals(kinds[i], EndCondition, StringComparison.Ordinal))
            {
                throw new ContentLoadException(
                    file.Name, Item(field, i), $"\"{EndCondition}\" needs the list \"ends\", which only a talent has (VG 7.6).");
            }
            else if (!IsKnown(kinds[i]))
            {
                throw new ContentLoadException(file.Name, Item(field, i), $"unknown class effect kind \"{kinds[i]}\".");
            }
        }

        return ClassJson.Distinct(file, field, kinds);
    }

    private static bool Contains(ImmutableArray<string> sorted, string kind) =>
        ImmutableArray.BinarySearch(sorted, kind, StringComparer.Ordinal) >= 0;
}

/// <summary>The JSON readers the class content kinds share.</summary>
internal static class ClassJson
{
    /// <summary>The file of the ability records a class names.</summary>
    public const string AbilitiesFile = "abilities/abilities.json";

    private const string Strings = "strings/en.json";

    /// <summary><paramref name="items"/> as given, refused at the later index if an entry repeats.</summary>
    public static ImmutableArray<T> Distinct<T>(ContentFile file, string field, ImmutableArray<T> items)
    {
        for (int i = 1; i < items.Length; i++)
        {
            if (items.IndexOf(items[i]) < i)
            {
                throw new ContentLoadException(file.Name, Item(field, i), $"\"{Token(items[i])}\" appears twice.");
            }
        }

        return items;
    }

    /// <summary>A required list of distinct content ids that each start with <paramref name="prefix"/>; it may be empty.</summary>
    public static ImmutableArray<string> Ids(ContentFile file, string field, string?[]? items, string prefix)
    {
        var array = Need(file, field, items);
        var ids = ImmutableArray.CreateBuilder<string>(array.Length);
        for (int i = 0; i < array.Length; i++)
        {
            ids.Add(ItemsKind.PrefixedId(file, Item(field, i), array[i], prefix));
        }

        return Distinct(file, field, ids.MoveToImmutable());
    }

    /// <summary>A required list of distinct mechanic ids, content ids without a common prefix; an empty one is refused.</summary>
    public static ImmutableArray<string> MechanicIds(ContentFile file, string field, string?[]? items)
    {
        var ids = Ids(file, field, items, prefix: "");
        return ids.IsEmpty ? throw new ContentLoadException(file.Name, field, "the list is empty.") : ids;
    }

    /// <summary>The enum values that <paramref name="items"/> name, each a member name with its first letter in lower case.</summary>
    public static ImmutableArray<T> Enums<T>(ContentFile file, string field, string?[] items)
        where T : struct, Enum
    {
        var values = ImmutableArray.CreateBuilder<T>(items.Length);
        for (int i = 0; i < items.Length; i++)
        {
            values.Add(ParseLowerEnum<T>(file, Item(field, i), items[i]));
        }

        return values.MoveToImmutable();
    }

    /// <summary>A required level, <paramref name="from"/> to <see cref="ClassLevels.Built"/>.</summary>
    public static int Level(ContentFile file, string field, int? value, int from = 1)
    {
        int level = Need(file, field, value);
        return level >= from && level <= ClassLevels.Built
            ? level
            : throw new ContentLoadException(
                file.Name, field, $"the level is {Text(level)}; the built levels are {Text(from)} to {Text(ClassLevels.Built)}.");
    }

    /// <summary>
    /// The record <paramref name="id"/>, refused at <paramref name="at"/> of <paramref name="file"/> if
    /// <paramref name="recordFile"/>, the file of the kind <typeparamref name="T"/>, has none.
    /// </summary>
    public static T NeedRecord<T>(ContentSet set, string file, string at, string id, string recordFile)
        where T : ContentRecord =>
        set.Find<T>(id) ?? throw new ContentLoadException(file, at, $"\"{id}\" names no record of {recordFile}.");

    /// <summary>A required wave, by its exact name.</summary>
    public static Wave Wave(ContentFile file, string field, string? s)
    {
        string text = RuleString(file, field, s);
        return Waves.TryParse(text, out var wave)
            ? wave
            : throw new ContentLoadException(file.Name, field, $"unknown wave \"{text}\".");
    }

    /// <summary>The optional <c>flag</c> block at the path <paramref name="at"/>; both its keys are required.</summary>
    public static ClassFlag? Flag(ContentFile file, string at, FlagDto? dto) =>
        dto is null
            ? null
            : new ClassFlag(
                ParseLowerEnum<FlagHolder>(file, Member(at, "heldBy"), dto.HeldBy),
                ParseLowerEnum<FlagDisplay>(file, Member(at, "display"), dto.Display));

    /// <summary>
    /// Refuses, at <paramref name="at"/> of <paramref name="file"/>, a record whose string <paramref name="key"/> is missing or
    /// is not of field <paramref name="field"/>.
    /// </summary>
    public static void NeedString(ContentSet set, string file, string at, string key, StringField field)
    {
        if (set.Find<StringEntry>(key) is not { } entry || entry.Field != field)
        {
            throw new ContentLoadException(
                file, at, $"there is no {field.ToString().ToLowerInvariant()} string \"{key}\" in {Strings}.");
        }
    }

    /// <summary>
    /// Refuses, at <c>ranks[j]</c> of the record at the path <paramref name="at"/> of <paramref name="file"/>, a rank without
    /// its line string <c>&lt;id&gt;.rank&lt;n&gt;.text</c>.
    /// </summary>
    public static void NeedRankTexts(ContentSet set, string file, string at, string id, ImmutableArray<OptionRank> ranks)
    {
        string field = Member(at, "ranks");
        for (int i = 0; i < ranks.Length; i++)
        {
            string rank = ranks[i].Rank.ToString(CultureInfo.InvariantCulture);
            NeedString(set, file, Item(field, i), $"{id}.rank{rank}.text", StringField.Line);
        }
    }

    /// <summary>
    /// The ability <paramref name="id"/> that a feature or an option links, refused at <paramref name="at"/> of
    /// <paramref name="file"/> if it names no record, or does not spend <paramref name="pool"/>, the linker's (null for none).
    /// </summary>
    public static AbilityDefinition NeedAbility(ContentSet set, string file, string at, string id, string? pool)
    {
        var ability = set.Find<AbilityDefinition>(id)
            ?? throw new ContentLoadException(file, at, $"\"{id}\" names no record of {AbilitiesFile}.");
        return string.Equals(ability.Pool?.PoolId, pool, StringComparison.Ordinal)
            ? ability
            : throw new ContentLoadException(
                file, at, $"\"{id}\" spends \"{ability.Pool?.PoolId ?? "no pool"}\", not \"{pool ?? "no pool"}\".");
    }

    /// <summary>
    /// Refuses, at <paramref name="at"/> of <paramref name="file"/>, a <paramref name="trigger"/> that is not the one of the
    /// linked <paramref name="ability"/>'s cost: <c>bonus</c> and <c>bonusAction</c>, <c>onHit</c> and <c>onHit</c>,
    /// <c>none</c> and <c>ownTurn</c>. An ability of any other cost has no trigger yet.
    /// </summary>
    public static void NeedTrigger(string file, string at, EffectTrigger? trigger, AbilityDefinition ability)
    {
        EffectTrigger? paid = ability.Cost.Kind switch
        {
            CostKind.Bonus => EffectTrigger.BonusAction,
            CostKind.OnHit => EffectTrigger.OnHit,
            CostKind.None => EffectTrigger.OwnTurn,
            _ => null,
        };
        if (paid is null || trigger != paid)
        {
            throw new ContentLoadException(
                file, at, $"\"{ability.Id}\" costs {Token(ability.Cost.Kind)}, which is not the trigger {Token(trigger)}.");
        }
    }

    /// <summary>
    /// The record <paramref name="id"/> at the path <paramref name="at"/> of <paramref name="file"/>, as the naming checks see
    /// it: its name is the string <c>&lt;id&gt;.name</c>, which the record's kind has already required.
    /// </summary>
    internal static NamedRecord Named(ContentSet set, string file, string at, string id, string category)
    {
        string key = id + ".name";
        string field = Member(at, "id");
        return new NamedRecord(
            file, field, set.Find<StringEntry>(key)!.Text, category, MeaningId: null, Internal: false, key, CategoryField: field, KeyField: field);
    }

    /// <summary>A value as content writes it: an enum value is its member name with the first letter in lower case.</summary>
    public static string Token<T>(T value)
    {
        string text = value?.ToString() ?? "";
        return value is Enum && text.Length > 0 ? char.ToLowerInvariant(text[0]) + text.Substring(1) : text;
    }

    private static string Text(int value) => value.ToString(CultureInfo.InvariantCulture);
}
