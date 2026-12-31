using System;
using System.Collections.Immutable;
using System.Linq;
using Dungeon.Core.ClassModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;

namespace Dungeon.Core.AbilityModel;

using ConditionApplication = Dungeon.Core.Conditions.ConditionApplication;
using ConditionEntry = Dungeon.Core.Conditions.ConditionEntry;
using ConditionOutcomeKind = Dungeon.Core.Conditions.ConditionOutcomeKind;
using CoreConditions = Dungeon.Core.Conditions.Conditions;
using DamageEvent = Dungeon.Core.Conditions.DamageEvent;

/// <summary>
/// The Shove a hit makes by <paramref name="Talent"/> before its push (M1-21d; VG 7.6): for Prone when
/// <paramref name="Prone"/> is true, else for one square more.
/// </summary>
internal sealed record ShoveTaken(TalentDefinition Talent, bool Prone);

/// <summary>
/// The Shove a talent adds to a hit that pushes (M1-21d; VG 7.6, Drive Through), read from the talent's record: the options
/// of a <see cref="DecisionKind.OnHitTalent"/> decision, and the Shove each stands for. The contest is the universal Shove's
/// (<see cref="Armour.ShoveId"/>); the talent's turn allowance pays for it as it is made. Off the unit's turn nothing is asked
/// (<see cref="OffTurn"/>).
/// </summary>
internal static class FreeShove
{
    /// <summary>The option that makes no Shove; always listed.</summary>
    internal const int None = 0;

    /// <summary>The option that Shoves the target to put it Prone.</summary>
    internal const int Prone = 1;

    /// <summary>The option that Shoves the target to push it one square more.</summary>
    internal const int Farther = 2;

