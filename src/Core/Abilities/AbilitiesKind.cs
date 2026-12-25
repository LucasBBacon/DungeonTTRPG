using System;
using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Serialization;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Content;
using Dungeon.Core.Damage;
using Dungeon.Core.Stats;
using static Dungeon.Core.Content.ContentJson;

namespace Dungeon.Core.AbilityModel;

/// <summary>
/// The ability records, <c>abilities/abilities.json</c> (AB 6.1, 7.1, 7.3, 8.1; M1-11 plan call 1): content ids, strict JSON.
/// A record is <c>{id, kind, cost, pool?, target?, resolve?, damage?, effects?, reaction?, forcedMovement?, hook?, combatOnly?,
/// weaponAttack?, ability?, heal?}</c>.
/// <list type="bullet">
/// <item><c>kind</c>: <c>atWill</c>, <c>limited</c> or <c>reaction</c>; <c>passive</c>, <c>toggle</c> and <c>sustained</c> are reserved.</item>
/// <item><c>cost</c>: <c>action</c>, <c>attack</c> (M1-14a), <c>bonus</c>, <c>free</c>, <c>none</c>, <c>reaction</c> or <c>onHit</c> (M1-16b-2: no target) or <c>move:N</c> (N at least 1); <c>onEvent:&lt;id&gt;</c> (M2-04) is reserved.</item>
/// <item><c>pool</c>: <c>{id, count}</c>, count at least 1.</item>
/// <item><c>target</c>: <c>{shape: single, range, count?, who?}</c> (<c>who</c>: <c>any</c>, the default, <c>foe</c> or
/// <c>allyOrSelf</c>), <c>{shape: burst, radius, range?}</c>, <c>{shape: cone, length}</c> or <c>{shape: line, length}</c>,
/// each with <c>selective?</c>, or <c>{shape: self}</c> alone (M1-14a); required unless the kind is <c>reaction</c>, and absent for one.</item>
/// <item><c>resolve</c>: <c>{attack, trained}</c>, <c>{save, onSuccess: "none"}</c> (<c>half</c> is ruled (D-22) but not
/// yet built) or <c>{skill, against, scope?, trainedOnly?, sizeRule?}</c> (M1-14a; scope <c>target</c>, the default,
/// <c>hide</c> or <c>search</c>).</item>
/// <item><c>hook</c>: <c>none</c>, the default, <c>dash</c> or <c>rally</c> (M1-14a), <c>disengage</c> (M1-14b), <c>raise</c>
/// (M1-17f-1) or <c>onslaught</c> (M1-20b), never beside a resolve.</item>
/// <item><c>combatOnly</c>: a boolean, default false (M1-14a).</item>
/// <item><c>weaponAttack</c>: a boolean, default false (M1-16b-2 plan call 6): the roll, range and leading damage come
/// from the wielded weapon, so a single target writes no <c>range</c> (stored as 0). <c>ability</c>: <c>strength</c> or
/// <c>dexterity</c>, the declared roll ability, only beside <c>weaponAttack: true</c>. The rest of the shape is
/// <see cref="AbilityRules"/>'s.</item>
/// <item><c>damage</c>: <c>[{type, dice?: "NdS", flat?}]</c>. The type <c>weapon</c> (M1-20a-1; VG 6.5, Hew) is that of the
/// weapon that hit, on an <c>onHit</c> ability only.</item>
/// <item><c>heal</c>: <c>{kind: "healRecovery", permille: 1..1000}</c> (M1-20a-1; VG 7.2), on a self target, beside no damage
/// and no resolve.</item>
/// <item><c>effects</c>: each an effect or condition id, or for a condition <c>{condition, value?, duration?, worsen?}</c>
/// (M1-13a plan call 8) with at least one of the overrides; <c>duration</c> is a non-empty term list and <c>worsen</c> at
/// least 1. That the id names a condition, the band, the value cap and the limited-only rules are the rules context's.</item>
/// <item><c>forcedMovement</c>: <c>[{kind: push|pull|shift, squares: 1..3, verbSourced, techniquePush?}]</c> (M1-13b plan call 6), non-empty when present, never on a reaction;
/// <c>techniquePush</c>, default false (M1-20a-1), marks a Technique's push.</item>
/// <item><c>reaction</c>: <c>{trigger, bonus, policy?: {kind, filter?: "none"}}</c>, present exactly when the kind and the cost are <c>reaction</c>;
/// <c>trigger</c> is <c>attackRoll</c>, <c>ownSave</c>, <c>leaveZone</c> (M1-14b; the opportunity attack's policy carrier, written
/// with <c>weaponAttack: true</c> and no target, M1-16d-1 Task 5) or <c>allyAttackRoll</c> (an adjacent ally's attack roll,
/// AR 10.4 tier 2, pool-free; M1-17e); its shape rules are <see cref="AbilityRules"/>'s.</item>
/// </list>
/// The structural rules are <see cref="AbilityRules"/>, shared with code-built definitions. Pool and effect references
/// are checked when the rules context is built (<c>RulesContext.Create</c>).
/// </summary>
public sealed class AbilitiesKind : ContentKind
{
    /// <inheritdoc />
    public override string FileName => "abilities/abilities.json";

