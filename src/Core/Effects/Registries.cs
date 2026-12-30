using System;
using System.Collections.Immutable;
using System.Linq;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;

namespace Dungeon.Core.Effects;

/// <summary>How a derived number folds its modifiers (M1-07 plan call 1; <c>docs/effects-vocabulary.md</c>).</summary>
public enum NumberRule
{
    /// <summary>
    /// The source-kind regime: <c>condition</c> modifiers give the best bonus plus the worst penalty (CO 6.7), every
    /// other kind sums (SM 9), and the two groups add.
    /// </summary>
    Stack,

    /// <summary>
    /// The ability rule, whatever the source kind: the base plus the highest bonus, capped, plus the worst penalty
    /// (SM 5.1: "+5 after all bonuses"; "a bonus and a penalty both apply").
    /// </summary>
    AbilityScore,

    /// <summary>
    /// <see cref="Stack"/> for the flat changes, then at most one halving rounding down, and any <c>zero</c>
    /// overrides everything (CO 6.7).
    /// </summary>
    Speed,
}

/// <summary>
/// A derived number's base for one unit, before the unit's effects fold in. Nothing derived is stored (SM 9): the base
/// reads what the unit stores and, through <see cref="NumberBaseArgs.Number"/>, other derived numbers of the same unit
/// after their effects (max HP reads Constitution, a save reads two abilities). It must be pure and make no draws.
/// </summary>
public delegate long NumberBase(NumberBaseArgs args);

/// <summary>What a <see cref="NumberBase"/> reads: the state, the unit, and the unit's other derived numbers.</summary>
public sealed class NumberBaseArgs
{
    private readonly RulesContext _rules;
    private readonly ImmutableArray<string> _path;

    internal NumberBaseArgs(RulesContext rules, GameState state, Unit unit, ImmutableArray<string> path)
    {
        _rules = rules;
        _path = path;
        State = state;
        Unit = unit;
    }

    /// <summary>
    /// The rules in force, for a content pool's maximum, which the unit's class and its picks decide
    /// (<see cref="ClassModel.Classes.PoolMax"/>).
    /// </summary>
    internal RulesContext Rules => _rules;

    /// <summary>The state the number is folded on.</summary>
    public GameState State { get; }

    /// <summary>The unit whose number it is.</summary>
    public Unit Unit { get; }

    /// <summary>
    /// The unit's derived number <paramref name="numberId"/>, folded with its effects, as
    /// <see cref="Effects.Number"/> gives it. Throws <see cref="ArgumentException"/> for an unknown number, and
    /// <see cref="InvalidOperationException"/> naming the path if the read closes a cycle of bases.
    /// </summary>
    public long Number(string numberId) => Effects.Fold(_rules, State, Unit.Id, numberId, _path);

    /// <summary>
    /// As <see cref="Number"/>, leaving out the modifiers of every condition-kind definition, as
    /// <see cref="Effects.NumberExcludingConditions"/> gives it (M1-15a plan call 5: capacity reads Strength excluding
    /// conditions, ITEMS 5.4).
    /// </summary>
    public long NumberExcludingConditions(string numberId) =>
        Effects.Fold(_rules, State, Unit.Id, numberId, _path, skipConditions: true);

    /// <summary>The inventory tuning in force (<see cref="RulesContext.Inventory"/>), for the capacity base.</summary>
    public InventoryTuning Inventory => _rules.Inventory;

    /// <summary>
    /// The unit's AC base parts (<see cref="Armour.PartsOf"/>; M1-17b lead's call 2, critic B1): its armour value, Dexterity
    /// mode and cap, and active-set shield part. They read the armour slot, the active set's off hand, the seams and the
    /// level, and no derived number, so the base still reads Dexterity through <see cref="Number"/> and the cycle guard
    /// holds.
    /// </summary>
    internal ArmourParts ArmourParts => Armour.PartsOf(_rules, State, Unit);

    /// <summary>
    /// The unit's armour speed penalty (M1-17c lead's calls 1 and 2; AR 7.1, AR 7.3): Weighty, plus the Strained penalty
    /// once when its Strength excluding conditions (gear counted) is below the larger threshold of its worn armour and
    /// active-set shield (<see cref="Armour.LoadOf"/>). Strength is folded only when there is a threshold, through
    /// <see cref="NumberExcludingConditions"/>, so the cycle guard holds; the test is <see cref="Armour.Strains"/>, so speed
    /// and <see cref="Armour.IsStrained"/> never disagree (Review Focus 1).
    /// </summary>
    internal int ArmourSpeedPenalty
    {
        get
        {
            var load = Armour.LoadOf(_rules, State, Unit);
            bool strained = load.Threshold is not null
                && Armour.Strains(load.Threshold, NumberExcludingConditions(StatIds.Number(Ability.Strength)));
            return checked(load.WeightyPenalty + (strained ? load.StrainedPenalty : 0));
        }
    }