    /// <summary>
    /// The first talent of <paramref name="unit"/> that gives a free Shove (<see cref="Gives"/>), or null. Throws as
    /// <see cref="Classes.Picks"/> does for a unit that has talents.
    /// </summary>
    internal static TalentDefinition? TalentOf(RulesContext rules, Unit unit)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(unit);
        return unit.Class is not { Talents.IsEmpty: false } ? null : Classes.Picks(rules, unit).Talents.FirstOrDefault(Gives);
    }

    /// <summary>Whether <paramref name="talent"/> gives a free Shove: its kinds name <see cref="ClassEffectKinds.ShoveFree"/>.</summary>
    internal static bool Gives(TalentDefinition talent)
    {
        ArgumentNullException.ThrowIfNull(talent);
        return talent.EffectKinds.Contains(ClassEffectKinds.ShoveFree, StringComparer.Ordinal);
    }

    /// <summary>
    /// The options <paramref name="talent"/> gives the hit of <paramref name="user"/> on <paramref name="target"/> that has
    /// taken <paramref name="charge"/>, ascending, on <paramref name="s"/>, the state after the payment and before the damage:
    /// <see cref="None"/>, then each Shove that would act. There is none unless the talent's allowance is left, the target is
    /// within the universal Shove's range and size limit, and the hit's move at step 10 has a push of the Technique itself, or
    /// of Push's Empower line, that keeps a square. <see cref="Prone"/> is listed on the user's own turn (VG 6.4 rule 5) when
    /// the target can fall, no Topple of this hit comes first, and Topple's count is unspent where the talent shares it;
    /// armour that would stop the Prone (Unbowed) is no bar. <see cref="Farther"/> is listed when the square changes how far
    /// the target goes or whether it collides, and the target's Low Stance is off (AR 14.4). <paramref name="ability"/> is
    /// the record the hit is made with: a Cleave's has no push of its own. Pure; draws nothing.
    /// </summary>
    internal static ImmutableArray<int> Options(
        RulesContext rules, GameState s, UnitId user, UnitId target, AbilityDefinition ability, AttackPlan plan,
        AbilityDefinition charge, TalentDefinition talent)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(talent);
        var (holder, foe) = (s.FindUnit(user)!, s.FindUnit(target)!);
        if (Pools.CheckSpend(rules, s, user, talent.Pool!, 1) != CommandError.None
            || GridPos.Distance(holder.Pos, foe.Pos) > rules.Ability(Armour.ShoveId).Target!.Range
            || AbilityUse.TooLarge(holder.Size, foe.Size))
        {
            return [None];
        }

        plan = EmpowerRules.On(rules, s, user, target, ability, plan, charge);
        var stepTen = WeaponAttack.StepTenOf(rules, s, user, target, ability, plan, charge);
        if (Resolution.ForcedPlanOf(rules, s, user, stepTen.Parts, target) is not { } move || !Pushes(plan, stepTen, move))
        {
            return [None];
        }

        var options = ImmutableArray.CreateBuilder<int>();
        options.Add(None);
        if (Turns.OwnTurn(s, user)
            && !(talent.SharesToppleCount && GameState.RoundMarked(s, target, RoundKeys.Topple))
            && WeaponAttack.ToppleSave(rules, s, user, target, plan, reserved: charge.Resolve is not null) is null
            && FallsProne(rules, s, user, target))
        {
            options.Add(Prone);
        }

        var farther = Resolution.ForcedPlanOf(
            rules, s, user, WeaponAttack.StepTenOf(rules, s, user, target, ability, plan, charge, farther: true).Parts, target)!;
        if ((farther.Path.Length != move.Path.Length || farther.Collides != move.Collides) && !Armour.LowStanceOn(rules, s, target))
        {
            options.Add(Farther);
        }

        return options.ToImmutable();
    }

    /// <summary>The Shove by <paramref name="talent"/> that <paramref name="option"/> stands for: null for <see cref="None"/>.</summary>
    internal static ShoveTaken? Of(TalentDefinition talent, int option) =>
        option == None ? null : new ShoveTaken(talent, option == Prone);

    /// <summary>
    /// The Shove that a hit of <paramref name="user"/> off its own turn, with <paramref name="charge"/> taken by its policy, makes
    /// with no question (VG 6.4 rule 5): the one for one square more where <see cref="Options"/> lists it, else null. Never one
    /// for Prone, which is listed on the own turn alone. <paramref name="s"/> is the state after the payment. Pure; draws nothing.
    /// </summary>
    internal static ShoveTaken? OffTurn(
        RulesContext rules, GameState s, UnitId user, UnitId target, AbilityDefinition ability, AttackPlan plan, AbilityDefinition charge) =>
        TalentOf(rules, s.FindUnit(user)!) is { } talent
            && Options(rules, s, user, target, ability, plan, charge, talent).Contains(Farther)
            ? Of(talent, Farther)
            : null;

    /// <summary>
    /// <paramref name="user"/> makes <paramref name="shove"/> against <paramref name="target"/>, which stands: the allowance is
    /// spent (<see cref="TurnAllowanceSpent"/>), and the universal Shove's contest is rolled (<see cref="SkillContested"/>), the
    /// one draw. Won for Prone, the target gets the condition, with the user's difficulty recorded, and Topple's count for the
    /// round is spent where the talent shares it. Returns the state, the hit's damage event after <paramref name="mark"/>
    /// (one transform a hit, CO 9.2), and whether the push goes one square more: a Shove for that, won.
    /// </summary>
    internal static (GameState Next, DamageEvent Mark, bool Farther) Make(
        RulesContext rules, GameState s, UnitId user, UnitId target, ShoveTaken shove, DamageEvent mark,
        ImmutableArray<GameEvent>.Builder events)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(shove);
        ArgumentNullException.ThrowIfNull(events);
        s = Allowances.Spend(rules, s, user, shove.Talent.Pool!, events);
        var record = rules.Ability(Armour.ShoveId);
        var skill = (SkillResolve)record.Resolve!;
        var setup = Resolution.SkillSetup(rules, s, user, target, skill, record);
        D20Roll roll;
        (roll, s) = CombatDraw.D20(s, setup.Mode);
        var result = Contests.ResolveCheck(setup, roll);
        events.Add(new SkillContested(
            user, target, skill.Scope, skill.Skill, skill.Defence, roll.Kept, result.Total, result.Target, roll.Mode, result.Success));
        if (!result.Success || !shove.Prone)
        {
            return (s, mark, result.Success);
        }

        if (shove.Talent.SharesToppleCount)
        {
            s = GameState.MarkRound(s, target, RoundKeys.Topple);
        }

        var (applied, next, outcome, _) = CoreConditions.Run(rules, s, Falls(rules, s, user, target) with { DamageEvent = mark });
        events.AddRange(applied);
        return (next, new DamageEvent(outcome.TransformUsed), false);
    }

    // Whether the hit's move has a push part of the Technique itself (Press) or of Push's Empower line that keeps a square, blocked
    // or not. Receive's line pushes too, but a Receive always meets its target 2 squares away or more, past the Shove's range.
    private static bool Pushes(AttackPlan plan, WeaponAttack.StepTen stepTen, ForcedPlan move) =>
        stepTen.ChargeParts.Any(i =>
            stepTen.Parts[i] is { TechniquePush: true, Kind: ForcedKind.Push } && ForcedMovement.Contributes(move, stepTen.Parts, i))
        || (plan.Empowered?.Verb.Id is VerbIds.Push && WeaponAttack.PushContributes(stepTen, move));

    // Whether Prone would land on `target`. Armour that would stop it (Unbowed) is no bar: it spends itself on that, as for
    // Topple's Empower line.
    private static bool FallsProne(RulesContext rules, GameState s, UnitId user, UnitId target) =>
        CoreConditions.Would(rules, s, Falls(rules, s, user, target))
            is not { Kind: ConditionOutcomeKind.Resisted, Reason: not ConditionResistReason.ArmourVerb };

    private static ConditionApplication Falls(RulesContext rules, GameState s, UnitId user, UnitId target) => new(
        CoreConditions.ProneId, target, new EffectSource(user), ConditionEntry.SkillAction,
        RecordedDifficulty: Effects.Effects.Number(rules, s, user, "abilityDifficulty"));
}
