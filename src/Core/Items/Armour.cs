using System;
using System.Collections.Immutable;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.ClassModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Dungeon.Core.Stats;

namespace Dungeon.Core.Items;

// The class shares its name with its namespace, so name it explicitly inside this namespace.
using CoreConditions = Dungeon.Core.Conditions.Conditions;

/// <summary>
/// A unit's armour training (AR 7.2): the heaviest category it is trained in. Each step includes the ones below it, so
/// <c>(int)category + 1</c> is the step that covers an <see cref="ArmourCategory"/>.
/// </summary>
public enum ArmourTraining
{
    /// <summary>Trained in no armour.</summary>
    None,

    /// <summary>Trained in light armour.</summary>
    Light,

    /// <summary>Trained in light and medium armour.</summary>
    Medium,

    /// <summary>Trained in every armour category.</summary>
    Heavy,
}

/// <summary>
/// One entry of the armour training seam (M1-17b lead's call 5; AR 7.2): <paramref name="Unit"/>'s armour training and
/// whether it is trained in shields. A unit with no entry has its class's training
/// (<see cref="Items.Armour.TrainingOf"/>).
/// </summary>
public sealed record UnitArmourTraining(UnitId Unit, ArmourTraining Armour, bool Shields);

/// <summary>
/// One entry of the monster and natural armour seam (M1-17b lead's call 10; AR 12.1): what <paramref name="Unit"/> wears
/// and holds for AC. <paramref name="Worn"/> is worn armour (an item with an <see cref="ItemDefinition.Armour"/>
/// sub-record), or <paramref name="NaturalOffset"/> is natural armour (medium value plus the offset, from
/// <see cref="Armour.NaturalOffsetMin"/> to <see cref="Armour.NaturalOffsetMax"/>), at most one of the two;
/// <paramref name="Shield"/> is a held shield (an item with a <see cref="ItemDefinition.Shield"/> sub-record). An entry
/// decides alone: the unit's inventory is not read. M1-22d replaces the seam with the monster records. <c>metal</c> arrives
/// with the rust rule (AR 9.4), a later step.
/// </summary>
public sealed record MonsterArmour(UnitId Unit, ItemDefinition? Worn, int? NaturalOffset, ItemDefinition? Shield);

/// <summary>
/// Why a unit's armour verb is off (AR 8.1 rule 3; M1-17c lead's call 14), or <see cref="None"/> when it is on. The
/// members after <see cref="None"/> are in <see cref="Armour.VerbStatus"/>'s order, the first that holds winning; the
/// order affects display only (M1-25).
/// </summary>
public enum ArmourVerbOff
{
    /// <summary>The verb is on.</summary>
    None,

    /// <summary>No armour is worn, or the worn armour names no armour verb record.</summary>
    NoVerb,

    /// <summary>The verb's wave is later than the build (<see cref="Waves.IsInert"/>).</summary>
    LaterWave,

    /// <summary>The wearer is a minion: every armour verb is off on one (lead's call 7).</summary>
    Minion,

    /// <summary>The wearer is not trained in the armour's category (AR 7.2; never asked of a seam entry).</summary>
    Untrained,

    /// <summary>The wearer is Strained by the worn armour itself (AR 7.1; lead's call 6).</summary>
    Strained,
}

/// <summary>
/// What a unit's AC base reads (M1-17b lead's calls 1 and 2; AR 6.1): the armour <paramref name="Value"/> (worn, natural
/// or unarmoured, by the wearer's band), the <paramref name="Dex"/> mode and its <paramref name="DexCap"/>, and the
/// active set's <paramref name="Shield"/> part (0 without a trained shield there). It reads no derived number: Dexterity
/// is folded by the caller through <see cref="Effects.NumberBaseArgs.Number"/>, so the cycle guard holds.
/// </summary>
internal readonly record struct ArmourParts(long Value, DexMode Dex, int DexCap, int Shield);

/// <summary>
/// What a unit's speed base reads of its armour (M1-17c lead's calls 1 and 6; AR 7.1, AR 7.3): the Weighty penalty, the
/// larger Strength threshold of its worn armour and active-set shield (null with neither), and the Strained penalty, paid
/// once when the unit's Strength excluding conditions is below the threshold (<see cref="Armour.Strains"/>). It reads no
/// derived number: Strength is folded by the caller through <see cref="Effects.NumberBaseArgs.NumberExcludingConditions"/>.
/// </summary>
internal readonly record struct ArmourLoad(int WeightyPenalty, int? Threshold, int StrainedPenalty);

/// <summary>
/// What an attack asks of the defender's AC (M1-17b lead's call 11; AR 6.1): <paramref name="Pry"/> drops the shield part
/// (W 7.1 :672). <see cref="Plain"/> is the visible AC's attack. M2 adds the piercing inputs (AR 9.1).
/// </summary>
public readonly record struct AcAttack(bool Pry)
{
    /// <summary>An attack with no AC input: it meets the visible AC.</summary>
    public static AcAttack Plain => default;

    /// <summary>The AC input of an attack whose verb is <paramref name="verb"/>: Pry iff it is <see cref="VerbIds.Pry"/>.</summary>
    internal static AcAttack Of(VerbDefinition? verb) => new(verb is { Id: VerbIds.Pry });
}

/// <summary>
/// The one gear effect that changed a weapon attack's roll mode (M1-17f-2; AR 8.1 rule 6, the roll-mode cap):
/// <paramref name="Id"/> is its source (<see cref="ArmourVerbIds.Supple"/> for Supple and for Ghost Step, M1-17f-2 lead's
/// call 6; <see cref="PropertyRules.ForewarnedId"/>; <see cref="PropertyRules.HailguardId"/>), <paramref name="Instance"/>
/// the item instance whose charge it spends (Hailguard's shield only; null otherwise) and <paramref name="From"/> the
/// mode before the gear. The plan's mode with it is its <c>Setup.Mode</c>. Derived per plan
/// (<see cref="Armour.GearRollMode"/>), never stored.
/// </summary>
internal readonly record struct GearMode(string Id, int? Instance, RollMode From);

/// <summary>
/// A gear prevention that would stop a condition application at the CO 9.2 gear step (AR 14.1, AR-51; M1-17g-1):
/// <paramref name="Armour"/> is the worn armour instance whose pool it spends and <paramref name="Pool"/> the pool key on
/// it (<c>averb.ringed</c>; the key is also the <see cref="ArmourVerbFired"/> source). Derived per application
/// (<see cref="Armour.GearPreventionOf"/>), never stored. A crit guard is a <see cref="CritGuard"/>.
/// </summary>
internal readonly record struct GearPrevention(int Armour, string Pool);

/// <summary>
/// The gear that turns a critical hit into a normal hit at W 7.5 step 6 (AR 8.1 rule 7; M1-17g-2):
/// <paramref name="Armour"/> is the worn armour instance whose pool it spends and <paramref name="Pool"/> the pool key.
/// Derived per plan (<see cref="Armour.CritGuardOf"/>), never stored; spent by <c>Resolution</c>, never through
/// <see cref="Armour.SpendGearPrevention"/> (lead's call 2).
/// </summary>
internal readonly record struct CritGuard(int Armour, string Pool);

/// <summary>
/// The armour queries (M1-17b). Training is derived, never stored on a unit, an item or the save: it is read from the
/// unit's class record (M1-19b) beneath the <see cref="RulesContext.ArmourTrainings"/> test seam, which outranks it; M1-22
/// brings the monsters' data (loadouts). Never ask <see cref="Training.IsTrained"/> for armour or shields: it throws for a
/// family with no weapon training.
/// </summary>
public static class Armour
{
    /// <summary>The visible AC's derived-number id (AR 6.1). The only place the literal is written (lead's call 17).</summary>
    public const string NumberId = "armourClass";

