using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.ClassModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Content;
using Dungeon.Core.Items;
using Dungeon.Core.MonsterModel;
using static Dungeon.Core.Content.ContentJson;

namespace Dungeon.Core.Effects;

// The class shares its name with its namespace, and this class has a member of that name.
using CoreConditions = Dungeon.Core.Conditions.Conditions;

/// <summary>
/// What the fold queries and the engine read the effect rules from: the effect definitions of the content, and the code
/// registries (derived numbers, roll targets, flags, rule events and hooks; M1-07 plan call 5). Building one checks every
/// reference the content makes into the registries, so a misspelt id fails at startup with the file and field named
/// (MAIN 6.5), never in play. The condition table (M1-12a plan calls 3 and 5) is the content's condition records plus
/// the core definitions (<see cref="CoreConditions.CoreDefinitions"/>); each condition contributes a synthesised
/// <see cref="EffectSourceKind.Condition"/> effect definition with its id, modifiers and triggers, so the folds and the
/// trigger dispatch read a condition instance as any other.
/// </summary>
public sealed class RulesContext
{
    // The conditions only the engine grants (CO 7.2; M1-12b plan call 10): Steeled, Unyielding and composure, whose
    // core definition arrives with the guards (plan call 15).
    private static readonly ImmutableArray<string> EngineGrants = [CoreConditions.SteeledId, CoreConditions.UnyieldingId, CoreConditions.ComposedId];

    // Every array is ordinal by id, for binary search (DS4).
    private readonly ImmutableArray<EffectDefinition> _definitions;
    private readonly ImmutableArray<ConditionDefinition> _conditions;
    private readonly ImmutableArray<DerivedNumber> _numbers;
    private readonly ImmutableArray<string> _rollTargets;
    private readonly ImmutableArray<string> _flagTargets;
    private readonly ImmutableArray<string> _flags;
    private readonly ImmutableArray<RuleEvent> _events;
    private readonly ImmutableArray<PoolDefinition> _pools;
    private readonly ImmutableArray<AbilityDefinition> _abilities;
    private readonly ImmutableArray<ItemDefinition> _items;
    private readonly ImmutableArray<FamilyDefinition> _families;
    private readonly ImmutableArray<VerbDefinition> _verbs;
    private readonly ImmutableArray<PropertyDefinition> _properties;
    private readonly ImmutableArray<ArmourVerbDefinition> _armourVerbs;
    private readonly ImmutableArray<ClassDefinition> _classes;
    private readonly ImmutableArray<OptionDefinition> _options;
    private readonly ImmutableArray<EmpowerLine> _empowerLines;

    // The abilities of the options that name verb.empower, ordinal (M1-20e).
    private readonly ImmutableArray<string> _empowers;
    private readonly ImmutableArray<string> _momentumOptions;
    private readonly ImmutableArray<StanceDefinition> _stances;
    private readonly ImmutableArray<SubclassDefinition> _subclasses;
    private readonly ImmutableArray<TalentDefinition> _talents;

    // Ordinal by kit id; FindKitOf looks them up by class.
    private readonly ImmutableArray<KitDefinition> _kits;
    private readonly ImmutableArray<MonsterDefinition> _monsters;

    // The ids any condition's implies names, ordinal, each once (M1-13a plan call 5: implied-only records).
    private readonly ImmutableArray<string> _implied;

    // The test and tuning seams (M1-16b-2 plan call 1), one record so a new seam is one field here and one With method.
    // Rules, never state: no digest or save carries them.
    private sealed record Seams(
        ImmutableArray<GridPos> StopShortSquares,
        ImmutableArray<UnitId> UntrainedUnits,
        int AttacksPerAction,
        int ActionsPerTurn,
        WeaponsTuning Weapons,
        ImmutableArray<MonsterAttackProfile> MonsterProfiles,
        ImmutableArray<UnitArmourTraining> ArmourTrainings,
        ImmutableArray<MonsterArmour> MonsterArmours);

    private readonly Seams _seams;

    // Keep in step with the copy constructor below: a field added here is copied there too.
    private RulesContext(
        ImmutableArray<EffectDefinition> definitions,
        ImmutableArray<ConditionDefinition> conditions,
        ImmutableArray<DerivedNumber> numbers,
        ImmutableArray<string> rollTargets,
        ImmutableArray<string> flags,
        ImmutableArray<RuleEvent> events,
        HookRegistry hooks,
        ImmutableArray<PoolDefinition> pools,
        ImmutableArray<AbilityDefinition> abilities,
        InventoryTuning inventory,
        ArmourTuning armour,
        ImmutableArray<ItemDefinition> items,
        ImmutableArray<FamilyDefinition> families,
        WeaponsTuning weapons,
        ImmutableArray<VerbDefinition> verbs,
        ImmutableArray<PropertyDefinition> properties,
        ImmutableArray<ArmourVerbDefinition> armourVerbs,
        ImmutableArray<ClassDefinition> classes,
        ImmutableArray<OptionDefinition> options,
        ImmutableArray<EmpowerLine> empowerLines,
        ImmutableArray<StanceDefinition> stances,
        ImmutableArray<SubclassDefinition> subclasses,
        ImmutableArray<TalentDefinition> talents,
        ImmutableArray<KitDefinition> kits,
        ImmutableArray<MonsterDefinition> monsters,
        MonsterTuning? monsterTuning)
    {
        _conditions = conditions;
        _definitions = SortedDefinitions(definitions, conditions);
        _numbers = numbers;
        _rollTargets = rollTargets;
        _flagTargets = SortedIds(Flags.Targets, nameof(Flags.Targets));
        _flags = flags;
        _events = events;
        Hooks = hooks;
        _pools = pools;
        _abilities = abilities;
        Inventory = inventory;
        Armour = armour;
        _items = items;
        _families = families;
        _verbs = verbs;
        _properties = properties;
        _armourVerbs = armourVerbs;
        _classes = classes;
        _options = options;
        _empowerLines = empowerLines;
        _empowers = [.. options.Where(o => o.Names(ClassEffectKinds.Empower)).Select(o => o.Ability).Distinct().Order(StringComparer.Ordinal)];
        _momentumOptions =
            [.. options.Where(o => o.RankCategory == RankCategory.Core && (o.Names(ClassEffectKinds.Empower) || o.Names(ClassEffectKinds.Push)))
                .Select(o => o.Ability).Distinct().Order(StringComparer.Ordinal)];
        _stances = stances;
        _subclasses = subclasses;
        _talents = talents;
        _kits = kits;
        _monsters = monsters;
        MonsterTuning = monsterTuning;
        _implied = ImpliedIds(conditions);
        _seams = new Seams(ImmutableArray<GridPos>.Empty, ImmutableArray<UnitId>.Empty, 1, 1, weapons, ImmutableArray<MonsterAttackProfile>.Empty,
            ImmutableArray<UnitArmourTraining>.Empty, ImmutableArray<MonsterArmour>.Empty);
    }

    // A copy of other with the seams replaced (M1-13b plan call 9). Every table is taken as built, so
    // nothing is sorted, synthesised or validated again. Keep in step with the constructor above: every field it sets is
    // copied here.
    private RulesContext(RulesContext other, Seams seams)
    {
        _definitions = other._definitions;
        _conditions = other._conditions;
        _numbers = other._numbers;
        _rollTargets = other._rollTargets;
        _flagTargets = other._flagTargets;
        _flags = other._flags;
        _events = other._events;
        Hooks = other.Hooks;
        _pools = other._pools;
        _abilities = other._abilities;
        Inventory = other.Inventory;
        Armour = other.Armour;
        _items = other._items;
        _families = other._families;
        _verbs = other._verbs;
        _properties = other._properties;
        _armourVerbs = other._armourVerbs;
        _classes = other._classes;
        _options = other._options;
        _empowerLines = other._empowerLines;
        _empowers = other._empowers;
        _momentumOptions = other._momentumOptions;
        _stances = other._stances;
        _subclasses = other._subclasses;
        _talents = other._talents;
        _kits = other._kits;
        _monsters = other._monsters;
        MonsterTuning = other.MonsterTuning;
        _implied = other._implied;
        _seams = seams;
    }

    /// <summary>
    /// No effect definitions, the core condition definitions, the core registries and no pools. The engine runs with it
    /// when no rules are given.
    /// </summary>
    public static RulesContext Empty { get; } = new(
        ImmutableArray<EffectDefinition>.Empty,
        CoreConditions.CoreDefinitions,
        SortedNumbers(DerivedNumbers.Core),
        SortedIds(RollTargets.Core, "rollTargets"),
        SortedIds(Flags.Core, "flags"),
        SortedEvents(RuleEvents.Core),
        HookRegistry.Core,
        ImmutableArray<PoolDefinition>.Empty,
        ImmutableArray<AbilityDefinition>.Empty,
        InventoryTuning.Default,
        ArmourTuning.Default,
        ImmutableArray<ItemDefinition>.Empty,
        ImmutableArray<FamilyDefinition>.Empty,
        WeaponsTuning.Default,
        ImmutableArray<VerbDefinition>.Empty,
        ImmutableArray<PropertyDefinition>.Empty,
        ImmutableArray<ArmourVerbDefinition>.Empty,
        ImmutableArray<ClassDefinition>.Empty,
        ImmutableArray<OptionDefinition>.Empty,
        ImmutableArray<EmpowerLine>.Empty,
        ImmutableArray<StanceDefinition>.Empty,
        ImmutableArray<SubclassDefinition>.Empty,
        ImmutableArray<TalentDefinition>.Empty,
        ImmutableArray<KitDefinition>.Empty,
        ImmutableArray<MonsterDefinition>.Empty,
        monsterTuning: null);

    /// <summary>
    /// The content files <see cref="Create"/> builds the rules from, in ordinal order: the read set of a static check that builds
    /// them. A record type that <see cref="Create"/> starts to read adds its file here.
    /// </summary>
    public static ImmutableArray<string> ContentFiles { get; } =
        [
            "abilities/abilities.json",
            ClassesKind.File,
            EmpowerKind.File,
            KitsKind.File,
            OptionsKind.File,
            PoolsKind.File,
            StancesKind.File,
            SubclassesKind.File,
            TalentsKind.File,
            "conditions/conditions.json",
            "effects/effects.json",
            ArmourKind.File,
            ArmourVerbsKind.File,
            FamiliesKind.File,
            InventoryKind.File,
            ItemsKind.File,
            PropertiesKind.File,
            VerbsKind.File,
            WeaponsKind.File,
            MonstersKind.File,
            MonsterTuningKind.File,
        ];

