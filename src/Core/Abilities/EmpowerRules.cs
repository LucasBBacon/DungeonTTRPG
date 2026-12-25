using System;
using System.Collections.Immutable;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;

namespace Dungeon.Core.AbilityModel;

// The class shares its name with its namespace.
using CoreConditions = Dungeon.Core.Conditions.Conditions;

/// <summary>
/// The Empower line that acts on one hit (M1-20e; VG 6.6): the verb of the hit's plan, and how far the unit's rank of the line
/// pushes, 0 for a line that pushes nobody.
/// </summary>
internal sealed record EmpoweredLine(VerbDefinition Verb, int PushSquares);

/// <summary>
/// Empower in play (M1-20e; VG 6.5, 6.6): "Apply this weapon's Empower line. Greyed when no line fires." The line is found by
/// the verb of the hit's plan, so a verb that is off (untrained, Strained, declined, a delivery outside its modes, a Cleave's
/// own hit) has none. Every effect is the verb's (VG 6.6), so its movement is verb-sourced. A line fires only if the hit comes
/// out differently with it than without it; one whose weapon already gives as much does not, and no Technique is paid for it.
/// </summary>
internal static class EmpowerRules
{
    /// <summary>
    /// The plan of <paramref name="ability"/>'s hit on <paramref name="target"/> once <paramref name="charge"/> is taken:
    /// <paramref name="plan"/> with the line of its verb (<see cref="AttackPlan.Empowered"/>), at the highest rank
    /// <paramref name="user"/>'s class level has reached, when the charge is a class's Empower
    /// (<see cref="RulesContext.IsEmpower"/>) and the line fires; else <paramref name="plan"/> itself. Judged on the step-7
    /// state <paramref name="s"/>, for the offer (<see cref="WeaponAttack.ChargeVoid"/>) and for the landing alike. As for any
    /// charge, a target that falls at step 8 makes the prediction wrong, and the price stays paid (M1-16e-3 lead's call 11).
    /// Pure; draws nothing.
    /// </summary>
    internal static AttackPlan On(
        RulesContext rules, GameState s, UnitId user, UnitId target, AbilityDefinition ability, AttackPlan plan,
        AbilityDefinition charge)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(charge);
        if (!rules.IsEmpower(charge.Id) || plan.Verb is not { } verb || rules.FindEmpowerLine(verb.Id) is not { } line
            || s.FindUnit(user) is not { } unit || line.RankAt(unit.Stats.Level) is not (> 0 and var rank))
        {
            return plan;
        }

