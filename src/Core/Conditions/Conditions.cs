using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Dungeon.Core.Determinism;
using Dungeon.Core.Effects;

namespace Dungeon.Core.Conditions;

// The class shares its name with its namespace, so name it explicitly inside this namespace.
using Effects = Dungeon.Core.Effects.Effects;

/// <summary>
/// Condition instances (M1-12a plan calls 5 to 7): the core definitions every rules context holds, the one way an
/// instance appears (<see cref="Insert"/>), the one way one ends
/// (<see cref="End(RulesContext, GameState, long, ConditionEndReason)"/>) and the rules-aware read of an instance's
/// condition part (<see cref="Read"/>). M1-12b puts the CO 9 pipeline in front of <see cref="Insert"/>.
/// </summary>
public static partial class Conditions
{
    /// <summary>Steeled's fixed id (CO 7.2).</summary>
    public const string SteeledId = "cond.steeled";

    /// <summary>Unyielding's fixed id (CO 5.7).</summary>
    public const string UnyieldingId = "cond.unyielding";

    /// <summary>Composure's fixed id (CO 7.2; M1-12b plan call 15).</summary>
    public const string ComposedId = "cond.composed";

    /// <summary>
    /// Surprised's fixed id (CO 18; M1-13a plan call 12): combat start's step 3 grants it (<see cref="Surprise"/>).
    /// </summary>
    public const string SurprisedId = "cond.surprised";

    /// <summary>
    /// Frightened's fixed id (CO 18.1; M1-14a plan call 1): when an instance ends in a fight,
    /// <see cref="End(RulesContext, GameState, long, ConditionEndReason)"/> records its source in the holder's
    /// <see cref="Unit.FrightenedBy"/>, and Frighten's repeat rule reads that set.
    /// </summary>
    public const string FrightenedId = "cond.frightened";

    /// <summary>The <c>boss.downgrade</c> that says an Unyielding holder resists the condition outright (CO 12.3).</summary>
    public const string NoDowngrade = "none";

    /// <summary>The tag of an engine-granted state such as Surprised (CO 18.2): it grants Steeled when it ends (CO 7.2).</summary>
    public const string EngineStateTag = "engineState";

    /// <summary>The prefix of a damage-type cure, <c>damageType:&lt;type&gt;</c>, such as <c>damageType:cold</c> (CO 8).</summary>
    public const string DamageTypeCurePrefix = "damageType:";

    /// <summary>
    /// The tag registry, ordinal (CO 12.1; M1-13a plan call 1): <c>mind, fear, sleep, restraint, sight, sound, goad, prone,
    /// petrify, poison, bleed, disease, agency, morale, dot, awareness, lingering, wet</c>, plus <see cref="EngineStateTag"/>.
    /// A condition record's <c>tags</c> name only these.
    /// </summary>
    public static ImmutableArray<string> Tags { get; } =
    [
        "agency", "awareness", "bleed", "disease", "dot", EngineStateTag, "fear", "goad", "lingering", "mind", "morale",
        "petrify", "poison", "prone", "restraint", "sight", "sleep", "sound", "wet",
    ];

    /// <summary>
    /// The cure vocabulary, ordinal (CO 8; M1-13a plan call 1): <c>heal, treat, rally, escape, stand, shakeOff, damage,
    /// tonic, cleanse, bossShed</c>. A record's <c>cures</c> and <c>cureImmune</c> name only these and
    /// <c>damageType:&lt;type&gt;</c> for a known damage type (<see cref="IsCure"/>).
    /// </summary>
    public static ImmutableArray<string> CureIds { get; } =
        ["bossShed", "cleanse", "damage", "escape", "heal", "rally", "shakeOff", "stand", "tonic", "treat"];

    /// <summary>True if <paramref name="tag"/> is a registered tag (<see cref="Tags"/>), compared ordinally.</summary>
    public static bool IsTag(string tag) => Named(Tags, tag);