    /// <inheritdoc />
    public override string ArrayName => "abilities";

    /// <inheritdoc />
    public override bool IdsAreContentIds => true;

    /// <inheritdoc />
    public override ImmutableArray<ContentRecord> Read(ContentFile file)
    {
        var rows = Need(file, "$.abilities", ContentJson.Read<AbilitiesDto>(file).Abilities);
        var result = ImmutableArray.CreateBuilder<ContentRecord>(rows.Length);
        for (int i = 0; i < rows.Length; i++)
        {
            result.Add(ReadAbility(file, Item("$.abilities", i), Need(file, Item("$.abilities", i), rows[i])));
        }

        return result.MoveToImmutable();
    }

    private static AbilityDefinition ReadAbility(ContentFile file, string at, AbilityDto a)
    {
        string id = Id(file, Member(at, "id"), a.Id).Value;
        var kind = ParseLowerEnum<AbilityKind>(file, Member(at, "kind"), a.Kind);
        var cost = Cost(file, Member(at, "cost"), a.Cost);

        // A weapon attack (M1-16b-2 plan call 6): the declared ability belongs to one alone, and its range is the weapon's.
        bool weaponAttack = a.WeaponAttack ?? false;
        Ability? declared = a.Ability is null ? null : ParseLowerEnum<Ability>(file, Member(at, "ability"), a.Ability);
        if (declared is not null && !weaponAttack)
        {
            throw Fail(file, Member(at, "ability"), "ability declares a weapon attack's roll; it needs weaponAttack: true.");
        }

        var ability = new AbilityDefinition(
            file.Name,
            id,
            kind,
            cost,
            a.Pool is null ? null : Pool(file, Member(at, "pool"), a.Pool),
            a.Target is null ? null : Target(file, Member(at, "target"), a.Target, weaponAttack),
            a.Resolve is null ? null : ReadResolve(file, Member(at, "resolve"), a.Resolve),
            Damage(file, Member(at, "damage"), a.Damage),
            Effects(file, Member(at, "effects"), a.Effects),
            a.Reaction is null ? null : Reaction(file, Member(at, "reaction"), a.Reaction),
            Forced(file, Member(at, "forcedMovement"), a.ForcedMovement),
            a.Hook is null ? ActionHook.None : ParseLowerEnum<ActionHook>(file, Member(at, "hook"), a.Hook),
            a.CombatOnly ?? false,
            weaponAttack,
            declared,
            a.Heal is null ? null : Heal(file, Member(at, "heal"), a.Heal));

        // The structural rules (reserved kinds and costs, kind/cost/reaction-block agreement, the target's sizes) are
        // shared with code-built definitions, which RulesContext.Create checks the same way.
        return AbilityRules.Check(ability, at) is { } broken ? throw Fail(file, broken.Field, broken.Problem) : ability;
    }