        var with = plan with { Empowered = new EmpoweredLine(verb, line.PushSquares.IsEmpty ? 0 : line.PushSquares[rank - 1]) };
        bool fires = verb.Id switch
        {
            VerbIds.Push or VerbIds.Receive => MovesFarther(rules, s, user, target, ability, plan, with, charge),
            VerbIds.Topple => SavesWorse(rules, s, user, target, plan, with, reserved: charge.Resolve is not null),
            TurnKeys.Cleave or TurnKeys.Skewer => ReachesAnother(rules, s, user, target, ability, plan, with, charge),
            VerbIds.Lunge => Marks(s, user, VerbIds.Lunge, target) && MayBeAttacked(rules, s, user, target),
            VerbIds.Pry => Marks(s, user, VerbIds.Pry, target) && (plan.Pried > 0 || plan.PriedInterpose),
            VerbIds.Nick => Marks(s, user, VerbIds.Nick, null) && NickThrowGains(rules, s, user, ability, plan),
            _ => false,
        };
        return fires ? with : plan;
    }

    // Whether step 10 ends elsewhere with the line, or collides where it did not: the squares of the two plans.
    private static bool MovesFarther(
        RulesContext rules, GameState s, UnitId user, UnitId target, AbilityDefinition ability, AttackPlan plan, AttackPlan with,
        AbilityDefinition charge)
    {
        var (farther, plain) = (Moved(with), Moved(plan));
        return farther is not null
            && (farther.Path.Length != (plain?.Path.Length ?? 0) || farther.Collides != (plain?.Collides ?? false));

        ForcedPlan? Moved(AttackPlan p) => StepTen(rules, s, user, target, ability, p, charge);
    }

    // Step 10's plan for `plan`, with `charge` taken.
    private static ForcedPlan? StepTen(
        RulesContext rules, GameState s, UnitId user, UnitId target, AbilityDefinition ability, AttackPlan plan, AbilityDefinition charge) =>
        Resolution.ForcedPlanOf(rules, s, user, WeaponAttack.StepTenOf(rules, s, user, target, ability, plan, charge).Parts, target);

    // Whether step 12 has a second target with the line that it does not have without it, from the square where step 10 leaves
    // the first, as the preview reads it.
    private static bool ReachesAnother(
        RulesContext rules, GameState s, UnitId user, UnitId target, AbilityDefinition ability, AttackPlan plan, AttackPlan with,
        AbilityDefinition charge)
    {
        if (s.FindUnit(target) is not { } first)
        {
            return false;
        }

        var forced = StepTen(rules, s, user, target, ability, plan, charge);
        var anchor = forced is { Path.Length: > 0 } ? forced.Path[^1] : first.Pos;
        return WeaponAttack.SecondOf(rules, s, user, target, ability, with, anchor) is { } second
            && second != WeaponAttack.SecondOf(rules, s, user, target, ability, plan, anchor);
    }

    // Whether a line that leaves a mark for the rest of the turn may leave one: `user` holds the turn, as a mark needs, and no
    // mark of the line is live, on `target` or on any unit.
    private static bool Marks(GameState s, UnitId user, string verb, UnitId? target) =>
        s.Combat is { } fight && fight.HoldsTurn(user) && !GameState.EmpowerMarked(s, user, verb, target);

    // Whether `target` could make an opportunity attack on `user` this turn: it holds a legal one, wherever it stands now, and the
    // user has not Disengaged.
    private static bool MayBeAttacked(RulesContext rules, GameState s, UnitId user, UnitId target) =>
        s.FindUnit(user) is { Budget.Disengaged: false } && s.FindUnit(target) is { } holder && Threat.HoldsLegalOpportunity(rules, s, holder);

    // Whether the Nick throw that this hit unlocks takes a disadvantage beside a hostile that the line lifts: the hit unlocks the
    // off-hand attack, which is unspent and will be a Nick attack, with a weapon that can be thrown and lifts none by itself.
    private static bool NickThrowGains(RulesContext rules, GameState s, UnitId user, AbilityDefinition ability, AttackPlan plan)
    {
        var self = s.FindUnit(user)!;
        var unlocked = s with
        {
            Units = s.Units.Replace(self, self with { Budget = self.Budget with { LightAttackAction = self.Budget.ActionsUsed } }),
        };
        return WeaponAttack.UnlocksOffHand(ability, plan)
            && !WeaponAttack.Spent(s, user, TurnKeys.OffHand)
            && WeaponAttack.NickApplies(rules, unlocked, user)
            && Weapons.Held(rules, s, user, Hand.Off) is { Weapon.ThrownRange: not null } off
            && !WeaponAttack.PairedThrowFor(rules, off, rules.FindVerb(VerbIds.Nick));
    }

    // Whether Topple attempts a save that is rolled worse with the line, and Prone would land if it fails. Armour that would
    // stop Prone (Unbowed) is no bar: a failed save spends it.
    private static bool SavesWorse(
        RulesContext rules, GameState s, UnitId user, UnitId target, AttackPlan plan, AttackPlan with, bool reserved) =>
        WeaponAttack.ToppleSave(rules, s, user, target, with, reserved) is { } worse
        && worse.Mode != WeaponAttack.ToppleSave(rules, s, user, target, plan, reserved)?.Mode
        && !CoreConditions.AutoFails(rules, s, target, Save.Fortitude)
        && CoreConditions.Would(rules, s, new ConditionApplication(CoreConditions.ProneId, target, new EffectSource(user), ConditionEntry.Verb))
            is not { Kind: ConditionOutcomeKind.Resisted, Reason: not ConditionResistReason.ArmourVerb };

    /// <summary>
    /// The line of <paramref name="plan"/> has acted on the hit on <paramref name="target"/>, or acts at step 12 or later in the
    /// turn: writes the mark of a line that leaves one (<see cref="EmpowerMark.Verbs"/>) and raises
    /// <see cref="EmpowerApplied"/>. Nothing when the plan has no line, the run has ended, the user is gone, or the target is
    /// gone, unless the line is Cleave's, Skewer's or Nick's, which act past a target that fell. Called after the first
    /// target's steps 10 and 11 and before step 12, since a Cleave may
    /// suspend the use there and the resume does not come back to this hit.
    /// </summary>
    internal static GameState Applied(
        GameState s, UnitId user, UnitId target, AttackPlan plan, ImmutableArray<GameEvent>.Builder events)
    {
        if (plan.Empowered is not { } line || s.Ended is not null || s.FindUnit(user) is null
            || (s.FindUnit(target) is null && line.Verb.Id is not (TurnKeys.Cleave or TurnKeys.Skewer or VerbIds.Nick)))
        {
            return s;
        }

        s = EmpowerMark.Verbs.Contains(line.Verb.Id) ? GameState.MarkEmpower(s, user, line.Verb.Id, target) : s;
        events.Add(new EmpowerApplied(user, target, line.Verb.Id));
        return s;
    }
}
