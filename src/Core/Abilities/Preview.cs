using System;
using System.Collections.Immutable;
using System.Linq;
using System.Numerics;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Content;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;

namespace Dungeon.Core.AbilityModel;

using CoreConditions = Dungeon.Core.Conditions.Conditions;
using Damage = Dungeon.Core.Damage.Damage;

/// <summary>What decides whether a previewed target takes the ability's damage.</summary>
public enum ContestKind
{
    /// <summary>An attack roll against the target: damage on a hit, the dice doubled on a crit.</summary>
    Attack,

    /// <summary>The target's save: damage when it fails.</summary>
    Save,

    /// <summary>No roll: the damage always lands.</summary>
    Automatic,

    /// <summary>The user's skill contest against the target (M1-14a plan call 3): damage when it succeeds.</summary>
    Skill,
}

/// <summary>
/// One target's odds (AB 8.3; M1-11 plan call 14). <paramref name="Setup"/> is the contest resolution would build, null
/// for <see cref="ContestKind.Automatic"/>. <paramref name="Chance"/> is P(hit) for an attack, P(the save fails) for a
/// save, P(success) for a skill contest, and 1 for automatic. <paramref name="Parts"/> are the ability's damage parts, or
/// for a weapon attack the parts its plan builds (<c>[part 0, Exploit?, ..the record's damage]</c>, M1-16b-2);
/// <paramref name="ExpectedDamage"/> is the exact mean of <see cref="DamageOutcome.Total"/> before the HP floors, weighted
/// by the normal and crit chances; for a weapon attack, a crit the plan's <c>CritGuard</c> downgrades counts as a normal
/// hit (M1-17g-2 lead's call 8; AR 8.1 rule 7). <paramref name="Attack"/> is the weapon attack's preview, null for any
/// other ability.
/// For a weapon attack whose reaction window folds a reaction (M1-16d-1 lead's call 22: Parry; M1-17e lead's call 6: an
/// adjacent ally's Interpose; <see cref="AbilityUse.Fold"/>), <paramref name="Setup"/> is the warded setup (the plain
/// target plus <see cref="WeaponAttack.ParryBonus"/>), and <paramref name="Chance"/> and
/// <paramref name="ExpectedDamage"/> are its odds; the plain setup (pried under Pry) is on each window line (Parry's and
/// Interpose's); the visible-AC setup is on the Pry line (<see cref="VerbPreview"/>). When a gear effect changes the
/// roll mode (M1-17f-2; AR 8.1 rule 6), <paramref name="Setup"/> is at the post-gear mode, and the pre-gear mode is on
/// the gear line.
/// </summary>
public sealed record TargetPreview(
    UnitId Target,
    ContestKind Kind,
    ContestSetup? Setup,
    Rational Chance,
    ImmutableArray<DamagePart> Parts,
    Rational ExpectedDamage,
    WeaponAttackPreview? Attack = null);

/// <summary>
/// A weapon attack previewed on one target (M1-16b-2): its <paramref name="Kind"/>, the roll <paramref name="Ability"/>
/// chosen, the <paramref name="Weapon"/> item id (the shield for a bash; null for an unarmed strike), the
/// <paramref name="ExploitDice"/> taken (0 when none), whether it is <paramref name="Strained"/> (W 10.1),
/// <paramref name="Trained"/> and made <paramref name="RangedInMelee"/> (W 9.2). <paramref name="Warnings"/> are
/// greyed-reason ids that never refuse (RM:963-966): <see cref="Weapons.StrainedReason"/> when Strained, then
/// <see cref="Weapons.UntrainedReason"/> when the unit is untrained in the weapon. A bash (M1-17d-2) warns
/// <see cref="Armour.UntrainedShieldReason"/> instead when the unit is untrained with shields, and its
/// <see cref="Weapons.StrainedReason"/> is the shield's strain, with <paramref name="Strained"/> false. An improvised
/// blow is untrained by rule, so it never warns, except the haft strike, a trained blow of the pike (ruling 3, WA-23),
/// which warns when the unit is untrained in the pike's family.
/// <paramref name="Verb"/> is the id of the weapon's verb when it is on (<c>AttackPlan.Verb</c>, W 7.2 rule 5), else null.
/// <paramref name="Verbs"/> are the lines of the verbs that can fire on this attack, in pipeline-step order (M1-16c-1):
/// one line per verb that fires, empty when none. <paramref name="Declinable"/> is whether the player may decline the verb
/// (<c>WeaponAttack.Declinable</c>, M1-16c-2 lead's call 6), whatever the opt-out input; a declined verb shows as a null
/// <paramref name="Verb"/>. A reaction attack (<see cref="AbilityUse.PreviewReaction"/>) is never declinable (M1-16d-1
/// lead's call 10). <paramref name="GearShut"/> (M1-17f-2; owner answer OQ2 (b)) is the plan's
/// <c>AttackPlan.WindowShut</c>: a gear effect applied and the attack rolls at Disadvantage, so the target's reaction
/// window offers nothing and the preview folds no window line. The gear effect itself is a line of
/// <paramref name="Verbs"/> (the gear line, <see cref="VerbPreview"/>); no list of the suppressed reactions is kept
/// (M1-17f-2 lead's call 23).
/// </summary>
public sealed record WeaponAttackPreview(
    AttackKind Kind,
    Ability Ability,
    string? Weapon,
    int ExploitDice,
    bool Strained,
    bool Trained,
    bool RangedInMelee,
    ImmutableArray<string> Warnings,
    string? Verb = null,
    ImmutableArray<VerbPreview> Verbs = default,
    bool Declinable = false,
    bool GearShut = false);