    private static AbilityCost Cost(ContentFile file, string field, string? text)
    {
        string s = RuleString(file, field, text);
        switch (s)
        {
            case "action": return new AbilityCost(CostKind.Action);
            case "attack": return new AbilityCost(CostKind.Attack);
            case "bonus": return new AbilityCost(CostKind.Bonus);
            case "reaction": return new AbilityCost(CostKind.Reaction);
            case "free": return new AbilityCost(CostKind.Free);
            case "none": return new AbilityCost(CostKind.None);
            case "onHit": return new AbilityCost(CostKind.OnHit); // its shape: AbilityRules.CheckOnHit
        }

        if (s.StartsWith("move:", StringComparison.Ordinal))
        {
            string digits = s.Substring("move:".Length);
            if (ContentJson.Digits(digits, maxLength: 4) is int n && n >= 1)
            {
                return new AbilityCost(CostKind.Move, n);
            }

            throw Fail(file, field, $"\"{s}\" is not a movement cost; write move:N with N a whole number of at least 1.");
        }

        if (s.StartsWith("onEvent:", StringComparison.Ordinal) && s.Length > "onEvent:".Length)
        {
            return new AbilityCost(CostKind.OnEvent, 0, s.Substring("onEvent:".Length)); // reserved to M2-04; refused by AbilityRules
        }

        throw Fail(file, field, $"unknown cost \"{s}\"; the costs are action, attack, bonus, reaction, free, none, onHit and move:N.");
    }

    private static PoolUse Pool(ContentFile file, string at, PoolDto p)
    {
        string id = Id(file, Member(at, "id"), p.Id).Value;
        int count = Need(file, Member(at, "count"), p.Count);
        return new PoolUse(id, count); // a count below 1 is refused by AbilityRules
    }

    private static TargetSpec Target(ContentFile file, string at, TargetDto t, bool weaponAttack)
    {
        var shape = ParseLowerEnum<TargetShape>(file, Member(at, "shape"), t.Shape);
        bool selective = t.Selective ?? false;

        // who (M1-14a plan call 2) filters the units a single use names; the other shapes name none, so it is any there
        // (refused by AbilityRules otherwise).
        var who = t.Who is null ? TargetWho.Any : ParseLowerEnum<TargetWho>(file, Member(at, "who"), t.Who);
        switch (shape)
        {
            case TargetShape.Single:
                Forbid(file, at, "radius", t.Radius);
                Forbid(file, at, "length", t.Length);
                if (weaponAttack && t.Range is not null)
                {
                    throw Fail(file, Member(at, "range"), "a weapon attack's range comes from the weapon.");
                }

                int range = weaponAttack ? 0 : AtLeast(file, Member(at, "range"), Need(file, Member(at, "range"), t.Range), 0);
                int count = t.Count is null ? 1 : AtLeast(file, Member(at, "count"), t.Count.Value, 1);
                return new TargetSpec(shape, range, count, 0, selective, who);
            case TargetShape.Self:
                Forbid(file, at, "range", t.Range);
                Forbid(file, at, "count", t.Count);
                Forbid(file, at, "radius", t.Radius);
                Forbid(file, at, "length", t.Length);
                if (t.Selective is not null)
                {
                    throw Fail(file, Member(at, "selective"), "selective does not apply to this shape.");
                }

                return new TargetSpec(shape, 0, 0, 0, false, who);
            case TargetShape.Burst:
                Forbid(file, at, "length", t.Length);
                Forbid(file, at, "count", t.Count);
                int radius = AtLeast(file, Member(at, "radius"), Need(file, Member(at, "radius"), t.Radius), 1);
                int burstRange = t.Range is null ? 0 : AtLeast(file, Member(at, "range"), t.Range.Value, 0);
                return new TargetSpec(shape, burstRange, 0, radius, selective, who);
            default:
                Forbid(file, at, "radius", t.Radius);
                Forbid(file, at, "range", t.Range);
                Forbid(file, at, "count", t.Count);
                int length = AtLeast(file, Member(at, "length"), Need(file, Member(at, "length"), t.Length), 1);
                return new TargetSpec(shape, 0, 0, length, selective, who);
        }
    }