    /// <summary>The lowest natural armour offset (AR 12.1).</summary>
    public const int NaturalOffsetMin = -3;

    /// <summary>The highest natural armour offset (AR 12.1).</summary>
    public const int NaturalOffsetMax = 2;

    /// <summary>
    /// Raise's AC bonus (AR 14.5; M1-17f-1 lead's call 10): added to the shield part while the holder's budget is
    /// <see cref="Combat.TurnBudget.Raised"/> and the shield part is above 0, so Pry drops it with the part.
    /// </summary>
    public const int RaiseBonus = 2;

    /// <summary>
    /// <paramref name="unit"/>'s armour training and shield training (AR 7.2): its <see cref="RulesContext.ArmourTrainings"/>
    /// entry (a test seam, which outranks the class), else what its class starts with, never the class's ceilings (M1-19b;
    /// <see cref="ClassDefinition.ArmourTraining"/>, <see cref="ClassDefinition.Shields"/>), else <c>(Heavy, true)</c> for a
    /// unit without a class, party or enemy, until M1-22 brings the monsters' data ("monsters are trained in their
    /// loadouts", settled). The weapon seam <see cref="RulesContext.UntrainedUnits"/> is not read. Throws
    /// <see cref="ArgumentException"/> for a unit not in the state, and <see cref="InvalidOperationException"/> for a class
    /// id that names no record (<see cref="Classes.Of"/>).
    /// </summary>
    public static (ArmourTraining Armour, bool Shields) TrainingOf(RulesContext rules, GameState s, UnitId unit)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        var found = s.FindUnit(unit) ?? throw new ArgumentException($"Unit {unit.Value} is not in the state.", nameof(unit));
        foreach (var entry in rules.ArmourTrainings)
        {
            if (entry.Unit == unit)
            {
                return (entry.Armour, entry.Shields);
            }
        }