/// <summary>
/// One verb's preview line on a weapon attack (M1-16c-1): the <paramref name="Verb"/> id, its <paramref name="Second"/>
/// target (a Skewer or Cleave second target; null for Graze), the exact <paramref name="Chance"/> that it fires, the
/// <paramref name="Parts"/> it deals, and its <paramref name="ExpectedDamage"/>: the chance times the exact mean of
/// <see cref="DamageOutcome.Total"/> before the HP floors. The window lines (M1-16d-1 lead's call 22, the <c>wardAc</c>
/// hint; M1-17e lead's calls 6, 12 and 16; <see cref="AbilityUse.Fold"/>) come after Aim's, Lunge's or Pry's, one per
/// folded candidate in walk order: the target's Parry (<c>verb.parry</c>, <paramref name="Reactor"/> null: its reactor
/// is the target), then each adjacent ally's Interpose (its ability id, <paramref name="Reactor"/> the ally). Each has no
/// second target, no parts, an expected damage of 0 and its <paramref name="Setup"/> the plain setup (the target's own
/// is the warded one); its chance is the chance it is the first candidate to fire (an "ask me" read as
/// <c>ifItChangesOutcome</c>): an <c>always</c> Parry's is 1, and an Interpose behind it shows at chance 0 (AR:1142-1144).
/// The gear line (M1-17f-2 lead's call 20; AR 8.1 rule 6) comes after Aim's, Lunge's and Pry's and before the window
/// lines, only when a gear effect changed the roll mode (<c>AttackPlan.Gear</c>): its <paramref name="Verb"/> is the
/// effect's source (<c>averb.supple</c>, for Ghost Step too; <c>prop.forewarned</c>; <c>prop.hailguard</c>), chance 1, no
/// second target, no parts, an expected damage of 0, <paramref name="Reactor"/> null, and its <paramref name="Setup"/> the
/// plan's setup at the pre-gear mode (the target's own is at the post-gear mode). When the gear leaves the roll at
/// Disadvantage the window is shut (<see cref="WeaponAttackPreview.GearShut"/>) and no window line follows.
/// The crit guard's line (M1-17g-2 lead's call 8; AR 8.1 rule 7, W 7.5 step 6) comes straight after the window lines (or
/// where they would be) and before Graze's, only when the plan has a crit guard (<c>AttackPlan.CritGuard</c>): its
/// <paramref name="Verb"/> is the guard's pool (<c>prop.adamant</c>), its chance the spend chance, P(natural 20) on the
/// target's (folded) setup, with no second target, no parts, an expected damage of 0, no setup and
/// <paramref name="Reactor"/> null. It is not a gear line: it changes no roll mode.
/// Pry's (M1-17b) comes after Aim's
/// or Lunge's, only when it drops a shield part: chance 1, no second target, no parts, an expected damage of 0, and its
/// <paramref name="Setup"/> the unpried setup, so its target is the visible AC; the target's own setup is the pried
/// one, plus the fold when a reaction folds. Graze's chance is P(miss) on the plain setup: a miss a folded reaction causes
/// is denied (W 7.6), and the preview models no ability ward, so every other miss qualifies. Topple's
/// (M1-16c-2) is P(hit or a Floorer near miss) times P(save fails); a face where a folded reaction fires never floors
/// (M1-16e-2 lead's call 15, <see cref="AbilityUse.NearMissFaces"/>). It has no parts, an expected damage of 0 and its
/// <paramref name="Setup"/> the target's Fortitude save (P(save fails) is 1 under <c>autoFail.fortitude</c>); its chance is
/// 0 when gear would stop the Prone on the paid state (M1-17g-1 lead's call 12: Unbowed). Then the prevention line comes
/// straight after Topple's, named by the gear's pool (<c>prop.unbowed</c>): its chance the spend chance (Topple's chance
/// were it not stopped, since only a failed save spends), no second target, no parts, an expected damage of 0, no setup and
/// <paramref name="Reactor"/> null. It is not a gear line: it changes no roll mode. Push's (M1-16c-2) is P(hit), with no parts, an expected damage of 0, no setup and its
/// <paramref name="Landing"/> the target's square after the step-10 forced move, and its <paramref name="Drive"/> the
/// square Driving steps the user into (M1-16e-2 lead's call 18, <see cref="WeaponAttack.DriveSquare"/> on the paid state
/// with that landing; null when there is none, and always on a reaction). Aim's and Lunge's (M1-16c-2 Task 9) come
/// first: the verb qualified on the paid state, so the chance is 1, with no second target, no parts, an expected damage
/// of 0, no setup and no landing. Topple, Push and Skewer read the primary's hit on the target's (warded) setup; Skewer
/// compares the same roll's total with the second unit's AC unchanged (it gets no window, W 7.6). Cleave's (M1-16c-2
/// Task 10) names its <paramref name="Second"/> target, its <paramref name="Setup"/> the second attack's (that target's
/// window folded the same way, on the state the primary's window leaves on a hit, M1-17e lead's call 7), its chance
/// P(hit) times P(the second attack hits),
/// its parts the weapon's dice plus min(0, Strength), and its expected damage P(hit) times that attack's expected
/// damage on the second target, crits included, a guarded crit as a normal hit (the Cleave plan's <c>CritGuard</c>; no
/// line of its own).
/// </summary>
public sealed record VerbPreview(
    string Verb, UnitId? Second, Rational Chance, ImmutableArray<DamagePart> Parts, Rational ExpectedDamage,
    GridPos? Landing = null, ContestSetup? Setup = null, GridPos? Drive = null, UnitId? Reactor = null);

/// <summary>
/// A use previewed (AB 8.3): <see cref="AbilityUse.CheckTarget"/>'s code, and when it is
/// <see cref="CommandError.None"/>, the area squares, the affected units in lock order, each one's odds, and what the
/// ability's <c>heal</c> gives its user (<paramref name="Heal"/>; null for an ability without one). A refused use has
/// empty arrays and no heal.
/// </summary>
public sealed record AbilityPreview(
    CommandError Error,
    ImmutableArray<GridPos> Squares,
    ImmutableArray<UnitId> Affected,
    ImmutableArray<TargetPreview> Targets,
    HealPreview? Heal = null);

/// <summary>
/// What a used ability's <c>heal</c> would give its user (M1-20b plan call 13): the amount offered, the HP gained, the
/// overheal, the HP after, and the ids of the conditions the heal itself would end, in order; then what the user's talents
/// add to it (M1-21b; <see cref="HealRider"/>): <paramref name="Ends"/>, the id of the one condition a talent would end, or
/// null, and <paramref name="Stands"/>, whether a talent would stand the user up from Prone. Out of combat the use is a tick,
/// whose turn-start steps run before it: all of it comes before the tick's own damage (Bleeding's, say), as a potion's
/// numbers do (<see cref="Drinking.Preview"/>). So out of combat at full HP it may show under <paramref name="Ends"/> a
/// Bleeding that the heal ends once the tick has hurt the user; the talent then ends nothing more. The record
/// compares <see cref="Cures"/> by reference; compare it with <c>SequenceEqual</c>.
/// </summary>
public sealed record HealPreview(long Amount, long Healed, long Overheal, int HpAfter, ImmutableArray<string> Cures, string? Ends, bool Stands);

public static partial class AbilityUse
{
    /// <summary>The most dice a damage part may roll (before a crit doubles them), so the preview stays cheap.</summary>
    public const int MaxPartDice = 20;

    /// <summary>The most sides a damage part's die may have.</summary>
    public const int MaxPartSides = 100;

    /// <summary>The largest magnitude of a damage part's flat amount.</summary>
    public const int MaxPartFlat = 9999;

    private const int D20Faces = 20;

    // The most faces a chance counts: 400 face pairs under advantage or disadvantage.
    private const int MaxFaces = D20Faces * D20Faces;

    /// <summary>
    /// A weapon attack's reaction window folded into its preview (M1-17e Task 5; lead's calls 6, 7, 14 and 16;
    /// <see cref="Fold"/>): the <paramref name="Plain"/> setup before the window, the <paramref name="Setup"/> the preview
    /// shows (the plain one plus <see cref="WeaponAttack.ParryBonus"/> when there is any candidate), the folded
    /// <paramref name="Candidates"/> in walk order, and their window <paramref name="Lines"/>.
    /// </summary>
    internal sealed record WindowFold(
        ContestSetup Plain, ContestSetup Setup, ImmutableArray<WindowCandidate> Candidates, ImmutableArray<VerbPreview> Lines)
    {
        /// <summary>
        /// The first candidate that fires on <paramref name="roll"/> (<see cref="Reactions.GuardFires"/> on the plain
        /// setup with its bonus): the one the window takes. Null when none does.
        /// </summary>
        public WindowCandidate? FirstFiring(D20Roll roll)
        {
            foreach (var c in Candidates)
            {
                if (Reactions.GuardFires(c.Mode, Plain, roll, c.Bonus))
                {
                    return c;
                }
            }

            return null;
        }

        /// <summary>Whether a folded reaction fires on <paramref name="roll"/> (Floorer reads it, owner answer 36).</summary>
        public bool Warded(D20Roll roll) => FirstFiring(roll) is not null;

        /// <summary>
        /// The first <see cref="ReactionMode.Always"/> candidate: the one taken on every face the attack hits (an
        /// <c>ifItChangesOutcome</c> one ahead of it fires only on a face it turns into a miss). Null when there is none.
        /// </summary>
        public WindowCandidate? OnHit
        {
            get
            {
                foreach (var c in Candidates)
                {
                    if (c.Mode == ReactionMode.Always)
                    {
                        return c;
                    }
                }

                return null;
            }
        }
    }