    private static ResolveSpec ReadResolve(ContentFile file, string at, ResolveDto r)
    {
        int forms = (r.Attack is null ? 0 : 1) + (r.Save is null ? 0 : 1) + (r.Skill is null ? 0 : 1);
        if (forms != 1)
        {
            throw Fail(file, at, "a resolve has exactly one of attack, save and skill.");
        }

        // The skill contest's fields (M1-14a plan call 2) belong to a skill alone.
        if (r.Skill is null)
        {
            foreach (var (name, present) in new[]
            {
                ("against", r.Against is not null), ("scope", r.Scope is not null),
                ("trainedOnly", r.TrainedOnly is not null), ("sizeRule", r.SizeRule is not null),
            })
            {
                if (present)
                {
                    throw Fail(file, Member(at, name), $"{name} belongs to a skill contest.");
                }
            }
        }
        else
        {
            var skill = ParseLowerEnum<Skill>(file, Member(at, "skill"), r.Skill);
            var against = ParseLowerEnum<Defence>(file, Member(at, "against"), r.Against);
            if (r.Trained is not null)
            {
                throw Fail(file, Member(at, "trained"), "trained belongs to an attack; a skill contest has trainedOnly.");
            }

            if (r.OnSuccess is not null)
            {
                throw Fail(file, Member(at, "onSuccess"), "onSuccess belongs to a save.");
            }

            var scope = r.Scope is null ? SkillScope.Target : ParseLowerEnum<SkillScope>(file, Member(at, "scope"), r.Scope);
            return new SkillResolve(skill, against, scope, r.TrainedOnly ?? false, r.SizeRule ?? false);
        }

        if (r.Attack is not null)
        {
            var ability = ParseLowerEnum<Ability>(file, Member(at, "attack"), r.Attack);
            bool trained = Need(file, Member(at, "trained"), r.Trained);
            if (r.OnSuccess is not null)
            {
                throw Fail(file, Member(at, "onSuccess"), "onSuccess belongs to a save.");
            }

            return new AttackResolve(new AttackSpec(ability, trained));
        }

        var save = ParseLowerEnum<Save>(file, Member(at, "save"), r.Save);
        if (r.Trained is not null)
        {
            throw Fail(file, Member(at, "trained"), "trained belongs to an attack.");
        }

        // onSuccess: half is ruled (D-22, M1-11 rulings record 1) and built in the D-22 step; written to the canonical
        // form only when not none (lead's call).
        string onSuccess = RuleString(file, Member(at, "onSuccess"), r.OnSuccess);
        if (onSuccess == "half")
        {
            throw Fail(file, Member(at, "onSuccess"), "\"half\" is ruled (D-22) but not yet built; a save supports onSuccess \"none\" only.");
        }

        return onSuccess == "none"
            ? new SaveResolve(save)
            : throw Fail(file, Member(at, "onSuccess"), $"unknown onSuccess \"{onSuccess}\"; a save supports \"none\".");
    }