    /// <summary>
    /// True if <paramref name="cure"/> is in <see cref="CureIds"/>, or is <see cref="DamageTypeCurePrefix"/> followed by a
    /// damage type's content id (<see cref="Dungeon.Core.Damage.DamageIds.Of"/>, such as <c>cold</c>), compared ordinally.
    /// </summary>
    public static bool IsCure(string cure)
    {
        if (Named(CureIds, cure))
        {
            return true;
        }

        if (!cure.StartsWith(DamageTypeCurePrefix, StringComparison.Ordinal))
        {
            return false;
        }

        string type = cure.Substring(DamageTypeCurePrefix.Length);
        foreach (var t in Enum.GetValues<Dungeon.Core.Damage.DamageType>())
        {
            if (string.Equals(Dungeon.Core.Damage.DamageIds.Of(t), type, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static bool Named(ImmutableArray<string> table, string id)
    {
        for (int i = 0; i < table.Length; i++)
        {
            if (string.Equals(table[i], id, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The file name the core definitions carry.</summary>
    public const string CoreFile = "core/conditions";

    /// <summary>
    /// The core definitions (plan call 5), ordinal by id, held by every rules context whatever the content: composure
    /// (M1-12b plan call 15), Steeled and Unyielding, beneficial and <c>combatOnly</c>, with no duration terms (Steeled's
    /// and composure's ends are engine windows) and no content. Their effects (the step-2 guards; the downgrade, Task 6)
    /// are M1-12b's; their display and tests M1-13's.
    /// </summary>
    public static ImmutableArray<ConditionDefinition> CoreDefinitions { get; } =
    [
        Core(ComposedId),
        Core(SteeledId),
        Core(UnyieldingId),
    ];

    /// <summary>True if <paramref name="id"/> is a core definition's id.</summary>
    public static bool IsCoreId(string id) =>
        string.Equals(id, SteeledId, StringComparison.Ordinal)
        || string.Equals(id, UnyieldingId, StringComparison.Ordinal)
        || string.Equals(id, ComposedId, StringComparison.Ordinal);

    /// <summary>
    /// Inserts an instance of <paramref name="conditionId"/> on <paramref name="holder"/> from <paramref name="source"/>
    /// (plan call 6), emitting <see cref="ConditionApplied"/> with <c>New: true</c>. It stamps
    /// <see cref="ConditionState.AppliedPhase"/> with <see cref="GameState.Phase"/>; resolves the terms from the first of
    /// the options' duration override, the record's out-of-combat list when no fight is on and the list is not empty, and
    /// the record's duration, in canonical order, marking <see cref="ConditionState.OnOutOfCombatTerms"/> when the
    /// out-of-combat list was chosen; takes the charges from a <c>charges</c> term; records the source's
    /// faction (the given one for a gone source); and sets <see cref="ConditionState.MarkedHard"/> from the options and <see cref="ConditionState.OwnTurn"/> for a hard or marked-hard instance inserted in the wearer's own-turn
    /// window (the Act phase of its own turn in combat, the step phase out of combat; CO 5.2). A second grant of a core
    /// definition re-stamps the existing instance's applied phase instead, keeping its seq and source, and emits
    /// <see cref="ConditionApplied"/> with <c>New: false</c>. Throws <see cref="ArgumentException"/> for an unknown
    /// condition or holder, a source unit that is not in the state when no <see cref="ConditionInsert.SourceFaction"/> is
    /// given (M1-12b plan call 3), a value outside the intensity (1 for binary, charges and staged; up to the cap
    /// for valued, decay and accumulating), a sustainer that is no live instance, or an override that is empty, malformed,
    /// names an unknown rule event, or breaks the CO 5.3 band for the holder's side, and for terms that roll a repeat save
    /// (a <c>charges</c> fallback included) with no recorded difficulty, or for the record's out-of-combat list chosen
    /// when its in-combat duration rolls one with no recorded difficulty (the difficulty carry, M1-12b plan call 7), or for a
    /// marked-hard option on a condition that is no lockout part (hard, not harmful, or denying neither turn part; M1-12b plan call 14); and <see cref="InvalidOperationException"/> if the
    /// holder already holds an instance of the condition (6.1 handling is M1-12b's), if, with no override, the record's
    /// in-combat duration breaks the party-facing band on a party holder (in a fight or out of one), or if the terms roll
    /// a repeat save with no fight on (D-23).
    /// </summary>
    internal static (ImmutableArray<GameEvent> Events, GameState Next) Insert(
        RulesContext rules, GameState s, string conditionId, UnitId holder, EffectSource source, ConditionInsert options)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(conditionId);
        ArgumentNullException.ThrowIfNull(options);
        var definition = rules.Condition(conditionId);
        var wearer = s.FindUnit(holder) ?? throw new ArgumentException($"Holder unit {holder.Value} is not in the state.", nameof(holder));
        Faction? faction = null;
        if (source.Unit is { } from)
        {
            // A gone source is accepted only with its faction (M1-12b plan call 3).
            faction = s.FindUnit(from)?.Faction
                ?? options.SourceFaction
                ?? throw new ArgumentException($"Source unit {from.Value} is not in the state, and no source faction was given.", nameof(source));
        }

        if (Held(s, conditionId, holder) is { } existing)
        {
            if (!IsCoreId(conditionId))
            {
                throw new InvalidOperationException(
                    $"Unit {holder.Value} already holds {conditionId} (instance {existing.Seq}); re-application is the pipeline's (M1-12b).");
            }

            // Plan call 5: a second grant re-stamps the existing instance.
            var (_, held) = Read(rules, existing);
            var restamped = existing with { Condition = held with { AppliedPhase = s.Phase } };
            return (
                [new ConditionApplied(existing.Seq, conditionId, holder, existing.Source, held.Value, false)],
                s with { Effects = s.Effects.SetItem(s.Effects.IndexOf(existing), restamped) });
        }

        int value = Value(definition, options.Value);
        if (options.MarkedHard && !Markable(definition))
        {
            throw new ArgumentException(
                $"{definition.Id} cannot be marked hard: only a lockout part, a harmful condition that is not hard and "
                + "denies the action or the bonus action, can be (CO 6.6).",
                nameof(options));
        }

        if (options.SustainedBy is { } sustainer && !s.Effects.Any(e => e.Seq == sustainer))
        {
            throw new ArgumentException($"The sustainer {sustainer} is not a live instance.", nameof(options));
        }

        ImmutableArray<DurationTerm> terms;
        bool onOutOfCombat = false;
        if (options.Duration is { } given)
        {
            CheckOverride(rules, definition, given, wearer.Faction == Faction.Party);
            terms = given;
        }
        else
        {
            // The record's own duration was checked enemy-facing at load; on a party holder it meets the party-facing band
            // too (CO 5.3: party-facing hard control is turns:1, or a trigger with cap 1). Out of combat as well: it is
            // what the combat-start step switches an instance on the out-of-combat list to.
            if (wearer.Faction == Faction.Party
                && ConditionRules.CheckBand(definition, definition.Duration, "duration", "condition", partyFacing: true) is { } broken)
            {
                throw new InvalidOperationException(
                    $"{definition.Id} cannot be placed on party unit {holder.Value} without a duration override: "
                    + $"{broken.Field}: {broken.Message}");
            }

            onOutOfCombat = s.Combat is null && !definition.OutOfCombat.IsEmpty;
            terms = onOutOfCombat ? definition.OutOfCombat : definition.Duration;
        }

        var sorted = new List<DurationTerm>(terms);
        sorted.Sort(DurationTermOrder.Instance);
        if (DurationTerm.HasRepeatSave(sorted))
        {
            // D-23: out-of-combat repeat saves are not built in M1; they would draw on the combat stream.
            if (s.Combat is null)
            {
                throw new InvalidOperationException(
                    $"{definition.Id} cannot be placed on unit {holder.Value} with no fight on: its terms roll a repeat save, "
                    + "and out-of-combat repeat saves are not built (D-23). It needs an out-of-combat list, or an override with no repeat save.");
            }

            if (options.RecordedDifficulty is null)
            {
                throw new ArgumentException(
                    $"{definition.Id}'s terms roll a repeat save, which needs a recorded difficulty.", nameof(options));
            }
        }

        // The difficulty carry (M1-12b plan call 7): the combat-start step may switch an instance on the out-of-combat
        // list to the in-combat duration, so a repeat save there needs its difficulty recorded now.
        if (onOutOfCombat && DurationTerm.HasRepeatSave(definition.Duration) && options.RecordedDifficulty is null)
        {
            throw new ArgumentException(
                $"{definition.Id} is placed on its out-of-combat terms, but its in-combat duration rolls a repeat save, "
                + "which needs a recorded difficulty for the combat-start switch.",
                nameof(options));
        }

        int? charges = null;
        foreach (var term in sorted)
        {
            if (term is DurationTerm.Charges c)
            {
                charges = c.N;
                break;
            }
        }

        var state = new ConditionState(
            value,
            s.Phase,
            0,
            [.. sorted],
            charges,
            options.RecordedDifficulty,
            faction,
            options.SustainedBy,
            false,
            onOutOfCombat,
            options.MarkedHard);
        state = state with { OwnTurn = Guards.IsHardLike(definition, state) && InOwnTurnWindow(s, holder) };
        long seq = s.NextEffectSeq;
        var next = Effects.Apply(s, conditionId, holder, source, state);
        return ([new ConditionApplied(seq, conditionId, holder, source, value, true)], next);
    }

    /// <summary>
    /// Ends the condition instance <paramref name="seq"/> for <paramref name="reason"/> (plan call 7): removes it and emits
    /// <see cref="ConditionEnded"/>; a <see cref="FrightenedId"/> instance ending in a fight, for any reason but
    /// <see cref="ConditionEndReason.CombatStart"/> or <see cref="ConditionEndReason.CombatEnd"/>, adds its source unit to
    /// the holder's <see cref="Unit.FrightenedBy"/> (M1-14a plan call 1; CO 18.1); then, at once, ends every instance it sustains (<see cref="ConditionState.SustainedBy"/>)
    /// with <see cref="ConditionEndReason.Ended"/> (with <see cref="ConditionEndReason.CombatStart"/> when this end is a
    /// combat-start end, so the whole cascade is), in seq order, each through this method; then each <c>onEnd</c>
    /// relation of the ended record that admits the reason, in data order, through the pipeline
    /// (<see cref="ConditionEntry.Relation"/>, on the holder, from the instance's source, with its recorded difficulty
    /// and source faction), but none for <see cref="ConditionEndReason.CombatStart"/> or
    /// <see cref="ConditionEndReason.Transformed"/> (M1-12b plan call 19; CO 5.4 item 3); then, if the ended instance
    /// was hard or marked hard (<see cref="Guards.IsHardLike"/>) or carries <see cref="EngineStateTag"/>, grants Steeled to its holder (CO 7.2), from the holder itself,
    /// unless the reason is <see cref="ConditionEndReason.CombatStart"/>. So no Steeled follows any end inside the
    /// combat-start step, the cascade included (CO 5.5, 7.2). Then, in a fight, if the ended definition is a turn-part
    /// major (<c>turnPartGroup</c>), its holder is a party unit or holds Unyielding, and the reason is neither
    /// <see cref="ConditionEndReason.CombatStart"/> nor <see cref="ConditionEndReason.CombatEnd"/>, grants composure
    /// (<see cref="ComposedId"/>) to the holder, from itself, through <see cref="ConditionEntry.EngineGrant"/> (M1-12b
    /// plan call 15). Out of combat no composure is granted. Every end except a dead holder's own instances comes
    /// through here; the holder must be in the state. Throws
    /// <see cref="ArgumentException"/> if no instance has the seq or it has no condition part, and
    /// <see cref="InvalidOperationException"/> as <see cref="Read"/> does.
    /// </summary>
    internal static (ImmutableArray<GameEvent> Events, GameState Next) End(
        RulesContext rules, GameState s, long seq, ConditionEndReason reason)
    {
        var (events, next, _) = End(rules, s, seq, reason, null);
        return (events, next);
    }

    /// <summary>
    /// <see cref="End(RulesContext, GameState, long, ConditionEndReason)"/> inside a damage event (the final-review fix
    /// F2: step 8's cancel and override ends): each <c>onEnd</c> application, the sustained cascade's included, carries
    /// <paramref name="damageEvent"/> (null: none, and its transform step may run), used once one of them has
    /// transformed. <c>TransformUsed</c> is whether the damage event's transform is used at the end (false with no
    /// event). When the ended instance was hard-like (or <see cref="EngineStateTag"/>) and the reason grants Steeled, its
    /// <c>onEnd</c> applications carry <see cref="ConditionApplication.PendingSteeled"/> (F3): CO 5.4 runs them before
    /// the Steeled, but guard 1 already treats the holder as Steeled.
    /// </summary>
    internal static (ImmutableArray<GameEvent> Events, GameState Next, bool TransformUsed) End(
        RulesContext rules, GameState s, long seq, ConditionEndReason reason, DamageEvent? damageEvent)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        var instance = Find(s, seq) ?? throw new ArgumentException($"No active effect has seq {seq}.", nameof(seq));
        if (instance.Condition is null)
        {
            throw new ArgumentException($"Instance {seq} ({instance.EffectId}) is not a condition instance.", nameof(seq));
        }

        var (definition, ended) = Read(rules, instance);
        if (s.FindUnit(instance.Holder) is null)
        {
            throw new InvalidOperationException($"Instance {seq}'s holder {instance.Holder.Value} is not in the state.");
        }

        var events = ImmutableArray.CreateBuilder<GameEvent>();
        bool used = damageEvent is { TransformUsed: true };
        DamageEvent? Carried() => damageEvent is null ? null : new DamageEvent(used);
        s = Effects.Remove(s, seq);
        events.Add(new ConditionEnded(seq, instance.EffectId, instance.Holder, reason));

        // M1-14a plan call 1 (CO 18.1): a Frightened ending in a fight, for any reason but the fight's own start or end,
        // puts its source in the holder's repeat set; Frighten's repeat rule reads it. A gone source still counts.
        if (s.Combat is not null
            && reason is not (ConditionEndReason.CombatStart or ConditionEndReason.CombatEnd)
            && string.Equals(instance.EffectId, FrightenedId, StringComparison.Ordinal)
            && instance.Source.Unit is { } frightener)
        {
            var holder = s.FindUnit(instance.Holder)!;
            s = s with
            {
                Units = s.Units.SetItem(
                    s.Units.IndexOf(holder), holder with { FrightenedBy = GameState.SortedInsert(holder.FrightenedBy, frightener) }),
            };
        }

        // The sustained instances, in seq order; each may already be gone, ended by an earlier one's cascade.
        var sustained = s.Effects.Where(e => e.Condition?.SustainedBy == seq).Select(e => e.Seq).ToList();
        foreach (long dependent in sustained)
        {
            if (Find(s, dependent) is not null)
            {
                // A combat-start end carries its reason down the cascade, so no dependent grants Steeled (CO 7.2).
                var cascade = reason == ConditionEndReason.CombatStart ? ConditionEndReason.CombatStart : ConditionEndReason.Ended;
                var (more, next, cascadeUsed) = End(rules, s, dependent, cascade, Carried());
                events.AddRange(more);
                s = next;
                used |= cascadeUsed;
            }
        }

        // Each admitted onEnd, in data order (M1-12b plan call 19; CO 5.4 item 3): through the pipeline as a relation, on
        // the ended instance's holder, from its source, inheriting its recorded difficulty and source faction (plan call
        // 8: a dead source still works), with the relation's duration and value. None for a combat-start end or a
        // consumed transform source; a dead holder's own instances never come here. Load refuses an onApply/onEnd cycle.
        bool steels = (Guards.IsHardLike(definition, ended) || definition.HasTag(EngineStateTag)) && reason != ConditionEndReason.CombatStart;
        if (reason is not (ConditionEndReason.CombatStart or ConditionEndReason.Transformed))
        {
            foreach (var relation in definition.Relations)
            {
                if (relation is Relation.OnEnd onEnd && onEnd.Admits(reason))
                {
                    var carried = Carried();
                    var (applied, next, outcome, _) = Run(
                        rules,
                        s,
                        new ConditionApplication(
                            onEnd.Apply,
                            instance.Holder,
                            instance.Source,
                            ConditionEntry.Relation,
                            Value: onEnd.Value,
                            Duration: onEnd.Duration,
                            RecordedDifficulty: ended.RecordedDifficulty,
                            SourceFaction: ended.SourceFaction,
                            DamageEvent: carried,
                            PendingSteeled: steels));
                    events.AddRange(applied);
                    s = next;
                    used |= carried is not null && outcome.TransformUsed;
                }
            }
        }

        if (steels)
        {
            var (granted, next) = Apply(rules, s, new ConditionApplication(SteeledId, instance.Holder, new EffectSource(instance.Holder), ConditionEntry.EngineGrant));
            events.AddRange(granted);
            s = next;
        }

        // Composure (plan call 15; CO 7.2, 12.3): after a turn-part major ends on a party or Unyielding unit in a fight.
        if (s.Combat is not null
            && definition.Flags.TurnPartGroup
            && reason is not (ConditionEndReason.CombatStart or ConditionEndReason.CombatEnd)
            && (s.FindUnit(instance.Holder)!.Faction == Faction.Party || Held(s, UnyieldingId, instance.Holder) is not null))
        {
            var (granted, next) = Apply(rules, s, new ConditionApplication(ComposedId, instance.Holder, new EffectSource(instance.Holder), ConditionEntry.EngineGrant));
            events.AddRange(granted);
            s = next;
        }

        return (events.ToImmutable(), s, damageEvent is not null && used);
    }

    /// <summary>
    /// The CO 5.5 combat-start condition step (plan call 14; M1-10 rulings record 5, step 2), run between combat start's
    /// checks and its step 4 (<see cref="Dungeon.Core.Combat.Turns.FightReady"/>). It draws nothing and advances no phase. Over the
    /// condition instances in seq order:
    /// <list type="bullet">
    /// <item>an instance whose definition is flagged <c>combatStartEnds</c> ends with
    /// <see cref="ConditionEndReason.CombatStart"/> through
    /// <see cref="End(RulesContext, GameState, long, ConditionEndReason)"/>; what it sustains ends with it, also with
    /// <see cref="ConditionEndReason.CombatStart"/>, and no Steeled follows any of these ends (CO 7.2 excepts
    /// <c>combatStart</c>);</item>
    /// <item>an instance running on its record's out-of-combat terms (<see cref="ConditionState.OnOutOfCombatTerms"/>; an
    /// override equal to the list is not) switches to the record's in-combat
    /// <see cref="ConditionDefinition.Duration"/>, counted from now, when that list's effective end comes sooner than what
    /// it has left (CO 5.5, 6.3): its <see cref="ConditionState.Terms"/> are replaced, its
    /// <see cref="ConditionState.TurnsCounted"/> goes to 0 and its charges follow the new terms, with no event. An
    /// instance that does not switch keeps its terms, count and mark.</item>
    /// </list>
    /// Then every unit's <see cref="Unit.HardTurnsLostThisFight"/> resets to 0 (CO 5.7), and its
    /// <see cref="Unit.FrightenedBy"/> and <see cref="Unit.Rallied"/> clear (M1-14a plan call 1), as do its
    /// <see cref="Unit.RoundMarks"/> (M1-16c-2 lead's call 2), <see cref="Unit.EmpowerMarks"/> (M1-20e) and <see cref="Unit.Momentum"/> (M1-20f). The messages are returned to
    /// be held; combat start sorts them (<see cref="SortHeld(ImmutableArray{HeldEntry})"/>) and emits them after
    /// <see cref="CombatStarted"/>. Throws <see cref="InvalidOperationException"/> as <see cref="Read"/> does, or when a
    /// switch would put a record's in-combat duration that breaks the party-facing band on a party holder, or that rolls
    /// a repeat save on an instance with no recorded difficulty: assertions, since <see cref="Insert"/> refuses both.
    /// </summary>
    internal static (ImmutableArray<GameEvent> Held, GameState Next) CombatStart(RulesContext rules, GameState s)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        var held = ImmutableArray.CreateBuilder<GameEvent>();
        var seqs = s.Effects.Where(e => e.Condition is not null).Select(e => e.Seq).ToList();
        foreach (long seq in seqs)
        {
            if (Find(s, seq) is not { } instance)
            {
                continue;
            }

            var (definition, state) = Read(rules, instance);
            if (definition.Flags.CombatStartEnds)
            {
                var (ended, next) = End(rules, s, seq, ConditionEndReason.CombatStart);
                held.AddRange(ended);
                s = next;
                continue;
            }

            if (Switches(definition, state) is not { } terms)
            {
                continue;
            }

            if (s.FindUnit(instance.Holder)!.Faction == Faction.Party
                && ConditionRules.CheckBand(definition, terms, "duration", "condition", partyFacing: true) is { } broken)
            {
                throw new InvalidOperationException(
                    $"{definition.Id} (instance {seq}) cannot switch to its in-combat duration on party unit "
                    + $"{instance.Holder.Value}: {broken.Field}: {broken.Message}");
            }

            // The difficulty carry (M1-12b plan call 7): Insert recorded one for a repeat save the switch would roll.
            if (DurationTerm.HasRepeatSave(terms) && state.RecordedDifficulty is null)
            {
                throw new InvalidOperationException(
                    $"{definition.Id} (instance {seq}) cannot switch to its in-combat duration: it rolls a repeat save, and "
                    + "the instance has no recorded difficulty.");
            }

            var switched = state with { Terms = terms, TurnsCounted = 0, Charges = ChargesOf(terms), OnOutOfCombatTerms = false };
            s = s with { Effects = s.Effects.SetItem(s.Effects.IndexOf(instance), instance with { Condition = switched }) };
        }

        s = s with
        {
            Units = s.Units.Select(u =>
                u.HardTurnsLostThisFight == 0 && u.FrightenedBy.Length == 0 && u.Rallied.Length == 0 && u.RoundMarks.Length == 0 && u.EmpowerMarks.Length == 0 && u.Momentum is null
                    ? u
                    : u with { HardTurnsLostThisFight = 0, FrightenedBy = [], Rallied = [], RoundMarks = [], EmpowerMarks = [], Momentum = null }).ToImmutableArray(),
        };
        return (held.ToImmutable(), s);
    }

    /// <summary>
    /// Combat start's step 3, surprise (M1-13a plan call 12; M1-10 rulings record 5, step 3; CO 18): each unit of
    /// <paramref name="surprised"/> (default: none) in ascending id order, once, skipping any not in the state, is either
    /// resisted (<see cref="ConditionResisted"/>, <see cref="ConditionResistReason.AlreadyControlled"/>, from itself)
    /// when it already holds control (<see cref="Guards.HoldsControl"/>), or given <see cref="SurprisedId"/> through the
    /// pipeline (<see cref="ConditionEntry.EngineGrant"/>, from itself). The grants run outside any own-turn window (the
    /// clock's step is <see cref="ClockStep.None"/> while they run and restored after), so none is own-turn. It draws
    /// nothing and advances no phase. The messages are returned to be held, as step 2's are, each with its sort key for
    /// <see cref="SortHeld(ImmutableArray{HeldEntry})"/>: a <see cref="ConditionResisted"/> is keyed by its holder and the
    /// next effect seq at its emission, so it sorts where its grant would have; the pipeline's messages carry their own
    /// seqs. Throws <see cref="InvalidOperationException"/> when the set names a unit and the rules hold no
    /// <see cref="SurprisedId"/> record (a content error).
    /// </summary>
    internal static (ImmutableArray<HeldEntry> Held, GameState Next) Surprise(
        RulesContext rules, GameState s, ImmutableArray<UnitId> surprised)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        if (surprised.IsDefaultOrEmpty)
        {
            return (ImmutableArray<HeldEntry>.Empty, s);
        }

        if (rules.FindCondition(SurprisedId) is null)
        {
            throw new InvalidOperationException($"Surprise needs a {SurprisedId} condition record, and the rules hold none.");
        }

        var units = new List<UnitId>(surprised);
        units.Sort(SurpriseOrder.Instance);
        var held = ImmutableArray.CreateBuilder<HeldEntry>();
        var step = s.Step;
        s = s with { Step = ClockStep.None };
        for (int i = 0; i < units.Count; i++)
        {
            var unit = units[i];
            if ((i > 0 && units[i - 1] == unit) || s.FindUnit(unit) is null)
            {
                continue;
            }

            if (Guards.HoldsControl(rules, s, unit))
            {
                held.Add(new HeldEntry(
                    new ConditionResisted(SurprisedId, unit, new EffectSource(unit), ConditionResistReason.AlreadyControlled),
                    s.NextEffectSeq));
                continue;
            }

            var (events, next, _, _) = Run(rules, s, new ConditionApplication(SurprisedId, unit, new EffectSource(unit), ConditionEntry.EngineGrant));
            foreach (var e in events)
            {
                held.Add(new HeldEntry(e));
            }

            s = next;
        }

        return (held.ToImmutable(), s with { Step = step });
    }

    /// <summary>
    /// One held combat-start message and its sort seq (M1-13a plan call 12): null for a <see cref="ConditionEnded"/> or
    /// <see cref="ConditionApplied"/>, which carry their own; required for a <see cref="ConditionResisted"/>.
    /// </summary>
    internal readonly record struct HeldEntry(GameEvent Message, long? Seq = null);

    /// <summary>
    /// Combat start's held condition messages in their CO 5.5 order (plan call 14; M1-10 rulings record 5, step 7):
    /// listed by holder, by unit id, then in the order the conditions were applied (the seq of the instance each message
    /// is about), then in emission order. Throws <see cref="ArgumentException"/> for a message that is not a
    /// <see cref="ConditionEnded"/> or <see cref="ConditionApplied"/> (a keyed <see cref="ConditionResisted"/> goes
    /// through <see cref="SortHeld(ImmutableArray{HeldEntry})"/>).
    /// </summary>
    internal static ImmutableArray<GameEvent> SortHeld(ImmutableArray<GameEvent> held) =>
        SortHeld([.. held.Select(e => new HeldEntry(e))]);

    /// <summary>
    /// <see cref="SortHeld(ImmutableArray{GameEvent})"/> over keyed messages (M1-13a plan call 12): a
    /// <see cref="ConditionResisted"/> sorts by its holder and its entry's seq (the next effect seq when it was emitted).
    /// An entry's seq, when given, overrides the message's own. Throws <see cref="ArgumentException"/> for a message
    /// that is not a <see cref="ConditionEnded"/>, <see cref="ConditionApplied"/> or <see cref="ConditionResisted"/>, or
    /// for a <see cref="ConditionResisted"/> with no seq.
    /// </summary>
    internal static ImmutableArray<GameEvent> SortHeld(ImmutableArray<HeldEntry> held)
    {
        var keyed = new List<HeldMessage>(held.Length);
        for (int i = 0; i < held.Length; i++)
        {
            var message = held[i].Message;
            var (holder, seq) = message switch
            {
                ConditionEnded e => (e.Holder, held[i].Seq ?? e.Seq),
                ConditionApplied a => (a.Holder, held[i].Seq ?? a.Seq),
                ConditionResisted r when held[i].Seq is { } key => (r.Holder, key),
                ConditionResisted => throw new ArgumentException("A held ConditionResisted needs its seq key.", nameof(held)),
                _ => throw new ArgumentException($"{message.GetType().Name} is not a held condition message.", nameof(held)),
            };
            keyed.Add(new HeldMessage(holder.Value, seq, i, message));
        }

        keyed.Sort(HeldOrder.Instance);
        return [.. keyed.Select(k => k.Message)];
    }

    // The in-combat terms an instance on its record's out-of-combat terms switches to, or null when it keeps its own
    // (CO 5.5: "if that is shorter"; plan call 14).
    private static ImmutableArray<DurationTerm>? Switches(ConditionDefinition d, ConditionState c)
    {
        if (!c.OnOutOfCombatTerms || d.Duration.IsEmpty)
        {
            return null;
        }

        var terms = Sorted(d.Duration);
        long? left = Left(c.Terms, c);
        long? fresh = Left(terms, c with { TurnsCounted = 0 });
        return fresh is { } shorter && (left is null || shorter < left) ? terms : null;
    }

    // The counted turns an instance on `terms` has left before its first terminator's effective end (CO 6.3): turns for
    // turns; the cap for saveEnds, trigger, staged and sustained; a charges term's fallback; the value for decay (a
    // charges term's decay fallback included); 1 for
    // a window (it ends by the source's next turn); null (never) for untilRest, untilCamp and a trigger without a cap.
    private static long? Left(ImmutableArray<DurationTerm> terms, ConditionState c)
    {
        long? least = null;
        foreach (var term in terms)
        {
            long? left = term is DurationTerm.Decay or DurationTerm.Charges { Fallback: DurationTerm.Decay }
                ? c.Value
                : EffectiveEnd(term) is { } end ? Math.Max(0, end - c.TurnsCounted) : null;
            if (left is { } l && (least is null || l < least))
            {
                least = l;
            }
        }

        return least;
    }

    private static long? EffectiveEnd(DurationTerm term) => term switch
    {
        DurationTerm.Turns t => t.N,
        DurationTerm.SaveEnds t => t.Cap,
        DurationTerm.TriggerEnd t => t.Cap,
        DurationTerm.Sustained t => t.Max,
        DurationTerm.Staged t => t.Cap,
        DurationTerm.Charges t => EffectiveEnd(t.Fallback),
        DurationTerm.UntilSourceTurnStart or DurationTerm.UntilSourceTurnEnd => 1,
        _ => null,
    };

    private static ImmutableArray<DurationTerm> Sorted(ImmutableArray<DurationTerm> terms)
    {
        var sorted = new List<DurationTerm>(terms);
        sorted.Sort(DurationTermOrder.Instance);
        return [.. sorted];
    }

    private static int? ChargesOf(ImmutableArray<DurationTerm> terms)
    {
        foreach (var term in terms)
        {
            if (term is DurationTerm.Charges c)
            {
                return c.N;
            }
        }

        return null;
    }

    // Ascending unit id: total, since a UnitId is its id.
    [TotalComparer]
    private sealed class SurpriseOrder : IComparer<UnitId>
    {
        public static readonly SurpriseOrder Instance = new();

        public int Compare(UnitId x, UnitId y) => x.Value.CompareTo(y.Value);
    }

    // One held message with its sort key: holder id, the seq it is about, its emission index.
    private sealed record HeldMessage(int Holder, long Seq, int Index, GameEvent Message);

    // Holder, then seq, then emission index: a total order, since emission indexes are unique.
    [TotalComparer]
    private sealed class HeldOrder : IComparer<HeldMessage>
    {
        public static readonly HeldOrder Instance = new();

        public int Compare(HeldMessage? x, HeldMessage? y)
        {
            ArgumentNullException.ThrowIfNull(x);
            ArgumentNullException.ThrowIfNull(y);
            int c = x.Holder.CompareTo(y.Holder);
            if (c == 0)
            {
                c = x.Seq.CompareTo(y.Seq);
            }

            return c != 0 ? c : x.Index.CompareTo(y.Index);
        }
    }

    /// <summary>
    /// The definition and condition part of <paramref name="instance"/>, where rules are present (plan call 2). Throws
    /// <see cref="ArgumentException"/> if it has no condition part, and <see cref="InvalidOperationException"/> if its id
    /// names no condition definition, it is marked hard but its definition is no lockout part (hard, not harmful, or denying neither turn part; M1-12b plan call 14),
    /// it is marked own-turn but is not hard-like (<see cref="Guards.IsHardLike"/>), or it is on its record's
    /// out-of-combat terms with no recorded difficulty while the in-combat duration rolls a repeat save (M1-12b plan
    /// call 7).
    /// </summary>
    internal static (ConditionDefinition Definition, ConditionState State) Read(RulesContext rules, EffectInstance instance)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(instance);
        var state = instance.Condition
            ?? throw new ArgumentException($"Instance {instance.Seq} ({instance.EffectId}) is not a condition instance.", nameof(instance));
        var definition = rules.FindCondition(instance.EffectId)
            ?? throw new InvalidOperationException(
                $"Instance {instance.Seq} has a condition part, but \"{instance.EffectId}\" names no condition definition.");
        if (state.MarkedHard && !Markable(definition))
        {
            throw new InvalidOperationException(
                $"Instance {instance.Seq} ({instance.EffectId}) is marked hard, but only a lockout part, a harmful condition "
                + "that is not hard and denies the action or the bonus action, can be.");
        }

        if (state.OwnTurn && !Guards.IsHardLike(definition, state))
        {
            throw new InvalidOperationException(
                $"Instance {instance.Seq} ({instance.EffectId}) is marked own-turn, but only a hard or marked-hard instance can be.");
        }

        // The difficulty carry (M1-12b plan call 7): a switch target that rolls a repeat save has its difficulty.
        if (state.OnOutOfCombatTerms && state.RecordedDifficulty is null && DurationTerm.HasRepeatSave(definition.Duration))
        {
            throw new InvalidOperationException(
                $"Instance {instance.Seq} ({instance.EffectId}) is on its out-of-combat terms with no recorded difficulty, "
                + "but the in-combat duration it may switch to rolls a repeat save.");
        }

        return (definition, state);
    }

    // A marked instance always comes from a lockout part (plan call 14): harmful, not hard, denying a turn part.
    private static bool Markable(ConditionDefinition d) =>
        d.Polarity == ConditionPolarity.Harmful && !d.IsHard && (d.Denies.Action || d.Denies.Bonus);

    // CO 5.2: the Act phase of the wearer's own turn in combat; out of combat, the tick's step phase.
    private static bool InOwnTurnWindow(GameState s, UnitId holder)
    {
        if (s.Step != ClockStep.Act)
        {
            return false;
        }

        if (s.Combat is not { } combat)
        {
            return true;
        }

        return !combat.TurnVacated && !combat.BeforeRound1 && combat.Current < combat.Order.Length && combat.CurrentUnit == holder;
    }

    private static int Value(ConditionDefinition d, int? given)
    {
        int value = given ?? 1;
        return ValueProblem(d, value) is { } problem ? throw new ArgumentException(problem, nameof(given)) : value;
    }

    /// <summary>
    /// Why <paramref name="value"/> is outside <paramref name="d"/>'s intensity (1 for binary, charges and staged; up to
    /// the cap for valued, decay and accumulating), or null when it is inside. Insert and the load check of a relation's
    /// <c>value</c> (M1-12b plan call 17) share it.
    /// </summary>
    internal static string? ValueProblem(ConditionDefinition d, int value)
    {
        int max = d.Intensity.Kind switch
        {
            IntensityKind.Valued or IntensityKind.Decay => d.Intensity.ValueCap ?? 1,
            IntensityKind.Accumulating => d.Intensity.LevelCap ?? 1,
            _ => 1,
        };
        return value >= 1 && value <= max ? null : $"{d.Id} takes a value from 1 to {max}; {value} was given.";
    }

    /// <summary>
    /// CO 17.1: the first problem of a duration override <paramref name="terms"/> for <paramref name="d"/>, paths under
    /// <paramref name="at"/>: its structure, the CO 5.3 band for the side it targets, and its rule events. Insert and the
    /// load check of a relation's <c>duration</c> (M1-12b plan call 17) share it.
    /// </summary>
    internal static ConditionProblem? OverrideProblem(
        RulesContext rules, ConditionDefinition d, ImmutableArray<DurationTerm> terms, string at, bool partyFacing) =>
        ConditionRules.CheckTerms(d, terms, at, "condition")
            ?? ConditionRules.CheckBand(d, terms, at, "condition", partyFacing)
            ?? rules.CheckTermEvents(terms, at);

    // CO 17.1: an override is validated against the CO 5.3 band for the side it targets, and its events must be known.
    private static void CheckOverride(RulesContext rules, ConditionDefinition d, ImmutableArray<DurationTerm> terms, bool partyFacing)
    {
        if (terms.IsDefaultOrEmpty)
        {
            throw new ArgumentException($"A duration override for {d.Id} needs at least one term.", nameof(terms));
        }

        if (OverrideProblem(rules, d, terms, "duration", partyFacing) is { } problem)
        {
            throw new ArgumentException($"The duration override for {d.Id} is refused at {problem.Field}: {problem.Message}", nameof(terms));
        }
    }

    // The condition instance `conditionId` that `holder` holds, or null. Internal since M1-17g-1, so the gear step's
    // reader (Armour.GearPreventionOf) asks "already holds" through the pipeline's own query.
    internal static EffectInstance? Held(GameState s, string conditionId, UnitId holder)
    {
        foreach (var e in s.Effects)
        {
            if (e.Condition is not null && e.Holder == holder && string.Equals(e.EffectId, conditionId, StringComparison.Ordinal))
            {
                return e;
            }
        }

        return null;
    }

    private static EffectInstance? Find(GameState s, long seq)
    {
        foreach (var e in s.Effects)
        {
            if (e.Seq == seq)
            {
                return e;
            }
        }

        return null;
    }

    private static ConditionDefinition Core(string id) =>
        new(
            CoreFile,
            id,
            ConditionPolarity.Beneficial,
            null,
            ImmutableArray<string>.Empty,
            null,
            Denies.None,
            ImmutableArray<DurationTerm>.Empty,
            ImmutableArray<DurationTerm>.Empty,
            Intensity.Binary,
            ConditionFlags.None with { CombatOnly = true },
            ImmutableArray<string>.Empty,
            ImmutableArray<string>.Empty,
            null,
            ImmutableArray<Modifier>.Empty,
            ImmutableArray<Trigger>.Empty,
            ImmutableArray<string>.Empty,
            ImmutableArray<Relation>.Empty);
}