    /// <summary>
    /// Previews <paramref name="abilityId"/> used by <paramref name="user"/> on <paramref name="target"/> (AB 8.3; plan
    /// call 14). It draws nothing and changes nothing. It reads the same view as <see cref="CheckTarget"/> (plan call 4),
    /// pays the cost on it as resolution does, locks the targets with <see cref="Affected"/>, and builds each setup with
    /// the code resolution uses; a weapon attack's (M1-16b-2) with <see cref="WeaponAttack.Plan"/>, a null mode read as
    /// <see cref="AttackMode.Melee"/>, whose setup and parts the preview shows. Chances count the d20 faces (or the 400
    /// face pairs under advantage or disadvantage) for
    /// which <see cref="Contests.ResolveAttack"/> hits, <see cref="Contests.ResolveCheck"/> fails (a save) or
    /// <see cref="Contests.ResolveCheck"/> succeeds (a skill contest; M1-14a plan call 3). Expected damage is
    /// exact: each part's dice-sum distribution (an integer convolution) through the ladder step
    /// <see cref="Damage.DealtByPart"/> applies, a crit doubling the dice, summed in <see cref="BigInteger"/> and reduced
    /// once. <see cref="CheckPreviewable"/>, which the loader and <see cref="RulesContext"/> enforce, guarantees the
    /// reduced result fits a <see cref="Rational"/>, so the preview never overflows on an ability the rules hold.
    /// An ability ward on the target is left out; Parry and an adjacent ally's Interpose are folded in (<c>wardAc</c>;
    /// M1-16d-1 lead's call 22, M1-17e lead's call 6, <see cref="Fold"/>: the target's setup is the warded one, and each
    /// window line holds the plain one); every target is previewed on the locked
    /// state, so damage dealt to an earlier target in the same use is not reflected. <paramref name="cure"/> is the condition a
    /// talent on the heal is to end (<see cref="UseAbilityCommand.Cure"/>), checked and applied as the use does.
    /// </summary>
    /// <remarks>
    /// For an opener the preview reads the combat-start view (<see cref="View"/>, <see cref="Turns.CombatStartView"/>:
    /// the combat-start condition step, step 3's surprise over the same set <see cref="Turns.BeginCombat"/> is given
    /// (none until M1-35; M1-13a plan call 12), then step 4; M1-12a plan call 14), the state
    /// <see cref="Turns.BeginCombat"/> rolls initiative on. So a condition that combat start ends or switches is reflected
    /// (M1-11 final review S1). The remaining gap is <c>combatStarted</c> triggers: the opener resolves after their
    /// dispatch, and their subject is the first unit in initiative order, so previewing them would need the hidden roll.
    /// For any other use out of combat the preview reads the tick view (<see cref="TickView"/>): the tick's resets, but
    /// not the turn-start condition steps (tick damage, windows ending) that run before the use resolves.
    /// </remarks>
    public static AbilityPreview Preview(
        RulesContext rules, GameState s, UnitId user, string abilityId, AbilityTarget target, AttackMode? mode = null,
        bool declineVerb = false, string? cure = null)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        var view = View(rules, s, user, abilityId, target);
        var error = Targetable(rules, view, user, abilityId, target, mode, declineVerb, cure);
        if (error != CommandError.None)
        {
            return new AbilityPreview(error, [], [], []);
        }

        var ability = rules.Ability(abilityId);
        int? weapon = ability.WeaponAttack ? WeaponAttack.LoadingInstance(rules, view, user, ability, mode ?? AttackMode.Melee) : null;
        var paid = Resolution.Pay(rules, view, user, ability, weapon).Next;

        // Out of combat the use is an opener or a tick: an opener closes the Attack action it opened (M1-16b-2 lead's
        // call 15), so the preview's paid state is resolution's.
        if (!view.CombatActive)
        {
            paid = Resolution.CloseAttack(paid, user);
        }

        var (squares, units) = Affected(rules, paid, user, ability, target);
        if (ability.WeaponAttack)
        {
            return new AbilityPreview(
                CommandError.None, squares, units,
                WeaponTargets(
                    rules, paid, user, ability, mode ?? AttackMode.Melee, units, declineVerb, WeaponAttack.RoleOf(ability)));
        }

        long difficulty = Resolution.Difficulty(rules, paid, user, ability);
        ImmutableArray<DamagePart> parts = ability.Damage.IsDefault ? [] : ability.Damage;

        var targets = ImmutableArray.CreateBuilder<TargetPreview>(units.Length);
        foreach (var unit in units)
        {
            // M1-14a plan call 5: a Search shows no chance; one would leak the hidden units it rolls against.
            if (ability.Resolve is SkillResolve { Scope: SkillScope.Search })
            {
                continue;
            }

            var setup = Resolution.Prepare(rules, paid, user, ability, unit, difficulty);

            // M1-13a plan call 5: an auto-failed save has no chance to succeed; it fails on every face.
            var (kind, normal, crits, faces) = ability.Resolve is SaveResolve auto && CoreConditions.AutoFails(rules, paid, unit, auto.Save)
                ? (ContestKind.Save, 1L, 0L, 1L)
                : Odds(KindOf(ability, setup), setup);

            var damage = Expected(rules, paid, unit, parts, normal, crits, faces);
            targets.Add(new TargetPreview(unit, kind, setup, Ratio(normal + crits, faces), parts, damage));
        }