    private static ImmutableArray<DamagePart> Damage(ContentFile file, string field, DamageDto?[]? items)
    {
        if (items is null)
        {
            return ImmutableArray<DamagePart>.Empty;
        }

        var result = ImmutableArray.CreateBuilder<DamagePart>(items.Length);
        for (int i = 0; i < items.Length; i++)
        {
            string at = Item(field, i);
            var d = Need(file, at, items[i]);

            // "weapon" (M1-20a-1; VG 6.5) is no DamageType: the part is marked, and takes its type from the weapon that hit.
            bool fromWeapon = d.Type == "weapon";
            var type = fromWeapon ? default : ParseLowerEnum<DamageType>(file, Member(at, "type"), d.Type);
            if (d.Dice is null && d.Flat is null)
            {
                throw Fail(file, at, "a damage part has dice, a flat amount, or both.");
            }

            int dice = 0;
            int sides = 0;
            if (d.Dice is not null)
            {
                (dice, sides) = ContentJson.Dice(file, Member(at, "dice"), d.Dice);
            }

            result.Add(new DamagePart(type, dice, sides, d.Flat ?? 0, FromWeapon: fromWeapon));
        }

        // The preview's exactness bound (plan call 14): a part past it names its field, the whole list names the list.
        var parts = result.MoveToImmutable();
        if (AbilityUse.CheckPreviewable(parts) is { } bad)
        {
            throw Fail(file, bad.Part < 0 ? field : Member(Item(field, bad.Part), bad.Field), bad.Problem);
        }

        return parts;
    }

    // heal (M1-20a-1; VG 7.2): both members are required; the values and the shape are AbilityRules'.
    private static HealSpec Heal(ContentFile file, string at, HealDto h) => new(
        ParseLowerEnum<HealKind>(file, Member(at, "kind"), h.Kind),
        Need(file, Member(at, "permille"), h.Permille));

    private static ImmutableArray<AbilityEffect> Effects(ContentFile file, string field, EffectDto?[]? items)
    {
        if (items is null)
        {
            return ImmutableArray<AbilityEffect>.Empty;
        }

        var result = ImmutableArray.CreateBuilder<AbilityEffect>(items.Length);
        for (int i = 0; i < items.Length; i++)
        {
            string at = Item(field, i);
            var entry = Need(file, at, items[i]);
            if (entry.Object is not { } o)
            {
                result.Add(new AbilityEffect(Id(file, at, entry.Id).Value));
                continue;
            }

            // The object form names a condition and overrides something; with no override, write the id as a string.
            string id = Id(file, Member(at, "condition"), o.Condition).Value;
            if (o.Value is null && o.Duration is null && o.Worsen is null)
            {
                throw Fail(file, at, "an object entry overrides a value, a duration or a worsen; with none, write the id as a string.");
            }

            int worsen = o.Worsen is { } w ? AtLeast(file, Member(at, "worsen"), w, 1) : 0;
            result.Add(new AbilityEffect(id, o.Value, ConditionsKind.OverrideTerms(file, Member(at, "duration"), o.Duration), worsen));
        }

        return result.MoveToImmutable();
    }

    // forcedMovement (M1-13b plan call 6): absent is empty; a present list is non-empty, and each part has a kind other
    // than drag, squares 1 to 3, a verbSourced and an optional techniquePush. The ordering, mixing, sum, techniquePush and
    // reaction rules are AbilityRules'.
    private static ImmutableArray<ForcedPart> Forced(ContentFile file, string field, ForcedDto?[]? items)
    {
        if (items is null)
        {
            return ImmutableArray<ForcedPart>.Empty;
        }

        if (items.Length == 0)
        {
            throw Fail(file, field, "the list is empty; leave the field out for no forced movement.");
        }

        var result = ImmutableArray.CreateBuilder<ForcedPart>(items.Length);
        for (int j = 0; j < items.Length; j++)
        {
            string at = Item(field, j);
            var p = Need(file, at, items[j]);
            var kind = ParseLowerEnum<ForcedKind>(file, Member(at, "kind"), p.Kind);
            if (kind == ForcedKind.Drag)
            {
                throw Fail(file, Member(at, "kind"), "\"drag\" is made by the grapple and is not valid in data; the kinds are push, pull and shift.");
            }

            int squares = Need(file, Member(at, "squares"), p.Squares);
            if (squares is < 1 or > 3)
            {
                throw Fail(file, Member(at, "squares"), "the value is 1 to 3.");
            }

            bool verbSourced = Need(file, Member(at, "verbSourced"), p.VerbSourced);
            result.Add(new ForcedPart(kind, squares, verbSourced, p.TechniquePush ?? false));
        }

        return result.MoveToImmutable();
    }