    /// <summary>
    /// The unit's Clatter (M1-17c lead's call 9; AR 7.3): <see cref="Armour.ClatterOf"/>, which the <c>stealth</c> skill
    /// base subtracts. It reads the armour slot and the seam, and no derived number, so the cycle guard holds.
    /// </summary>
    internal int ArmourClatter => Armour.ClatterOf(_rules, State, Unit);
}

/// <summary>
/// A derived number effects can change: its id (a modifier's <c>target</c>), its fold rule, its base per unit, a cap
/// and a floor. Only an <see cref="NumberRule.AbilityScore"/> number may have a cap (SM 5.1, the only cap the designs
/// give); <see cref="RulesContext"/> rejects a cap on any other rule. The floor binds after the rule's whole result,
/// cap included: the value is max(result, floor) (M1-09 plan call 5; Recovery "minimum 1", DH 8). The context rejects a
/// floor on an <see cref="NumberRule.AbilityScore"/> number (SM 12 leaves ability floors open) and on a
/// <see cref="NumberRule.Speed"/> number (speed 0 overrides everything, CO 6.7). Numbers are integers (SM 3).
/// </summary>
public sealed record DerivedNumber(string Id, NumberRule Rule, NumberBase Base, long? Cap, long? Floor = null)
{
    /// <summary>A number whose base is the same constant for every unit.</summary>
    public DerivedNumber(string id, NumberRule rule, long constantBase, long? cap, long? floor = null)
        : this(id, rule, _ => constantBase, cap, floor)
    {
    }
}

/// <summary>The production derived-number table (plan call 5). Later steps add rows; tests pass their own tables.</summary>
public static class DerivedNumbers
{
    /// <summary>
    /// <c>speed</c> (SM 6, base 6 squares less Weighty and Strained, M1-17c <see cref="Armour.LoadOf"/>), then the M1-08
    /// stat rows (<see cref="Dungeon.Core.Stats.StatNumbers.Rows"/>).
    /// The context sorts them by id.
    /// </summary>
    public static ImmutableArray<DerivedNumber> Core { get; } =
        [
            new DerivedNumber("speed", NumberRule.Speed, a => checked(6 - a.ArmourSpeedPenalty), null),
            .. Dungeon.Core.Stats.StatNumbers.Rows,
        ];
}

/// <summary>The production roll-target table: the targets a <c>rollMode</c> modifier may name (plan call 5).</summary>
public static class RollTargets
{
    /// <summary>
    /// <c>attackRoll</c> (the holder's own attack rolls) and <c>attacksAgainst</c> (attack rolls made against the
    /// holder), then the M1-08 save and skill targets (<see cref="Dungeon.Core.Stats.StatNumbers.RollTargets"/>).
    /// </summary>
    public static ImmutableArray<string> Core { get; } =
        ["attackRoll", "attacksAgainst", .. Dungeon.Core.Stats.StatNumbers.RollTargets];
}

/// <summary>
/// The production flag tables: the targets and names a <c>flag</c> modifier may give (plan call 5). A flag is a
/// boolean a unit's active effects set on it, read with <see cref="Effects.Flag"/>.
/// </summary>
public static class Flags
{
    /// <summary>The flag targets, ordinal: <c>unit</c> (the effect's holder). Fixed in code; not a registry parameter.</summary>
    public static ImmutableArray<string> Targets { get; } = ["unit"];

    /// <summary>
    /// The condition flags, ordinal: M1-13a's six (plan call 1): <c>autoFail.fortitude</c>, <c>autoFail.reflex</c> and
    /// <c>autoFail.will</c> (the save fails without a roll; Stunned's Reflex), <c>incapacitated</c> (CO 18's derived
    /// flag), <c>noOwnMovement</c> (own movement 0; forced movement still moves it) and <c>noReaction</c>; and M1-13b's
    /// <c>crawling</c> (Prone's per-step cost; M1-13b plan call 2). Seven in all.
    /// </summary>
    public static ImmutableArray<string> ConditionFlagNames { get; } =
        ["autoFail.fortitude", "autoFail.reflex", "autoFail.will", "crawling", "incapacitated", "noOwnMovement", "noReaction"];

    /// <summary>
    /// The flag names, ordinal: the 30 M1-09 ladder flags (<see cref="Dungeon.Core.Damage.DamageIds.LadderFlags"/>:
    /// <c>resistant.&lt;type&gt;</c>, <c>weak.&lt;type&gt;</c> and <c>immune.&lt;type&gt;</c> per damage type; M1-09
    /// plan call 6) and the seven condition flags (<see cref="ConditionFlagNames"/>: M1-13a's six incapacitation and
    /// denial flags, plan call 1, and M1-13b's <c>crawling</c>, M1-13b plan call 2).
    /// The other steps that read a flag (M1-14 Dodge and Hide, M1-17 Raise) add their rows; tests pass their own table.
    /// The context sorts them.
    /// </summary>
    public static ImmutableArray<string> Core { get; } =
        [.. Dungeon.Core.Damage.DamageIds.LadderFlags.Concat(ConditionFlagNames).OrderBy(f => f, StringComparer.Ordinal)];
}

