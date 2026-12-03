using System;
using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Serialization;
using Dungeon.Core.Content;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Dungeon.Core.Stats;
using static Dungeon.Core.Content.ContentJson;

namespace Dungeon.Core.Conditions;

/// <summary>
/// The condition records, <c>conditions/conditions.json</c> (CO 17.1; M1-12a plan calls 3 and 4): content ids, strict
/// JSON. A record is <c>{id, polarity, tier?, tags?, family?, denies?, duration?, outOfCombat?, intensity?, flags?, cures?,
/// cureImmune?, tick?, modifiers?, triggers?, boss?, implies?, relations?}</c>.
/// <list type="bullet">
/// <item><c>polarity</c>: <c>harmful</c>, <c>beneficial</c> or <c>token</c>; <c>tier</c> (<c>token</c>, <c>minor</c>,
/// <c>major</c>, <c>hard</c>) is required on a harmful condition and refused on any other.</item>
/// <item><c>duration</c> and <c>outOfCombat</c>: lists of terms, each an object with exactly one key: <c>{"turns": N}</c>,
/// <c>{"untilSourceTurnStart": true}</c>, <c>{"untilSourceTurnEnd": true}</c>, <c>{"saveEnds": {save, cap, graceTurns?}}</c>,
/// <c>{"charges": {count, on, fallback}}</c>, <c>{"decay": true}</c>, <c>{"trigger": {event, cap?}}</c>,
/// <c>{"sustained": {max}}</c>, <c>{"staged": {stages, save, cap, then?}}</c>, <c>{"untilRest": true}</c>,
/// <c>{"untilCamp": true}</c>. Saves are written <c>fortitude</c>, <c>reflex</c>, <c>will</c>. A harmful condition needs
/// a duration; <c>rounds</c> is refused (CO 5.1).</item>
/// <item><c>intensity</c>: <c>{kind, valueCap?, levelCap?, stages?, noRefresh?}</c>, binary when absent.</item>
/// <item><c>denies</c>: <c>{action?, bonus?, oneOf?}</c>; <c>flags</c>: <c>{combatOnly?, sourceTied?, turnPartGroup?,
/// noProne?, combatStartEnds?, fearMovement?}</c>; each flag is written <c>true</c> or left out.</item>
/// <item><c>tags</c>: words of the CO 12.1 tag registry (<see cref="Conditions.Tags"/>); <c>tick</c>: <c>{damageType}</c>
/// or <c>{untyped: true}</c> (never both; M1-13a plan call 2), on a harmful condition only; <c>cures</c> and <c>cureImmune</c>: words of the CO 8 cure vocabulary
/// (<see cref="Conditions.CureIds"/>) or <c>damageType:&lt;type&gt;</c> for a damage type (M1-13a plan call 1). An unknown
/// word is refused at its index.</item>
/// <item><c>modifiers</c> and <c>triggers</c>: the M1-07 shapes of <c>effects/effects.json</c>; a roll-mode modifier may
/// also carry a <c>when</c> gate (<see cref="ModifierWhen"/>; M1-13a plan call 3), refused on any other operation.</item>
/// <item><c>boss</c>: <c>{downgrade}</c> (M1-12b plan call 16), a condition id or <c>"none"</c>; required on every hard
/// record but an <c>engineState</c> one and refused on any other, checked after the bands. Every other <c>boss</c> key,
/// and an empty <c>boss</c>, is refused until boss resolve (M1-24).</item>
/// <item><c>implies</c>: condition ids, none twice; <c>relations</c>: objects tagged by <c>kind</c> (M1-12b plan call 17):
/// <c>onApply {apply, to?: holder|source, duration?, value?, linked?}</c> (<c>linked</c> written true: the child ends with
/// its parent, which must be <c>noRefresh</c>; M1-13a plan call 4), <c>onEnd {apply, reasons | except, duration?, value?}</c>,
/// <c>cancel {with}</c>, <c>override {target}</c>, <c>suppress {target, parts?}</c>, <c>blocks {target}</c> and
/// <c>transform {by: {condition}, into, fallback: id | "none", consumes?}</c> (<c>consumes</c> true when absent). A
/// <c>target</c> is <c>{condition}</c>, <c>{tag}</c> (a registered tag, as in <c>tags</c>) or <c>{all: true}</c> (suppress only); <c>parts</c> are
/// <c>tick</c>, <c>modifiers</c> and <c>triggers</c> (all three when absent); end reasons are
/// <see cref="ConditionEndReason"/> names, lower camel. A kind reads only its own fields, and no two relations of one
/// record share a kind and partner. Refused with the path and owner: <c>kind: implies</c> (use the top-level list),
/// <c>by.damageType</c> (M2, owner ruling 2), <c>by.property</c>, <c>parts: [cures]</c> (M2), <c>transformed</c> and
/// <c>combatStart</c> as end reasons, a self-cancel and a transform without a fallback. The cross-record rules are the
/// rules context's.</item>
/// </list>
/// Refused at load, with the path: <c>ai</c> and <c>controlRank</c> (M1-23),
/// <c>boss</c> keys but <c>downgrade</c> (M1-24), <c>display</c> (M1-25), <c>extraSave</c> and <c>effects</c>; a <c>saveEnds</c> or <c>staged</c>
/// term without <c>combatOnly</c> (out-of-combat repeat saves are D-23's); <c>denies.oneOf</c> beside <c>action</c> or
/// <c>bonus</c>, both parts denied by a condition that is not hard, and <c>turnPartGroup</c> anywhere but on a harmful
/// major that denies a turn part, or missing from one (M1-12b plan call 13); and a breach of the CO 5.3 bands
/// (<see cref="ConditionRules"/>), checked on the enemy-facing side, the most lenient, and of the CO 5.5 out-of-combat
/// limit, and a lingering record that denies a turn part. <see cref="Resolve"/> checks that a trigger's <c>applyEffect</c> names an effect or a condition and a
/// <c>staged</c> term's <c>then</c> a hard condition (CO 6.5; M1-12b plan call 20); rule-event ids, modifier targets and
/// hooks are checked when the rules context is built, which also refuses an <c>applyEffect</c> naming an engine grant
/// or, on <c>combatStarted</c>, a hard condition (M1-12b plan call 10), and a <c>boss.downgrade</c> naming no condition,
/// a hard one or an engine grant (M1-12b plan call 16).
/// </summary>
public sealed class ConditionsKind : ContentKind
{
    /// <inheritdoc />
    public override string FileName => "conditions/conditions.json";

    /// <inheritdoc />
    public override string ArrayName => "conditions";

    /// <inheritdoc />
    public override bool IdsAreContentIds => true;

    /// <inheritdoc />
    public override ImmutableArray<ContentRecord> Read(ContentFile file)
    {
        var rows = Need(file, "$.conditions", ContentJson.Read<ConditionsDto>(file).Conditions);
        var result = ImmutableArray.CreateBuilder<ContentRecord>(rows.Length);
        for (int i = 0; i < rows.Length; i++)
        {
            string at = Item("$.conditions", i);
            result.Add(ReadCondition(file, at, Need(file, at, rows[i])));
        }

        return result.MoveToImmutable();
    }