    /// <summary>
    /// Builds the context for <paramref name="content"/>'s effect definitions. Each registry defaults to its core
    /// table (<see cref="DerivedNumbers.Core"/>, <see cref="RollTargets.Core"/>, <see cref="RuleEvents.Core"/>,
    /// <see cref="HookRegistry.Core"/>, <see cref="Flags.Core"/>); tests pass their own. The pool table (M1-10 plan
    /// call 7) is the content's class pool records, each holding its maximum for a unit whose class lists it or whose
    /// picks spend it, and 0 for any other (<see cref="Classes.PoolMax"/>), plus the fixture <paramref name="pools"/>,
    /// ordinal by id. Throws <see cref="ContentLoadException"/> naming the definition's file and path when an <c>add</c>, <c>halve</c> or
    /// <c>zero</c> target names no derived number, a <c>halve</c> or <c>zero</c> targets a number whose rule is not
    /// <see cref="NumberRule.Speed"/>, a <c>rollMode</c> target names no roll target, a <c>flag</c> target is not one of
    /// <see cref="Flags.Targets"/> or its flag names no registered flag, a trigger's <c>on</c> names no event, or an
    /// action names no registered hook, or a <c>unitDied</c> trigger gives an effect <c>"to": "subject"</c> (the subject
    /// has been removed). Throws <see cref="ArgumentException"/> if a registry repeats an id, or a derived
    /// number has no base, has a cap but is not an <see cref="NumberRule.AbilityScore"/> number, or has a floor but is an
    /// <see cref="NumberRule.AbilityScore"/> or <see cref="NumberRule.Speed"/> number, or a fixture pool is null, has an
    /// id that is not a content id, an undefined refill tag or no maximum, or repeats the id of a fixture or content pool.
    /// The ability table (M1-11 Task 3) is the content's ability records plus the code-built <paramref name="abilities"/>,
    /// ordinal by id; <see cref="ArgumentException"/> if a definition is null or an id repeats, and
    /// <see cref="ContentLoadException"/> naming the definition's file and path when a pool or an effect it names does not exist.
    /// Conditions (M1-12a plan call 3): <see cref="ContentLoadException"/> naming the file and path when a condition's id is
    /// also an effect's or a core definition's, its modifiers or triggers break the rules above, or a <c>charges.on</c> or
    /// <c>trigger.event</c> of its terms names no rule event. Condition routing (M1-12b plan call 10): an ability's
    /// <c>effects</c> entry or any trigger's <c>applyEffect</c> naming an engine grant (<c>cond.steeled</c>,
    /// <c>cond.unyielding</c>, <c>cond.composed</c>: "engine grants only (CO 7.2)"); a hard condition in a
    /// <c>combatStarted</c> trigger's <c>applyEffect</c> (M1-12a ruling 4); and a hard condition in the <c>effects</c> of
    /// a reaction or of an ability whose cost spends no limited pool (CO 7.1: a pool whose refill is not
    /// <see cref="RefillTag.Turn"/>). Unyielding's downgrade (M1-12b plan call 16): a <c>boss.downgrade</c> naming no
    /// condition, a hard condition or an engine grant. Relations (M1-12b plan call 17): an <c>implies</c> id naming no
    /// condition, a core definition or a condition that implies anything; a relation partner naming no condition or an
    /// engine grant; a one-sided <c>cancel</c>; a <c>suppress</c> of Steeled, Unyielding, composure or an
    /// <c>engineState</c> record, or two records suppressing each other; an <c>onApply</c> or <c>onEnd</c> applying a
    /// hard condition, closing a cycle, or with a duration override outside the applied condition's band or a value
    /// outside its intensity. Incapacitation (M1-13a plan calls 5 and 7): a record implying one that sets the
    /// <c>incapacitated</c> flag that does not deny both the action and the bonus action; a record named by any
    /// <c>implies</c> named by an ability's <c>effects</c>, a trigger's <c>applyEffect</c>, an <c>onApply</c>,
    /// <c>onEnd</c> or <c>transform</c>, a <c>boss.downgrade</c> or a staged <c>then</c>, or carrying a <c>when</c> gate on
    /// a modifier; and <c>cond.grappling</c> named anywhere but in an <c>onApply</c> of <c>cond.grappled</c>.
    /// Items (M1-15a plan call 1): the item table is the content's item records plus the fixture <paramref name="items"/>,
    /// ordinal by id; <see cref="ArgumentException"/> if a fixture item is null or breaks <see cref="ItemRules.Check"/>
    /// against <see cref="Inventory"/>, an item id repeats, or a fixture item's <see cref="ItemDefinition.Properties"/>
    /// names no property record (M1-16e-1 Task 3).
    /// </summary>
    public static RulesContext Create(
        ContentSet content,
        ImmutableArray<DerivedNumber>? numbers = null,
        ImmutableArray<string>? rollTargets = null,
        ImmutableArray<RuleEvent>? events = null,
        HookRegistry? hooks = null,
        ImmutableArray<string>? flags = null,
        ImmutableArray<PoolDefinition>? pools = null,
        ImmutableArray<AbilityDefinition>? abilities = null,
        ImmutableArray<ItemDefinition>? items = null)
    {
        ArgumentNullException.ThrowIfNull(content);
        CheckConditionIds(content);
        var inventory = content.Find<InventoryTuning>(InventoryTuning.RecordId) ?? InventoryTuning.Default;
        var context = new RulesContext(
            content.All<EffectDefinition>(),
            SortedConditions(content.All<ConditionDefinition>()),
            SortedNumbers(numbers ?? DerivedNumbers.Core),
            SortedIds(rollTargets ?? RollTargets.Core, nameof(rollTargets)),
            SortedIds(flags ?? Flags.Core, nameof(flags)),
            SortedEvents(events ?? RuleEvents.Core),
            hooks ?? HookRegistry.Core,
            SortedPools(content.All<PoolRecord>(), pools ?? ImmutableArray<PoolDefinition>.Empty),
            SortedAbilities(content.All<AbilityDefinition>(), abilities ?? ImmutableArray<AbilityDefinition>.Empty),
            inventory,
            content.Find<ArmourTuning>(ArmourTuning.RecordId) ?? ArmourTuning.Default,
            SortedItems(content.All<ItemDefinition>(), items ?? ImmutableArray<ItemDefinition>.Empty, inventory),
            content.All<FamilyDefinition>(),
            content.Find<WeaponsTuning>(WeaponsTuning.RecordId) ?? WeaponsTuning.Default,
            content.All<VerbDefinition>(),
            content.All<PropertyDefinition>(),
            content.All<ArmourVerbDefinition>(),
            content.All<ClassDefinition>(),
            content.All<OptionDefinition>(),
            content.All<EmpowerLine>(),
            content.All<StanceDefinition>(),
            content.All<SubclassDefinition>(),
            content.All<TalentDefinition>(),
            content.All<KitDefinition>(),
            content.All<MonsterDefinition>(),
            content.Find<MonsterTuning>(MonsterTuning.RecordId));
        context.CheckFixtureProperties(items ?? ImmutableArray<ItemDefinition>.Empty);
        context.Validate(content);
        return context;
    }

    // A fixture item's property ids each name a property record (M1-16e-1 Task 3); content items are the loader's.
    private void CheckFixtureProperties(ImmutableArray<ItemDefinition> fixtures)
    {
        foreach (var item in fixtures)
        {
            foreach (string id in item.Properties)
            {
                if (FindProperty(id) is null)
                {
                    throw new ArgumentException($"Item \"{item.Id}\" names the unknown property \"{id}\".", nameof(fixtures));
                }
            }
        }
    }

    /// <summary>
    /// The stop-short test seam (M1-13b plan call 9): squares a forced move stops before, with reason
    /// <see cref="StopShortReason.Hazard"/> (CO 20.2 "M1 pushes and drags stop before hazard and terrain squares").
    /// Internal and data-only: no tile, map, content or save carries it. Empty unless set by
    /// <see cref="WithStopShortSquares"/>.
    /// </summary>
    internal ImmutableArray<GridPos> StopShortSquares => _seams.StopShortSquares;

    /// <summary>This context with <see cref="StopShortSquares"/> set to <paramref name="squares"/> (a default array reads as empty).</summary>
    internal RulesContext WithStopShortSquares(ImmutableArray<GridPos> squares) =>
        new(this, _seams with { StopShortSquares = squares.IsDefault ? ImmutableArray<GridPos>.Empty : squares });

    /// <summary>
    /// The training test seam (M1-16b-1 WA-17, ruling 2): units that are untrained in every weapon family. Internal and
    /// data-only: rules, never state, so no digest or save carries it. Empty unless set by <see cref="WithUntrainedUnits"/>.
    /// It outranks the unit's class, which <see cref="Items.Training.IsTrained"/> reads since M1-19b; M1-22 brings the
    /// monsters' data.
    /// </summary>
    internal ImmutableArray<UnitId> UntrainedUnits => _seams.UntrainedUnits;

    /// <summary>This context with <see cref="UntrainedUnits"/> set to <paramref name="units"/> (a default array reads as empty).</summary>
    internal RulesContext WithUntrainedUnits(ImmutableArray<UnitId> units) =>
        new(this, _seams with { UntrainedUnits = units.IsDefault ? ImmutableArray<UnitId>.Empty : units });

    /// <summary>
    /// The armour and shield training seam (M1-17b lead's call 5; AR 7.2): each listed unit's armour training and shield
    /// training, sorted by unit, each unit once. It outranks the unit's class, which
    /// <see cref="Items.Armour.TrainingOf"/> reads since M1-19b; a unit neither listed nor of a class is trained in heavy
    /// armour and shields. Separate from the weapon seam <see cref="UntrainedUnits"/>. Internal and
    /// data-only: rules, never state, so no digest or save carries it. Empty unless set by
    /// <see cref="WithArmourTraining"/>; M1-22 brings the monsters' data.
    /// </summary>
    internal ImmutableArray<UnitArmourTraining> ArmourTrainings => _seams.ArmourTrainings;