        return new AbilityPreview(
            CommandError.None, squares, units, targets.ToImmutable(),
            ability.Heal is { } heal ? HealOf(rules, paid, user, ability, heal, cure) : null);
    }

    // Read from the resolution's own events, so the two cannot drift.
    private static HealPreview HealOf(
        RulesContext rules, GameState paid, UnitId user, AbilityDefinition ability, HealSpec heal, string? cure)
    {
        var result = Resolution.Heal(rules, paid, user, ability, heal, cure).Result;
        var (outcome, events) = result.Heal;
        return new HealPreview(
            outcome.Amount,
            outcome.Healed,
            outcome.Overheal,
            outcome.HpAfter,
            [.. events.OfType<ConditionEnded>().Where(e => e.Reason == ConditionEndReason.Cured).Select(e => e.ConditionId)],
            result.Ended,
            result.Stood);
    }

    /// <summary>
    /// Previews <paramref name="reactor"/>'s reaction attack of <paramref name="role"/> on <paramref name="mover"/> (M1-16d-1
    /// Task 11, M1-16d-2 lead's call 19; W 21.2 box 3), as resolution would make it now: for
    /// <see cref="AttackRole.Opportunity"/>, the opportunity attack <c>Resolution.Opportunity</c> makes when the mover
    /// leaves the reactor's zone from its square; for <see cref="AttackRole.Receive"/>, the Receive
    /// <c>Resolution.Receive</c> makes on the state after the mover's step, which began on <paramref name="from"/>. It
    /// draws nothing and changes nothing. Refused, with empty arrays, unless the reactor can take this attack now. Both
    /// roles share the head: <see cref="CommandError.UnknownUnit"/> for a unit not in the state, then
    /// <see cref="CommandError.NotInCombat"/> when the state is not in a fight.
    /// <para>
    /// The opportunity attack, then: <see cref="CommandError.NotAReaction"/> when the reactor holds no
    /// <see cref="ReactionTrigger.LeaveZone"/> reaction; <see cref="CommandError.ReactionOnly"/> when its reaction is used,
    /// a held effect sets <c>noReaction</c> or it is downed (Hp 0; after the no-record check);
    /// <see cref="CommandError.NotAReaction"/> when none of its leaveZone reactions is legal
    /// (<see cref="Threat.HoldsLegalOpportunity"/>: its pool cannot pay); <see cref="CommandError.OutOfRange"/> when the
    /// mover's square is not in the reactor's zone (<see cref="Threat.InZone"/>); <see cref="CommandError.InvalidTarget"/>
    /// when the mover is of the reactor's faction or exempt (<see cref="Threat.Exempt(RulesContext, GameState, Unit)"/>), or
    /// holds the mark of Lunge's Empower line on the reactor this turn (M1-20e), as <see cref="Threat.Provokes"/> reads it.
    /// The paid state is the first legal leaveZone reaction in ordinal order taken
    /// (<see cref="Reactions.Take(RulesContext, GameState, UnitId, string, ReactionTrigger)"/>), and the pick
    /// <see cref="WeaponAttack.OpportunityWeapon"/> at the distance.
    /// </para>
    /// <para>
    /// The Receive, then (lead's call 19): <see cref="CommandError.NotAReaction"/> when the reactor has no usable Receive
    /// hand (<see cref="WeaponAttack.GuardHand"/>: no Receive weapon in the active set, untrained, Strained, a minion, or
    /// a monster); <see cref="CommandError.ReactionOnly"/> when its reaction is used, a held effect sets <c>noReaction</c>
    /// or it is downed; <see cref="CommandError.OutOfRange"/> when the mover's square is not in the reactor's zone or the
    /// reactor has no Receive weapon at the distance (<see cref="WeaponAttack.ReceiveWeapon"/>);
    /// <see cref="CommandError.InvalidTarget"/> when the mover is of the reactor's faction, exempt judged at
    /// <paramref name="from"/> (<see cref="Threat.Exempt(RulesContext, GameState, Unit, GridPos)"/>; owner answer 16), or
    /// a minion, whom Receive's filter keeps it from answering
    /// (<see cref="Reactions.Filtered(RulesContext, GameState, VerbDefinition, UnitId)"/>; owner answer 10). Whether the
    /// mover entered the zone from outside is the caller's fact (<see cref="Queries.Receivers"/>): the preview does not
    /// judge it. The paid state is the Receive taken (<see cref="Reactions.TakeGuard"/>), and the pick
    /// <see cref="WeaponAttack.ReceiveWeapon"/> at the distance.
    /// </para>
    /// <para>
    /// Neither role reads the policy: the preview shows the attack the reaction would make, and box 3 shows it without the
    /// off-turn <c>onHit</c> charge (M1-16d-2 lead's call 27: as if the reactor's policy were never; the "will spend
    /// charge" line is M1-25's). On the paid state the one target is the mover, built as resolution builds it: the pick
    /// stripped to its surrogate (<c>Resolution.Surrogate</c>), planned with <paramref name="role"/>; so Topple, Aim,
    /// Lunge and Nick are off, the verb is never declinable (lead's call 10), no line is shown for Receive itself, and the
    /// mover's Parry is folded in (lead's call 22; on a reaction attack no ability ward answers, lead's call 16).
    /// </para>
    /// Throws, before anything else, <see cref="ArgumentOutOfRangeException"/> for a <paramref name="role"/> other than
    /// <see cref="AttackRole.Opportunity"/> or <see cref="AttackRole.Receive"/>; <see cref="ArgumentNullException"/> for
    /// <see cref="AttackRole.Receive"/> with no <paramref name="from"/> (the step's start square, where fear is judged);
    /// and <see cref="ArgumentException"/> for <see cref="AttackRole.Opportunity"/> with <paramref name="from"/> set (the
    /// mover still stands on the square it leaves).
    /// </summary>
    public static AbilityPreview PreviewReaction(
        RulesContext rules, GameState s, UnitId reactor, UnitId mover, AttackRole role, GridPos? from = null)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        if (role is not (AttackRole.Opportunity or AttackRole.Receive))
        {
            throw new ArgumentOutOfRangeException(
                nameof(role), role, "Only the reaction attacks (Opportunity and Receive) are previewed here.");
        }

        if (role == AttackRole.Receive && from is null)
        {
            throw new ArgumentNullException(nameof(from), "A Receive preview needs the square the mover's step began on.");
        }

        if (role == AttackRole.Opportunity && from is not null)
        {
            throw new ArgumentException(
                "An opportunity attack preview takes no start square: the mover still stands on the square it leaves.", nameof(from));
        }

        if (s.FindUnit(reactor) is not { } holder || s.FindUnit(mover) is not { } moving)
        {
            return new AbilityPreview(CommandError.UnknownUnit, [], [], []);
        }

        if (s.Combat is null)
        {
            return new AbilityPreview(CommandError.NotInCombat, [], [], []);
        }

        var (error, paid, pick) = role == AttackRole.Opportunity
            ? OpportunityPaid(rules, s, holder, moving)
            : ReceivePaid(rules, s, holder, moving, from!.Value);
        if (error != CommandError.None)
        {
            return new AbilityPreview(error, [], [], []);
        }

        return new AbilityPreview(
            CommandError.None, [], [mover],
            WeaponTargets(rules, paid!, reactor, Resolution.Surrogate(pick), pick.Mode, [mover], declineVerb: false, role));
    }

    // The opportunity attack's gate, paid state and pick (M1-16d-1 Task 11; M1-16d-2 Task 8), after the shared head.
    private static (CommandError Error, GameState? Paid, ReactionWeapon Pick) OpportunityPaid(
        RulesContext rules, GameState s, Unit holder, Unit moving)
    {
        string? held = null;
        string? legal = null;
        foreach (var id in holder.Abilities)
        {
            if (rules.FindAbility(id) is { Reaction.Trigger: ReactionTrigger.LeaveZone } ability)
            {
                held ??= id;
                if (legal is null && Reactions.Legal(rules, s, holder, ability))
                {
                    legal = id;
                }
            }
        }

        bool denied = holder.Budget.ReactionUsed || holder.Hp <= 0 || CoreConditions.HasFlag(rules, s, holder.Id, CoreConditions.NoReactionFlag);
        var error = held is null ? CommandError.NotAReaction
            : denied ? CommandError.ReactionOnly
            : legal is null ? CommandError.NotAReaction
            : !Threat.InZone(rules, s, holder, moving.Pos) ? CommandError.OutOfRange
            : moving.Faction == holder.Faction || Threat.Exempt(rules, s, moving)
                || GameState.EmpowerMarked(s, moving.Id, VerbIds.Lunge, holder.Id) ? CommandError.InvalidTarget
            : CommandError.None;
        if (error != CommandError.None)
        {
            return (error, null, default);
        }

        var paid = Reactions.Take(rules, s, holder.Id, legal!, ReactionTrigger.LeaveZone);
        return WeaponAttack.OpportunityWeapon(rules, paid, holder.Id, GridPos.Distance(holder.Pos, moving.Pos)) is { } pick
            ? (CommandError.None, paid, pick)
            : (CommandError.OutOfRange, null, default);
    }

    // The Receive's gate, paid state and pick (M1-16d-2 lead's call 19), after the shared head: resolution's take
    // (Reactions.TakeGuard) and pick (WeaponAttack.ReceiveWeapon on the paid state), and the exemption judged at `from`.
    private static (CommandError Error, GameState? Paid, ReactionWeapon Pick) ReceivePaid(
        RulesContext rules, GameState s, Unit holder, Unit moving, GridPos from)
    {
        int distance = GridPos.Distance(holder.Pos, moving.Pos);
        bool denied = holder.Budget.ReactionUsed || holder.Hp <= 0 || CoreConditions.HasFlag(rules, s, holder.Id, CoreConditions.NoReactionFlag);
        var error = WeaponAttack.GuardHand(rules, s, holder.Id, VerbIds.Receive) is null ? CommandError.NotAReaction
            : denied ? CommandError.ReactionOnly
            : !Threat.InZone(rules, s, holder, moving.Pos) || WeaponAttack.ReceiveWeapon(rules, s, holder.Id, distance) is null
                ? CommandError.OutOfRange
            : moving.Faction == holder.Faction || Threat.Exempt(rules, s, moving, from)
                || Reactions.Filtered(rules, s, rules.FindVerb(VerbIds.Receive)!, moving.Id) ? CommandError.InvalidTarget
            : CommandError.None;
        if (error != CommandError.None)
        {
            return (error, null, default);
        }

        var paid = Reactions.TakeGuard(rules, s, holder.Id, VerbIds.Receive);
        return WeaponAttack.ReceiveWeapon(rules, paid, holder.Id, distance) is { } pick
            ? (CommandError.None, paid, pick)
            : (CommandError.OutOfRange, null, default);
    }

    // A weapon attack's targets (M1-16b-2): each one's plan on the paid state (WeaponAttack.Plan, the builder resolution
    // uses, with the opt-out and `role`), the target's window folded in (Fold: Parry and Interpose, M1-17e Task 5), its
    // attack odds and its parts, with the weapon preview and its warnings. A reaction role (M1-16d-1 lead's call 10) has
    // no opt-out: it is never declinable, and the opt-out input is ignored.
    private static ImmutableArray<TargetPreview> WeaponTargets(
        RulesContext rules, GameState paid, UnitId user, AbilityDefinition ability, AttackMode mode, ImmutableArray<UnitId> units,
        bool declineVerb, AttackRole role)
    {
        bool reaction = WeaponAttack.IsReaction(role);
        bool declinable = !reaction && WeaponAttack.Declinable(rules, paid, user, ability, mode);
        declineVerb &= !reaction;
        var targets = ImmutableArray.CreateBuilder<TargetPreview>(units.Length);
        foreach (var unit in units)
        {
            var plan = WeaponAttack.Plan(rules, paid, user, ability, mode, unit, declineVerb: declineVerb, role: role);
            var fold = Fold(rules, paid, user, unit, plan, reaction);
            var setup = fold.Setup;
            var (kind, normal, crits, faces) = Odds(ContestKind.Attack, setup);
            // M1-17g-2 Task 3 (lead's call 8; AR 8.1 rule 7): a crit the plan's crit guard downgrades at step 6 rolls
            // normal dice, so it counts as a normal hit; the hit chance is unchanged.
            var damage = plan.CritGuard is null
                ? Expected(rules, paid, unit, plan.Parts, normal, crits, faces)
                : Expected(rules, paid, unit, plan.Parts, checked(normal + crits), 0, faces);

            // A bash is Strained by its shield, not by a weapon (M1-17d-2, lead's calls 7 and 11): the warning reads the
            // attacker (`user`, never the target `unit`), and `Strained` stays false (W 10.1's disadvantage is weapons
            // only).
            var source = plan.Source;
            var warnings = ImmutableArray.CreateBuilder<string>();
            if (plan.Strained)
            {
                warnings.Add(Weapons.StrainedReason);
            }
            else if (source.Kind == AttackKind.Bash && Armour.StrengthWarning(rules, paid, user, source.Item!) is { } strain)
            {
                warnings.Add(strain);
            }

            // An improvised blow or an unarmed strike is untrained by rule, not by the unit; the haft strike is a trained
            // blow of the pike (ruling 3, WA-23). An untrained bash warns of its shield's training.
            if (!plan.Spec.Trained && (source.Kind is not (AttackKind.Improvised or AttackKind.Unarmed) || source.Haft))
            {
                warnings.Add(source.Kind == AttackKind.Bash ? Armour.UntrainedShieldReason : Weapons.UntrainedReason);
            }

            // M1-16c-2 Task 9: Aim's or Lunge's line, ahead of the others. It qualified on the paid state, so its chance is
            // 1, with no parts and no expected damage.
            var verbs = ImmutableArray.CreateBuilder<VerbPreview>();
            if (plan.Aim || plan.Lunge)
            {
                verbs.Add(new VerbPreview(plan.Aim ? VerbIds.Aim : VerbIds.Lunge, null, Rational.Of(1, 1), [], Rational.Of(0, 1)));
            }

            // M1-17b Task 7: Pry's line, after Aim's or Lunge's and before the window lines (Parry's, then each
            // Interpose's), only when the plan dropped a shield part or (M1-17e owner answer OQ1 (a)) denied an adjacent
            // ally's Interpose; its setup is the unpried one (the visible AC).
            if (plan.Pried > 0 || plan.PriedInterpose)
            {
                verbs.Add(new VerbPreview(
                    VerbIds.Pry, null, Rational.Of(1, 1), [], Rational.Of(0, 1),
                    Setup: plan.Setup with { Target = checked(plan.Setup.Target + plan.Pried) }));
            }

            // M1-17f-2 Task 6 (lead's call 20; AR 8.1 rule 6): the gear line, the roll-mode cap's one effect, named by its
            // source, after Aim's, Lunge's and Pry's and before the window lines. It applied on the paid state, so its
            // chance is 1, with no parts and no expected damage; its setup is the plan's at the pre-gear mode, and its
            // Reactor stays null (a non-null Reactor marks a window line).
            if (plan.Gear is { } g)
            {
                verbs.Add(new VerbPreview(g.Id, null, Rational.Of(1, 1), [], Rational.Of(0, 1), Setup: plan.Setup with { Mode = g.From }));
            }

            // M1-16d-1 Task 11, M1-17e Task 5: the window lines (step 5: Parry's, then each Interpose's), after Aim's,
            // Lunge's, Pry's or the gear line. On a gear-shut plan there are none (Fold; owner answer OQ2 (b)).
            verbs.AddRange(fold.Lines);

            // M1-17g-2 Task 3 (lead's call 8; AR 8.1 rule 7): the crit guard's line, step 6 after the window lines, at the
            // spend chance: a natural 20 on the folded setup, which always hits; not a gear line (it changes no roll mode).
            if (plan.CritGuard is { } guard)
            {
                verbs.Add(new VerbPreview(guard.Pool, null, Ratio(crits, faces), [], Rational.Of(0, 1)));
            }

            // M1-16c-1: Graze's line, P(miss) on the plan's plain setup (W 7.6: a miss a folded reaction causes is denied,
            // as resolution's preWindow test denies it; the preview models no ability ward, so every other miss qualifies).
            if (Resolution.GrazeFlat(rules, paid, plan, user, unit) is { } flat)
            {
                ImmutableArray<DamagePart> grazeParts = [new DamagePart(source.Type, 0, 0, flat)];
                long misses = checked(faces - AttackFaces(plan.Setup).Hits);
                verbs.Add(new VerbPreview(
                    MonsterWeapons.GrazeVerb, null, Ratio(misses, faces), grazeParts,
                    Expected(rules, paid, unit, grazeParts, misses, crits: 0, faces)));
            }

            // M1-16c-2: Topple's line, P(hit) times P(save fails) on the paid state's save (1 under autoFail.fortitude).
            // The preview assumes the target survives step 8 (lead's call 15). M1-16e-2 Task 6b (lead's call 15): the hit
            // faces are the warded setup's, plus Floorer's near misses on the plain setup, the fold deciding each face
            // (NearMissFaces; M1-17e: any folded reaction that fires denies it, owner answer 36); with no toppleMissBy
            // there are none.
            if (WeaponAttack.ToppleSave(rules, paid, user, unit, plan) is { } save)
            {
                long near = NearMissFaces(fold, WeaponAttack.ToppleMissByFor(rules, source.Item, plan.Verb));
                long fails = 1;
                long saveFaces = 1;
                if (!CoreConditions.AutoFails(rules, paid, unit, Save.Fortitude))
                {
                    (_, fails, _, saveFaces) = Odds(ContestKind.Save, save);
                }

                // M1-17g-1 Task 5 (lead's call 12): when gear would stop the Prone on the paid state (Unbowed, through the
                // one reader the pipeline's gear step uses), the Topple line is 0 and a prevention line follows it, named by
                // the spent pool, at the spend chance: only a failed save spends (AR 17.2), so it is the Topple chance.
                var chance = Ratio(checked(normal + crits + near), faces).Multiply(Ratio(fails, saveFaces));
                var stop = Armour.GearPreventionOf(
                    rules, paid, new ConditionApplication(CoreConditions.ProneId, unit, new EffectSource(user), ConditionEntry.Verb));
                verbs.Add(new VerbPreview(VerbIds.Topple, null, stop is null ? chance : Rational.Of(0, 1), [], Rational.Of(0, 1), Setup: save));
                if (stop is { } prevention)
                {
                    verbs.Add(new VerbPreview(prevention.Pool, null, chance, [], Rational.Of(0, 1)));
                }
            }

            // M1-16c-2 Task 7: Push's line, P(hit), landing where the step-10 plan on the paid state ends (the target's
            // square when it moves none), shown when Push's verb part contributes to that plan. The preview assumes the
            // target survives step 8 (lead's call 15). M1-16e-2 lead's call 18: its Drive is Driving's square for that
            // landing (null on a reaction role, which DriveSquare refuses).
            var stepTen = WeaponAttack.StepTenOf(rules, paid, user, unit, ability, plan);
            var forced = Resolution.ForcedPlanOf(rules, paid, user, stepTen.Parts, unit);
            if (WeaponAttack.PushContributes(stepTen, forced))
            {
                var landing = LandingOf(paid, unit, forced);
                var drive = landing is { } l ? WeaponAttack.DriveSquare(rules, paid, user, unit, plan, l) : null;
                verbs.Add(new VerbPreview(
                    VerbIds.Push, null, Ratio(normal + crits, faces), [], Rational.Of(0, 1), Landing: landing, Drive: drive));
            }

            if (SkewerLine(rules, paid, user, unit, ability, plan, setup) is { } skewer)
            {
                verbs.Add(skewer);
            }

            if (CleaveLine(rules, paid, user, unit, ability, mode, plan, fold, normal + crits, faces) is { } cleave)
            {
                verbs.Add(cleave);
            }

            var attack = new WeaponAttackPreview(
                source.Kind, plan.Spec.Ability, source.Item?.Id, plan.ExploitDice, plan.Strained, plan.Spec.Trained,
                plan.RangedInMelee, warnings.ToImmutable(), plan.Verb?.Id, verbs.ToImmutable(), declinable, plan.WindowShut);
            targets.Add(new TargetPreview(unit, kind, setup, Ratio(normal + crits, faces), plan.Parts, damage, attack));
        }

        return targets.ToImmutable();
    }

    /// <summary>
    /// <paramref name="target"/>'s reaction window folded into <paramref name="attacker"/>'s attack of
    /// <paramref name="plan"/> on the paid state (M1-17e Task 5; lead's calls 6, 12, 14 and 16; M1-16d-1 lead's call 22,
    /// <c>wardAc</c>): the candidates the window walks that the preview folds, in walk order. First the target's Parry,
    /// when the roll is a close one (<see cref="WeaponAttack.IsMeleeRoll"/>), Parry is offered
    /// (<see cref="Reactions.ParryOffered"/>, the test resolution's window reads) and its policy is <c>always</c> or
    /// <c>ifItChangesOutcome</c> ("ask me" read as <c>ifItChangesOutcome</c>: on a reaction attack resolution decides it
    /// so, and on an own-turn attack the answer can match only one of the two runs). Then, unless
    /// <paramref name="reactionAttack"/>, the plan's role is a reaction (AB 7.3: a reaction attack's window stops after
    /// Parry) or the plan is Pry's (AR:1120: Pry skips tier 2), tier 2's <see cref="Reactions.AllyCandidates"/> on those
    /// two policies, the window's own list. The target's ability wards (tiers 1 and 3a) are left out (AB 8.3), so parity
    /// holds for a target with none (carried to M2-05).
    /// <para>
    /// Every folded bonus is <see cref="WeaponAttack.ParryBonus"/>, so one warded setup is exact: a natural 20 hits it,
    /// <c>ifItChangesOutcome</c> fires exactly where the plain setup hits and the warded one misses, and the first
    /// candidate to fire closes the window, so on every face the attack's hit and crit faces are the warded setup's when
    /// there is any candidate. Throws <see cref="InvalidOperationException"/> when a candidate's bonus is not
    /// <see cref="WeaponAttack.ParryBonus"/>. Each candidate has a line: its id, its chance the faces (or face pairs) on
    /// which it is <see cref="WindowFold.FirstFiring"/> over the face count, its setup the plain one, and its
    /// <see cref="VerbPreview.Reactor"/> the ally for an Interpose (null for Parry). When the target is not in the state
    /// the fold is the plan's setup with no candidates and no lines. Draws nothing.
    /// </para>
    /// <para>
    /// M1-17f-2 (owner answer OQ2 (b); critic S1): on a gear-shut plan (<c>AttackPlan.WindowShut</c>) the window offers
    /// nothing, so the fold is the plain one, with no candidates and no lines, as resolution's early return in
    /// <see cref="Reactions.Window"/>; Floorer, Graze and the Cleave line read it.
    /// </para>
    /// </summary>
    internal static WindowFold Fold(
        RulesContext rules, GameState paid, UnitId attacker, UnitId target, AttackPlan plan, bool reactionAttack = false)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(paid);
        ArgumentNullException.ThrowIfNull(plan);
        var plain = plan.Setup;
        if (paid.FindUnit(target) is null || plan.WindowShut)
        {
            return new WindowFold(plain, plain, [], []);
        }

        static bool Folds(ReactionMode mode) => mode is ReactionMode.Always or ReactionMode.IfItChangesOutcome;
        var candidates = ImmutableArray.CreateBuilder<WindowCandidate>();
        if (WeaponAttack.IsMeleeRoll(plan.Source) && Reactions.ParryOffered(rules, paid, target, attacker))
        {
            var mode = Reactions.Mode(rules, paid, target, VerbIds.Parry);
            if (mode == ReactionMode.AskMe)
            {
                mode = ReactionMode.IfItChangesOutcome;
            }

            if (Folds(mode))
            {
                candidates.Add(new WindowCandidate(VerbIds.Parry, target, ReactionTrigger.AttackRoll, mode, WeaponAttack.ParryBonus));
            }
        }

        if (!reactionAttack && !WeaponAttack.IsReaction(plan.Role) && !plan.Ac.Pry)
        {
            foreach (var c in Reactions.AllyCandidates(rules, paid, target, attacker))
            {
                if (Folds(c.Mode))
                {
                    candidates.Add(c);
                }
            }
        }

        foreach (var c in candidates)
        {
            if (c.Bonus != WeaponAttack.ParryBonus)
            {
                throw new InvalidOperationException(
                    $"Reaction \"{c.Id}\" of unit {c.By.Value} adds {c.Bonus} to the target's AC; the preview folds only a "
                    + $"+{WeaponAttack.ParryBonus} reaction (M1-17e lead's call 14).");
            }
        }

        if (candidates.Count == 0)
        {
            return new WindowFold(plain, plain, [], []);
        }

        var fold = new WindowFold(
            plain, plain with { Target = checked(plain.Target + WeaponAttack.ParryBonus) }, candidates.ToImmutable(), []);
        var firsts = new long[fold.Candidates.Length];
        long faces = 0;
        ForEachFace(plain, roll =>
        {
            faces++;
            if (fold.FirstFiring(roll) is { } first)
            {
                firsts[fold.Candidates.IndexOf(first)]++;
            }
        });

        var lines = ImmutableArray.CreateBuilder<VerbPreview>(fold.Candidates.Length);
        for (int i = 0; i < fold.Candidates.Length; i++)
        {
            var c = fold.Candidates[i];
            UnitId? reactor = string.Equals(c.Id, VerbIds.Parry, StringComparison.Ordinal) ? null : c.By;
            lines.Add(new VerbPreview(c.Id, null, Ratio(firsts[i], faces), [], Rational.Of(0, 1), Setup: plain, Reactor: reactor));
        }

        return fold with { Lines = lines.MoveToImmutable() };
    }

    // The target's square after `forced`, its step-10 plan: the last square of its path, or the target's square when the
    // path is empty or there is no plan. Null when the target is not in the state.
    private static GridPos? LandingOf(GameState paid, UnitId unit, ForcedPlan? forced) =>
        forced is { Path.IsEmpty: false } ? forced.Path[^1] : paid.FindUnit(unit)?.Pos;

    // M1-16c-1: Skewer's line (W 7.5 step 12; W 7.6), or null. It shows when the plan's verb is verb.skewer, the key is
    // unspent on the paid state and the line from the user through the anchor reaches a unit U (Skewer.SecondOf, which
    // resolution reads through WeaponAttack.SecondOf). The anchor is the target's step-10 landing (M1-16c-2 lead's call
    // 15; owner answer 4): the end of the plan of WeaponAttack.StepTenParts (the record's forced movement) on the paid
    // state, its square when that plan is null or moves it none; the preview assumes the target survives step 8. Its
    // chance counts the d20 faces (or face pairs) on which the primary is hit on `setup` (the target's setup, warded when
    // its Parry is folded, M1-16d-1) and the same roll hits U: a natural 20 or a total meeting U's AC, unchanged (U gets
    // no window, W 7.6 :961; Resolution.Skewered). It deals the weapon's dice only, never a crit. Lead's call: the
    // preview models no run end, so a hit that would end the run still shows the line. It reads
    // WeaponAttack.SkewerAllySkipsFor of the plan's item and verb (Long Skewer, M1-16e-2 lead's call 12). Resolution
    // reads WeaponAttack.SkewerAllySkips of the plan, which counts the ally square of Skewer's Empower line too: the
    // preview shows the hit with Empower declined (M1-20e lead's call 19).
    private static VerbPreview? SkewerLine(
        RulesContext rules, GameState paid, UnitId user, UnitId unit, AbilityDefinition ability, AttackPlan plan, ContestSetup setup)
    {
        if (plan.Verb is not { } verb || !string.Equals(verb.Id, TurnKeys.Skewer, StringComparison.Ordinal)
            || WeaponAttack.Spent(paid, user, TurnKeys.Skewer) || paid.FindUnit(unit) is null)
        {
            return null;
        }

        var forced = Resolution.ForcedPlanOf(rules, paid, user, WeaponAttack.StepTenParts(rules, paid, user, unit, ability, plan), unit);
        int skips = WeaponAttack.SkewerAllySkipsFor(rules, plan.Source.Item, verb);
        if (LandingOf(paid, unit, forced) is not { } anchor || Skewer.SecondOf(rules, paid, user, anchor, skips) is not { } second)
        {
            return null;
        }

        long secondAc = WeaponAttack.SecondAc(rules, paid, user, second, plan);
        long both = 0;
        long faces = 0;
        ForEachFace(setup, roll =>
        {
            faces++;
            var result = Contests.ResolveAttack(setup, roll);
            if (result.Hit && (result.Roll.Kept == 20 || result.Total >= secondAc))
            {
                both++;
            }
        });

        var die = plan.Source.Die;
        ImmutableArray<DamagePart> parts = [new DamagePart(plan.Source.Type, die.Count, die.Sides, 0)];
        return new VerbPreview(
            TurnKeys.Skewer, second, Ratio(both, faces), parts, Expected(rules, paid, second, parts, both, crits: 0, faces));
    }

    // M1-16c-2 Task 10: Cleave's line (W 7.5 step 12; W 7.6 :969-972), or null. It shows when the plan's verb is
    // verb.cleave, the key is unspent on the paid state and WeaponAttack.CleaveCandidate (which resolution reads through
    // WeaponAttack.SecondOf, with the wielder's ring too when Cleave's Empower line acts; not here, M1-20e lead's call 19)
    // gives a unit U around the anchor: the target's step-10 landing on the paid state (lead's call 15; owner answer 4),
    // as for Skewer, then around the wielder for Wide Cleave (the plan's item and verb; M1-16e-2 lead's call 11). Its
    // setup is the Cleave plan's (WeaponAttack.Plan with AttackRole.Cleave, on the paid state), U's window folded as the
    // primary's is (Fold), and Exploit and Aim never apply to it. M1-17e lead's call 7 (critic B1): U's fold is read on
    // one state, the one the primary's `primary` window leaves on a face where the primary hits. On such a face no
    // ifItChangesOutcome candidate fired (one that fires turns the face into a miss), so the first always candidate in
    // walk order was taken (WindowFold.OnHit, through Reactions.Take); with none, it is the paid state. So a reactor the
    // primary's window spent answers no Cleave window. The primary is assumed alive at its step-10 landing (lead's call
    // 15; a Cleave weapon never pushes, so that is its square), and after a reaction attack U's fold is Parry-only, as
    // resolution's Cleave window is (AB 7.3). Its chance is P(hit) of the primary (`hits` of `faces`) times P(hit) of
    // that setup; its parts are the Cleave plan's (the weapon's dice plus min(0, Strength)); its expected damage is P(hit)
    // of the primary times the expected damage of those parts on U, crits included, a guarded crit as a normal hit (the
    // Cleave plan's CritGuard; M1-17g-2 lead's call 8). Like Skewer's, the line models no run end.
    private static VerbPreview? CleaveLine(
        RulesContext rules, GameState paid, UnitId user, UnitId unit, AbilityDefinition ability, AttackMode mode, AttackPlan plan,
        WindowFold primary, long hits, long faces)
    {
        if (plan.Verb is not { } verb || !string.Equals(verb.Id, TurnKeys.Cleave, StringComparison.Ordinal)
            || WeaponAttack.Spent(paid, user, TurnKeys.Cleave) || paid.FindUnit(unit) is null)
        {
            return null;
        }

        var forced = Resolution.ForcedPlanOf(rules, paid, user, WeaponAttack.StepTenParts(rules, paid, user, unit, ability, plan), unit);
        if (LandingOf(paid, unit, forced) is not { } anchor
            || WeaponAttack.CleaveCandidate(rules, paid, user, ability, unit, anchor, plan.Source.Item, plan.Verb) is not { } second)
        {
            return null;
        }

        var cleave = WeaponAttack.Plan(rules, paid, user, ability, mode, second, role: AttackRole.Cleave);
        var left = primary.OnHit is { } c ? Reactions.Take(rules, paid, c.By, c.Id, c.Trigger, primary.Plain).Next : paid;
        var setup = Fold(rules, left, user, second, cleave, reactionAttack: WeaponAttack.IsReaction(plan.Role)).Setup;
        var (_, normal2, crits2, faces2) = Odds(ContestKind.Attack, setup);
        var first = Ratio(hits, faces);
        var chance = first.Multiply(Ratio(normal2 + crits2, faces2));
        if (cleave.CritGuard is not null)
        {
            (normal2, crits2) = (checked(normal2 + crits2), 0);
        }

        return new VerbPreview(
            TurnKeys.Cleave, second, chance, cleave.Parts,
            first.Multiply(Expected(rules, paid, second, cleave.Parts, normal2, crits2, faces2)), Setup: setup);
    }

    // (normal · E[normal] + crits · E[crit]) / faces, exact.
    private static Rational Expected(
        RulesContext rules, GameState paid, UnitId unit, ImmutableArray<DamagePart> parts, long normal, long crits, long faces)
    {
        var expected = Scale(Mean(rules, paid, unit, parts, false), normal);
        if (crits != 0)
        {
            expected = Sum(expected, Scale(Mean(rules, paid, unit, parts, true), crits));
        }

        return Reduce(expected.Num, expected.Den * faces);
    }

    /// <summary>
    /// Whether <paramref name="parts"/> can be previewed exactly (plan call 14). Null when they can; otherwise the index
    /// of the offending part (-1 for the list as a whole), the part's field (<c>dice</c> or <c>flat</c>; empty for the
    /// list) and the problem. The ability loader and <see cref="RulesContext"/> (for code-built definitions) refuse what
    /// this refuses, and <see cref="RulesContext"/> refuses a weapon attack whose stored parts this refuses behind any
    /// part 0 and Exploit part its weapons can build (<see cref="WeaponAttack.DerivedBoundProblem"/>, final review RC-1),
    /// so <see cref="Preview"/> never throws on an ability the rules hold.
    /// <para>
    /// Each part needs 0 to <see cref="MaxPartDice"/> dice of 1 to <see cref="MaxPartSides"/> sides and a flat of
    /// magnitude at most <see cref="MaxPartFlat"/>. Then the list must fit a <c>long</c> rational, by this bound. Over m
    /// dice of s sides, the denominator of a part's mean dealt amount divides L(m): 1 when m = 0 or s = 1; 4 when s is
    /// even and flat + m &gt;= 2; s^m otherwise. Proof: the mean is a sum of integer amounts times probabilities of
    /// denominator s^m, so s^m always works. When s is even and flat + m &gt;= 2, every raw amount is at least 2, so no
    /// ladder step reaches the minimum of 1, and the dealt amount is raw (normal), floor(raw / 2) (resistant),
    /// raw + floor(raw / 2) (weak) or 0 (immune). With floor(raw / 2) = (raw - [raw odd]) / 2, E[raw] = flat +
    /// m(s + 1) / 2 of denominator 2, and P(raw odd) = 1/2 (an even-sided die is odd or even with equal chance), the mean
    /// has a denominator dividing 4. A target's expected damage is (normal · E[normal] + crits · E[crit]) / faces with at
    /// most 400 faces, so its reduced denominator is at most Q = 400 · Π L(n) · L(2n) over the parts; every dealt amount
    /// lies in 0..A with A = Σ (2 · (|flat| + 2 · n · s) + 1), so its numerator is at most A · Q. The list is accepted
    /// when A · Q &lt;= <see cref="long.MaxValue"/>.
    /// </para>
    /// <para>
    /// With <c>onSuccess: half</c>, the bound gains a halved term, checked per record at load; the largest approved
    /// records are 8d8 (D-22, M1-11 rulings record 1.6).
    /// </para>
    /// </summary>
    public static (int Part, string Field, string Problem)? CheckPreviewable(ImmutableArray<DamagePart> parts)
    {
        if (parts.IsDefaultOrEmpty)
        {
            return null;
        }

        BigInteger q = MaxFaces;
        BigInteger a = BigInteger.Zero;
        for (int i = 0; i < parts.Length; i++)
        {
            var part = parts[i];
            if (part.Dice < 0 || part.Dice > MaxPartDice)
            {
                return (i, "dice", $"a part rolls 0 to {MaxPartDice} dice, so its preview stays exact and cheap; this one rolls {part.Dice}.");
            }

            if (part.Dice > 0 && (part.Sides < 1 || part.Sides > MaxPartSides))
            {
                return (i, "dice", $"a die has 1 to {MaxPartSides} sides, so its preview stays exact and cheap; this one has {part.Sides}.");
            }

            if (part.Flat < -MaxPartFlat || part.Flat > MaxPartFlat)
            {
                return (i, "flat", $"a flat amount lies in -{MaxPartFlat}..{MaxPartFlat}; this one is {part.Flat}.");
            }

            q *= DenominatorBound(part, part.Dice) * DenominatorBound(part, 2 * part.Dice);
            a += (2 * (Math.Abs((long)part.Flat) + (2L * part.Dice * part.Sides))) + 1;
        }

        return a * q <= long.MaxValue
            ? null
            : (-1, string.Empty, "the damage list is too large for an exact preview: its expected damage could need more than 64 bits (odd-sided dice, and dice a negative flat can take below 2, count sides^dice).");
    }

    // L(m) in CheckPreviewable: a bound on the denominator of one part's mean dealt amount over m dice.
    private static BigInteger DenominatorBound(DamagePart part, int m)
    {
        if (m == 0 || part.Sides == 1)
        {
            return BigInteger.One;
        }

        return IntMath.FloorMod(part.Sides, 2) == 0 && (long)part.Flat + m >= 2 ? new BigInteger(4) : BigInteger.Pow(part.Sides, m);
    }

    // The kind of a non-weapon ability's contest, read from its Resolve: Automatic with no setup.
    private static ContestKind KindOf(AbilityDefinition ability, ContestSetup? setup) =>
        setup is null ? ContestKind.Automatic
        : ability.Resolve is AttackResolve ? ContestKind.Attack
        : ability.Resolve is SkillResolve ? ContestKind.Skill
        : ContestKind.Save;

    /// <summary>
    /// The d20 faces (or the 400 face pairs under advantage or disadvantage) of an attack with <paramref name="setup"/>
    /// that hit (crits included), that crit, and the face count (M1-16b-2: the ability choice and the preview count the
    /// same faces).
    /// </summary>
    internal static (long Hits, long Crits, long Faces) AttackFaces(ContestSetup setup)
    {
        long hits = 0;
        long crits = 0;
        long faces = 0;
        ForEachFace(setup, roll =>
        {
            faces++;
            var result = Contests.ResolveAttack(setup, roll);
            if (result.Crit)
            {
                crits++;
            }

            if (result.Hit)
            {
                hits++;
            }
        });
        return (hits, crits, faces);
    }

    /// <summary>
    /// The d20 faces (or face pairs) of an attack whose window is <paramref name="fold"/> that floor (M1-16e-2 lead's call
    /// 15; owner answer 24; W 18.4 Floorer; M1-17e Task 5): on each face of the fold's plain setup (before the window),
    /// the fold fires as the window decides it (<see cref="WindowFold.Warded"/>), and the face counts when
    /// <see cref="WeaponAttack.FloorerQualifies"/> (a fired reaction AC bonus denies it, owner answer 36) holds on the
    /// result against the warded setup when it fired, else the plain one. A face where a folded reaction fires never
    /// floors, so this is the plain setup's near misses within <paramref name="margin"/>, not natural 1s, on which none
    /// fires. The plain setup is read from the fold, so no caller can pass a mismatched one. 0 when
    /// <paramref name="margin"/> is 0. Pure; draws nothing.
    /// </summary>
    internal static long NearMissFaces(WindowFold fold, int margin)
    {
        ArgumentNullException.ThrowIfNull(fold);
        if (margin <= 0)
        {
            return 0;
        }

        var plain = fold.Plain;
        var warded = plain with { Target = checked(plain.Target + WeaponAttack.ParryBonus) };
        long near = 0;
        ForEachFace(plain, roll =>
        {
            bool fires = fold.Warded(roll);
            if (WeaponAttack.FloorerQualifies(Contests.ResolveAttack(fires ? warded : plain, roll), fires, margin))
            {
                near++;
            }
        });
        return near;
    }

    // The kind; the faces (or face pairs) for which the damage lands unmodified (a normal hit, a failed save) and as a
    // crit; and the face count. Automatic (no setup) is 1 of 1.
    private static (ContestKind Kind, long Normal, long Crits, long Faces) Odds(ContestKind kind, ContestSetup? setup)
    {
        if (setup is not { } contest)
        {
            return (ContestKind.Automatic, 1, 0, 1);
        }

        if (kind == ContestKind.Attack)
        {
            var (hits, crits, attackFaces) = AttackFaces(contest);
            return (kind, checked(hits - crits), crits, attackFaces);
        }

        bool skill = kind == ContestKind.Skill;
        long normal = 0;
        long faces = 0;
        ForEachFace(contest, roll =>
        {
            faces++;

            // A save lands on a failure; a skill contest on a success (M1-14a plan call 3).
            if (Contests.ResolveCheck(contest, roll).Success == skill)
            {
                normal++;
            }
        });
        return (kind, normal, 0, faces);
    }

    // Every d20 face, or every face pair under advantage or disadvantage, in order.
    private static void ForEachFace(ContestSetup setup, Action<D20Roll> visit)
    {
        for (int first = 1; first <= D20Faces; first++)
        {
            int seconds = setup.Mode == RollMode.Normal ? 1 : D20Faces;
            for (int second = 1; second <= seconds; second++)
            {
                visit(new D20Roll(setup.Mode, first, setup.Mode == RollMode.Normal ? null : second));
            }
        }
    }

    // The exact mean of the parts' dealt total on target, as an unreduced fraction: the sum of each part's mean, since
    // the parts are independent.
    private static (BigInteger Num, BigInteger Den) Mean(
        RulesContext rules, GameState s, UnitId target, ImmutableArray<DamagePart> parts, bool crit)
    {
        (BigInteger Num, BigInteger Den) mean = (BigInteger.Zero, BigInteger.One);
        foreach (var part in parts)
        {
            int dice = crit ? checked(2 * part.Dice) : part.Dice;
            if (dice < 0 || (dice > 0 && part.Sides < 1))
            {
                throw new ArgumentException($"Damage part {part} cannot be rolled.", nameof(parts));
            }

            // counts[k]: how many of the sides^dice outcomes sum to dice + k. Each die convolves by a sliding window
            // of `sides` entries.
            BigInteger[] counts = [BigInteger.One];
            for (int d = 0; d < dice; d++)
            {
                var next = new BigInteger[checked(counts.Length + part.Sides - 1)];
                var window = BigInteger.Zero;
                for (int j = 0; j < next.Length; j++)
                {
                    if (j < counts.Length)
                    {
                        window += counts[j];
                    }

                    if (j >= part.Sides)
                    {
                        window -= counts[j - part.Sides];
                    }

                    next[j] = window;
                }

                counts = next;
            }

            // Damage.DealtByPart is Ladder.Apply at the target's step for the part (Normal for an untyped part); the step
            // is read once.
            var step = Damage.StepFor(rules, s, target, part);
            var weighted = BigInteger.Zero;
            var outcomes = BigInteger.Zero;
            for (int k = 0; k < counts.Length; k++)
            {
                long raw = checked(part.Flat + dice + k);
                weighted += counts[k] * Ladder.Apply(step, raw);
                outcomes += counts[k];
            }

            mean = Sum(mean, (weighted, outcomes));
        }

        return mean;
    }

    private static (BigInteger Num, BigInteger Den) Scale((BigInteger Num, BigInteger Den) x, long by) =>
        (x.Num * by, x.Den);

    private static (BigInteger Num, BigInteger Den) Sum((BigInteger Num, BigInteger Den) x, (BigInteger Num, BigInteger Den) y) =>
        ((x.Num * y.Den) + (y.Num * x.Den), x.Den * y.Den);

    // num / den reduced, as a Rational; den > 0 and num >= 0. CheckPreviewable guarantees both fit a long.
    private static Rational Reduce(BigInteger num, BigInteger den)
    {
        var g = BigInteger.GreatestCommonDivisor(num, den);
        return Rational.Of((long)BigInteger.Divide(num, g), (long)BigInteger.Divide(den, g));
    }

    // p / q reduced; q > 0.
    private static Rational Ratio(long p, long q) => Rational.Of(p, 1).Multiply(Rational.Of(1, q));
}