    /// <inheritdoc />
    public override void Resolve(ContentSet set)
    {
        var rows = set.RecordsIn(FileName);
        for (int i = 0; i < rows.Length; i++)
        {
            var condition = (ConditionDefinition)rows[i];
            string at = Item("$.conditions", i);
            for (int t = 0; t < condition.Triggers.Length; t++)
            {
                var actions = condition.Triggers[t].Do;
                string field = Member(Item(Member(at, "triggers"), t), "do");
                for (int a = 0; a < actions.Length; a++)
                {
                    if (actions[a].ApplyEffect is { } id && !EffectsKind.NamesEffectOrCondition(set, id))
                    {
                        throw new ContentLoadException(FileName, Member(Item(field, a), "applyEffect"), $"\"{id}\" names no effect.");
                    }
                }
            }

            CheckThen(set, condition.Duration, Member(at, "duration"));
            CheckThen(set, condition.OutOfCombat, Member(at, "outOfCombat"));
        }
    }

    // Every staged term's then names a hard condition record (CO 6.5: "Its last stage applies a named hard condition";
    // M1-12b plan call 20). No core definition is hard.
    private void CheckThen(ContentSet set, ImmutableArray<DurationTerm> terms, string at)
    {
        for (int k = 0; k < terms.Length; k++)
        {
            string termAt = Item(at, k);
            var term = terms[k];
            if (term is DurationTerm.Charges charges)
            {
                term = charges.Fallback;
                termAt = Member(Member(termAt, "charges"), "fallback");
            }

            if (term is not DurationTerm.Staged { Then: { } then })
            {
                continue;
            }

            string thenAt = Member(Member(termAt, "staged"), "then");
            var named = set.Find<ConditionDefinition>(then);
            if (named is null && !Conditions.IsCoreId(then))
            {
                throw new ContentLoadException(FileName, thenAt, $"\"{then}\" names no condition.");
            }

            if (named is not { IsHard: true })
            {
                throw new ContentLoadException(
                    FileName, thenAt, $"\"{then}\" is not a hard condition; a staged condition's last stage applies a hard one (CO 6.5).");
            }
        }
    }

    private static ConditionDefinition ReadCondition(ContentFile file, string at, ConditionDto c)
    {
        string id = Id(file, Member(at, "id"), c.Id).Value;
        Reserved(file, at, "ai", c.Ai, "ai is reserved until enemy AI (M1-23).");
        Reserved(file, at, "controlRank", c.ControlRank, "controlRank is reserved until enemy AI (M1-23).");
        Reserved(file, at, "display", c.Display, "display is reserved until the combat display (M1-25).");
        Reserved(file, at, "extraSave", c.ExtraSave, "extraSave is reserved; no M1 condition has an extra save.");
        Reserved(file, at, "effects", c.Effects, "a condition's modifiers are written as modifiers, in the M1-07 shapes.");

        var polarity = ParseLowerEnum<ConditionPolarity>(file, Member(at, "polarity"), c.Polarity);
        ConditionTier? tier = null;
        if (polarity == ConditionPolarity.Harmful)
        {
            tier = ParseLowerEnum<ConditionTier>(file, Member(at, "tier"), c.Tier);
        }
        else if (c.Tier is not null)
        {
            throw new ContentLoadException(file.Name, Member(at, "tier"), "only a harmful condition has a tier.");
        }

        var definition = new ConditionDefinition(
            file.Name,
            id,
            polarity,
            tier,
            c.Tags is null ? ImmutableArray<string>.Empty : Vocabulary(file, Member(at, "tags"), c.Tags, Conditions.IsTag, "tag", "the CO 12.1 tag registry"),
            OptionalRuleString(file, Member(at, "family"), c.Family),
            c.Denies is null ? Denies.None : ReadDenies(file, Member(at, "denies"), c.Denies),
            Terms(file, Member(at, "duration"), c.Duration),
            Terms(file, Member(at, "outOfCombat"), c.OutOfCombat),
            c.Intensity is null ? Intensity.Binary : ReadIntensity(file, Member(at, "intensity"), c.Intensity),
            c.Flags is null ? ConditionFlags.None : ReadFlags(file, Member(at, "flags"), c.Flags),
            c.Cures is null ? ImmutableArray<string>.Empty : Vocabulary(file, Member(at, "cures"), c.Cures, Conditions.IsCure, "cure", CureVocabulary),
            c.CureImmune is null ? ImmutableArray<string>.Empty : Vocabulary(file, Member(at, "cureImmune"), c.CureImmune, Conditions.IsCure, "cure", CureVocabulary),
            c.Tick is null ? null : ReadTick(file, Member(at, "tick"), c.Tick),
            EffectsKind.Modifiers(file, Member(at, "modifiers"), c.Modifiers, gated: true),
            EffectsKind.Triggers(file, Member(at, "triggers"), c.Triggers),
            Implies(file, Member(at, "implies"), c.Implies),
            ReadRelations(file, Member(at, "relations"), id, c.Relations),
            Downgrade(file, Member(at, "boss"), c.Boss));

        // The rules that do not depend on the JSON layout: structure, the combatOnly rule and the bands.
        return ConditionRules.CheckRecord(definition, at) is { } broken
            ? throw new ContentLoadException(file.Name, broken.Field, broken.Message)
            : definition;
    }

    // A tick (M1-13a plan call 2): {damageType}, or {untyped: true} for the untyped tick; never both.
    private static TickSpec ReadTick(ContentFile file, string at, TickDto tick)
    {
        if (tick.Untyped is null)
        {
            return new TickSpec(ParseLowerEnum<DamageType>(file, Member(at, "damageType"), tick.DamageType));
        }

        string untypedAt = Member(at, "untyped");
        Flag(file, untypedAt, tick.Untyped);
        return tick.DamageType is null
            ? new TickSpec(null)
            : throw new ContentLoadException(file.Name, untypedAt, "an untyped tick has no damageType; write one or the other.");
    }

    private const string CureVocabulary = "the CO 8 cure vocabulary, or damageType:<type> for a damage type";

    // tags, cures and cureImmune (M1-13a plan call 1): rules strings, each a registered word; an unknown one is refused at
    // its own index.
    private static ImmutableArray<string> Vocabulary(
        ContentFile file, string field, string?[] items, Func<string, bool> known, string what, string registry)
    {
        var words = RuleStrings(file, field, items);
        for (int j = 0; j < words.Length; j++)
        {
            if (!known(words[j]))
            {
                throw new ContentLoadException(file.Name, Item(field, j), $"unknown {what} \"{words[j]}\"; a {what} names {registry}.");
            }
        }

        return words;
    }

    private static string RegisteredTag(ContentFile file, string field, string? tag)
    {
        string word = RuleString(file, field, tag);
        return Conditions.IsTag(word)
            ? word
            : throw new ContentLoadException(file.Name, field, $"unknown tag \"{word}\"; a tag names the CO 12.1 tag registry.");
    }