/// <summary>
/// A rule event a trigger's <c>on</c> may name: its id, the <see cref="GameEvent"/> type that raises it, and its
/// subject, the unit a <c>holder</c>-scope trigger compares with its holder and <c>"to": "subject"</c> gives an effect
/// to. Built with <see cref="Of{T}"/>.
/// </summary>
public sealed record RuleEvent
{
    private RuleEvent(string id, Type eventType, Func<GameEvent, UnitId> subject)
    {
        Id = id;
        EventType = eventType;
        Subject = subject;
    }

    /// <summary>The id content names in a trigger's <c>on</c>.</summary>
    public string Id { get; }

    /// <summary>The event type that raises it: an event raises it when its runtime type is exactly this.</summary>
    public Type EventType { get; }

    /// <summary>The event's subject unit.</summary>
    public Func<GameEvent, UnitId> Subject { get; }

    /// <summary>The rule event <paramref name="id"/>, raised by each <typeparamref name="T"/>, with the given subject.</summary>
    public static RuleEvent Of<T>(string id, Func<T, UnitId> subject)
        where T : GameEvent
    {
        ArgumentNullException.ThrowIfNull(id);
        ArgumentNullException.ThrowIfNull(subject);
        return new RuleEvent(id, typeof(T), e => subject((T)e));
    }
}

/// <summary>The production rule-event table: the events a trigger's <c>on</c> may name (plan call 5).</summary>
public static class RuleEvents
{
    /// <summary>
    /// The rows, ordinal by id: <c>abilityResolved</c>, raised by <see cref="AbilityResolved"/> (an ability use has
    /// resolved every target; the subject is the user; M1-11 plan call 9, AB's <c>ownActionResolved</c>);
    /// <c>combatStarted</c>, raised by <see cref="CombatStarted"/> (the subject is the first
    /// unit in the order); <c>conditionApplied</c> and <c>conditionEnded</c>, raised by <see cref="ConditionApplied"/>
    /// (a Steeled re-stamp included) and <see cref="ConditionEnded"/> (the subject is the holder; M1-12b plan call 12: a
    /// condition's own <c>conditionApplied</c> trigger fires, its own <c>conditionEnded</c> trigger never does, since the
    /// instance is gone); <c>turnEnded</c> and <c>turnStarted</c>, raised by <see cref="TurnEnded"/> and
    /// <see cref="TurnStarted"/> (the subject is the turn's unit; M1-10 plan call 14); <c>unitDied</c>, raised by
    /// <see cref="UnitDied"/> (the subject is the dead unit, whose effects are already gone, so only other units'
    /// triggers answer it; plan call 14); <c>unitMoved</c>, raised by
    /// <see cref="UnitMoved"/> (a unit finished a move; the subject is that unit); <c>grappleEscaped</c> and
    /// <c>unitStood</c>, raised by <see cref="GrappleEscaped"/> and <see cref="UnitStood"/> (the subject is the unit that
    /// escaped or stood; M1-13a plan call 1: registered then; <see cref="UnitStood"/> is raised by Stand
    /// (M1-13b plan call 4), by an Escape that stands the unit up (M1-14a) and by a heal with a talent that does (M1-21b;
    /// VG 7.6, Grim Resolve), and <see cref="GrappleEscaped"/> by an Escape). <c>docs/effects-vocabulary.md</c> section 6 keeps the same table.
    /// </summary>
    public static ImmutableArray<RuleEvent> Core { get; } =
        [
            RuleEvent.Of<AbilityResolved>("abilityResolved", e => e.User),
            RuleEvent.Of<CombatStarted>("combatStarted", e => e.Order[0].Unit),
            RuleEvent.Of<ConditionApplied>("conditionApplied", e => e.Holder),
            RuleEvent.Of<ConditionEnded>("conditionEnded", e => e.Holder),
            RuleEvent.Of<GrappleEscaped>("grappleEscaped", e => e.Unit),
            RuleEvent.Of<TurnEnded>("turnEnded", e => e.Unit),
            RuleEvent.Of<TurnStarted>("turnStarted", e => e.Unit),
            RuleEvent.Of<UnitDied>("unitDied", e => e.Unit),
            RuleEvent.Of<UnitMoved>("unitMoved", e => e.Unit),
            RuleEvent.Of<UnitStood>("unitStood", e => e.Unit),
        ];
}