    private static ReactionSpec Reaction(ContentFile file, string at, ReactionDto r)
    {
        var trigger = ParseLowerEnum<ReactionTrigger>(file, Member(at, "trigger"), r.Trigger);
        int bonus = Need(file, Member(at, "bonus"), r.Bonus);
        ReactionMode? policy = null;
        if (r.Policy is { } p)
        {
            string pat = Member(at, "policy");
            policy = ParseLowerEnum<ReactionMode>(file, Member(pat, "kind"), p.Kind);
            if (p.Filter is not null && RuleString(file, Member(pat, "filter"), p.Filter) != "none")
            {
                throw Fail(file, Member(pat, "filter"), "reaction filters other than \"none\" arrive with M1-22.");
            }
        }

        return new ReactionSpec(trigger, bonus, policy);
    }

    private static void Forbid(ContentFile file, string at, string name, int? value)
    {
        if (value is not null)
        {
            throw Fail(file, Member(at, name), $"{name} does not apply to this shape.");
        }
    }

    private static int AtLeast(ContentFile file, string field, int value, int min) =>
        value >= min ? value : throw Fail(file, field, $"the value is at least {min}.");

    private static ContentLoadException Fail(ContentFile file, string field, string problem) => new(file.Name, field, problem);

    private sealed class AbilitiesDto
    {
        [JsonPropertyName("abilities")] public AbilityDto?[]? Abilities { get; set; }
    }

    private sealed class AbilityDto
    {
        [JsonPropertyName("id")] public string? Id { get; set; }
        [JsonPropertyName("kind")] public string? Kind { get; set; }
        [JsonPropertyName("cost")] public string? Cost { get; set; }
        [JsonPropertyName("pool")] public PoolDto? Pool { get; set; }
        [JsonPropertyName("target")] public TargetDto? Target { get; set; }
        [JsonPropertyName("resolve")] public ResolveDto? Resolve { get; set; }
        [JsonPropertyName("damage")] public DamageDto?[]? Damage { get; set; }
        [JsonPropertyName("effects")] public EffectDto?[]? Effects { get; set; }
        [JsonPropertyName("reaction")] public ReactionDto? Reaction { get; set; }
        [JsonPropertyName("forcedMovement")] public ForcedDto?[]? ForcedMovement { get; set; }
        [JsonPropertyName("hook")] public string? Hook { get; set; }
        [JsonPropertyName("combatOnly")] public bool? CombatOnly { get; set; }
        [JsonPropertyName("weaponAttack")] public bool? WeaponAttack { get; set; }
        [JsonPropertyName("ability")] public string? Ability { get; set; }
        [JsonPropertyName("heal")] public HealDto? Heal { get; set; }
    }

    private sealed class HealDto
    {
        [JsonPropertyName("kind")] public string? Kind { get; set; }
        [JsonPropertyName("permille")] public int? Permille { get; set; }
    }

    private sealed class ForcedDto
    {
        [JsonPropertyName("kind")] public string? Kind { get; set; }
        [JsonPropertyName("squares")] public int? Squares { get; set; }
        [JsonPropertyName("verbSourced")] public bool? VerbSourced { get; set; }
        [JsonPropertyName("techniquePush")] public bool? TechniquePush { get; set; }
    }

    private sealed class PoolDto
    {
        [JsonPropertyName("id")] public string? Id { get; set; }
        [JsonPropertyName("count")] public int? Count { get; set; }
    }