    // boss: only downgrade opens before boss resolve (M1-24; M1-12b plan call 16). Absent: no downgrade.
    private static string? Downgrade(ContentFile file, string at, JsonElement boss)
    {
        const string reserved = "is reserved until boss resolve (M1-24); only boss.downgrade is read.";
        if (boss.ValueKind == JsonValueKind.Undefined)
        {
            return null;
        }

        if (boss.ValueKind != JsonValueKind.Object)
        {
            throw new ContentLoadException(file.Name, at, $"boss is an object; boss {reserved}");
        }

        JsonElement? downgrade = null;
        foreach (var property in boss.EnumerateObject())
        {
            if (!string.Equals(property.Name, "downgrade", StringComparison.Ordinal))
            {
                throw new ContentLoadException(file.Name, Member(at, property.Name), $"boss.{property.Name} {reserved}");
            }

            downgrade = property.Value;
        }

        string field = Member(at, "downgrade");
        if (downgrade is not { } value)
        {
            throw new ContentLoadException(file.Name, at, $"an empty boss; every other boss key {reserved}");
        }

        if (value.ValueKind != JsonValueKind.String)
        {
            throw new ContentLoadException(file.Name, field, "a downgrade is a condition id or \"none\".");
        }

        string named = value.GetString()!;
        return string.Equals(named, Conditions.NoDowngrade, StringComparison.Ordinal) ? named : Id(file, field, named).Value;
    }

    // The top-level implies list (CO 17.1; plan call 17): condition ids, none twice. That each resolves, is depth 1 and is
    // no core id is the rules context's (cross-record).
    private static ImmutableArray<string> Implies(ContentFile file, string field, string?[]? items)
    {
        if (items is null)
        {
            return ImmutableArray<string>.Empty;
        }

        var ids = ImmutableArray.CreateBuilder<string>(items.Length);
        for (int k = 0; k < items.Length; k++)
        {
            string at = Item(field, k);
            string id = Id(file, at, items[k]).Value;
            if (ids.IndexOf(id, 0, ids.Count, StringComparer.Ordinal) >= 0)
            {
                throw new ContentLoadException(file.Name, at, $"\"{id}\" appears twice.");
            }

            ids.Add(id);
        }

        return ids.MoveToImmutable();
    }

    // The relations list (CO 9.1; plan call 17), each tagged by kind, in file order; no two of one kind and partner.
    private static ImmutableArray<Relation> ReadRelations(ContentFile file, string field, string self, RelationDto?[]? items)
    {
        if (items is null)
        {
            return ImmutableArray<Relation>.Empty;
        }

        var relations = ImmutableArray.CreateBuilder<Relation>(items.Length);
        for (int j = 0; j < items.Length; j++)
        {
            string at = Item(field, j);
            var relation = ReadRelation(file, at, self, Need(file, at, items[j]));
            for (int i = 0; i < j; i++)
            {
                if (relations[i].Kind == relation.Kind && Equals(Partner(relations[i]), Partner(relation)))
                {
                    throw new ContentLoadException(
                        file.Name, at, "a relation of this kind and partner appears twice; two relations of one record never cover the same pair (CO 20.1).");
                }
            }

            relations.Add(relation);
        }

        return relations.MoveToImmutable();
    }

    // What a relation pairs its record with: the applied, cancelling or transforming condition, or the selector.
    private static object Partner(Relation relation) => relation switch
    {
        Relation.OnApply r => r.Apply,
        Relation.OnEnd r => r.Apply,
        Relation.Cancel r => r.With,
        Relation.Override r => r.Target,
        Relation.Suppress r => r.Target,
        Relation.Blocks r => r.Target,
        Relation.Transform r => r.By,
        _ => throw new ArgumentOutOfRangeException(nameof(relation)),
    };

    private static Relation ReadRelation(ContentFile file, string at, string self, RelationDto r)
    {
        string kindAt = Member(at, "kind");
        if (string.Equals(RuleString(file, kindAt, r.Kind), "implies", StringComparison.Ordinal))
        {
            throw new ContentLoadException(file.Name, kindAt, "implies is not a relation kind; use the record's top-level implies list (CO 17.1).");
        }

        var kind = ParseLowerEnum<RelationKind>(file, kindAt, r.Kind);
        OnlyKindFields(file, at, r, kind);
        switch (kind)
        {
            case RelationKind.OnApply:
                return new Relation.OnApply(
                    Id(file, Member(at, "apply"), r.Apply).Value,
                    r.To is null ? RelationTo.Holder : ParseLowerEnum<RelationTo>(file, Member(at, "to"), r.To),
                    OverrideTerms(file, Member(at, "duration"), r.Duration),
                    r.Value,
                    Flag(file, Member(at, "linked"), r.Linked));
            case RelationKind.OnEnd:
                if ((r.Reasons is null) == (r.Except is null))
                {
                    throw new ContentLoadException(file.Name, at, "an onEnd has exactly one of reasons or except.");
                }

                bool except = r.Except is not null;
                return new Relation.OnEnd(
                    Id(file, Member(at, "apply"), r.Apply).Value,
                    Reasons(file, Member(at, except ? "except" : "reasons"), except ? r.Except! : r.Reasons!),
                    except,
                    OverrideTerms(file, Member(at, "duration"), r.Duration),
                    r.Value);
            case RelationKind.Cancel:
                string withAt = Member(at, "with");
                string with = Id(file, withAt, r.With).Value;
                return string.Equals(with, self, StringComparison.Ordinal)
                    ? throw new ContentLoadException(file.Name, withAt, "nothing cancels itself (CO 9.1).")
                    : new Relation.Cancel(with);
            case RelationKind.Override:
                return new Relation.Override(Selector(file, Member(at, "target"), r.Target, all: false));
            case RelationKind.Suppress:
                return new Relation.Suppress(Selector(file, Member(at, "target"), r.Target, all: true), Parts(file, Member(at, "parts"), r.Parts));
            case RelationKind.Blocks:
                return new Relation.Blocks(Selector(file, Member(at, "target"), r.Target, all: false));
            default:
                string by = By(file, Member(at, "by"), Need(file, Member(at, "by"), r.By));
                string into = Id(file, Member(at, "into"), r.Into).Value;
                string fallbackAt = Member(at, "fallback");
                if (r.Fallback is null)
                {
                    throw new ContentLoadException(file.Name, fallbackAt, "a transform needs a fallback: a condition id or \"none\" (CO 20.1).");
                }

                string fallback = string.Equals(r.Fallback, Relation.NoFallback, StringComparison.Ordinal)
                    ? Relation.NoFallback
                    : Id(file, fallbackAt, r.Fallback).Value;
                return new Relation.Transform(by, into, fallback, r.Consumes ?? true);
        }
    }

    // Each kind reads only its own fields; a field of another kind is refused at its path.
    private static void OnlyKindFields(ContentFile file, string at, RelationDto r, RelationKind kind)
    {
        (string Name, bool Present, RelationKind[] Kinds)[] fields =
        [
            ("apply", r.Apply is not null, [RelationKind.OnApply, RelationKind.OnEnd]),
            ("to", r.To is not null, [RelationKind.OnApply]),
            ("linked", r.Linked is not null, [RelationKind.OnApply]),
            ("duration", r.Duration is not null, [RelationKind.OnApply, RelationKind.OnEnd]),
            ("value", r.Value is not null, [RelationKind.OnApply, RelationKind.OnEnd]),
            ("reasons", r.Reasons is not null, [RelationKind.OnEnd]),
            ("except", r.Except is not null, [RelationKind.OnEnd]),
            ("with", r.With is not null, [RelationKind.Cancel]),
            ("target", r.Target is not null, [RelationKind.Override, RelationKind.Suppress, RelationKind.Blocks]),
            ("parts", r.Parts is not null, [RelationKind.Suppress]),
            ("by", r.By is not null, [RelationKind.Transform]),
            ("into", r.Into is not null, [RelationKind.Transform]),
            ("fallback", r.Fallback is not null, [RelationKind.Transform]),
            ("consumes", r.Consumes is not null, [RelationKind.Transform]),
        ];
        foreach (var (name, present, kinds) in fields)
        {
            if (present && Array.IndexOf(kinds, kind) < 0)
            {
                string written = char.ToLowerInvariant(kind.ToString()[0]) + kind.ToString().Substring(1);
                throw new ContentLoadException(file.Name, Member(at, name), $"a {written} relation has no {name}.");
            }
        }
    }