    /// <summary>
    /// This context with <see cref="ArmourTrainings"/> set to <paramref name="entries"/> (a default array reads as empty).
    /// Throws <see cref="ArgumentException"/> unless no entry is null, each entry's armour training is a defined value, and
    /// the entries are sorted by unit with each unit once.
    /// </summary>
    internal RulesContext WithArmourTraining(ImmutableArray<UnitArmourTraining> entries)
    {
        entries = entries.IsDefault ? ImmutableArray<UnitArmourTraining>.Empty : entries;
        for (int i = 0; i < entries.Length; i++)
        {
            var entry = entries[i] ?? throw new ArgumentException($"Entry {i} is null.", nameof(entries));
            if (entry.Armour is < ArmourTraining.None or > ArmourTraining.Heavy)
            {
                throw new ArgumentException($"Entry {i} ({entry.Unit.Value}) has the undefined armour training {(int)entry.Armour}.", nameof(entries));
            }

            if (i > 0 && entries[i - 1] is { } before && before.Unit.Value >= entry.Unit.Value)
            {
                throw new ArgumentException(
                    $"Entry {i} ({entry.Unit.Value}) is not after ({before.Unit.Value}): entries are sorted by unit, each unit once.",
                    nameof(entries));
            }
        }

        return new(this, _seams with { ArmourTrainings = entries });
    }

    /// <summary>
    /// The attacks one Attack action makes (M1-16b-2 WA-38): a test seam, 1 by default. Read only by
    /// <c>Turns.AttacksPerAction</c>; M2-04 (Extra Attack, level 5) replaces it with data.
    /// </summary>
    internal int AttacksPerActionSeam => _seams.AttacksPerAction;

    /// <summary>This context with <see cref="AttacksPerActionSeam"/> set to <paramref name="n"/>, 1 to <see cref="TurnBudget.MaxAttacksPerAction"/>.</summary>
    internal RulesContext WithAttacksPerAction(int n) =>
        n < 1 || n > TurnBudget.MaxAttacksPerAction
            ? throw new ArgumentOutOfRangeException(nameof(n), n, $"Attacks per action run 1 to {TurnBudget.MaxAttacksPerAction}.")
            : new(this, _seams with { AttacksPerAction = n });

    /// <summary>
    /// The actions a unit has each turn before any extra action (M1-16b-2 WA-38): a test seam, 1 by default. Read only by
    /// <c>Turns.ActionsPerTurn</c>, which adds <see cref="TurnBudget.ExtraActions"/> (Onslaught; M1-20b plan call 3).
    /// </summary>
    internal int ActionsPerTurnSeam => _seams.ActionsPerTurn;

    /// <summary>This context with <see cref="ActionsPerTurnSeam"/> set to <paramref name="n"/>, 1 to <see cref="TurnBudget.MaxActionsPerTurn"/>.</summary>
    internal RulesContext WithActionsPerTurn(int n) =>
        n < 1 || n > TurnBudget.MaxActionsPerTurn
            ? throw new ArgumentOutOfRangeException(nameof(n), n, $"Actions per turn run 1 to {TurnBudget.MaxActionsPerTurn}.")
            : new(this, _seams with { ActionsPerTurn = n });

    /// <summary>
    /// This context with <see cref="Weapons"/> replaced by <paramref name="tuning"/> (a test seam, e.g. Precision switched
    /// on). Throws <see cref="ArgumentException"/> when a weapon attack's stored damage no longer fits the derived-part
    /// bound under the new Exploit dice or monster row dice (final review RC-1).
    /// </summary>
    internal RulesContext WithWeaponsTuning(WeaponsTuning tuning) => Rechecked(new(this, _seams with { Weapons = tuning }), nameof(tuning));

    /// <summary>
    /// The monster-attack profiles (M1-16b-2 ruling 1, WA-14, lead's call 13): what each (unit, ability) monster attack is
    /// made with, sorted by unit, then ordinal by ability id, each pair once. A test seam, empty by default; M1-22 fills
    /// it from monster data. Rules, never state: no digest or save carries it, so a fixture replay uses the same rules.
    /// </summary>
    internal ImmutableArray<MonsterAttackProfile> MonsterProfiles => _seams.MonsterProfiles;

    /// <summary>
    /// This context with <see cref="MonsterProfiles"/> set to <paramref name="profiles"/> (a default array reads as empty).
    /// Throws <see cref="ArgumentException"/> unless the profiles are sorted by (unit, ordinal ability id) with no pair
    /// twice, each names an ability of this context that is a <c>weaponAttack</c>, and an item profile's record declares
    /// its roll ability (so <c>act.attack</c> never has one) and its item's family resolves; and unless every weapon
    /// attack's stored damage still fits the derived-part bound behind the profiles' dice (final review RC-1).
    /// </summary>
    internal RulesContext WithMonsterProfiles(ImmutableArray<MonsterAttackProfile> profiles)
    {
        profiles = profiles.IsDefault ? ImmutableArray<MonsterAttackProfile>.Empty : profiles;
        for (int i = 0; i < profiles.Length; i++)
        {
            var profile = profiles[i] ?? throw new ArgumentException($"Profile {i} is null.", nameof(profiles));
            if (i > 0)
            {
                var before = profiles[i - 1];
                int order = before.Unit.Value != profile.Unit.Value
                    ? before.Unit.Value.CompareTo(profile.Unit.Value)
                    : string.CompareOrdinal(before.AbilityId, profile.AbilityId);
                if (order >= 0)
                {
                    throw new ArgumentException(
                        $"Profile {i} ({profile.Unit.Value}, {profile.AbilityId}) is not after ({before.Unit.Value}, {before.AbilityId}): "
                        + "profiles are sorted by unit, then ordinal by ability, each pair once.",
                        nameof(profiles));
                }
            }

            var ability = FindAbility(profile.AbilityId);
            if (ability is not { WeaponAttack: true })
            {
                throw new ArgumentException($"Profile {i} names {profile.AbilityId}, which is not a weaponAttack ability.", nameof(profiles));
            }

            if (profile.Item is { } item)
            {
                if (ability.DeclaredAbility is null)
                {
                    throw new ArgumentException(
                        $"Profile {i} gives {profile.AbilityId} an item, but the record declares no roll ability.", nameof(profiles));
                }

                if (FindFamily(item.Family) is null)
                {
                    throw new ArgumentException($"Profile {i}'s item {item.Id} names the unknown family {item.Family}.", nameof(profiles));
                }
            }
        }

        return Rechecked(new(this, _seams with { MonsterProfiles = profiles }), nameof(profiles));
    }

    /// <summary>
    /// The monster and natural armour seam (M1-17b lead's call 10; AR 12.1): each listed unit's worn armour or natural
    /// offset and its shield, sorted by unit, each unit once. Keyed by unit, never faction; an entry decides alone, and a
    /// unit not listed reads its inventory. A test seam, empty by default; M1-22 fills it from monster data. Rules, never
    /// state: no digest or save carries it.
    /// </summary>
    internal ImmutableArray<MonsterArmour> MonsterArmours => _seams.MonsterArmours;

    /// <summary>
    /// This context with <see cref="MonsterArmours"/> set to <paramref name="entries"/> (a default array reads as empty).
    /// Throws <see cref="ArgumentException"/> naming the entry unless no entry is null, the entries are sorted by unit with
    /// each unit once, no entry has both worn armour and a natural offset, the worn item has an armour sub-record and the
    /// shield a shield sub-record, each given item's family resolves, and the offset is from
    /// <see cref="Items.Armour.NaturalOffsetMin"/> to <see cref="Items.Armour.NaturalOffsetMax"/>.
    /// </summary>
    internal RulesContext WithMonsterArmour(ImmutableArray<MonsterArmour> entries)
    {
        entries = entries.IsDefault ? ImmutableArray<MonsterArmour>.Empty : entries;
        for (int i = 0; i < entries.Length; i++)
        {
            var entry = entries[i] ?? throw new ArgumentException($"Entry {i} is null.", nameof(entries));
            if (i > 0 && entries[i - 1] is { } before && before.Unit.Value >= entry.Unit.Value)
            {
                throw new ArgumentException(
                    $"Entry {i} ({entry.Unit.Value}) is not after ({before.Unit.Value}): entries are sorted by unit, each unit once.",
                    nameof(entries));
            }

            if (entry.Worn is not null && entry.NaturalOffset is not null)
            {
                throw new ArgumentException(
                    $"Entry {i} ({entry.Unit.Value}) has both worn armour {entry.Worn.Id} and a natural offset: at most one.", nameof(entries));
            }

            if (entry.Worn is { } worn)
            {
                if (worn.Armour is null)
                {
                    throw new ArgumentException($"Entry {i} ({entry.Unit.Value}) wears {worn.Id}, which is not armour.", nameof(entries));
                }

                if (FindFamily(worn.Family) is null)
                {
                    throw new ArgumentException($"Entry {i}'s worn {worn.Id} names the unknown family {worn.Family}.", nameof(entries));
                }
            }

            if (entry.Shield is { } shield)
            {
                if (shield.Shield is null)
                {
                    throw new ArgumentException($"Entry {i} ({entry.Unit.Value}) holds {shield.Id} as a shield, which is not a shield.", nameof(entries));
                }

                if (FindFamily(shield.Family) is null)
                {
                    throw new ArgumentException($"Entry {i}'s shield {shield.Id} names the unknown family {shield.Family}.", nameof(entries));
                }
            }

            if (entry.NaturalOffset is int offset && (offset < Items.Armour.NaturalOffsetMin || offset > Items.Armour.NaturalOffsetMax))
            {
                throw new ArgumentException(
                    $"Entry {i} ({entry.Unit.Value}) has the natural offset {offset}, outside "
                    + $"{Items.Armour.NaturalOffsetMin} to {Items.Armour.NaturalOffsetMax} (AR 12.1).",
                    nameof(entries));
            }
        }

        return new(this, _seams with { MonsterArmours = entries });
    }

    // Final review RC-1: a seam that changes the derived dice (the profiles, or the tuning's Exploit dice and row dice)
    // checks the derived-part bound again, so no seam lets WeaponAttack.Plan build unpreviewable parts.
    private static RulesContext Rechecked(RulesContext next, string paramName)
    {
        foreach (var ability in next._abilities)
        {
            if (next.DerivedBoundMessage(ability) is { } problem)
            {
                throw new ArgumentException($"The weapon attack {ability.Id}: {problem}", paramName);
            }
        }

        return next;
    }

    // The derived-part bound (M1-16b-2 plan call 8, lead's call 4, WA-53; final review RC-1): null when every part list
    // WeaponAttack.Plan can build for the ability in this context passes AbilityUse.CheckPreviewable; else the problem.
    private string? DerivedBoundMessage(AbilityDefinition ability)
    {
        if (!ability.WeaponAttack
            || WeaponAttack.DerivedBoundProblem(ability, DerivedDice(ability.Id), Weapons.ExploitDiceByBand) is not { } problem)
        {
            return null;
        }

        string flat = problem.Flat.ToString("+0;-0", CultureInfo.InvariantCulture);
        return $"the stored parts exceed the preview bound behind the weapon part {problem.Die}{flat} and {problem.ExploitDice} "
            + "Exploit dice this context can build (lead's call 4; final review RC-1).";
    }