        return Classes.Of(rules, found) is { } held ? (held.ArmourTraining, held.Shields) : (ArmourTraining.Heavy, true);
    }

    /// <summary>Whether <paramref name="unit"/> is trained in armour of <paramref name="category"/> (AR 7.2).</summary>
    public static bool IsTrained(RulesContext rules, GameState s, UnitId unit, ArmourCategory category) =>
        (int)TrainingOf(rules, s, unit).Armour >= checked((int)category + 1);

    /// <summary>Whether <paramref name="unit"/> is trained in shields (AR 7.2's <c>shields</c> boolean).</summary>
    public static bool IsShieldTrained(RulesContext rules, GameState s, UnitId unit) => TrainingOf(rules, s, unit).Shields;

    /// <summary>
    /// The training half of AR 16.3's <c>CanWear</c> (AR-33): <see cref="CommandError.Untrained"/> for armour whose
    /// category <paramref name="unit"/> is not trained in, or a shield when it lacks shield training; otherwise, and for
    /// any item that is neither armour nor a shield, <see cref="CommandError.None"/>. No slot parameter until M2: the slot
    /// only feeds <see cref="CommandError.LocationOccupied"/> (worn pieces, M2; lead's call 8). Throws
    /// <see cref="ArgumentException"/> for a unit not in the state.
    /// </summary>
    public static CommandError CanWear(RulesContext rules, GameState s, UnitId unit, ItemDefinition item)
    {
        ArgumentNullException.ThrowIfNull(item);
        var (armour, shields) = TrainingOf(rules, s, unit);
        if (item.Armour is { } worn)
        {
            return (int)armour >= checked((int)worn.Category + 1) ? CommandError.None : CommandError.Untrained;
        }

        if (item.Shield is not null)
        {
            return shields ? CommandError.None : CommandError.Untrained;
        }

        return CommandError.None;
    }

    /// <summary>
    /// <paramref name="unit"/>'s visible AC (AR 6.1, Pry false): the <see cref="NumberId"/> number, its base
    /// (<see cref="PartsOf"/>: value + Dexterity term + shield part) with traits and conditions folded on top. Throws
    /// <see cref="ArgumentException"/> for a unit not in the state.
    /// </summary>
    public static long VisibleAC(RulesContext rules, GameState s, UnitId unit) =>
        Effects.Effects.Number(rules, s, unit, NumberId);

    /// <summary>
    /// The AC <paramref name="attack"/> meets on <paramref name="unit"/> (AR 6.1): <see cref="VisibleAC"/>, less the
    /// <see cref="ShieldPart"/> when the attack is <see cref="AcAttack.Pry"/>. Throws <see cref="ArgumentException"/> for a
    /// unit not in the state.
    /// </summary>
    public static long AC(RulesContext rules, GameState s, UnitId unit, AcAttack attack) =>
        checked(VisibleAC(rules, s, unit) - (attack.Pry ? ShieldPart(rules, s, unit) : 0));

    /// <summary>
    /// The AC <paramref name="unit"/>'s active-set shield gives (AR 10.1): the <see cref="ArmourParts.Shield"/> of
    /// <see cref="PartsOf"/>, so the base and Pry read one number. Throws <see cref="ArgumentException"/> for a unit not in
    /// the state.
    /// </summary>
    public static int ShieldPart(RulesContext rules, GameState s, UnitId unit)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        var u = s.FindUnit(unit) ?? throw new ArgumentException($"Unit {unit.Value} is not in the state.", nameof(unit));
        return PartsOf(rules, s, u).Shield;
    }

    /// <summary>
    /// The charged bonus in the AC <paramref name="ac"/> meets on <paramref name="unit"/> (AR 8.1 rule 6's charged
    /// exclusion; M1-17f-2 lead's call 7): <see cref="RaiseBonus"/> while the unit is raised and the attack meets its
    /// shield part, else 0. It reads the AC term, so under <see cref="AcAttack.Pry"/> it is 0. <see cref="PartsOf"/>'s
    /// shield term is above 0 exactly when the held part is, since Raise is added only then. Fortified is the M1-17f-1
    /// lead's call 11 deferral. Throws <see cref="ArgumentException"/> for a unit not in the state.
    /// </summary>
    internal static int ChargedBonus(RulesContext rules, GameState s, UnitId unit, AcAttack ac)
    {
        var u = UnitOf(rules, s, unit);
        return ac.Pry || !u.Budget.Raised ? 0 : PartsOf(rules, s, u).Shield > 0 ? RaiseBonus : 0;
    }

    /// <summary>
    /// The one gear effect that changes the roll mode of a weapon attack on <paramref name="target"/> (AR 8.1 rule 6, the
    /// M1 half of the roll-mode cap; M1-17f-2), or null. The caller asks only when gear would change the mode (lead's call
    /// 3: one more disadvantage changes <paramref name="from"/>, so no disadvantage source is already in the fold, D-15),
    /// so the first candidate here is the one effect (at most one per attack). Read in this order:
    /// <list type="number">
    /// <item>The charged exclusion (lead's call 7): none while the AC <paramref name="ac"/> meets holds a charged bonus
    /// (<see cref="ChargedBonus"/>; under Pry it is 0, so gear applies). In M1 practice it suppresses Supple and Ghost
    /// Step only: no legal play raises a unit before its first turn (lead's call 18).</item>
    /// <item>Body armour (lead's call 5: Supple, then Ghost Step, then Forewarned). Supple: an
    /// <see cref="AttackRole.Opportunity"/> against a wearer whose Supple is on (<see cref="VerbOn"/>). Ghost Step: a
    /// <see cref="AttackRole.Receive"/> against a wearer whose Ghost Step is on (<see cref="GhostStepOn"/>), attributed to
    /// Supple (lead's call 6). Both go off with the verb (untrained, Strained, minion; lead's call 10). Forewarned: the worn
    /// record holds <c>prop.forewarned</c>, its record's window is <see cref="PropertyWindow.FightStart"/>, and the
    /// wearer's first turn is pending (<see cref="Turns.FirstTurnPending"/>); a property, so it survives the verb's
    /// switch-off (lead's call 10). Supple never applies to a Cleave second (lead's call 12).</item>
    /// <item>Once per round: none in M1.</item>
    /// <item>Charges: Hailguard (<see cref="HailguardOf"/>; lead's calls 15-17), whose <see cref="GearMode.Instance"/> is
    /// the shield the resolution spends a charge of (<c>Resolution.RecordAttackFacts</c>). The plan only reads the pool.</item>
    /// </list>
    /// <paramref name="attacker"/> and <paramref name="source"/> are read by Hailguard only (its filter and its ranged
    /// test). Throws <see cref="ArgumentException"/> for a target not in the state.
    /// </summary>
    internal static GearMode? GearRollMode(
        RulesContext rules, GameState s, UnitId attacker, UnitId target, AttackSource source, AttackRole role, AcAttack ac,
        RollMode from)
    {
        if (ChargedBonus(rules, s, target, ac) > 0)
        {
            return null;
        }

        if ((role == AttackRole.Opportunity && VerbOn(rules, s, target, ArmourVerbIds.Supple))
            || (role == AttackRole.Receive && GhostStepOn(rules, s, target)))
        {
            return new GearMode(ArmourVerbIds.Supple, null, from);
        }

        if (WornOf(rules, s, UnitOf(rules, s, target)) is { } worn
            && worn.Properties.Contains(PropertyRules.ForewarnedId, StringComparer.Ordinal)
            && rules.FindProperty(PropertyRules.ForewarnedId)?.Window == PropertyWindow.FightStart
            && Turns.FirstTurnPending(s, target))
        {
            return new GearMode(PropertyRules.ForewarnedId, null, from);
        }

        return HailguardOf(rules, s, attacker, target, source, role) is { } shield
            ? new GearMode(PropertyRules.HailguardId, shield, from)
            : null;
    }

    /// <summary>
    /// The instance of the shield whose Hailguard (AR 14.5; M1-17f-2 lead's calls 15 and 16) would give
    /// <paramref name="attacker"/>'s attack on <paramref name="target"/> disadvantage, or null. Every test holds, in order:
    /// <list type="number">
    /// <item>the role is not <see cref="AttackRole.Cleave"/> (<c>ForestrokeOf</c>'s guard; Cleave is melee-only, but a
    /// Cleave plan carrying Hailguard would trip <c>DecideCleave</c>'s replan);</item>
    /// <item>the attack is ranged: not a close attack (<see cref="WeaponAttack.IsMeleeRoll"/>), so a throw or a launcher's
    /// shot;</item>
    /// <item>the target is in the state and not a <see cref="RulesContext.MonsterArmours"/> seam unit, whose gear has no
    /// instance (as <see cref="ItemPools.GearGrants"/>);</item>
    /// <item>its active set's off hand holds a shield (never <see cref="ItemPools.HeldPayer"/>: a main-hand item never
    /// guards);</item>
    /// <item>the shield's Hailguard policy fires (<see cref="GearPolicyFires"/>: a charge left, the <c>nonMinion</c>
    /// filter, the holder's setting).</item>
    /// </list>
    /// No reaction economy, no incapacitation gate, no faction gate and no training gate (lead's call 15). Pure; draws
    /// nothing; spends nothing.
    /// </summary>
    internal static int? HailguardOf(
        RulesContext rules, GameState s, UnitId attacker, UnitId target, AttackSource source, AttackRole role)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(source);
        if (role == AttackRole.Cleave
            || WeaponAttack.IsMeleeRoll(source)
            || s.FindUnit(target) is not { } holder
            || rules.MonsterArmourOf(target) is not null
            || Inventory.At(s, new WeaponSetSlot(target, holder.ActiveSet, Hand.Off)) is not { } off
            || PartyView.Record(rules, off) is not { Shield: not null })
        {
            return null;
        }

        return GearPolicyFires(rules, s, target, off, PropertyRules.HailguardId, attacker) ? off.Id : null;
    }

    /// <summary>
    /// AR 8.1 rule 7's gear sources, in its order; M1 has step 3 only: Fortified is Later (CO:2805) and Proof and
    /// Twice-Proof are M2. <c>CritCapTests</c> pins the list (lead's calls 3 and 11).
    /// </summary>
    internal static readonly ImmutableArray<string> CritDowngraders = [PropertyRules.AdamantId];

    /// <summary>
    /// The gear that would turn <paramref name="attacker"/>'s critical hit on <paramref name="target"/> into a normal hit
    /// (AR 8.1 rule 7, its M1 step 3; M1-17g-2), or null. None when the target is not in the state, is a
    /// <see cref="RulesContext.MonsterArmours"/> seam unit (its gear has no instance) or has an empty armour slot.
    /// Otherwise the first source in <see cref="CritDowngraders"/> whose policy fires on the worn armour
    /// (<see cref="GearPolicyFires"/>: a policy record, a charge left, the <c>nonMinion</c> filter against the attacker,
    /// owner answer OQ3 (b); the wearer's setting, <see cref="ReactionMode.AskMe"/> decided as always with no prompt,
    /// OQ2 (a)). A property, so no role, verb, training, Strained, minion-wearer, faction or charged-exclusion gate
    /// (rule 7 has none). Pure; draws nothing; spends nothing.
    /// </summary>
    internal static CritGuard? CritGuardOf(RulesContext rules, GameState s, UnitId attacker, UnitId target)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        if (s.FindUnit(target) is null
            || rules.MonsterArmourOf(target) is not null
            || Inventory.At(s, new ArmourSlot(target)) is not { } armour)
        {
            return null;
        }

        foreach (var id in CritDowngraders)
        {
            if (GearPolicyFires(rules, s, target, armour, id, attacker))
            {
                return new CritGuard(armour.Id, id);
            }
        }

        return null;
    }

    /// <summary>
    /// Whether <paramref name="holder"/>'s automatic gear policy <paramref name="propertyId"/>, carried by
    /// <paramref name="payer"/>, fires against <paramref name="other"/> (M1-17f-2 lead's calls 14-16; M1-17g-1 owner
    /// answers OQ2 (a) and OQ3 (b); M1-17g-2 lead's call 4). False when the property has no policy record, its pool on
    /// <paramref name="payer"/> has no charge left, or the policy's filter keeps <paramref name="other"/> out
    /// (<see cref="Reactions.Filtered(GameState, VerbPolicy?, UnitId)"/>: a minion; a null <paramref name="other"/> is
    /// unfiltered). Otherwise the holder's setting (<see cref="Reactions.Mode"/>, keyed by the property id) decides:
    /// <see cref="ReactionMode.Always"/>, <see cref="ReactionMode.AskMe"/> decided as always with no prompt, or
    /// <see cref="ReactionMode.WhilePoolAtLeastHalf"/> while the pool is at least half
    /// (<see cref="Reactions.PropertyPoolAtLeastHalf"/>). Pure; draws nothing; spends nothing.
    /// </summary>
    private static bool GearPolicyFires(
        RulesContext rules, GameState s, UnitId holder, ItemInstance payer, string propertyId, UnitId? other)
    {
        if (rules.FindProperty(propertyId) is not { Policy: { } policy }
            || ItemPools.Current(rules, s, payer, propertyId) is not >= 1
            || (other is { } o && Reactions.Filtered(s, policy, o)))
        {
            return false;
        }

        return Reactions.Mode(rules, s, holder, propertyId) switch
        {
            ReactionMode.Always or ReactionMode.AskMe => true,
            ReactionMode.WhilePoolAtLeastHalf => Reactions.PropertyPoolAtLeastHalf(rules, s, payer, propertyId),
            _ => false,
        };
    }

    /// <summary>
    /// The gear prevention that would stop <paramref name="app"/> at the CO 9.2 gear step (AR 14.1, AR-51; M1-17g-1), or
    /// null. None when, in order: the application is the target's own ability on itself (an
    /// <see cref="ConditionEntry.AbilityUse"/> whose source unit is the target: Drop prone never meets gear; a trigger
    /// action is sourced from the trigger's holder, so a wearer's own held trigger still does; a null source is
    /// unfiltered; lead's call 3); the target is not in the state or is a <see cref="RulesContext.MonsterArmours"/> seam
    /// unit, whose gear has no instance (lead's call 8); its armour slot is empty; or it already holds the condition
    /// (gear prevents only a new instance, so no use is spent on an application stacking would raise or replace; lead's
    /// call 4). Then the candidates, in CO 9.2 order (lead's call 14): the armour verb, then the body armour's property.
    /// <list type="bullet">
    /// <item>Ringed: the condition is in its record's <see cref="ArmourVerbDefinition.ConditionsUsed"/> (read from data,
    /// lead's call 16; tested first, so no other condition runs the verb gate) and the verb is on (<see cref="VerbOn"/>:
    /// off untrained, Strained or on a minion, lead's call 15); keyed <c>averb.ringed</c> on the worn armour, it fires
    /// while its one use per fight is left. When the armour's Double Ring signature (<c>prop.double_ring</c>, AR 14.4) is
    /// on, the key is Double Ring's own <c>fight</c> pool instead (2 / 2 / 3 uses by band), which replaces Ringed's one
    /// use and does not add to it (lead's call 7). No policy, no filter and no faction gate (AR 14.1: <c>fight</c> uses always
    /// fire; lead's call 5), and no combat gate (lead's call 9: a use spent out of combat refills at the next fight
    /// start).</item>
    /// <item>Unbowed (<see cref="PropertyRules.UnbowedId"/>, AR 14.2; M1-17g-1): the condition is Prone, Unbowed's policy
    /// fires (<see cref="GearPolicyFires"/>, as <see cref="HailguardOf"/>'s does: a policy record, a charge left on the
    /// worn armour's pool, the <c>nonMinion</c> filter against the source, owner answer OQ3 (b); a null source is
    /// unfiltered; the wearer's setting, <see cref="ReactionMode.AskMe"/> decided as always with no prompt, OQ2 (a)). A property, so no verb, training, Strained or minion-wearer gate (lead's call 15), and no faction
    /// gate (lead's call 5).</item>
    /// </list>
    /// Pure; draws nothing; spends nothing. The pipeline's gear step and its re-check read it, and spend it through
    /// <see cref="SpendGearPrevention"/>; the preview reads it too.
    /// </summary>
    internal static GearPrevention? GearPreventionOf(RulesContext rules, GameState s, ConditionApplication app)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(app);
        if ((app.Entry == ConditionEntry.AbilityUse && app.Source.Unit == app.Target)
            || s.FindUnit(app.Target) is null
            || rules.MonsterArmourOf(app.Target) is not null
            || Inventory.At(s, new ArmourSlot(app.Target)) is not { } armour
            || CoreConditions.Held(s, app.ConditionId, app.Target) is not null)
        {
            return null;
        }

        if (rules.FindArmourVerb(ArmourVerbIds.Ringed) is { } ringed
            && ringed.ConditionsUsed.Contains(app.ConditionId, StringComparer.Ordinal)
            && VerbOn(rules, s, app.Target, ArmourVerbIds.Ringed))
        {
            var key = SignatureOn(rules, s, app.Target, PropertyRules.DoubleRingId) ? PropertyRules.DoubleRingId : ArmourVerbIds.Ringed;
            return PreventionCurrent(rules, s, armour, key) >= 1 ? new GearPrevention(armour.Id, key) : null;
        }

        if (string.Equals(app.ConditionId, CoreConditions.ProneId, StringComparison.Ordinal)
            && GearPolicyFires(rules, s, app.Target, armour, PropertyRules.UnbowedId, app.Source.Unit))
        {
            return new GearPrevention(armour.Id, PropertyRules.UnbowedId);
        }

        return null;
    }

    /// <summary>
    /// <paramref name="target"/> spends one use of <paramref name="prevention"/> (from <see cref="GearPreventionOf"/>)
    /// against <paramref name="conditionId"/>: the next state and the events, <see cref="ItemChargeSpent"/> on the worn
    /// armour's pool key, then <see cref="ArmourVerbFired"/> naming that key (lead's call 10). Throws
    /// <see cref="InvalidOperationException"/> when the armour instance is gone or the pool has no use left: a caller bug.
    /// </summary>
    internal static (GameState Next, ImmutableArray<GameEvent> Events) SpendGearPrevention(
        RulesContext rules, GameState s, UnitId target, string conditionId, GearPrevention prevention)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(conditionId);
        if (Inventory.Find(s, prevention.Armour) is not { } armour || PreventionCurrent(rules, s, armour, prevention.Pool) < 1)
        {
            throw new InvalidOperationException(
                $"The gear prevention of unit {target.Value} cannot spend item [{prevention.Armour}]'s {prevention.Pool} pool.");
        }

        var (next, spent) = ItemPools.Spend(s, target, prevention.Armour, prevention.Pool);
        return (next, [spent, new ArmourVerbFired(target, prevention.Pool, conditionId)]);
    }

    // The uses left of a gear prevention's pool key on the worn armour: Ringed's oncePer: fight is one use (AR 16.3), read
    // here because ItemPools' maximum is property-only (lead's call 7); any other key is a property pool's current.
    private static int PreventionCurrent(RulesContext rules, GameState s, ItemInstance armour, string pool) =>
        string.Equals(pool, ArmourVerbIds.Ringed, StringComparison.Ordinal)
            ? Math.Max(0, checked(1 - ItemPools.Spent(armour, pool)))
            : ItemPools.Current(rules, s, armour, pool) ?? 0;

    /// <summary>
    /// The Strength threshold of <paramref name="item"/> (AR 7.1, AR 16.2): for armour, its family's
    /// <see cref="ArmourFamilyFacts.StrengthClass"/>; for a shield, its family's <see cref="ShieldFamilyFacts.StrengthClass"/>;
    /// read through <see cref="ArmourTuning.Threshold"/>, so null for <see cref="ArmourStrengthClass.None"/>. Null for any
    /// item that is neither armour nor a shield. Null for a Fitted item (<see cref="PropertyRules.FittedId"/>; AR 7.1
    /// "Fitted removes the threshold"), before the family is read (M1-17d-1), so every strain reader follows. Throws
    /// <see cref="InvalidOperationException"/> naming the family when an armour or shield item's family is missing or
    /// lacks the matching facts (critic S9). A Fitted item returns null before that throw, which a loaded item never
    /// reaches (the loader refuses an armour or shield item without its family), so the order matters only for a
    /// hand-built record.
    /// </summary>
    public static int? Threshold(RulesContext rules, ItemDefinition item)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(item);
        if (item.Properties.Contains(PropertyRules.FittedId, StringComparer.Ordinal))
        {
            return null;
        }

        if (item.Armour is not null)
        {
            var facts = rules.FindFamily(item.Family)?.Armour ?? throw new InvalidOperationException(
                $"Armour {item.Id} names the family \"{item.Family}\", which is missing or has no armour facts.");
            return rules.Armour.Threshold(facts.StrengthClass);
        }

        if (item.Shield is not null)
        {
            var facts = rules.FindFamily(item.Family)?.Shield ?? throw new InvalidOperationException(
                $"Shield {item.Id} names the family \"{item.Family}\", which is missing or has no shield facts.");
            return rules.Armour.Threshold(facts.StrengthClass);
        }

        return null;
    }

    /// <summary>
    /// The one strain test (M1-17c Review Focus 1): <paramref name="strength"/> is below <paramref name="threshold"/>;
    /// never with no threshold. <see cref="IsStrainedBy"/> and the speed base both call it, so they never disagree.
    /// </summary>
    internal static bool Strains(int? threshold, long strength) => threshold is { } t && strength < t;

    /// <summary>
    /// Whether <paramref name="unit"/> is Strained by <paramref name="item"/> (AR 7.1; open questions ruling 1): its
    /// Strength excluding conditions (gear counted, conditions not) is below the item's <see cref="Threshold"/>. Strength
    /// is folded only when there is a threshold. False for weapons and other items. Never a condition; never a refusal.
    /// Per item (lead's call 6): Strain turns off that item's verb (the verb gate reads it).
    /// </summary>
    public static bool IsStrainedBy(RulesContext rules, GameState s, UnitId unit, ItemDefinition item) =>
        Threshold(rules, item) is { } threshold
        && Strains(threshold, Effects.Effects.NumberExcludingConditions(rules, s, unit, StatIds.Number(Ability.Strength)));

    /// <summary>
    /// Whether <paramref name="unit"/> is Strained (AR 7.1, AR 16.3 <c>IsStrained</c>; open questions ruling 1): by its
    /// worn armour or its active-set shield (<see cref="WornOf"/>, <see cref="ActiveShieldOf"/>; a
    /// <see cref="RulesContext.MonsterArmours"/> entry decides alone). Gear Strength counts, condition Strength does not.
    /// Derived: never a condition; never a refusal. AC and other properties are kept (lead's call 22). Throws
    /// <see cref="ArgumentException"/> for a unit not in the state.
    /// </summary>
    public static bool IsStrained(RulesContext rules, GameState s, UnitId unit)
    {
        var u = UnitOf(rules, s, unit);
        return (WornOf(rules, s, u) is { } worn && IsStrainedBy(rules, s, unit, worn))
            || (ActiveShieldOf(rules, s, u) is { } shield && IsStrainedBy(rules, s, unit, shield));
    }

    /// <summary>
    /// The greyed-reason id of the untrained-shield warning on a bash (M1-17d-2, lead's call 11). Like
    /// <see cref="Weapons.UntrainedReason"/> it is a warning, never a refusal: it has a greyed row and no
    /// <see cref="CommandError"/> member.
    /// </summary>
    public const string UntrainedShieldReason = "UntrainedShield";

    /// <summary>
    /// <see cref="Weapons.StrainedReason"/> if <paramref name="unit"/> <see cref="IsStrainedBy"/> <paramref name="item"/>,
    /// else null (AR 7.1, AR 16.3; open questions ruling 1): a warning, never a refusal and never a condition.
    /// <see cref="CanWear"/> is unchanged.
    /// </summary>
    public static string? StrengthWarning(RulesContext rules, GameState s, UnitId unit, ItemDefinition item) =>
        IsStrainedBy(rules, s, unit, item) ? Weapons.StrainedReason : null;

    /// <summary>
    /// The Strength <paramref name="unit"/> needs (AR 7.1's verdict "needs Str +1"; lead's call 12; open questions ruling
    /// 1): the larger <see cref="Threshold"/> among its worn armour and active-set shield that it
    /// <see cref="IsStrainedBy"/>, else null. The threshold, not the gap. Never a condition; never a refusal. Throws
    /// <see cref="ArgumentException"/> for a unit not in the state.
    /// </summary>
    public static int? StrainNeed(RulesContext rules, GameState s, UnitId unit)
    {
        var u = UnitOf(rules, s, unit);
        int? worn = WornOf(rules, s, u) is { } armour && IsStrainedBy(rules, s, unit, armour) ? Threshold(rules, armour) : null;
        int? held = ActiveShieldOf(rules, s, u) is { } shield && IsStrainedBy(rules, s, unit, shield) ? Threshold(rules, shield) : null;
        return worn is { } w && held is { } h ? Math.Max(w, h) : worn ?? held;
    }

    /// <summary>
    /// <paramref name="unit"/>'s Weighty penalty (AR 7.3; AR 16.3 <c>heavySpeedPenalty(unit)</c>; lead's call 1):
    /// <see cref="ArmourTuning.HeavySpeedPenalty"/> when its worn armour (<see cref="WornOf"/>; a
    /// <see cref="RulesContext.MonsterArmours"/> entry decides alone, monsters included) is heavy, else 0. It never reads
    /// <see cref="CountsAsHeavy"/>: the <c>armoured</c> trait never costs speed (AR 6.1). Throws
    /// <see cref="ArgumentException"/> for a unit not in the state.
    /// </summary>
    public static int HeavySpeedPenalty(RulesContext rules, GameState s, UnitId unit) =>
        WeightyOf(rules, s, UnitOf(rules, s, unit));

    /// <summary>
    /// Whether <paramref name="unit"/> counts as heavy (AR 6.1, AR 16.3 <c>CountsAsHeavy(unit)</c>): its worn armour is
    /// heavy (<see cref="CountsAsHeavyOf"/>). Throws <see cref="ArgumentException"/> for a unit not in the state.
    /// </summary>
    public static bool CountsAsHeavy(RulesContext rules, GameState s, UnitId unit) =>
        CountsAsHeavyOf(rules, s, UnitOf(rules, s, unit));

    /// <summary>
    /// Whether <paramref name="unit"/>'s worn armour (<see cref="WornOf"/>: the inventory's armour slot or the seam's
    /// <see cref="MonsterArmour.Worn"/>) is heavy (lead's call 3). 17c builds the worn-heavy half; M1-22 adds the
    /// <c>armoured</c> trait here, so Clatter picks it up; Weighty (<see cref="WeightyOf"/>) must not read this.
    /// </summary>
    internal static bool CountsAsHeavyOf(RulesContext rules, GameState s, Unit unit) =>
        WornOf(rules, s, unit)?.Armour!.Category == ArmourCategory.Heavy;

    /// <summary>
    /// <paramref name="unit"/>'s Clatter (AR 7.3; M1-17c lead's call 9): <see cref="ArmourTuning.HeavyStealthPenalty"/> when
    /// it counts as heavy (<see cref="CountsAsHeavy"/>) and its worn armour is not Muffled (M1-17d-1), else 0; the
    /// <c>stealth</c> skill base subtracts it, so the Stealth check and passive Stealth both pay. Throws
    /// <see cref="ArgumentException"/> for a unit not in the state.
    /// </summary>
    public static int Clatter(RulesContext rules, GameState s, UnitId unit) =>
        ClatterOf(rules, s, UnitOf(rules, s, unit));

    /// <summary>
    /// The Clatter of <paramref name="unit"/>: <see cref="ArmourTuning.HeavyStealthPenalty"/> when
    /// <see cref="CountsAsHeavyOf"/> and not <see cref="QuietOf"/>, else 0. It reads no derived number.
    /// <see cref="CountsAsHeavyOf"/> is unchanged: a Muffled wearer still counts as heavy (M1-17d-1 lead's call 11).
    /// </summary>
    internal static int ClatterOf(RulesContext rules, GameState s, Unit unit) =>
        CountsAsHeavyOf(rules, s, unit) && !QuietOf(rules, s, unit) ? rules.Armour.HeavyStealthPenalty : 0;

    /// <summary>
    /// Muffled (AR 7.3, AR 14.3; M1-17d-1 lead's call 11): the unit's Clatter is silenced; its worn armour
    /// (<see cref="WornOf"/>) holds <see cref="PropertyRules.MuffledId"/>. M2-03 ORs Hushed in here.
    /// </summary>
    internal static bool QuietOf(RulesContext rules, GameState s, Unit unit) =>
        WornOf(rules, s, unit) is { } worn && worn.Properties.Contains(PropertyRules.MuffledId, StringComparer.Ordinal);

    /// <summary>
    /// Whether <paramref name="unit"/>'s worn armour (<see cref="WornOf"/>: the inventory's armour slot or the seam's
    /// <see cref="MonsterArmour.Worn"/>) is element-proof against <paramref name="type"/> (AR 14.3; M1-17d-1 lead's call 3):
    /// it holds a property record whose <see cref="PropertyDefinition.Resist"/> names the type. A shield is never read
    /// (no shield may hold an <c>armourMajor</c> record), and training is not asked (lead's call 12). False for a unit not
    /// in the state; <see cref="Dungeon.Core.Damage.Ladder.StepFor"/> never asks for one, since its immunity read throws
    /// first. Throws <see cref="InvalidOperationException"/> as <see cref="WornOf"/>.
    /// </summary>
    internal static bool IsProofAgainst(RulesContext rules, GameState s, UnitId unit, DamageType type)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        if (s.FindUnit(unit) is not { } u || WornOf(rules, s, u) is not { } worn)
        {
            return false;
        }

        foreach (var property in Properties.Of(rules, worn))
        {
            if (property.Resist?.DamageType == type)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Whether <paramref name="unit"/> is Stiff (AR 6.1, AR 7.3; M1-17c lead's calls 8 and 10): the category of its worn
    /// armour (<see cref="WornOf"/>: the inventory's armour slot or the seam's <see cref="MonsterArmour.Worn"/>) is in
    /// <see cref="ArmourTuning.StiffCategories"/>. Natural armour is never Stiff; an untrained wearer still is. Derived:
    /// never a condition. Throws <see cref="ArgumentException"/> for a unit not in the state.
    /// </summary>
    public static bool IsStiff(RulesContext rules, GameState s, UnitId unit) =>
        WornOf(rules, s, UnitOf(rules, s, unit)) is { } worn && rules.Armour.StiffCategories.Contains(worn.Armour!.Category);

    /// <summary>
    /// Stiff's disadvantage flag (AR 7.3; M1-17c lead's call 10): <paramref name="skill"/> is Acrobatics and
    /// <paramref name="unit"/> <see cref="IsStiff"/>. Both skill-check chokepoints, <c>Contests.PrepareSkill</c> and
    /// <c>Resolution.SkillSetup</c>, OR it into the <c>extraDisadvantage</c> of the one D-15 fold, so an Acrobatics
    /// advantage cancels it. Outside the AR-40 cap, which covers attacks only.
    /// </summary>
    internal static bool StiffDisadvantage(RulesContext rules, GameState s, UnitId unit, Skill skill) =>
        skill == Skill.Acrobatics && IsStiff(rules, s, unit);

    /// <summary>
    /// <paramref name="unit"/>'s armour verb and whether it is off (AR 8.1 rule 3; M1-17c lead's calls 6, 7, 14 and 15),
    /// checked in this order: (1) <see cref="ArmourVerbOff.NoVerb"/> when nothing is worn (<see cref="WornOf"/>; a
    /// <see cref="RulesContext.MonsterArmours"/> entry decides alone) or its verb names no record
    /// (<see cref="RulesContext.FindArmourVerb"/>), with a null verb; (2) <see cref="ArmourVerbOff.LaterWave"/> when the
    /// record's wave is later than the build; (3) <see cref="ArmourVerbOff.Minion"/> when the wearer is a minion, for every
    /// verb; (4) <see cref="ArmourVerbOff.Untrained"/> when the unit has no seam entry and is not trained in the armour's
    /// category (<see cref="IsTrained"/>); (5) <see cref="ArmourVerbOff.Strained"/> when it <see cref="IsStrainedBy"/> the
    /// worn armour (the item's own threshold); else <see cref="ArmourVerbOff.None"/>. From (2) on the verb is the record.
    /// Derived, never stored. Throws <see cref="ArgumentException"/> for a unit not in the state.
    /// </summary>
    public static (ArmourVerbDefinition? Verb, ArmourVerbOff Off) VerbStatus(RulesContext rules, GameState s, UnitId unit)
    {
        var u = UnitOf(rules, s, unit);
        if (WornOf(rules, s, u) is not { } worn || rules.FindArmourVerb(worn.Armour!.Verb) is not { } verb)
        {
            return (null, ArmourVerbOff.NoVerb);
        }

        if (Waves.IsInert(verb.Wave))
        {
            return (verb, ArmourVerbOff.LaterWave);
        }

        if (u.Rank == UnitRank.Minion)
        {
            return (verb, ArmourVerbOff.Minion);
        }

        if (rules.MonsterArmourOf(unit) is null && !IsTrained(rules, s, unit, worn.Armour.Category))
        {
            return (verb, ArmourVerbOff.Untrained);
        }

        return IsStrainedBy(rules, s, unit, worn) ? (verb, ArmourVerbOff.Strained) : (verb, ArmourVerbOff.None);
    }

    /// <summary>
    /// <paramref name="unit"/>'s armour verb when it is on (<see cref="VerbStatus"/> is <see cref="ArmourVerbOff.None"/>),
    /// else null. Throws <see cref="ArgumentException"/> for a unit not in the state.
    /// </summary>
    public static ArmourVerbDefinition? VerbOf(RulesContext rules, GameState s, UnitId unit) =>
        VerbStatus(rules, s, unit) is ({ } verb, ArmourVerbOff.None) ? verb : null;

    /// <summary>
    /// Whether <paramref name="unit"/>'s armour verb is on and is <paramref name="averbId"/> (ordinal;
    /// <see cref="VerbOf"/>). Every reader of an armour verb or its <c>props.averb.*</c> signature gates on this (17f,
    /// 17g; AR 14.1: verb signatures are off whenever the verb is off). The shield bash gate is not an armour verb:
    /// the shield bash's verb is off when the shield is Strained (<see cref="IsStrainedBy"/>, AR 7.1's "the item's verb
    /// is off") or untrained (<see cref="IsShieldTrained"/>, never <see cref="Training.IsTrained"/>), read in
    /// <c>WeaponAttack.FrameOf</c> (M1-17d-2). Throws <see cref="ArgumentException"/> for a unit not in the state, and
    /// <see cref="ArgumentNullException"/> for a null <paramref name="averbId"/>: with no verb on, <see cref="VerbOf"/> is
    /// null, so a null id would otherwise read as on.
    /// </summary>
    public static bool VerbOn(RulesContext rules, GameState s, UnitId unit, string averbId)
    {
        ArgumentNullException.ThrowIfNull(averbId);
        return string.Equals(VerbOf(rules, s, unit)?.Id, averbId, StringComparison.Ordinal);
    }

    /// <summary>The Shove's ability id (AR 13.1's "Shove attempts", with <see cref="ShoveProneId"/>; M1-17f-1 lead's call 18).</summary>
    internal const string ShoveId = "act.shove";

    /// <summary>The Shove-to-Prone's ability id, the other Shove attempt (M1-17f-1 lead's call 18).</summary>
    internal const string ShoveProneId = "act.shove_prone";

    /// <summary>
    /// Whether <paramref name="unit"/>'s armour-verb signature <paramref name="propertyId"/> is on (M1-17f-1 lead's call
    /// 16; AR 14.1: a verb signature is off whenever its verb is off): its worn armour's record (<see cref="WornOf"/>)
    /// holds the property, the property's record is of table <see cref="PropertyTable.Averb"/>, and the property's verb is
    /// on (<see cref="VerbOn"/>). Checked in that order, so a property of another table, or one with no verb, never
    /// reaches <see cref="VerbOn"/>'s null throw; an id the rules lack gives false. The one reader of an <c>averb</c>
    /// signature (<c>ArchitectureTests.Only_SignatureOn_reads_an_averb_signature</c>). Throws
    /// <see cref="ArgumentException"/> for a unit not in the state.
    /// </summary>
    internal static bool SignatureOn(RulesContext rules, GameState s, UnitId unit, string propertyId)
    {
        ArgumentNullException.ThrowIfNull(propertyId);
        var u = UnitOf(rules, s, unit);
        return WornOf(rules, s, u) is { } worn
            && worn.Properties.Contains(propertyId, StringComparer.Ordinal)
            && rules.FindProperty(propertyId) is { Table: PropertyTable.Averb, Verb: { } verb }
            && VerbOn(rules, s, unit, verb);
    }

    /// <summary>
    /// Whether <paramref name="unit"/>'s Low Stance is on (AR 14.4; M1-17f-1 lead's call 19): its worn armour holds
    /// Low Stance (<c>prop.low_stance</c>) and that signature's verb is on (<see cref="SignatureOn"/>). A Shove
    /// (<see cref="ShoveId"/>) that beats it pushes it nowhere (<c>Resolution.ForcedPartsOf</c>); the Shove still rolls.
    /// A talent's free Shove for one square more is not offered against it (<c>FreeShove.Options</c>, M1-21d).
    /// Throws <see cref="ArgumentException"/> for a unit not in the state.
    /// </summary>
    internal static bool LowStanceOn(RulesContext rules, GameState s, UnitId unit) => SignatureOn(rules, s, unit, PropertyRules.LowStanceId);

    /// <summary>
    /// Whether <paramref name="unit"/>'s Ghost Step is on (AR 14.4; M1-17f-2 lead's call 6): its worn armour holds Ghost
    /// Step (<c>prop.ghost_step</c>) and that signature's verb, Supple, is on (<see cref="SignatureOn"/>). Supple widened
    /// to Receive attacks, read by <see cref="GearRollMode"/>. Throws <see cref="ArgumentException"/> for a unit not in the
    /// state.
    /// </summary>
    internal static bool GhostStepOn(RulesContext rules, GameState s, UnitId unit) => SignatureOn(rules, s, unit, PropertyRules.GhostStepId);

    /// <summary>
    /// Sure-Footed's Shove disadvantage (AR 13.1, the Hide row; M1-17f-1 lead's call 18): <paramref name="ability"/> is a
    /// Shove (<see cref="ShoveId"/> or <see cref="ShoveProneId"/>) and <paramref name="against"/>'s Sure-Footed is on
    /// (<see cref="VerbOn"/>, <see cref="ArmourVerbIds.SureFooted"/>). The id is tested first, so Hide, Search and the
    /// other skill contests never reach <see cref="VerbOn"/>. <c>Resolution.SkillSetup</c> ORs it into the
    /// <c>extraDisadvantage</c> of the one D-15 fold, beside Stiff, so an advantage cancels it. Off the roll-mode cap (AR
    /// 8.1 rule 6). Throws <see cref="ArgumentException"/> for a Shove against a unit not in the state; any other
    /// ability gives false before the unit is read.
    /// </summary>
    internal static bool ShoveDisadvantage(RulesContext rules, GameState s, UnitId against, AbilityModel.AbilityDefinition ability)
    {
        ArgumentNullException.ThrowIfNull(ability);
        return (string.Equals(ability.Id, ShoveId, StringComparison.Ordinal)
                || string.Equals(ability.Id, ShoveProneId, StringComparison.Ordinal))
            && VerbOn(rules, s, against, ArmourVerbIds.SureFooted);
    }

    /// <summary>
    /// Whether <paramref name="unit"/> has advantage on a save against <paramref name="conditionId"/> from its armour verb
    /// (AR 13.1, the Hide row; M1-17f-1 lead's call 20): Sure-Footed's against falling Prone, when the condition is
    /// <c>cond.prone</c> and its Sure-Footed is on (<see cref="VerbOn"/>, <see cref="ArmourVerbIds.SureFooted"/>). Read at
    /// <c>WeaponAttack.ToppleSave</c> only (Topple and Floorer; the preview follows); the ability-save sites are dormant
    /// for Prone in M1. Throws <see cref="ArgumentException"/> for <c>cond.prone</c> against a unit not in the state;
    /// any other condition gives false before the unit is read.
    /// </summary>
    internal static bool SaveAdvantageAgainst(RulesContext rules, GameState s, UnitId unit, string conditionId)
    {
        ArgumentNullException.ThrowIfNull(conditionId);
        return string.Equals(conditionId, Conditions.Conditions.ProneId, StringComparison.Ordinal)
            && VerbOn(rules, s, unit, ArmourVerbIds.SureFooted);
    }

    /// <summary>
    /// The verb <paramref name="item"/> declares, for the copy rule (AR 8.1 rule 8; W 21.1 rule 10): its
    /// <c>armour.verb</c>, else its <c>shield.bash.verb</c>, else its <c>weapon.verb</c>; null when it has none. It lives
    /// here so only <c>Armour.cs</c> reads an item's armour verb outside the loader (M1-17d-1 lead's call 8). Static checks
    /// only; a runtime reader goes through <see cref="VerbStatus"/> and <see cref="VerbOn"/>.
    /// </summary>
    internal static string? DeclaredVerb(ItemDefinition item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return item.Armour?.Verb ?? item.Shield?.Bash?.Verb ?? item.Weapon?.Verb;
    }

    /// <summary>
    /// The Weighty penalty of <paramref name="unit"/> (critic S4): <see cref="ArmourTuning.HeavySpeedPenalty"/> when its
    /// worn armour is heavy, else 0. Reads worn heavy directly, never <see cref="CountsAsHeavyOf"/>.
    /// </summary>
    internal static int WeightyOf(RulesContext rules, GameState s, Unit unit) =>
        WornOf(rules, s, unit)?.Armour!.Category == ArmourCategory.Heavy ? rules.Armour.HeavySpeedPenalty : 0;

    /// <summary>
    /// What <paramref name="unit"/>'s speed base reads of its armour (lead's calls 1 and 6): the <see cref="WeightyOf"/>
    /// penalty, the larger non-null <see cref="Threshold"/> of its worn armour and active-set shield
    /// (<see cref="WornOf"/>, <see cref="ActiveShieldOf"/>), and <see cref="ArmourTuning.StrainedSpeedPenalty"/>. It reads no
    /// derived number: Strength is folded by the caller (<see cref="Effects.NumberBaseArgs.ArmourSpeedPenalty"/>), so the
    /// cycle guard holds. Throws <see cref="InvalidOperationException"/> as <see cref="WornOf"/> and
    /// <see cref="ActiveShieldOf"/> do, and as <see cref="Threshold"/> does for an armour or shield item whose family is
    /// missing.
    /// </summary>
    internal static ArmourLoad LoadOf(RulesContext rules, GameState s, Unit unit)
    {
        int? worn = WornOf(rules, s, unit) is { } armour ? Threshold(rules, armour) : null;
        int? held = ActiveShieldOf(rules, s, unit) is { } shield ? Threshold(rules, shield) : null;
        int? threshold = worn is { } w && held is { } h ? Math.Max(w, h) : worn ?? held;
        return new ArmourLoad(WeightyOf(rules, s, unit), threshold, rules.Armour.StrainedSpeedPenalty);
    }

    // The unit, after the null guards; throws ArgumentException for a unit not in the state.
    private static Unit UnitOf(RulesContext rules, GameState s, UnitId unit)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        return s.FindUnit(unit) ?? throw new ArgumentException($"Unit {unit.Value} is not in the state.", nameof(unit));
    }

    /// <summary>
    /// The AC base's parts for <paramref name="unit"/> (AR 6.1, 6.2, 10.1, 12.1), in order: (1) a
    /// <see cref="RulesContext.MonsterArmours"/> entry decides alone, no training asked: worn armour by its category,
    /// natural armour as the medium value plus the offset with the medium Dexterity mode, neither unarmoured; its shield
    /// gives its AC. (2) Otherwise the unit's inventory, any faction: the armour slot's record by its category, and the
    /// active set's off hand when it holds a shield the unit is trained in (an untrained shield gives 0, lead's call 6).
    /// (3) Otherwise unarmoured. The band is the unit's level. AR 6.2 values come from <see cref="RulesContext.Armour"/>.
    /// Throws <see cref="InvalidOperationException"/> naming the item for an occupied slot whose record the rules lack,
    /// and for a record in the armour slot that is not armour.
    /// </summary>
    internal static ArmourParts PartsOf(RulesContext rules, GameState s, Unit unit)
    {
        var tuning = rules.Armour;
        int level = unit.Stats.Level;
        var entry = rules.MonsterArmourOf(unit.Id);
        var worn = WornOf(rules, s, unit);
        long value;
        DexMode dex;
        if (worn is not null)
        {
            var category = worn.Armour!.Category;
            value = tuning.Value(category, level);
            dex = tuning.DexModeOf(category);
        }
        else if (entry?.NaturalOffset is { } offset)
        {
            value = checked(tuning.Value(ArmourCategory.Medium, level) + offset);
            dex = tuning.DexModeOf(ArmourCategory.Medium);
        }
        else
        {
            value = tuning.UnarmouredBase;
            dex = tuning.DexModeOf(null);
        }

        int held = ActiveShieldOf(rules, s, unit) is { } shield && (entry is not null || IsShieldTrained(rules, s, unit.Id))
            ? tuning.ShieldAc(shield.Shield!.Kind)
            : 0;

        // AR 6.1's "+ raise" (M1-17f-1 lead's call 10): part of the shield part, so only with an active trained shield.
        // AR 6.1's max(Fortified, Raise) reduces to Raise: no M1 content defines Fortified (lead's call 11).
        return new ArmourParts(value, dex, tuning.MediumDexCap, held + (unit.Budget.Raised && held > 0 ? RaiseBonus : 0));
    }

    /// <summary>
    /// The one read of what <paramref name="unit"/> wears (M1-17c lead's call 4): AC, Weighty, Stiff, Clatter (and
    /// Muffled through it), Strain (and Fitted through <see cref="Threshold"/>), the verb gate and element-proof
    /// (<see cref="IsProofAgainst"/>, M1-17d-1) read it. A <see cref="RulesContext.MonsterArmours"/> entry decides alone: its
    /// <see cref="MonsterArmour.Worn"/> (null for natural armour and an all-null entry). Otherwise the record in the
    /// unit's armour slot, else null. Throws <see cref="InvalidOperationException"/> naming the item for an occupied slot
    /// whose record the rules lack, and for a record in the armour slot that is not armour.
    /// </summary>
    internal static ItemDefinition? WornOf(RulesContext rules, GameState s, Unit unit)
    {
        if (rules.MonsterArmourOf(unit.Id) is { } entry)
        {
            return entry.Worn;
        }

        if (Inventory.At(s, new ArmourSlot(unit.Id)) is not { } wornItem)
        {
            return null;
        }

        var record = PartyView.Record(rules, wornItem);
        return record.Armour is not null ? record : throw new InvalidOperationException(
            $"Item {wornItem.Id} has the record \"{record.Id}\", which is worn in the armour slot but not armour.");
    }

    /// <summary>
    /// The one read of the shield <paramref name="unit"/> holds (M1-17c lead's call 4): AC (<see cref="PartsOf"/>) and
    /// Strain (<see cref="IsStrained"/>, <see cref="StrainNeed"/> and <see cref="LoadOf"/>'s threshold) read it. Weighty,
    /// Stiff, Clatter and the verb gate read only <see cref="WornOf"/>. A <see cref="RulesContext.MonsterArmours"/> entry decides alone: its
    /// <see cref="MonsterArmour.Shield"/>. Otherwise the active set's off hand (<see cref="Hand.Off"/> only, lead's call
    /// 20) when its record has a <see cref="ItemDefinition.Shield"/> sub-record, else null. No training term (lead's call
    /// 5): an untrained shield is still held, and <see cref="PartsOf"/> asks training for AC itself. Throws
    /// <see cref="InvalidOperationException"/> naming the item for an occupied off hand whose record the rules lack.
    /// </summary>
    internal static ItemDefinition? ActiveShieldOf(RulesContext rules, GameState s, Unit unit)
    {
        if (rules.MonsterArmourOf(unit.Id) is { } entry)
        {
            return entry.Shield;
        }

        return Inventory.At(s, new WeaponSetSlot(unit.Id, unit.ActiveSet, Hand.Off)) is { } offItem
            && PartyView.Record(rules, offItem) is { Shield: not null } record
            ? record
            : null;
    }

    /// <summary>
    /// The shield whose bash <paramref name="unit"/> can make (AR 10.2): the active set's off-hand inventory shield with a
    /// bash; null for a <see cref="RulesContext.MonsterArmours"/> seam unit (AR 10.5; its shield has no instance), an empty
    /// or weapon-holding off hand, or a bashless kind. It never returns an item with no instance.
    /// </summary>
    internal static ItemDefinition? BashShield(RulesContext rules, GameState s, UnitId unit)
    {
        if (rules.MonsterArmourOf(unit) is not null)
        {
            return null;
        }

        return ActiveShieldOf(rules, s, UnitOf(rules, s, unit)) is { Shield.Bash: not null } shield ? shield : null;
    }

    /// <summary>
    /// The Dexterity term of AC (AR 6.1 <c>dex</c>; lead's call 4): the whole of <paramref name="dex"/> for
    /// <see cref="DexMode.Full"/>, at most <paramref name="cap"/> for <see cref="DexMode.Capped"/> (a negative applies), 0
    /// for <see cref="DexMode.None"/>. <paramref name="dex"/> is folded Dexterity, conditions included.
    /// </summary>
    internal static long DexTerm(DexMode mode, int cap, long dex) => mode switch
    {
        DexMode.Full => dex,
        DexMode.Capped => Math.Min(dex, cap),
        DexMode.None => 0,
        _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, "Not a DexMode."),
    };
}