    // A target: exactly one of condition, tag and all (all written true, and in suppress only). A tag names the CO 12.1
    // tag registry (M1-13a plan call 1; CO 20.1).
    private static ConditionSelector Selector(ContentFile file, string at, SelectorDto? dto, bool all)
    {
        var t = Need(file, at, dto);
        int keys = (t.Condition is null ? 0 : 1) + (t.Tag is null ? 0 : 1) + (t.All is null ? 0 : 1);
        if (keys != 1)
        {
            throw new ContentLoadException(file.Name, at, $"a target has exactly one of condition, tag and all; this one has {keys}.");
        }

        if (t.All is { } every)
        {
            string allAt = Member(at, "all");
            Flag(file, allAt, every);
            return all
                ? new ConditionSelector(null, null, true)
                : throw new ContentLoadException(file.Name, allAt, "all is a suppress target only (plan call 17).");
        }

        return t.Condition is not null
            ? new ConditionSelector(Id(file, Member(at, "condition"), t.Condition).Value, null, false)
            : new ConditionSelector(null, RegisteredTag(file, Member(at, "tag"), t.Tag), false);
    }

    // A suppress's parts: tick, modifiers and triggers, none twice; absent: all three. Cures are M2.
    private static ImmutableArray<SuppressPart> Parts(ContentFile file, string field, string?[]? items)
    {
        if (items is null)
        {
            return [SuppressPart.Tick, SuppressPart.Modifiers, SuppressPart.Triggers];
        }

        if (items.Length == 0)
        {
            throw new ContentLoadException(file.Name, field, "parts lists at least one part; leave it out for all three.");
        }

        var parts = ImmutableArray.CreateBuilder<SuppressPart>(items.Length);
        for (int k = 0; k < items.Length; k++)
        {
            string at = Item(field, k);
            if (string.Equals(RuleString(file, at, items[k]), "cures", StringComparison.Ordinal))
            {
                throw new ContentLoadException(file.Name, at, "suppressing cures arrives with M2.");
            }

            var part = ParseLowerEnum<SuppressPart>(file, at, items[k]);
            if (parts.Contains(part))
            {
                throw new ContentLoadException(file.Name, at, "the part appears twice.");
            }

            parts.Add(part);
        }

        return parts.MoveToImmutable();
    }

    // An onEnd's reasons or except list: ConditionEndReason names, lower camel, none twice, at least one; never
    // transformed (a consumed source fires no onEnd, CO 9.1) or combatStart (the combat-start step is no pipeline window).
    private static ImmutableArray<ConditionEndReason> Reasons(ContentFile file, string field, string?[] items)
    {
        if (items.Length == 0)
        {
            throw new ContentLoadException(file.Name, field, "the list names at least one end reason.");
        }

        var reasons = ImmutableArray.CreateBuilder<ConditionEndReason>(items.Length);
        for (int k = 0; k < items.Length; k++)
        {
            string at = Item(field, k);
            var reason = ParseLowerEnum<ConditionEndReason>(file, at, items[k]);
            string? refused = reason switch
            {
                ConditionEndReason.Transformed => "transformed is never an onEnd reason: a consumed transform source fires no onEnd (CO 9.1).",
                ConditionEndReason.CombatStart => "combatStart is never an onEnd reason: the combat-start step is no pipeline window (plan call 17).",
                _ => null,
            };
            if (refused is not null)
            {
                throw new ContentLoadException(file.Name, at, refused);
            }

            if (reasons.Contains(reason))
            {
                throw new ContentLoadException(file.Name, at, "the reason appears twice.");
            }

            reasons.Add(reason);
        }

        return reasons.MoveToImmutable();
    }

    // A transform's by: {condition} only. A damage type is M2 (owner ruling 2); an ability property waits for properties.
    private static string By(ContentFile file, string at, ByDto by)
    {
        if (by.DamageType.ValueKind != JsonValueKind.Undefined)
        {
            throw new ContentLoadException(file.Name, Member(at, "damageType"), "damage-triggered transforms arrive with M2 (owner ruling 2).");
        }

        if (by.Property.ValueKind != JsonValueKind.Undefined)
        {
            throw new ContentLoadException(file.Name, Member(at, "property"), "abilities have no properties yet; a transform is by a condition.");
        }

        return Id(file, Member(at, "condition"), by.Condition).Value;
    }

    // An application-level duration override (CO 17.1): at least one term, each of a good shape. Its band is checked
    // against the applied condition by the rules context, as Conditions.Insert checks one at insert. The abilities kind
    // reads an effect entry's override here too (M1-13a plan call 8).
    internal static ImmutableArray<DurationTerm>? OverrideTerms(ContentFile file, string field, TermDto?[]? items)
    {
        if (items is null)
        {
            return null;
        }

        return items.Length == 0
            ? throw new ContentLoadException(file.Name, field, "a duration override has at least one term; leave it out for the record's own.")
            : Terms(file, field, items);
    }

    private static void Reserved(ContentFile file, string at, string name, JsonElement value, string problem)
    {
        if (value.ValueKind != JsonValueKind.Undefined)
        {
            throw new ContentLoadException(file.Name, Member(at, name), problem);
        }
    }

    // A flag is written true or left out, as an effect's halve and zero are.
    private static bool Flag(ContentFile file, string field, bool? value) =>
        value switch
        {
            null => false,
            true => true,
            false => throw new ContentLoadException(file.Name, field, "the value is true; leave the key out instead of writing false."),
        };

    private static Denies ReadDenies(ContentFile file, string at, DeniesDto d) =>
        new(Flag(file, Member(at, "action"), d.Action), Flag(file, Member(at, "bonus"), d.Bonus), Flag(file, Member(at, "oneOf"), d.OneOf));

    private static ConditionFlags ReadFlags(ContentFile file, string at, FlagsDto f) =>
        new(
            Flag(file, Member(at, "combatOnly"), f.CombatOnly),
            Flag(file, Member(at, "sourceTied"), f.SourceTied),
            Flag(file, Member(at, "turnPartGroup"), f.TurnPartGroup),
            Flag(file, Member(at, "noProne"), f.NoProne),
            Flag(file, Member(at, "combatStartEnds"), f.CombatStartEnds),
            Flag(file, Member(at, "fearMovement"), f.FearMovement));