    // Every part 0 die a weapon attack of abilityId can build here (final review RC-1): the unarmed strike's none; each
    // item's weapon dice and versatile dice, which Exploit can follow (melee, reach, throw or launcher); the shield bash
    // dice, which Exploit cannot follow (M1-17d-2); each family's improvised dice, which it cannot (an improvised blow or
    // the haft); and one die per monster profile of abilityId at
    // each row die level, as a minion too (MonsterWeapons.Die or NaturalDie), which Exploit can follow for an item.
    private ImmutableArray<DerivedDie> DerivedDice(string abilityId)
    {
        var dice = ImmutableArray.CreateBuilder<DerivedDie>();
        void Add(WeaponDice die, bool exploit)
        {
            var derived = new DerivedDie(die, exploit);
            if (!dice.Contains(derived))
            {
                dice.Add(derived);
            }
        }

        Add(new WeaponDice(0, 0), false);
        foreach (var item in _items)
        {
            if (item.Weapon is { } weapon)
            {
                foreach (var die in weapon.Dice)
                {
                    Add(die, true);
                }

                if (weapon.VersatileDice is { } versatile)
                {
                    Add(versatile, true);
                }
            }

            if (item.Shield?.Bash is { } bash)
            {
                foreach (var die in bash.Dice)
                {
                    Add(die, false);
                }
            }
        }

        foreach (var family in _families)
        {
            if (family.Improvised is { } improvised)
            {
                foreach (var die in improvised.Dice)
                {
                    Add(die, false);
                }
            }
        }

        // The row die changes only at a row's level, so level 0 and each row's level reach every row die.
        var levels = ImmutableArray.CreateBuilder<int>();
        levels.Add(0);
        foreach (var row in Weapons.MonsterRowDie)
        {
            if (row.FromLevel > 0)
            {
                levels.Add(row.FromLevel);
            }
        }

        foreach (var profile in _seams.MonsterProfiles)
        {
            if (!string.Equals(profile.AbilityId, abilityId, StringComparison.Ordinal))
            {
                continue;
            }

            foreach (int level in levels)
            {
                if (profile.Item is { Weapon: { } block })
                {
                    AddMonsterDie(MonsterWeapons.Die(Weapons, block, level, false, false), true);
                    AddMonsterDie(MonsterWeapons.Die(Weapons, block, level, false, true), true);
                }
                else
                {
                    AddMonsterDie(MonsterWeapons.NaturalDie(Weapons, level, false), false);
                }
            }
        }

        return dice.ToImmutable();

        // A monster's one die, and its minion die when the sides have one (SmallerDie throws for the rest, as Source would).
        void AddMonsterDie(int sides, bool exploit)
        {
            Add(new WeaponDice(1, sides), exploit);
            if (WeaponDice.IsWeaponSides(sides))
            {
                Add(new WeaponDice(1, MonsterWeapons.SmallerDie(sides)), exploit);
            }
        }
    }

    /// <summary>The profile of <paramref name="unit"/>'s attack <paramref name="abilityId"/>, or null if there is none.</summary>
    internal MonsterAttackProfile? MonsterProfile(UnitId unit, string abilityId)
    {
        foreach (var profile in _seams.MonsterProfiles)
        {
            if (profile.Unit == unit && string.Equals(profile.AbilityId, abilityId, StringComparison.Ordinal))
            {
                return profile;
            }
        }

        return null;
    }

    /// <summary>The <see cref="MonsterArmours"/> entry for <paramref name="unit"/>, or null if there is none.</summary>
    internal MonsterArmour? MonsterArmourOf(UnitId unit)
    {
        foreach (var entry in _seams.MonsterArmours)
        {
            if (entry.Unit == unit)
            {
                return entry;
            }
        }

        return null;
    }

    /// <summary>The effect definition <paramref name="id"/>. Throws <see cref="ArgumentException"/> if there is none.</summary>
    public EffectDefinition Definition(string id) =>
        Find(_definitions, id, d => d.Id) ?? throw new ArgumentException($"No effect definition \"{id}\".", nameof(id));

    /// <summary>The condition <paramref name="id"/>. Throws <see cref="ArgumentException"/> if there is none.</summary>
    public ConditionDefinition Condition(string id) =>
        FindCondition(id) ?? throw new ArgumentException($"No condition definition \"{id}\".", nameof(id));

    /// <summary>The condition table: the content's condition records and the core definitions, ordinal by id.</summary>
    public ImmutableArray<ConditionDefinition> Conditions => _conditions;

    /// <summary>The ability <paramref name="id"/>. Throws <see cref="ArgumentException"/> if there is none.</summary>
    public AbilityDefinition Ability(string id) =>
        Find(_abilities, id, a => a.Id) ?? throw new ArgumentException($"No ability \"{id}\".", nameof(id));

    /// <summary>The ability table, ordinal by id.</summary>
    public ImmutableArray<AbilityDefinition> Abilities => _abilities;

    /// <summary>The inventory tuning: the loaded <c>items/inventory.json</c>, else <see cref="InventoryTuning.Default"/> (ITEMS 5.1).</summary>
    public InventoryTuning Inventory { get; }

    /// <summary>
    /// The armour tuning: the loaded <c>items/armour.json</c>, else <see cref="ArmourTuning.Default"/> (AR 16.2). Read by
    /// <see cref="Items.Armour.PartsOf"/> since M1-17b, and by the requirement queries (<see cref="Items.Armour.LoadOf"/>,
    /// <see cref="Items.Armour.ClatterOf"/>, <see cref="Items.Armour.IsStiff"/>) since M1-17c.
    /// </summary>
    public ArmourTuning Armour { get; }

    /// <summary>The weapon tuning: the loaded <c>items/weapons.json</c>, else <see cref="WeaponsTuning.Default"/> (W 20.2).</summary>
    public WeaponsTuning Weapons => _seams.Weapons;

    /// <summary>
    /// The monster tuning: the loaded <c>monsters/tuning.json</c> (ENM 6.2, 10.1, 13.3), or null without the file.
    /// </summary>
    public MonsterTuning? MonsterTuning { get; }

    /// <summary>The monster record <paramref name="id"/> of <c>monsters/monsters.json</c> (ENM 5.1), or null if there is none.</summary>
    public MonsterDefinition? FindMonster(string id) => Find(_monsters, id, m => m.Id);

    /// <summary>The item record <paramref name="id"/> (content or fixture), or null if there is none.</summary>
    public ItemDefinition? FindItem(string id) => Find(_items, id, i => i.Id);

    /// <summary>The item family <paramref name="id"/>, or null if there is none.</summary>
    public FamilyDefinition? FindFamily(string id) => Find(_families, id, f => f.Id);

    /// <summary>The verb record <paramref name="id"/> (W 7.1), or null if there is none.</summary>
    public VerbDefinition? FindVerb(string id) => Find(_verbs, id, v => v.Id);

    /// <summary>
    /// The armour verb record <paramref name="id"/> of <c>items/averbs.json</c> (AR 16.1), or null; read by
    /// <see cref="Items.Armour.VerbStatus"/> since M1-17c.
    /// </summary>
    public ArmourVerbDefinition? FindArmourVerb(string id) => Find(_armourVerbs, id, a => a.Id);

    /// <summary>The class record <paramref name="id"/> of <c>classes/classes.json</c> (CL 12.1), or null if there is none.</summary>
    public ClassDefinition? FindClass(string id) => Find(_classes, id, c => c.Id);

    /// <summary>
    /// The starting kit of the class <paramref name="classId"/> (<c>classes/kits.json</c>, SK 9.1), or null if it has none. The
    /// loader refuses a second kit for a class. Throws <see cref="ArgumentNullException"/> on null.
    /// </summary>
    public KitDefinition? FindKitOf(string classId)
    {
        ArgumentNullException.ThrowIfNull(classId);
        foreach (var kit in _kits)
        {
            if (string.Equals(kit.ClassId, classId, StringComparison.Ordinal))
            {
                return kit;
            }
        }

        return null;
    }

    /// <summary>The class option record <paramref name="id"/> of <c>classes/options.json</c> (VG 13.1), or null if there is none.</summary>
    public OptionDefinition? FindOption(string id) => Find(_options, id, o => o.Id);

    /// <summary>The Empower line of the verb <paramref name="verbId"/>, of <c>classes/empower.json</c> (VG 6.6), or null if it has none.</summary>
    public EmpowerLine? FindEmpowerLine(string verbId) => Find(_empowerLines, verbId, l => l.VerbId);

    /// <summary>
    /// Whether <paramref name="abilityId"/> is a class's Empower (M1-20e; VG 6.5): the ability of an option that names
    /// <see cref="ClassEffectKinds.Empower"/>. No id is written in the code.
    /// </summary>
    public bool IsEmpower(string abilityId) => _empowers.Contains(abilityId, StringComparer.Ordinal);

    /// <summary>
    /// Whether <paramref name="abilityId"/> is one of the two options Momentum is about, Press and Empower (M1-20f; VG 6.7): the
    /// ability of a core option that names <see cref="ClassEffectKinds.Empower"/> or <see cref="ClassEffectKinds.Push"/>. Hew
    /// names neither. No id is written in the code.
    /// </summary>
    public bool IsMomentumOption(string abilityId) => _momentumOptions.Contains(abilityId, StringComparer.Ordinal);

    /// <summary>
    /// Whether what <paramref name="unit"/>'s class has given it by its level names <paramref name="kind"/> (M1-20f, M1-21b): a
    /// feature of the class or of the unit's subclass, or one of its talents. False for a unit without a class and for a class
    /// that has no record; otherwise it throws as <see cref="Classes.Picks"/> does for a pick the class does not offer.
    /// </summary>
    public bool HasFeatureKind(Unit unit, string kind)
    {
        ArgumentNullException.ThrowIfNull(unit);
        return FeaturesOf(unit).Any(f => f.EffectKinds.Contains(kind, StringComparer.Ordinal))
            || (unit.Class is { } held && FindClass(held.Id) is not null
                && Classes.Picks(this, unit).Talents.Any(t => t.EffectKinds.Contains(kind, StringComparer.Ordinal)));
    }