    private sealed class TargetDto
    {
        [JsonPropertyName("shape")] public string? Shape { get; set; }
        [JsonPropertyName("range")] public int? Range { get; set; }
        [JsonPropertyName("count")] public int? Count { get; set; }
        [JsonPropertyName("radius")] public int? Radius { get; set; }
        [JsonPropertyName("length")] public int? Length { get; set; }
        [JsonPropertyName("selective")] public bool? Selective { get; set; }
        [JsonPropertyName("who")] public string? Who { get; set; }
    }

    private sealed class ResolveDto
    {
        [JsonPropertyName("attack")] public string? Attack { get; set; }
        [JsonPropertyName("trained")] public bool? Trained { get; set; }
        [JsonPropertyName("save")] public string? Save { get; set; }
        [JsonPropertyName("onSuccess")] public string? OnSuccess { get; set; }
        [JsonPropertyName("skill")] public string? Skill { get; set; }
        [JsonPropertyName("against")] public string? Against { get; set; }
        [JsonPropertyName("scope")] public string? Scope { get; set; }
        [JsonPropertyName("trainedOnly")] public bool? TrainedOnly { get; set; }
        [JsonPropertyName("sizeRule")] public bool? SizeRule { get; set; }
    }

    private sealed class DamageDto
    {
        [JsonPropertyName("type")] public string? Type { get; set; }
        [JsonPropertyName("dice")] public string? Dice { get; set; }
        [JsonPropertyName("flat")] public int? Flat { get; set; }
    }

    // An effects entry: an id string, or the object form (M1-13a plan call 8).
    [JsonConverter(typeof(EffectConverter))]
    private sealed class EffectDto
    {
        public string? Id { get; init; }

        public EffectObjectDto? Object { get; init; }
    }

    private sealed class EffectObjectDto
    {
        [JsonPropertyName("condition")] public string? Condition { get; set; }
        [JsonPropertyName("value")] public int? Value { get; set; }
        [JsonPropertyName("duration")] public ConditionsKind.TermDto?[]? Duration { get; set; }
        [JsonPropertyName("worsen")] public int? Worsen { get; set; }
    }

    // A string reads as an id, an object as the object form with the same strict options; anything else is refused.
    // The object is read by a nested deserialisation, whose failures carry a path relative to the entry: they are
    // rethrown without one, so the reader names the entry and the message names the member.
    private sealed class EffectConverter : JsonConverter<EffectDto>
    {
        public override EffectDto? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            switch (reader.TokenType)
            {
                case JsonTokenType.String:
                    return new EffectDto { Id = reader.GetString() };
                case JsonTokenType.StartObject:
                    try
                    {
                        return new EffectDto
                        {
                            Object = JsonSerializer.Deserialize<EffectObjectDto>(ref reader, options)
                                ?? throw new JsonException("an effect entry is an id or an object."),
                        };
                    }
                    catch (JsonException ex) when (ex.Path is not null)
                    {
                        throw new JsonException($"in the effect entry, at {ex.Path}: {ex.Message}");
                    }

                default:
                    throw new JsonException("an effect entry is an id string or {condition, value?, duration?, worsen?}.");
            }
        }

        public override void Write(Utf8JsonWriter writer, EffectDto value, JsonSerializerOptions options) =>
            throw new NotSupportedException("Content is read, never written.");
    }

    private sealed class ReactionDto
    {
        [JsonPropertyName("trigger")] public string? Trigger { get; set; }
        [JsonPropertyName("bonus")] public int? Bonus { get; set; }
        [JsonPropertyName("policy")] public PolicyDto? Policy { get; set; }
    }

    private sealed class PolicyDto
    {
        [JsonPropertyName("kind")] public string? Kind { get; set; }
        [JsonPropertyName("filter")] public string? Filter { get; set; }
    }
}