    private static Intensity ReadIntensity(ContentFile file, string at, IntensityDto i) =>
        new(
            ParseLowerEnum<IntensityKind>(file, Member(at, "kind"), i.Kind),
            i.ValueCap,
            i.LevelCap,
            i.Stages,
            Flag(file, Member(at, "noRefresh"), i.NoRefresh));

    private static ImmutableArray<DurationTerm> Terms(ContentFile file, string field, TermDto?[]? items)
    {
        if (items is null)
        {
            return ImmutableArray<DurationTerm>.Empty;
        }

        var result = ImmutableArray.CreateBuilder<DurationTerm>(items.Length);
        for (int k = 0; k < items.Length; k++)
        {
            string at = Item(field, k);
            result.Add(Term(file, at, Need(file, at, items[k])));
        }

        return result.MoveToImmutable();
    }

    private static DurationTerm Term(ContentFile file, string at, TermDto t)
    {
        if (t.Rounds.ValueKind != JsonValueKind.Undefined)
        {
            throw new ContentLoadException(
                file.Name, Member(at, "rounds"), "rounds:N is not a condition duration (CO 5.1); a condition counts on the wearer's turns.");
        }

        int keys = (t.Turns is null ? 0 : 1) + (t.UntilSourceTurnStart is null ? 0 : 1) + (t.UntilSourceTurnEnd is null ? 0 : 1)
            + (t.SaveEnds is null ? 0 : 1) + (t.Charges is null ? 0 : 1) + (t.Decay is null ? 0 : 1) + (t.Trigger is null ? 0 : 1)
            + (t.Sustained is null ? 0 : 1) + (t.Staged is null ? 0 : 1) + (t.UntilRest is null ? 0 : 1) + (t.UntilCamp is null ? 0 : 1);
        if (keys != 1)
        {
            throw new ContentLoadException(
                file.Name,
                at,
                "a duration term has exactly one of turns, untilSourceTurnStart, untilSourceTurnEnd, saveEnds, charges, decay, "
                + $"trigger, sustained, staged, untilRest and untilCamp; this one has {keys}.");
        }

        switch (t)
        {
            case { Turns: { } n }:
                return new DurationTerm.Turns(n);
            case { UntilSourceTurnStart: { } start }:
                Flag(file, Member(at, "untilSourceTurnStart"), start);
                return new DurationTerm.UntilSourceTurnStart();
            case { UntilSourceTurnEnd: { } end }:
                Flag(file, Member(at, "untilSourceTurnEnd"), end);
                return new DurationTerm.UntilSourceTurnEnd();
            case { SaveEnds: { } s }:
                string saveAt = Member(at, "saveEnds");
                int grace = s.GraceTurns is { } g
                    ? (g >= 1 ? g : throw new ContentLoadException(file.Name, Member(saveAt, "graceTurns"), "graceTurns is at least 1; leave it out for none."))
                    : 0;
                return new DurationTerm.SaveEnds(
                    ParseLowerEnum<Save>(file, Member(saveAt, "save"), s.Save), Need(file, Member(saveAt, "cap"), s.Cap), grace);
            case { Charges: { } c }:
                string chargesAt = Member(at, "charges");
                return new DurationTerm.Charges(
                    Need(file, Member(chargesAt, "count"), c.Count),
                    RuleString(file, Member(chargesAt, "on"), c.On),
                    Term(file, Member(chargesAt, "fallback"), Need(file, Member(chargesAt, "fallback"), c.Fallback)));
            case { Decay: { } decay }:
                Flag(file, Member(at, "decay"), decay);
                return new DurationTerm.Decay();
            case { Trigger: { } e }:
                string triggerAt = Member(at, "trigger");
                return new DurationTerm.TriggerEnd(RuleString(file, Member(triggerAt, "event"), e.Event), e.Cap);
            case { Sustained: { } m }:
                return new DurationTerm.Sustained(Need(file, Member(Member(at, "sustained"), "max"), m.Max));
            case { Staged: { } st }:
                string stagedAt = Member(at, "staged");
                return new DurationTerm.Staged(
                    Need(file, Member(stagedAt, "stages"), st.Stages),
                    ParseLowerEnum<Save>(file, Member(stagedAt, "save"), st.Save),
                    Need(file, Member(stagedAt, "cap"), st.Cap),
                    st.Then is null ? null : Id(file, Member(stagedAt, "then"), st.Then).Value);
            case { UntilRest: { } rest }:
                Flag(file, Member(at, "untilRest"), rest);
                return new DurationTerm.UntilRest();
            default:
                Flag(file, Member(at, "untilCamp"), t.UntilCamp);
                return new DurationTerm.UntilCamp();
        }
    }

    private sealed class ConditionsDto
    {
        [JsonPropertyName("conditions")] public ConditionDto?[]? Conditions { get; set; }
    }

    private sealed class ConditionDto
    {
        [JsonPropertyName("id")] public string? Id { get; set; }
        [JsonPropertyName("polarity")] public string? Polarity { get; set; }
        [JsonPropertyName("tier")] public string? Tier { get; set; }
        [JsonPropertyName("tags")] public string?[]? Tags { get; set; }
        [JsonPropertyName("family")] public string? Family { get; set; }
        [JsonPropertyName("denies")] public DeniesDto? Denies { get; set; }
        [JsonPropertyName("duration")] public TermDto?[]? Duration { get; set; }
        [JsonPropertyName("outOfCombat")] public TermDto?[]? OutOfCombat { get; set; }
        [JsonPropertyName("intensity")] public IntensityDto? Intensity { get; set; }
        [JsonPropertyName("flags")] public FlagsDto? Flags { get; set; }
        [JsonPropertyName("cures")] public string?[]? Cures { get; set; }
        [JsonPropertyName("cureImmune")] public string?[]? CureImmune { get; set; }
        [JsonPropertyName("tick")] public TickDto? Tick { get; set; }
        [JsonPropertyName("modifiers")] public EffectsKind.ModifierDto?[]? Modifiers { get; set; }
        [JsonPropertyName("triggers")] public EffectsKind.TriggerDto?[]? Triggers { get; set; }

        [JsonPropertyName("implies")] public string?[]? Implies { get; set; }
        [JsonPropertyName("relations")] public RelationDto?[]? Relations { get; set; }

        // Reserved: any value, null included, is refused, so each key is captured whatever it holds.
        [JsonPropertyName("ai")] public JsonElement Ai { get; set; }
        [JsonPropertyName("controlRank")] public JsonElement ControlRank { get; set; }
        [JsonPropertyName("boss")] public JsonElement Boss { get; set; }
        [JsonPropertyName("display")] public JsonElement Display { get; set; }
        [JsonPropertyName("extraSave")] public JsonElement ExtraSave { get; set; }
        [JsonPropertyName("effects")] public JsonElement Effects { get; set; }
    }