    /// <summary>
    /// The features <paramref name="unit"/> has by its level (M1-21e): its class's in record order, then its subclass's. None for a
    /// unit without a class and for a class that has no record; otherwise it throws as <see cref="Classes.Picks"/> does for a pick
    /// the class does not offer.
    /// </summary>
    internal IEnumerable<ClassFeature> FeaturesOf(Unit unit)
    {
        ArgumentNullException.ThrowIfNull(unit);
        if (unit.Class is not { } held || FindClass(held.Id) is not { } record)
        {
            return [];
        }

        int level = unit.Stats.Level;
        return record.Features.Where(f => f.Level <= level).Concat(Classes.Picks(this, unit).FeaturesBy(level));
    }

    /// <summary>The stance record <paramref name="id"/> of <c>classes/stances.json</c> (VG 7.4), or null if there is none.</summary>
    public StanceDefinition? FindStance(string id) => Find(_stances, id, s => s.Id);

    /// <summary>The subclass record <paramref name="id"/> of <c>classes/subclasses.json</c> (VG 8.1), or null if there is none.</summary>
    public SubclassDefinition? FindSubclass(string id) => Find(_subclasses, id, s => s.Id);

    /// <summary>The talent record <paramref name="id"/> of <c>classes/talents.json</c> (VG 7.6), or null if there is none.</summary>
    public TalentDefinition? FindTalent(string id) => Find(_talents, id, t => t.Id);

    /// <summary>The verb records of <c>items/verbs.json</c>, ordinal by id; data only in M1-16a.</summary>
    public ImmutableArray<VerbDefinition> Verbs => _verbs;

    /// <summary>The property record <paramref name="id"/> of <c>items/properties.json</c> (W 18), or null if there is none.</summary>
    public PropertyDefinition? FindProperty(string id) => Find(_properties, id, p => p.Id);

    /// <summary>The derived number <paramref name="id"/>. Throws <see cref="ArgumentException"/> if there is none.</summary>
    public DerivedNumber Number(string id) =>
        Find(_numbers, id, n => n.Id) ?? throw new ArgumentException($"No derived number \"{id}\".", nameof(id));

    /// <summary>The pool <paramref name="id"/>. Throws <see cref="ArgumentException"/> if there is none.</summary>
    public PoolDefinition Pool(string id) =>
        FindPool(id) ?? throw new ArgumentException($"No pool \"{id}\".", nameof(id));

    /// <summary>The pool table, ordinal by id.</summary>
    public ImmutableArray<PoolDefinition> Pools => _pools;

    /// <summary>True if <paramref name="id"/> is a registered roll target.</summary>
    public bool IsRollTarget(string id) => Contains(_rollTargets, id);

    /// <summary>True if <paramref name="target"/> is a flag target and <paramref name="name"/> a registered flag.</summary>
    public bool IsFlag(string target, string name) => Contains(_flagTargets, target) && Contains(_flags, name);

    /// <summary>The condition <paramref name="id"/>, or null if there is none.</summary>
    internal ConditionDefinition? FindCondition(string id) => Find(_conditions, id, c => c.Id);

    /// <summary>
    /// The first term of <paramref name="terms"/> (a fallback included) whose <c>charges.on</c> or <c>trigger.event</c>
    /// names no registered rule event, as a problem at its path under <paramref name="at"/>; null if there is none.
    /// </summary>
    internal ConditionProblem? CheckTermEvents(ImmutableArray<DurationTerm> terms, string at)
    {
        for (int k = 0; k < terms.Length; k++)
        {
            string termAt = Item(at, k);
            var term = terms[k];
            if (term is DurationTerm.Charges charges)
            {
                if (Find(_events, charges.On, e => e.Id) is null)
                {
                    return new(Member(Member(termAt, "charges"), "on"), $"\"{charges.On}\" names no rule event.");
                }

                term = charges.Fallback;
                termAt = Member(Member(termAt, "charges"), "fallback");
            }

            if (term is DurationTerm.TriggerEnd trigger && Find(_events, trigger.Event, e => e.Id) is null)
            {
                return new(Member(Member(termAt, "trigger"), "event"), $"\"{trigger.Event}\" names no rule event.");
            }
        }

        return null;
    }

    /// <summary>The ability <paramref name="id"/>, or null if there is none.</summary>
    internal AbilityDefinition? FindAbility(string id) => Find(_abilities, id, a => a.Id);

    /// <summary>The pool <paramref name="id"/>, or null if there is none.</summary>
    internal PoolDefinition? FindPool(string id) => Find(_pools, id, p => p.Id);

    /// <summary>The hooks content may name.</summary>
    internal HookRegistry Hooks { get; }

    /// <summary>The registered rule events <paramref name="e"/> raises, ordinal by id (most often none or one).</summary>
    internal ImmutableArray<RuleEvent> EventsRaisedBy(GameEvent e)
    {
        var raised = ImmutableArray<RuleEvent>.Empty;
        foreach (var ruleEvent in _events)
        {
            if (ruleEvent.EventType == e.GetType())
            {
                raised = raised.Add(ruleEvent);
            }
        }

        return raised;
    }

    private void Validate(ContentSet content)
    {
        foreach (string file in content.KindFiles)
        {
            var records = content.RecordsIn(file);
            for (int i = 0; i < records.Length; i++)
            {
                if (records[i] is EffectDefinition definition)
                {
                    ValidateDefinition(definition, Item("$.effects", i));
                }
                else if (records[i] is ConditionDefinition condition)
                {
                    ValidateCondition(condition, Item("$.conditions", i));
                }
            }
        }

        // Content abilities name their JSON path by file position; code-built ones by id.
        foreach (var ability in _abilities)
        {
            ValidateAbility(content, ability);
        }
    }

    private void ValidateAbility(ContentSet content, AbilityDefinition ability)
    {
        int index = IndexIn(content, ability);
        string at = index >= 0 ? Item("$.abilities", index) : $"$.abilities[{ability.Id}]";

        // The loader's structural rules, for code-built definitions too (M1-11 final review C5).
        if (AbilityRules.Check(ability, at) is { } broken)
        {
            throw new ContentLoadException(ability.File, broken.Field, broken.Problem);
        }

        if (ability.Pool is { } use)
        {
            string poolAt = Member(Member(at, "pool"), "id");
            var pool = FindPool(use.PoolId)
                ?? throw new ContentLoadException(ability.File, poolAt, $"\"{use.PoolId}\" names no pool.");

            // An extra action is a camp spend, so AB 6.4's one a turn holds for every record of the hook (M1-20b plan call 5).
            if (ability.Hook == ActionHook.Onslaught && pool.Refill != RefillTag.Camp)
            {
                throw new ContentLoadException(
                    ability.File, poolAt, $"\"{use.PoolId}\" is no camp pool; an extra action is a camp spend (VG 7.3).");
            }
        }

        // The preview's exactness bound (plan call 14), for code-built definitions too.
        if (AbilityUse.CheckPreviewable(ability.Damage) is { } bad)
        {
            string damage = Member(at, "damage");
            throw new ContentLoadException(
                ability.File, bad.Part < 0 ? damage : Member(Item(damage, bad.Part), bad.Field), bad.Problem);
        }

        // A weapon attack's stored parts behind every derived part this context can build (final review RC-1).
        if (DerivedBoundMessage(ability) is { } derived)
        {
            throw new ContentLoadException(ability.File, Member(at, "damage"), derived);
        }

        bool limited = IsLimited(ability);
        for (int e = 0; e < ability.Effects.Length; e++)
        {
            var effect = ability.Effects[e] ?? throw new ContentLoadException(ability.File, Item(Member(at, "effects"), e), "the entry is null.");
            string id = effect.Id;
            string field = Item(Member(at, "effects"), e);
            if (EngineGrants.Contains(id))
            {
                throw new ContentLoadException(ability.File, field, EngineGrantOnly(id));
            }

            if (Restricted(id) is { } restricted)
            {
                throw new ContentLoadException(ability.File, field, restricted);
            }

            if (Find(_definitions, id, d => d.Id) is null)
            {
                throw new ContentLoadException(ability.File, field, $"\"{id}\" names no effect.");
            }

            var condition = FindCondition(id);

            // M1-16e-3 (lead's call 15): an onHit save gates condition records only, so the charge's save has no plain
            // Effects.Apply branch. The record is what counts: a condition-kind definition with no record is refused too.
            if (condition is null && ability.Cost.Kind == CostKind.OnHit && ability.Resolve is SaveResolve)
            {
                throw new ContentLoadException(ability.File, field, $"\"{id}\" is not a condition record; an onHit save gates conditions only.");
            }

            // CO 7.1: no hard condition from an at-will or a reaction. M1-23's cooldowns widen "limited" later.
            if (condition is { IsHard: true } && !limited)
            {
                throw new ContentLoadException(
                    ability.File,
                    field,
                    $"\"{id}\" is a hard condition; it comes only from an ability that spends a limited pool, never from an at-will or a reaction (CO 7.1).");
            }

            if (CheckEffectOverrides(ability, effect, condition, limited, field) is { } overrideProblem)
            {
                throw new ContentLoadException(ability.File, overrideProblem.Field, overrideProblem.Message);
            }
        }

        // CO 18.4: Grappled with Prone in one ability is limited ("on cooldown" once M1-23 builds cooldowns).
        if (!limited && Applies(ability, CoreConditions.GrappledId) && Applies(ability, CoreConditions.ProneId))
        {
            throw new ContentLoadException(
                ability.File,
                Member(at, "effects"),
                $"an ability applying both \"{CoreConditions.GrappledId}\" and \"{CoreConditions.ProneId}\" is limited: it spends a limited pool and is no reaction (CO 18.4).");
        }
    }

    // M1-13a plan call 8 (CO 20.1): an entry's overrides. Only a condition takes them; the value is within its intensity,
    // the duration within its band (enemy-facing here: an ability is held by either side, so the party-facing band is
    // the PartyFacing guard's at insert, as for a relation's override), and a worsen only on a limited ability.
    private ConditionProblem? CheckEffectOverrides(
        AbilityDefinition ability, AbilityEffect effect, ConditionDefinition? condition, bool limited, string field)
    {
        if (!effect.HasOverrides)
        {
            return null;
        }

        if (condition is null)
        {
            return new(
                Member(field, "condition"),
                $"\"{effect.Id}\" names no condition; an entry with a value, a duration or a worsen applies a condition (M1-13a plan call 8).");
        }

        if (effect.Value is { } v && CoreConditions.ValueProblem(condition, v) is { } valueProblem)
        {
            return new(Member(field, "value"), valueProblem);
        }

        if (effect.Duration is { } terms)
        {
            string durationAt = Member(field, "duration");
            if (terms.IsDefaultOrEmpty)
            {
                return new(durationAt, "a duration override has at least one term; leave it out for the record's own.");
            }

            if (CoreConditions.OverrideProblem(this, condition, terms, durationAt, partyFacing: false) is { } band)
            {
                return band;
            }
        }

        if (effect.Worsen < 0)
        {
            return new(Member(field, "worsen"), $"worsen is at least 1, or left out; {effect.Worsen} was given.");
        }

        return effect.Worsen > 0 && !limited
            ? new(
                Member(field, "worsen"),
                $"\"{ability.Id}\" is not limited; worsen comes only from an ability that spends a limited pool and is no reaction (CO 20.1).")
            : null;
    }