    private sealed class RelationDto
    {
        [JsonPropertyName("kind")] public string? Kind { get; set; }
        [JsonPropertyName("apply")] public string? Apply { get; set; }
        [JsonPropertyName("to")] public string? To { get; set; }
        [JsonPropertyName("linked")] public bool? Linked { get; set; }
        [JsonPropertyName("duration")] public TermDto?[]? Duration { get; set; }
        [JsonPropertyName("value")] public int? Value { get; set; }
        [JsonPropertyName("reasons")] public string?[]? Reasons { get; set; }
        [JsonPropertyName("except")] public string?[]? Except { get; set; }
        [JsonPropertyName("with")] public string? With { get; set; }
        [JsonPropertyName("target")] public SelectorDto? Target { get; set; }
        [JsonPropertyName("parts")] public string?[]? Parts { get; set; }
        [JsonPropertyName("by")] public ByDto? By { get; set; }
        [JsonPropertyName("into")] public string? Into { get; set; }
        [JsonPropertyName("fallback")] public string? Fallback { get; set; }
        [JsonPropertyName("consumes")] public bool? Consumes { get; set; }
    }

    private sealed class SelectorDto
    {
        [JsonPropertyName("condition")] public string? Condition { get; set; }
        [JsonPropertyName("tag")] public string? Tag { get; set; }
        [JsonPropertyName("all")] public bool? All { get; set; }
    }

    private sealed class ByDto
    {
        [JsonPropertyName("condition")] public string? Condition { get; set; }

        // Refused (owner ruling 2; plan call 17): captured whatever they hold.
        [JsonPropertyName("damageType")] public JsonElement DamageType { get; set; }
        [JsonPropertyName("property")] public JsonElement Property { get; set; }
    }

    private sealed class DeniesDto
    {
        [JsonPropertyName("action")] public bool? Action { get; set; }
        [JsonPropertyName("bonus")] public bool? Bonus { get; set; }
        [JsonPropertyName("oneOf")] public bool? OneOf { get; set; }
    }

    private sealed class FlagsDto
    {
        [JsonPropertyName("combatOnly")] public bool? CombatOnly { get; set; }
        [JsonPropertyName("sourceTied")] public bool? SourceTied { get; set; }
        [JsonPropertyName("turnPartGroup")] public bool? TurnPartGroup { get; set; }
        [JsonPropertyName("noProne")] public bool? NoProne { get; set; }
        [JsonPropertyName("combatStartEnds")] public bool? CombatStartEnds { get; set; }
        [JsonPropertyName("fearMovement")] public bool? FearMovement { get; set; }
    }

    private sealed class IntensityDto
    {
        [JsonPropertyName("kind")] public string? Kind { get; set; }
        [JsonPropertyName("valueCap")] public int? ValueCap { get; set; }
        [JsonPropertyName("levelCap")] public int? LevelCap { get; set; }
        [JsonPropertyName("stages")] public int? Stages { get; set; }
        [JsonPropertyName("noRefresh")] public bool? NoRefresh { get; set; }
    }

    private sealed class TickDto
    {
        [JsonPropertyName("damageType")] public string? DamageType { get; set; }
        [JsonPropertyName("untyped")] public bool? Untyped { get; set; }
    }

    internal sealed class TermDto
    {
        [JsonPropertyName("turns")] public int? Turns { get; set; }
        [JsonPropertyName("untilSourceTurnStart")] public bool? UntilSourceTurnStart { get; set; }
        [JsonPropertyName("untilSourceTurnEnd")] public bool? UntilSourceTurnEnd { get; set; }
        [JsonPropertyName("saveEnds")] public SaveEndsDto? SaveEnds { get; set; }
        [JsonPropertyName("charges")] public ChargesDto? Charges { get; set; }
        [JsonPropertyName("decay")] public bool? Decay { get; set; }
        [JsonPropertyName("trigger")] public TriggerEndDto? Trigger { get; set; }
        [JsonPropertyName("sustained")] public SustainedDto? Sustained { get; set; }
        [JsonPropertyName("staged")] public StagedDto? Staged { get; set; }
        [JsonPropertyName("untilRest")] public bool? UntilRest { get; set; }
        [JsonPropertyName("untilCamp")] public bool? UntilCamp { get; set; }

        // Refused (CO 5.1): captured whatever it holds.
        [JsonPropertyName("rounds")] public JsonElement Rounds { get; set; }
    }

    internal sealed class SaveEndsDto
    {
        [JsonPropertyName("save")] public string? Save { get; set; }
        [JsonPropertyName("cap")] public int? Cap { get; set; }
        [JsonPropertyName("graceTurns")] public int? GraceTurns { get; set; }
    }

    internal sealed class ChargesDto
    {
        [JsonPropertyName("count")] public int? Count { get; set; }
        [JsonPropertyName("on")] public string? On { get; set; }
        [JsonPropertyName("fallback")] public TermDto? Fallback { get; set; }
    }

    internal sealed class TriggerEndDto
    {
        [JsonPropertyName("event")] public string? Event { get; set; }
        [JsonPropertyName("cap")] public int? Cap { get; set; }
    }

    internal sealed class SustainedDto
    {
        [JsonPropertyName("max")] public int? Max { get; set; }
    }

    internal sealed class StagedDto
    {
        [JsonPropertyName("stages")] public int? Stages { get; set; }
        [JsonPropertyName("save")] public string? Save { get; set; }
        [JsonPropertyName("cap")] public int? Cap { get; set; }
        [JsonPropertyName("then")] public string? Then { get; set; }
    }
}

/// <summary>A broken rule: the field's path and the problem.</summary>
internal readonly record struct ConditionProblem(string Field, string Message);

/// <summary>
/// The condition rules that do not depend on the JSON layout (M1-12a plan calls 4 and 6), shared by the loader and
/// <see cref="Conditions.Insert"/>'s duration override: the <c>denies</c> and <c>turnPartGroup</c> agreement (M1-12b
/// plan call 13), the structure of a term list, the term and intensity agreement,
/// the <c>combatOnly</c> rule for repeat saves, the CO 5.3 bands for a side, the CO 5.5 out-of-combat limit, and a hard
/// record's <c>boss.downgrade</c> (M1-12b plan call 16).
/// Paths are built from the given list path: a term's key is <c>list[k].key</c>, its fields <c>list[k].key.field</c>,
/// and a fallback <c>list[k].charges.fallback.key</c>.
/// </summary>
internal static class ConditionRules
{
    /// <summary>The out-of-combat limit for a non-lingering harmful condition, in ticks (CO 5.5).</summary>
    public const int OutOfCombatLimit = 20;

    /// <summary>
    /// Every rule of a record: a harmful condition has a duration; a tick is harmful; <c>oneOf</c> stands alone, only a
    /// hard condition denies both turn parts, and <c>turnPartGroup</c> is set exactly on a harmful major that denies a
    /// turn part; the intensity's caps fit its kind;
    /// each list's structure, agreement and <c>combatOnly</c> rule; the duration within the enemy-facing CO 5.3 band and
    /// the out-of-combat list within CO 5.5; then a hard record's downgrade, on it alone. <paramref name="at"/> is the
    /// record's path.
    /// </summary>
    public static ConditionProblem? CheckRecord(ConditionDefinition d, string at)
    {
        string duration = Member(at, "duration");
        string outOfCombat = Member(at, "outOfCombat");
        if (d.Polarity == ConditionPolarity.Harmful && d.Duration.IsEmpty)
        {
            return new(duration, "a harmful condition needs a duration: at least one term.");
        }

        if (d.Tick is not null && d.Polarity != ConditionPolarity.Harmful)
        {
            return new(Member(at, "tick"), "a tick deals damage; only a harmful condition ticks.");
        }

        return CheckDenies(d, at)
            ?? CheckIntensity(d.Intensity, Member(at, "intensity"))
            ?? CheckLinked(d, at)
            ?? CheckTerms(d, d.Duration, duration, at)
            ?? CheckTerms(d, d.OutOfCombat, outOfCombat, at)
            ?? CheckBand(d, d.Duration, duration, at, partyFacing: false)
            ?? CheckOutOfCombat(d, d.OutOfCombat, outOfCombat)
            ?? CheckDowngrade(d, at);
    }