    // Whether any of the ability's entries names `id`.
    private static bool Applies(AbilityDefinition ability, string id)
    {
        foreach (var effect in ability.Effects)
        {
            if (string.Equals(effect.Id, id, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    // "Limited" for CO 7.1, CO 18.4 and CO 20.1's worsen: a spend of a pool that does not refill every turn, and no
    // reaction. M1-23's cooldowns widen it.
    private bool IsLimited(AbilityDefinition ability) =>
        ability.Kind != AbilityKind.Reaction && SpendsLimitedPool(ability);

    // A pool spend whose pool does not refill every turn.
    private bool SpendsLimitedPool(AbilityDefinition ability) =>
        ability.Pool is { } use && FindPool(use.PoolId) is { Refill: not RefillTag.Turn };

    private static string EngineGrantOnly(string id) => $"\"{id}\" is a core condition; engine grants only (CO 7.2).";

    // A condition record: its synthesised effect definition's modifiers and triggers, then its terms' rule events.
    private void ValidateCondition(ConditionDefinition condition, string at)
    {
        ValidateDefinition(Definition(condition.Id), at);
        var broken = CheckTermEvents(condition.Duration, Member(at, "duration"))
            ?? CheckTermEvents(condition.OutOfCombat, Member(at, "outOfCombat"))
            ?? CheckDowngrade(condition, at)
            ?? CheckImplies(condition, at)
            ?? CheckRelations(condition, at)
            ?? CheckImpliedOnly(condition, at)
            ?? CheckGrappling(condition, at);
        if (broken is { } problem)
        {
            throw new ContentLoadException(condition.File, problem.Field, problem.Message);
        }
    }

    // M1-12b plan call 17: each implied id resolves to a content condition that implies nothing (depth 1).
    private ConditionProblem? CheckImplies(ConditionDefinition condition, string at)
    {
        for (int k = 0; k < condition.Implies.Length; k++)
        {
            string id = condition.Implies[k];
            string field = Item(Member(at, "implies"), k);
            if (CoreConditions.IsCoreId(id))
            {
                return new(field, $"\"{id}\" is a core definition; implies names a content condition (plan call 17).");
            }

            if (FindCondition(id) is not { } implied)
            {
                return new(field, $"\"{id}\" names no condition.");
            }

            if (!implied.Implies.IsEmpty)
            {
                return new(field, $"\"{id}\" implies conditions itself; implies is depth 1 (plan call 17).");
            }

            // M1-13a plan call 5: the denial of a turn part is the record's own (CO 7.1 reads held records), so one that
            // implies an incapacitated record denies the action and the bonus itself.
            if (CoreConditions.SetsFlag(implied, CoreConditions.IncapacitatedFlag) && !(condition.Denies.Action && condition.Denies.Bonus))
            {
                return new(
                    Member(at, "denies"),
                    $"\"{condition.Id}\" implies \"{id}\", which sets incapacitated, so it must deny the action and the bonus action itself (M1-13a plan call 5).");
            }
        }

        return null;
    }

    // M1-13a plan call 5 (CO 18: "Sources: implies only"): a record named by an implies is applied by no relation, no
    // downgrade and no staged then (abilities and triggers are refused in ValidateAbility and ValidateDefinition); and its
    // modifiers carry no when gate, which would be ambiguous under the first-implier dedupe (the Task 2 review).
    private ConditionProblem? CheckImpliedOnly(ConditionDefinition condition, string at)
    {
        if (IsImplied(condition.Id))
        {
            for (int j = 0; j < condition.Modifiers.Length; j++)
            {
                if (condition.Modifiers[j].When is not null)
                {
                    return new(
                        Member(Item(Member(at, "modifiers"), j), "when"),
                        $"\"{condition.Id}\" is named by an implies; its modifiers take no when gate, which the first implier would decide (M1-13a plan call 5).");
                }
            }
        }

        for (int j = 0; j < condition.Relations.Length; j++)
        {
            string field = Item(Member(at, "relations"), j);
            var (id, path) = condition.Relations[j] switch
            {
                Relation.OnApply r => (r.Apply, Member(field, "apply")),
                Relation.OnEnd r => (r.Apply, Member(field, "apply")),
                Relation.Transform r when IsImplied(r.Into) => (r.Into, Member(field, "into")),
                Relation.Transform r => (r.Fallback, Member(field, "fallback")),
                _ => ((string?)null, string.Empty),
            };
            if (id is not null && IsImplied(id))
            {
                return new(path, ImpliedOnly(id));
            }
        }

        if (condition.Downgrade is { } downgrade && IsImplied(downgrade))
        {
            return new(Member(Member(at, "boss"), "downgrade"), ImpliedOnly(downgrade));
        }

        return CheckStagedThen(condition.Duration, Member(at, "duration"), IsImplied, ImpliedOnly);
    }

    // M1-13a plan call 7: cond.grappling is named only in an onApply of cond.grappled. No implies, relation, downgrade or
    // staged then of any record names it otherwise (abilities and triggers are refused in ValidateAbility and
    // ValidateDefinition).
    private static ConditionProblem? CheckGrappling(ConditionDefinition condition, string at)
    {
        for (int k = 0; k < condition.Implies.Length; k++)
        {
            if (IsGrappling(condition.Implies[k]))
            {
                return new(Item(Member(at, "implies"), k), GrapplingOnly);
            }
        }

        bool grappled = string.Equals(condition.Id, CoreConditions.GrappledId, StringComparison.Ordinal);
        for (int j = 0; j < condition.Relations.Length; j++)
        {
            string field = Item(Member(at, "relations"), j);
            string? path = condition.Relations[j] switch
            {
                Relation.OnApply r when IsGrappling(r.Apply) && !grappled => Member(field, "apply"),
                Relation.OnEnd r when IsGrappling(r.Apply) => Member(field, "apply"),
                Relation.Cancel r when IsGrappling(r.With) => Member(field, "with"),
                Relation.Override { Target.Condition: { } c } when IsGrappling(c) => Member(Member(field, "target"), "condition"),
                Relation.Blocks { Target.Condition: { } c } when IsGrappling(c) => Member(Member(field, "target"), "condition"),
                Relation.Suppress { Target.Condition: { } c } when IsGrappling(c) => Member(Member(field, "target"), "condition"),
                Relation.Transform r when IsGrappling(r.By) => Member(Member(field, "by"), "condition"),
                Relation.Transform r when IsGrappling(r.Into) => Member(field, "into"),
                Relation.Transform r when IsGrappling(r.Fallback) => Member(field, "fallback"),
                _ => null,
            };
            if (path is not null)
            {
                return new(path, GrapplingOnly);
            }
        }

        if (condition.Downgrade is { } downgrade && IsGrappling(downgrade))
        {
            return new(Member(Member(at, "boss"), "downgrade"), GrapplingOnly);
        }

        return CheckStagedThen(condition.Duration, Member(at, "duration"), IsGrappling, _ => GrapplingOnly);
    }

    // The first staged term of `terms` (a charges fallback included) whose then `refused` refuses, at its path.
    private static ConditionProblem? CheckStagedThen(
        ImmutableArray<DurationTerm> terms, string at, Func<string, bool> refused, Func<string, string> message)
    {
        for (int k = 0; k < terms.Length; k++)
        {
            var (term, termAt) = terms[k] is DurationTerm.Charges c
                ? (c.Fallback, Member(Member(Item(at, k), "charges"), "fallback"))
                : (terms[k], Item(at, k));
            if (term is DurationTerm.Staged { Then: { } then } && refused(then))
            {
                return new(Member(Member(termAt, "staged"), "then"), message(then));
            }
        }

        return null;
    }

    private const string GrapplingOnly =
        $"\"{CoreConditions.GrapplingId}\" is named only in an onApply of \"{CoreConditions.GrappledId}\", which links it (M1-13a plan call 7).";

    private static bool IsGrappling(string id) => string.Equals(id, CoreConditions.GrapplingId, StringComparison.Ordinal);

    private bool IsImplied(string id) => Contains(_implied, id);

    private static string ImpliedOnly(string id) =>
        $"\"{id}\" is named by an implies; such a record comes from implies only and is never applied (M1-13a plan call 5).";

    // Why an ability's effects or a trigger's applyEffect may not name `id` (M1-13a plan calls 5 and 7), or null.
    private string? Restricted(string id) =>
        IsImplied(id) ? ImpliedOnly(id) : IsGrappling(id) ? GrapplingOnly : null;

    // Every id a condition's implies names, ordinal, each once.
    private static ImmutableArray<string> ImpliedIds(ImmutableArray<ConditionDefinition> conditions)
    {
        var ids = conditions.SelectMany(c => c.Implies.IsDefault ? [] : c.Implies).OrderBy(id => id, StringComparer.Ordinal).ToList();
        var unique = ImmutableArray.CreateBuilder<string>(ids.Count);
        foreach (string id in ids)
        {
            if (unique.Count == 0 || !string.Equals(unique[^1], id, StringComparison.Ordinal))
            {
                unique.Add(id);
            }
        }

        return unique.ToImmutable();
    }

    // M1-12b plan call 17 (CO 8, 9.1, 20.1): every partner resolves to a condition; a cancel is declared on both sides;
    // suppress never targets Steeled, Unyielding, composure or an engineState record, and no two records suppress each
    // other; an onApply or onEnd applies no engine grant and no hard condition, closes no cycle, and its duration and
    // value overrides fit the applied condition (enemy-facing, the most lenient side, as the records' own bands are
    // checked at load; Conditions.Insert checks the holder's side).
    private ConditionProblem? CheckRelations(ConditionDefinition condition, string at)
    {
        for (int j = 0; j < condition.Relations.Length; j++)
        {
            string field = Item(Member(at, "relations"), j);
            var broken = condition.Relations[j] switch
            {
                Relation.OnApply r => CheckApplied(condition, r.Apply, r.Duration, r.Value, field) ?? CheckLinked(r, field),
                Relation.OnEnd r => CheckApplied(condition, r.Apply, r.Duration, r.Value, field),
                Relation.Cancel r => CheckCancel(condition, r, field),
                Relation.Override r => CheckSelector(r.Target, Member(field, "target")),
                Relation.Blocks r => CheckSelector(r.Target, Member(field, "target")),
                Relation.Suppress r => CheckSuppress(condition, r, field),
                Relation.Transform r => CheckPartner(r.By, Member(Member(field, "by"), "condition"))
                    ?? CheckPartner(r.Into, Member(field, "into"))
                    ?? (string.Equals(r.Fallback, Relation.NoFallback, StringComparison.Ordinal)
                        ? null
                        : CheckPartner(r.Fallback, Member(field, "fallback")) ?? CheckFallback(r.Fallback, Member(field, "fallback"))),
                _ => null,
            };
            if (broken is not null)
            {
                return broken;
            }
        }

        return null;
    }

    // A partner names a condition, and no engine grant.
    private ConditionProblem? CheckPartner(string id, string field)
    {
        if (EngineGrants.Contains(id))
        {
            return new(field, EngineGrantOnly(id));
        }

        return FindCondition(id) is null ? new(field, $"\"{id}\" names no condition.") : null;
    }

    // Final-review fix F9: a transform fallback is no hard condition. Step 5 runs before step 6, so a hard fallback would
    // land un-downgraded on an Unyielding holder.
    private ConditionProblem? CheckFallback(string id, string field) =>
        FindCondition(id)!.IsHard
            ? new(field, $"\"{id}\" is a hard condition; a transform fallback names no hard condition (it is never downgraded).")
            : null;

    private ConditionProblem? CheckSelector(ConditionSelector target, string field) =>
        target.Condition is { } id && FindCondition(id) is null
            ? new(Member(field, "condition"), $"\"{id}\" names no condition.")
            : null;

    private ConditionProblem? CheckCancel(ConditionDefinition condition, Relation.Cancel cancel, string field)
    {
        string with = Member(field, "with");
        if (CheckPartner(cancel.With, with) is { } broken)
        {
            return broken;
        }

        foreach (var back in FindCondition(cancel.With)!.Relations)
        {
            if (back is Relation.Cancel c && string.Equals(c.With, condition.Id, StringComparison.Ordinal))
            {
                return null;
            }
        }

        return new(with, $"a cancel is declared on both sides (CO 20.1); \"{cancel.With}\" does not cancel \"{condition.Id}\".");
    }

    private ConditionProblem? CheckSuppress(ConditionDefinition condition, Relation.Suppress suppress, string field)
    {
        string target = Member(field, "target");
        if (CheckSelector(suppress.Target, target) is { } broken)
        {
            return broken;
        }

        if (suppress.Target.Condition is { } id && (CoreConditions.IsCoreId(id) || FindCondition(id)!.HasTag(CoreConditions.EngineStateTag)))
        {
            return new(Member(target, "condition"), $"\"{id}\" is never suppressed: Steeled, Unyielding, composure and engineState records are not (CO 8).");
        }

        // One level only (plan call 18): two records that would suppress each other are refused, unless both are hard
        // (final-review fix F8): exclusivity (CO 6.6) never lets one holder hold both, as CO 19's Petrified and Banished.
        foreach (var other in _conditions)
        {
            if (!suppress.Target.Matches(condition, other) || (condition.IsHard && other.IsHard))
            {
                continue;
            }

            foreach (var back in other.Relations)
            {
                if (back is Relation.Suppress s && s.Target.Matches(other, condition))
                {
                    return new(target, $"\"{condition.Id}\" and \"{other.Id}\" suppress each other; suppression is one level (plan call 18).");
                }
            }
        }

        return null;
    }

    // An onApply or onEnd target: a condition that is no engine grant and not hard (plan call 17; CO 5.4 runs onEnd before
    // Steeled), whose apply graph does not lead back here, with a duration override within its band and a value within its
    // intensity.
    private ConditionProblem? CheckApplied(ConditionDefinition condition, string apply, ImmutableArray<DurationTerm>? duration, int? value, string field)
    {
        string applyAt = Member(field, "apply");
        if (CheckPartner(apply, applyAt) is { } broken)
        {
            return broken;
        }

        var applied = FindCondition(apply)!;
        if (applied.IsHard)
        {
            return new(applyAt, $"\"{apply}\" is a hard condition; an onApply or onEnd applies no hard condition (plan call 17).");
        }

        if (Leads(apply, condition.Id))
        {
            return new(applyAt, $"\"{condition.Id}\"'s onApply and onEnd relations lead back to it through \"{apply}\": a cycle (plan call 17).");
        }

        if (duration is { } terms && CoreConditions.OverrideProblem(this, applied, terms, Member(field, "duration"), partyFacing: false) is { } band)
        {
            return band;
        }

        return value is { } v && CoreConditions.ValueProblem(applied, v) is { } problem ? new(Member(field, "value"), problem) : null;
    }

    // M1-13a plan call 4: a linked onApply applies a beneficial record with no duration terms (in combat or out of it),
    // and no duration override: it lasts exactly as long as its parent. That the parent is noRefresh is the loader's.
    private ConditionProblem? CheckLinked(Relation.OnApply onApply, string field)
    {
        if (!onApply.Linked)
        {
            return null;
        }

        var applied = FindCondition(onApply.Apply)!;
        if (applied.Polarity != ConditionPolarity.Beneficial || !applied.Duration.IsEmpty || !applied.OutOfCombat.IsEmpty)
        {
            return new(
                Member(field, "apply"),
                $"\"{onApply.Apply}\" is not a beneficial condition with no duration terms; a linked onApply applies one, which ends with its parent (M1-13a plan call 4).");
        }

        return onApply.Duration is not null
            ? new(Member(field, "duration"), "a linked onApply takes no duration override; its child lasts as long as its parent (M1-13a plan call 4).")
            : null;
    }

    // Whether the onApply/onEnd graph leads from `from` to `to` (`from` itself included). A walk with a list, no set.
    private bool Leads(string from, string to)
    {
        var seen = new System.Collections.Generic.List<string>();
        var todo = new System.Collections.Generic.List<string> { from };
        while (todo.Count > 0)
        {
            string id = todo[^1];
            todo.RemoveAt(todo.Count - 1);
            if (string.Equals(id, to, StringComparison.Ordinal))
            {
                return true;
            }

            if (seen.Contains(id, StringComparer.Ordinal) || FindCondition(id) is not { } d)
            {
                continue;
            }

            seen.Add(id);
            foreach (var relation in d.Relations)
            {
                if (relation is Relation.OnApply a)
                {
                    todo.Add(a.Apply);
                }
                else if (relation is Relation.OnEnd e)
                {
                    todo.Add(e.Apply);
                }
            }
        }

        return false;
    }

    // M1-12b plan call 16 (CO 12.3): a downgrade other than "none" names a non-hard condition that is no engine grant.
    private ConditionProblem? CheckDowngrade(ConditionDefinition condition, string at)
    {
        if (condition.Downgrade is not { } id || string.Equals(id, CoreConditions.NoDowngrade, StringComparison.Ordinal))
        {
            return null;
        }

        string field = Member(Member(at, "boss"), "downgrade");
        if (EngineGrants.Contains(id))
        {
            return new(field, EngineGrantOnly(id));
        }

        return FindCondition(id) switch
        {
            null => new(field, $"\"{id}\" names no condition."),
            { IsHard: true } => new(field, $"\"{id}\" is a hard condition; a downgrade names a non-hard one (CO 12.3)."),
            _ => null,
        };
    }

    // Ids are unique across effects and conditions, and no effect or condition record takes a core definition's id (M1-12a
    // plan calls 3, 5).
    private static void CheckConditionIds(ContentSet content)
    {
        foreach (string file in content.KindFiles)
        {
            var records = content.RecordsIn(file);
            for (int i = 0; i < records.Length; i++)
            {
                // An effect may not take a core condition's id either: the definition table would hold it twice.
                if (records[i] is EffectDefinition named && CoreConditions.IsCoreId(named.Id))
                {
                    throw new ContentLoadException(
                        named.File, Member(Item("$.effects", i), "id"), $"\"{named.Id}\" is a core condition definition's id.");
                }

                if (records[i] is not ConditionDefinition condition)
                {
                    continue;
                }

                string field = Member(Item("$.conditions", i), "id");
                if (CoreConditions.IsCoreId(condition.Id))
                {
                    throw new ContentLoadException(condition.File, field, $"\"{condition.Id}\" is a core condition definition's id.");
                }

                if (content.Find<EffectDefinition>(condition.Id) is { } effect)
                {
                    throw new ContentLoadException(
                        condition.File, field, $"\"{condition.Id}\" is also an effect id in {effect.File}; ids are unique across effects and conditions.");
                }
            }
        }
    }

    // The record's position in its own file, or -1 for a code-built definition, whose path then names the id.
    private static int IndexIn(ContentSet content, AbilityDefinition ability)
    {
        var records = content.RecordsIn(ability.File);
        for (int i = 0; i < records.Length; i++)
        {
            if (ReferenceEquals(records[i], ability))
            {
                return i;
            }
        }

        return -1;
    }

    private void ValidateDefinition(EffectDefinition definition, string at)
    {
        for (int j = 0; j < definition.Modifiers.Length; j++)
        {
            var m = definition.Modifiers[j];
            string field = Item(Member(at, "modifiers"), j);
            switch (m.Op)
            {
                case ModifierOp.Add or ModifierOp.Halve or ModifierOp.Zero:
                    var number = Find(_numbers, m.Target, n => n.Id)
                        ?? throw new ContentLoadException(
                            definition.File, Member(field, "target"), $"\"{m.Target}\" names no derived number.");
                    if (m.Op != ModifierOp.Add && number.Rule != NumberRule.Speed)
                    {
                        string op = m.Op == ModifierOp.Halve ? "halve" : "zero";
                        throw new ContentLoadException(
                            definition.File, Member(field, op), $"{op} applies only to a speed-rule number; \"{m.Target}\" is not one.");
                    }

                    break;
                case ModifierOp.RollMode:
                    if (!IsRollTarget(m.Target))
                    {
                        throw new ContentLoadException(
                            definition.File, Member(field, "target"), $"\"{m.Target}\" names no roll target.");
                    }

                    break;
                case ModifierOp.Flag:
                    if (!Contains(_flagTargets, m.Target))
                    {
                        throw new ContentLoadException(
                            definition.File, Member(field, "target"), $"\"{m.Target}\" is not a flag target (\"unit\").");
                    }

                    if (m.FlagName is not { } flag || !Contains(_flags, flag))
                    {
                        throw new ContentLoadException(
                            definition.File, Member(field, "flag"), $"\"{m.FlagName}\" names no flag.");
                    }

                    break;
            }
        }

        for (int t = 0; t < definition.Triggers.Length; t++)
        {
            var trigger = definition.Triggers[t];
            string field = Item(Member(at, "triggers"), t);
            if (Find(_events, trigger.On, e => e.Id) is null)
            {
                throw new ContentLoadException(definition.File, Member(field, "on"), $"\"{trigger.On}\" names no rule event.");
            }

            for (int a = 0; a < trigger.Do.Length; a++)
            {
                var action = trigger.Do[a];
                if (action.ApplyEffect is { } applied && EngineGrants.Contains(applied))
                {
                    throw new ContentLoadException(
                        definition.File, Member(Item(Member(field, "do"), a), "applyEffect"), EngineGrantOnly(applied));
                }

                if (action.ApplyEffect is { } named && Restricted(named) is { } restricted)
                {
                    throw new ContentLoadException(definition.File, Member(Item(Member(field, "do"), a), "applyEffect"), restricted);
                }

                // M1-12a ruling 4: combat start puts no hard control on anyone.
                if (action.ApplyEffect is { } hard && FindCondition(hard) is { IsHard: true }
                    && string.Equals(trigger.On, "combatStarted", StringComparison.Ordinal))
                {
                    throw new ContentLoadException(
                        definition.File,
                        Member(Item(Member(field, "do"), a), "applyEffect"),
                        $"\"{hard}\" is a hard condition; a combatStarted trigger cannot apply one (M1-12a ruling 4).");
                }

                if (action.Hook is { } hook && !Hooks.Contains(hook))
                {
                    throw new ContentLoadException(
                        definition.File, Member(Item(Member(field, "do"), a), "hook"), $"\"{hook}\" names no hook.");
                }

                // unitDied is raised after its subject has been removed, so no effect can be given to it.
                if (action.ApplyEffect is not null && action.To == TriggerTarget.Subject
                    && string.Equals(trigger.On, "unitDied", StringComparison.Ordinal))
                {
                    throw new ContentLoadException(
                        definition.File,
                        Member(Item(Member(field, "do"), a), "to"),
                        "a unitDied trigger cannot give an effect to its subject, which has been removed.");
                }
            }
        }
    }

    // The content's effect definitions and one synthesised condition-kind definition per condition, ordinal by id. The
    // ids are distinct: CheckConditionIds has refused a clash.
    private static ImmutableArray<EffectDefinition> SortedDefinitions(
        ImmutableArray<EffectDefinition> effects, ImmutableArray<ConditionDefinition> conditions) =>
        effects
            .Concat(conditions.Select(c => new EffectDefinition(c.File, c.Id, EffectSourceKind.Condition, c.Modifiers, c.Triggers)))
            .OrderBy(d => d.Id, StringComparer.Ordinal)
            .ToImmutableArray();

    // The content's condition records and the core definitions, ordinal by id.
    private static ImmutableArray<ConditionDefinition> SortedConditions(ImmutableArray<ConditionDefinition> fromContent) =>
        fromContent.Concat(CoreConditions.CoreDefinitions).OrderBy(c => c.Id, StringComparer.Ordinal).ToImmutableArray();

    private static ImmutableArray<DerivedNumber> SortedNumbers(ImmutableArray<DerivedNumber> numbers)
    {
        var sorted = numbers
            .Select(n => n ?? throw new ArgumentException("A derived number is null.", nameof(numbers)))
            .Select(n => n.Base is not null && n.Id is not null
                ? n
                : throw new ArgumentException("A derived number has no id or no base.", nameof(numbers)))
            .Select(n => n.Cap is null || n.Rule == NumberRule.AbilityScore
                ? n
                : throw new ArgumentException(
                    $"Derived number \"{n.Id}\" has a cap, but only an {nameof(NumberRule.AbilityScore)} number may have one.",
                    nameof(numbers)))
            .Select(n => n.Floor is null || n.Rule == NumberRule.Stack
                ? n
                : throw new ArgumentException(
                    $"Derived number \"{n.Id}\" has a floor, but an {n.Rule} number may not have one.",
                    nameof(numbers)))
            .OrderBy(n => n.Id, StringComparer.Ordinal)
            .ToImmutableArray();
        for (int i = 1; i < sorted.Length; i++)
        {
            if (string.Equals(sorted[i - 1].Id, sorted[i].Id, StringComparison.Ordinal))
            {
                throw new ArgumentException($"Derived number \"{sorted[i].Id}\" is registered twice.", nameof(numbers));
            }
        }

        return sorted;
    }

    // A content pool belongs to the classes that list it (CL 12.1) and to the picks that spend it (VG 7.9). For any other unit
    // its maximum is 0, so a use of it is refused NoUsesLeft.
    private static PoolDefinition FromContent(PoolRecord record) =>
        new(record.Id, record.Refill, a => Classes.PoolMax(a.Rules, a.Unit, record));

    // The content's pools and the fixture pools, ordinal by id. Only the fixture pools are checked: the loader has checked
    // the content's.
    private static ImmutableArray<PoolDefinition> SortedPools(
        ImmutableArray<PoolRecord> fromContent, ImmutableArray<PoolDefinition> pools)
    {
        var sorted = pools
            .Select(p => p ?? throw new ArgumentException("A pool is null.", nameof(pools)))
            .Select(p => ContentId.IsValid(p.Id)
                ? p
                : throw new ArgumentException($"Pool id \"{p.Id}\" is not a content id ([a-z0-9_.:-]).", nameof(pools)))
            .Select(p => Enum.IsDefined(p.Refill)
                ? p
                : throw new ArgumentException($"Pool \"{p.Id}\" has an undefined refill tag.", nameof(pools)))
            .Select(p => p.Max is not null
                ? p
                : throw new ArgumentException($"Pool \"{p.Id}\" has no maximum.", nameof(pools)))
            .OrderBy(p => p.Id, StringComparer.Ordinal)
            .ToImmutableArray();
        for (int i = 1; i < sorted.Length; i++)
        {
            if (string.Equals(sorted[i - 1].Id, sorted[i].Id, StringComparison.Ordinal))
            {
                throw new ArgumentException($"Pool \"{sorted[i].Id}\" is registered twice.", nameof(pools));
            }
        }

        foreach (var pool in sorted)
        {
            if (fromContent.Any(r => string.Equals(r.Id, pool.Id, StringComparison.Ordinal)))
            {
                throw new ArgumentException(
                    $"Fixture pool \"{pool.Id}\" repeats a content pool of {PoolsKind.File}.", nameof(pools));
            }
        }

        return sorted.Concat(fromContent.Select(FromContent)).OrderBy(p => p.Id, StringComparer.Ordinal).ToImmutableArray();
    }

    private static ImmutableArray<AbilityDefinition> SortedAbilities(
        ImmutableArray<AbilityDefinition> fromContent, ImmutableArray<AbilityDefinition> built)
    {
        var sorted = fromContent
            .Concat(built.Select(a => a ?? throw new ArgumentException("An ability is null.", nameof(built))))
            .OrderBy(a => a.Id, StringComparer.Ordinal)
            .ToImmutableArray();
        for (int i = 1; i < sorted.Length; i++)
        {
            if (string.Equals(sorted[i - 1].Id, sorted[i].Id, StringComparison.Ordinal))
            {
                throw new ArgumentException($"Ability \"{sorted[i].Id}\" is registered twice.", nameof(built));
            }
        }

        return sorted;
    }

    // The content's item records and the fixture ones, ordinal by id; a fixture item is checked with ItemRules.Check (its
    // family is not looked up: fixture families need not exist), and a repeated id is refused.
    private static ImmutableArray<ItemDefinition> SortedItems(
        ImmutableArray<ItemDefinition> fromContent, ImmutableArray<ItemDefinition> fixtures, InventoryTuning inventory)
    {
        foreach (var item in fixtures)
        {
            if (item is null)
            {
                throw new ArgumentException("An item is null.", nameof(fixtures));
            }

            if (ItemRules.Check(item, inventory) is { } problem)
            {
                throw new ArgumentException($"Item \"{item.Id}\": {problem}", nameof(fixtures));
            }
        }

        var sorted = fromContent
            .Concat(fixtures)
            .OrderBy(i => i.Id, StringComparer.Ordinal)
            .ToImmutableArray();
        for (int i = 1; i < sorted.Length; i++)
        {
            if (string.Equals(sorted[i - 1].Id, sorted[i].Id, StringComparison.Ordinal))
            {
                throw new ArgumentException($"Item \"{sorted[i].Id}\" is registered twice.", nameof(fixtures));
            }
        }

        return sorted;
    }

    private static ImmutableArray<RuleEvent> SortedEvents(ImmutableArray<RuleEvent> events)
    {
        var sorted = events
            .Select(e => e ?? throw new ArgumentException("A rule event is null.", nameof(events)))
            .OrderBy(e => e.Id, StringComparer.Ordinal)
            .ToImmutableArray();
        for (int i = 1; i < sorted.Length; i++)
        {
            if (string.Equals(sorted[i - 1].Id, sorted[i].Id, StringComparison.Ordinal))
            {
                throw new ArgumentException($"Rule event \"{sorted[i].Id}\" is registered twice.", nameof(events));
            }
        }

        return sorted;
    }

    private static ImmutableArray<string> SortedIds(ImmutableArray<string> ids, string name)
    {
        var sorted = ids
            .Select(id => id ?? throw new ArgumentException("An id is null.", name))
            .OrderBy(id => id, StringComparer.Ordinal)
            .ToImmutableArray();
        for (int i = 1; i < sorted.Length; i++)
        {
            if (string.Equals(sorted[i - 1], sorted[i], StringComparison.Ordinal))
            {
                throw new ArgumentException($"\"{sorted[i]}\" is registered twice.", name);
            }
        }

        return sorted;
    }

    private static bool Contains(ImmutableArray<string> sorted, string id) =>
        ImmutableArray.BinarySearch(sorted, id, StringComparer.Ordinal) >= 0;

    private static T? Find<T>(ImmutableArray<T> sorted, string id, Func<T, string> idOf)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(id);
        int lo = 0;
        int hi = sorted.Length - 1;
        while (lo <= hi)
        {
            int mid = lo + ((hi - lo) >> 1);
            int c = string.CompareOrdinal(idOf(sorted[mid]), id);
            if (c == 0)
            {
                return sorted[mid];
            }

            if (c < 0)
            {
                lo = mid + 1;
            }
            else
            {
                hi = mid - 1;
            }
        }

        return null;
    }
}