    // M1-13a plan call 4: a linked onApply's parent is noRefresh, so a re-application never replaces the instance its
    // linked child is sustained by. That the child is a beneficial record with no duration terms is the rules
    // context's (cross-record).
    private static ConditionProblem? CheckLinked(ConditionDefinition d, string at)
    {
        if (d.Relations.IsDefault || d.Intensity.NoRefresh)
        {
            return null;
        }

        for (int j = 0; j < d.Relations.Length; j++)
        {
            if (d.Relations[j] is Relation.OnApply { Linked: true })
            {
                return new(
                    Member(Item(Member(at, "relations"), j), "linked"),
                    "a linked onApply's parent is noRefresh (intensity.noRefresh), so its child ends only with it (M1-13a plan call 4).");
            }
        }

        return null;
    }

    // M1-12b plan call 16 (CO 7.1, 12.3): a hard record names exactly one downgrade, an engineState one excepted, and no
    // other record names any. Checked after the duration and the bands, so their refusals keep their paths. That the
    // downgrade names a non-hard condition is the rules context's (cross-record).
    private static ConditionProblem? CheckDowngrade(ConditionDefinition d, string at)
    {
        string field = Member(Member(at, "boss"), "downgrade");
        if (d.IsHard && d.Downgrade is null && !d.HasTag(Conditions.EngineStateTag))
        {
            return new(field, "a hard condition needs a boss.downgrade, a non-hard condition id or \"none\": what it becomes on an Unyielding holder (CO 12.3).");
        }

        if (!d.IsHard && d.Downgrade is not null)
        {
            return new(field, "only a hard condition has a boss.downgrade (CO 12.3).");
        }

        return null;
    }

    /// <summary>
    /// The structure of <paramref name="terms"/> at <paramref name="at"/> for <paramref name="d"/>: each count at least 1,
    /// a grace within the cap, a fallback that is not <c>charges</c>, no term twice; a <c>decay</c> term needs a decay
    /// intensity and a <c>staged</c> term a staged one with the same stages; a <c>saveEnds</c> or <c>staged</c> term needs
    /// <c>combatOnly</c>. <paramref name="recordAt"/> is the record's path.
    /// </summary>
    public static ConditionProblem? CheckTerms(ConditionDefinition d, ImmutableArray<DurationTerm> terms, string at, string recordAt)
    {
        if (terms.IsDefault)
        {
            return new(at, "the duration is uninitialised.");
        }

        for (int k = 0; k < terms.Length; k++)
        {
            string termAt = Item(at, k);
            if (terms[k] is null)
            {
                return new(termAt, "a term is null.");
            }

            for (int j = 0; j < k; j++)
            {
                if (terms[j] == terms[k])
                {
                    return new(termAt, "the term appears twice.");
                }
            }

            if (CheckTerm(d, terms[k], termAt, recordAt, fallback: false) is { } broken)
            {
                return broken;
            }
        }

        return null;
    }

    // A term's shape (DurationTerm.CheckShape), then its agreement with the record.
    private static ConditionProblem? CheckTerm(ConditionDefinition d, DurationTerm term, string termAt, string recordAt, bool fallback) =>
        DurationTerm.CheckShape(term, termAt, fallback) ?? CheckAgreement(d, term, termAt, recordAt);

    // The record-dependent half of a term's rules, a charges fallback included: a decay term needs a decay intensity, a
    // staged term a staged one with the same stages, and a repeat save combatOnly.
    private static ConditionProblem? CheckAgreement(ConditionDefinition d, DurationTerm term, string termAt, string recordAt)
    {
        string key = Member(termAt, term.Tag);
        switch (term)
        {
            case DurationTerm.Charges c:
                return CheckAgreement(d, c.Fallback, Member(key, "fallback"), recordAt);
            case DurationTerm.Decay when d.Intensity.Kind != IntensityKind.Decay:
                return new(key, "a decay duration needs intensity kind decay.");
            case DurationTerm.Staged st when d.Intensity.Kind != IntensityKind.Staged || d.Intensity.Stages != st.Stages:
                return new(Member(key, "stages"), "a staged duration needs intensity kind staged with the same stages.");
        }

        // Out-of-combat repeat saves are D-23's: a repeat save lives only on a combatOnly condition, and
        // Conditions.Insert refuses to place one with no fight on.
        if (term is DurationTerm.SaveEnds or DurationTerm.Staged && !d.Flags.CombatOnly)
        {
            return new(key, "a saveEnds or staged duration needs combatOnly: out-of-combat repeat saves are not built (D-23).");
        }

        return null;
    }

    // CO 7.1 / 7.2 (M1-12b plan call 13): oneOf stands alone; only a hard condition denies both turn parts; a turn-part
    // major (turnPartGroup) is exactly a harmful major that denies something.
    private static ConditionProblem? CheckDenies(ConditionDefinition d, string at)
    {
        string denies = Member(at, "denies");
        string group = Member(Member(at, "flags"), "turnPartGroup");
        var x = d.Denies;
        if (x.OneOf && (x.Action || x.Bonus))
        {
            return new(Member(denies, "oneOf"), "oneOf denies whichever turn part is left; it is not combined with action or bonus.");
        }

        if (x.Action && x.Bonus && !d.IsHard)
        {
            return new(denies, "only a hard condition denies both the action and the bonus action (CO 7.1); a lockout is built from parts.");
        }

        bool deniesAny = x.Action || x.Bonus || x.OneOf;
        bool harmfulMajor = d.Polarity == ConditionPolarity.Harmful && d.Tier == ConditionTier.Major;
        if (d.Flags.TurnPartGroup && !(harmfulMajor && deniesAny))
        {
            return new(group, "turnPartGroup marks a turn-part major: a harmful major condition that denies a turn part (CO 7.2).");
        }

        if (harmfulMajor && deniesAny && !d.Flags.TurnPartGroup)
        {
            return new(group, "a harmful major condition that denies a turn part is a turn-part major and needs turnPartGroup (CO 7.2).");
        }

        // CO 7.1 / 20.1 (plan call 17): a lingering condition denies no turn part.
        if (deniesAny && (Lingering(d.Duration) || Lingering(d.OutOfCombat)))
        {
            return new(denies, "a lingering condition (untilRest, untilCamp) denies no turn part (CO 7.1).");
        }

        return null;
    }

    // An untilRest or untilCamp term, a charges fallback included.
    private static bool Lingering(ImmutableArray<DurationTerm> terms)
    {
        foreach (var term in terms)
        {
            if (term is DurationTerm.UntilRest or DurationTerm.UntilCamp
                or DurationTerm.Charges { Fallback: DurationTerm.UntilRest or DurationTerm.UntilCamp })
            {
                return true;
            }
        }

        return false;
    }

    private static ConditionProblem? CheckIntensity(Intensity i, string at)
    {
        if (!Enum.IsDefined(i.Kind))
        {
            return new(Member(at, "kind"), "unknown intensity kind.");
        }

        bool valued = i.Kind is IntensityKind.Valued or IntensityKind.Decay;
        if (i.ValueCap is { } v ? !valued || v < 1 : valued)
        {
            return new(Member(at, "valueCap"), "valueCap, at least 1, belongs to a valued or decay intensity, and only to one.");
        }

        if (i.LevelCap is { } l ? i.Kind != IntensityKind.Accumulating || l < 1 : i.Kind == IntensityKind.Accumulating)
        {
            return new(Member(at, "levelCap"), "levelCap, at least 1, belongs to an accumulating intensity, and only to one.");
        }

        if (i.Stages is { } s ? i.Kind != IntensityKind.Staged || s < 1 : i.Kind == IntensityKind.Staged)
        {
            return new(Member(at, "stages"), "stages, at least 1, belongs to a staged intensity, and only to one.");
        }

        return null;
    }

    /// <summary>
    /// The CO 5.3 band of <paramref name="d"/> on one side, term by term (a <c>charges</c> fallback against this band and
    /// the token band). Party-facing hard control is <c>turns:1</c> or a trigger with cap 1; a party-facing turn-part
    /// major is <c>turns:1</c>. Windows fit every band.
    /// </summary>
    public static ConditionProblem? CheckBand(
        ConditionDefinition d, ImmutableArray<DurationTerm> terms, string at, string recordAt, bool partyFacing)
    {
        var band = Band.For(d, partyFacing);
        for (int k = 0; k < terms.Length; k++)
        {
            if (CheckBandTerm(d, band, terms[k], Item(at, k), recordAt) is { } broken)
            {
                return broken;
            }
        }

        return null;
    }

    private static ConditionProblem? CheckBandTerm(ConditionDefinition d, Band band, DurationTerm term, string termAt, string recordAt)
    {
        string key = Member(termAt, term.Tag);
        string who = $"a {band.Name} condition";
        if (band.OnlyTurns && term is not (DurationTerm.Turns or DurationTerm.UntilSourceTurnStart or DurationTerm.UntilSourceTurnEnd))
        {
            return new(key, $"{who} lasts turns:{band.TurnsMax} (CO 5.3).");
        }

        switch (term)
        {
            case DurationTerm.Turns t when t.N > band.TurnsMax:
                return new(key, $"{who} lasts at most {band.TurnsMax} turns (CO 5.3).");
            case DurationTerm.SaveEnds or DurationTerm.Staged when !band.RepeatSaves:
                return new(key, $"{who} takes no repeat save (CO 5.3).");
            case DurationTerm.SaveEnds s when s.Cap > band.CapMax:
                return new(Member(key, "cap"), $"{who} has a cap of at most {band.CapMax} (CO 5.3).");
            case DurationTerm.Staged st when st.Cap > band.CapMax:
                return new(Member(key, "cap"), $"{who} has a cap of at most {band.CapMax} (CO 5.3).");
            case DurationTerm.TriggerEnd { Cap: null } when band.TriggerNeedsCap:
                return new(Member(key, "cap"), $"{who} needs a trigger cap (CO 5.3).");
            case DurationTerm.TriggerEnd { Cap: { } cap } when cap > band.CapMax:
                return new(Member(key, "cap"), $"{who} has a cap of at most {band.CapMax} (CO 5.3).");
            case DurationTerm.Sustained s when band.SustainedMax is { } max && s.Max > max:
                return new(Member(key, "max"), $"{who} is sustained for at most {max} turns (CO 5.3).");
            case DurationTerm.Decay when d.Intensity.ValueCap is { } cap && cap > band.TurnsMax:
                return new(Member(Member(recordAt, "intensity"), "valueCap"), $"{who} decays from at most {band.TurnsMax} (CO 5.1, 5.3).");
            case DurationTerm.UntilRest or DurationTerm.UntilCamp when !band.Lingering:
                return new(key, $"{who} is never lingering (CO 5.3).");
            case DurationTerm.Charges c:
                string fallbackAt = Member(key, "fallback");
                return CheckBandTerm(d, band, c.Fallback, fallbackAt, recordAt)
                    ?? (band.Name == Band.Token.Name ? null : CheckBandTerm(d, Band.Token, c.Fallback, fallbackAt, recordAt));
        }

        return null;
    }

    /// <summary>
    /// The CO 5.5 out-of-combat list: no repeat save (D-23), and for a harmful condition every count at most
    /// <see cref="OutOfCombatLimit"/> ticks (lingering terms are exempt).
    /// </summary>
    public static ConditionProblem? CheckOutOfCombat(ConditionDefinition d, ImmutableArray<DurationTerm> terms, string at)
    {
        int limit = d.Polarity == ConditionPolarity.Harmful ? OutOfCombatLimit : int.MaxValue;
        for (int k = 0; k < terms.Length; k++)
        {
            var term = terms[k] is DurationTerm.Charges c ? c.Fallback : terms[k];
            string key = terms[k] is DurationTerm.Charges
                ? Member(Member(Member(Item(at, k), "charges"), "fallback"), term.Tag)
                : Member(Item(at, k), term.Tag);
            string over = $"a harmful condition lasts at most {OutOfCombatLimit} ticks out of combat (CO 5.5).";
            switch (term)
            {
                case DurationTerm.SaveEnds or DurationTerm.Staged:
                    return new(key, "out-of-combat repeat saves are not built (D-23).");
                case DurationTerm.Turns t when t.N > limit:
                    return new(key, over);
                case DurationTerm.TriggerEnd { Cap: { } cap } when cap > limit:
                    return new(Member(key, "cap"), over);
                case DurationTerm.Sustained s when s.Max > limit:
                    return new(Member(key, "max"), over);
            }
        }

        return null;
    }

    // A side's band: the most turns, the most cap, whether repeat saves and lingering terms are allowed, whether a trigger
    // needs a cap, the most sustained turns (null: no bound), and whether only turns (and windows) are allowed.
    private sealed record Band(
        string Name, int TurnsMax, int CapMax, bool RepeatSaves, bool TriggerNeedsCap, bool Lingering, int? SustainedMax, bool OnlyTurns)
    {
        public static readonly Band Token = new("token", 3, 3, true, false, true, 3, false);

        public static Band For(ConditionDefinition d, bool partyFacing) => (d.Polarity, d.Tier) switch
        {
            (ConditionPolarity.Token, _) or (_, ConditionTier.Token) => Token,
            (ConditionPolarity.Beneficial, _) => new("beneficial", 10, 10, true, false, true, null, false),
            (_, ConditionTier.Minor) => new("minor", 3, 3, true, false, true, 3, false),
            (_, ConditionTier.Major) when partyFacing && d.Flags.TurnPartGroup =>
                new("party-facing turn-part major", 1, 1, false, true, false, 1, true),
            (_, ConditionTier.Major) => new("major", 2, 3, true, false, true, 3, false),
            (_, ConditionTier.Hard) when partyFacing => new("party-facing hard", 1, 1, false, true, false, 1, false),
            _ => new("hard", 1, 2, true, true, false, 2, false),
        };
    }
}
