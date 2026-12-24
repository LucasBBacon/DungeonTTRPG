using System;
using Dungeon.Core.Combat;
using Dungeon.Core.Stats;
using static Dungeon.Core.Content.ContentJson;

namespace Dungeon.Core.AbilityModel;

/// <summary>
/// The structural rules every ability definition meets, whether loaded from <c>abilities/abilities.json</c> or built
/// in code (M1-11 final review C5). <see cref="AbilitiesKind"/> runs them on each record it reads, and
/// <c>RulesContext.Create</c> runs them on every definition it holds, so a code-built definition is refused at
/// <c>$.abilities[id]</c> just as a record is at <c>$.abilities[i]</c>:
/// <list type="bullet">
/// <item>the kind is <c>atWill</c>, <c>limited</c> or <c>reaction</c> (the rest are reserved);</item>
/// <item>the cost is an M1 cost (<c>onEvent</c> is reserved; <c>attack</c> is unreserved by M1-14a and <c>onHit</c> by
/// M1-16b-2), <c>move:N</c> has N at least 1, and no other cost carries a move count or an event id;</item>
/// <item>an <c>onHit</c> ability (M1-16b-2 ruling 4, WA-33) has effects, and optionally a save resolve, forced
/// movement (M1-16e-3) and damage parts (M1-20a-1); no reaction block, target, hook or <c>weaponAttack</c>;</item>
/// <item>a reaction ability, and only one, has the <c>reaction</c> cost and a reaction block; a target is required
/// unless the ability is a reaction, and absent for one;</item>
/// <item>a pool use spends at least 1;</item>
/// <item>a single target has range at least 0, count at least 1 and no size; a burst has radius at least 1, range at
/// least 0 and no count; a cone or line has length at least 1 and no range or count; a self target has none of them
/// and is not selective; <c>who</c> other than <c>any</c> is on a single target only (M1-14a plan call 2);</item>
/// <item>a resolve is an attack, a save with <c>onSuccess: "none"</c> (the only save form a
/// <see cref="SaveResolve"/> can express; <c>onSuccess: half</c> is ruled (D-22, M1-11 rulings record 1) and built in
/// the D-22 step, written to the canonical form only when not <c>none</c> (lead's call)), or a skill contest whose scope
/// fits the shape: <c>target</c> on a single target, <c>hide</c> and <c>search</c> on a self target;</item>
/// <item>a hook is never beside a resolve, and <c>rally</c> needs a single target with <c>who: allyOrSelf</c>;
/// <c>onslaught</c> (M1-20b plan call 5) needs a self target, the cost <c>none</c>, <c>combatOnly</c> and a pool, which
/// <see cref="Effects.RulesContext"/> holds to a camp pool;</item>
/// <item>a <c>leaveZone</c> reaction (M1-14b plan call 1; M1-16d-1 Task 5) is a policy carrier: <c>weaponAttack</c>,
/// with no resolve, no damage, no declared ability, bonus 0, no effects, and a policy other than
/// <c>ifItChangesOutcome</c>;</item>
/// <item>the damage and effects lists are not default; a damage part has dice and sides both at least 1 or both 0, and
/// one of the weapon's type (<c>FromWeapon</c>) is on an <c>onHit</c> ability only (M1-20a-1);</item>
/// <item>a heal (M1-20a-1; VG 7.2) is of a defined kind and 1 to 1000 permille, on a self target, beside no damage and no
/// resolve;</item>
/// <item>a <c>techniquePush</c> part (M1-20a-1; VG 3.3 D1) is a push of an <c>onHit</c> ability, and not verb-sourced;</item>
/// <item>a declared ability (<c>ability</c>) is on a weapon attack only, and is Strength or Dexterity (W 6.2); a weapon
/// attack (M1-16b-2 plan call 6, lead's call 1) has no resolve, a single target of count 1 and range 0 (the weapon's
/// range is used), no hook, and the cost <c>attack</c>, <c>action</c> or <c>bonus</c>. Effects and forced movement are
/// allowed. A weapon reaction is a <c>leaveZone</c> record, which names no target and costs a reaction.</item>
/// </list>
/// Pool and effect references, the preview bound (a weapon attack's behind its derived parts: lead's call 4, checked by
/// <see cref="Effects.RulesContext"/> against the loaded weapons and tuning, final review RC-1) and the AB 14.5 static
/// checks are separate.
/// </summary>
internal static class AbilityRules
{
    /// <summary>The first rule <paramref name="ability"/> breaks, as a JSON path under <paramref name="at"/> and a problem; or null.</summary>
    internal static (string Field, string Problem)? Check(AbilityDefinition ability, string at)
    {
        ArgumentNullException.ThrowIfNull(ability);
        string kindAt = Member(at, "kind");
        if (!Enum.IsDefined(ability.Kind))
        {
            return (kindAt, $"unknown kind {(int)ability.Kind}; M1 abilities are atWill, limited or reaction.");
        }

        if (ability.Kind is AbilityKind.Passive or AbilityKind.Toggle or AbilityKind.Sustained)
        {
            return (kindAt, $"\"{LowerFirst(ability.Kind.ToString())}\" is reserved; M1 abilities are atWill, limited or reaction.");
        }

        if (CheckCost(ability.Cost) is { } costProblem)
        {
            return (Member(at, "cost"), costProblem);
        }

        if (CheckOnHit(ability, at) is { } onHitProblem)
        {
            return onHitProblem;
        }

        bool reaction = ability.Kind == AbilityKind.Reaction;
        if (reaction != (ability.Cost.Kind == CostKind.Reaction))
        {
            return (Member(at, "cost"), "a reaction ability, and only one, has the cost \"reaction\".");
        }

        if (reaction)
        {
            if (ability.Reaction is null)
            {
                return (Member(at, "reaction"), "a reaction ability has a reaction block.");
            }

            if (ability.Target is not null)
            {
                return (Member(at, "target"), "a reaction ability has no target.");
            }
        }
        else
        {
            if (ability.Reaction is not null)
            {
                return (Member(at, "reaction"), "only a reaction ability has a reaction block.");
            }

            if (ability.Target is null && ability.Cost.Kind != CostKind.OnHit)
            {
                return (Member(at, "target"), "the field is missing.");
            }
        }

        if (ability.Pool is { } pool && pool.Count < 1)
        {
            return (Member(Member(at, "pool"), "count"), "a pool use spends at least 1.");
        }

        if (ability.Target is { } target && CheckTarget(target, Member(at, "target")) is { } targetProblem)
        {
            return targetProblem;
        }

        if (ability.Resolve is not (null or AttackResolve or SaveResolve or SkillResolve))
        {
            return (Member(at, "resolve"), "a resolve is an attack roll, a save with onSuccess \"none\" or a skill contest.");
        }

        if (ability.Resolve is SkillResolve skill && CheckSkill(skill, ability.Target, Member(at, "resolve")) is { } skillProblem)
        {
            return skillProblem;
        }

        if (CheckHook(ability, Member(at, "hook")) is { } hookProblem)
        {
            return hookProblem;
        }

        if (ability.Damage.IsDefault)
        {
            return (Member(at, "damage"), "the damage list is default; give an empty list instead.");
        }

        if (ability.Effects.IsDefault)
        {
            return (Member(at, "effects"), "the effects list is default; give an empty list instead.");
        }

        if (CheckWeaponAttack(ability, at) is { } weaponProblem)
        {
            return weaponProblem;
        }

        for (int i = 0; i < ability.Damage.Length; i++)
        {
            var part = ability.Damage[i];
            if (!(part.Dice == 0 && part.Sides == 0) && !(part.Dice >= 1 && part.Sides >= 1))
            {
                return (Member(Item(Member(at, "damage"), i), "dice"), "dice and sides are both at least 1, or both 0 for a flat part.");
            }

            if (part.FromWeapon && ability.Cost.Kind != CostKind.OnHit)
            {
                return (Member(Item(Member(at, "damage"), i), "type"), "\"weapon\" is the type of the weapon that hit; only an onHit ability has one.");
            }
        }

        if (CheckHeal(ability, Member(at, "heal")) is { } healProblem)
        {
            return healProblem;
        }

        if (ability.Reaction is { } block && (!Enum.IsDefined(block.Trigger) || (block.Policy is { } p && !Enum.IsDefined(p))))
        {
            return (Member(at, "reaction"), "the reaction's trigger or policy is not a defined value.");
        }

        if (ability.Reaction is { Trigger: ReactionTrigger.LeaveZone } leave && CheckLeaveZone(ability, leave, at) is { } leaveProblem)
        {
            return leaveProblem;
        }

        // M1-17e lead's call 8: Interpose spends no pool; allies' charges (Guarding) are M2.
        if (ability.Reaction is { Trigger: ReactionTrigger.AllyAttackRoll } && ability.Pool is not null)
        {
            return (Member(at, "pool"), "an allyAttackRoll reaction spends no pool: allies' charges (Guarding) arrive in M2.");
        }

        return CheckForced(ability, Member(at, "forcedMovement"));
    }

    // An onHit ability (M1-16b-2 ruling 4, WA-33) acts on the unit an attack hit, so it names nothing and rolls no attack.
    // It may carry a save resolve and forced movement (M1-16e-3, Thunderous); CheckForced keeps the shape rules, and
    // RulesContext refuses a save beside an effect that is not a condition record.
    private static (string Field, string Problem)? CheckOnHit(AbilityDefinition ability, string at)
    {
        if (ability.Cost.Kind != CostKind.OnHit)
        {
            return null;
        }

        if (ability.Reaction is not null)
        {
            return (Member(at, "reaction"), "only a reaction ability has a reaction block.");
        }

        if (ability.Target is not null)
        {
            return (Member(at, "target"), "an onHit ability has no target; it acts on the unit the attack hit.");
        }

        if (ability.Resolve is not (null or SaveResolve))
        {
            return (Member(at, "resolve"), "an onHit ability's resolve is a save only.");
        }

        if (ability.Hook != ActionHook.None)
        {
            return (Member(at, "hook"), "an onHit ability runs no hook.");
        }

        if (ability.WeaponAttack)
        {
            return (Member(at, "weaponAttack"), "an onHit ability is not a weapon attack.");
        }

        return null;
    }

    // A heal (M1-20a-1; VG 7.2, Patch Up) is its user's own and is all the ability does to hit points.
    private static (string Field, string Problem)? CheckHeal(AbilityDefinition ability, string at)
    {
        if (ability.Heal is not { } heal)
        {
            return null;
        }

        if (!Enum.IsDefined(heal.Kind))
        {
            return (Member(at, "kind"), $"unknown heal kind {(int)heal.Kind}; the one kind is healRecovery.");
        }

        if (heal.Permille is < 1 or > 1000)
        {
            return (Member(at, "permille"), "the value is 1 to 1000.");
        }

        if (ability.Target is not { Shape: TargetShape.Self })
        {
            return (at, "a heal is its user's own; it needs a self target.");
        }

        return !ability.Damage.IsEmpty || ability.Resolve is not null
            ? (at, "an ability that heals has no damage and no resolve.")
            : null;
    }

    // A weapon attack (M1-16b-2 plan call 6; lead's call 1): what the weapon supplies is never stored. The derived-part
    // bound (lead's call 4) needs the weapons and the tuning, so RulesContext checks it (final review RC-1).
    private static (string Field, string Problem)? CheckWeaponAttack(AbilityDefinition ability, string at)
    {
        if (ability.DeclaredAbility is { } declared)
        {
            if (!ability.WeaponAttack)
            {
                return (Member(at, "ability"), "ability declares a weapon attack's roll; it needs weaponAttack.");
            }

            if (declared is not (Ability.Strength or Ability.Dexterity))
            {
                return (Member(at, "ability"), "a weapon attack rolls strength or dexterity (W 6.2).");
            }
        }

        if (!ability.WeaponAttack)
        {
            return null;
        }

        if (ability.Resolve is not null)
        {
            return (Member(at, "resolve"), "a weapon attack rolls against the weapon's target; it has no resolve.");
        }

        // A leaveZone record (M1-16d-1 Task 5) is a policy carrier: it names no target, runs no hook and costs a
        // reaction, so the target, hook and cost rules below are an own-turn weapon attack's only.
        if (ability.Kind == AbilityKind.Reaction)
        {
            return ability.Reaction is { Trigger: ReactionTrigger.LeaveZone }
                ? null
                : (Member(at, "weaponAttack"), "a weapon reaction is a leaveZone opportunity attack.");
        }

        string targetAt = Member(at, "target");
        if (ability.Target is not { Shape: TargetShape.Single } target)
        {
            return (Member(targetAt, "shape"), "a weapon attack names a single target.");
        }

        if (target.Count != 1)
        {
            return (Member(targetAt, "count"), "a weapon attack names one target.");
        }

        if (target.Range != 0)
        {
            return (Member(targetAt, "range"), "a weapon attack's range comes from the weapon.");
        }

        if (ability.Hook != ActionHook.None)
        {
            return (Member(at, "hook"), "a weapon attack runs no hook.");
        }

        return ability.Cost.Kind is not (CostKind.Attack or CostKind.Action or CostKind.Bonus)
            ? (Member(at, "cost"), "a weapon attack costs attack, action or bonus.")
            : null;
    }

    // M1-14b plan call 1, M1-16d-1 Task 5 (W 21.1 rule 5; RMR 14b answer Q2): a leaveZone reaction is a policy carrier.
    // It says whether and when its holder takes opportunity attacks; what they hit with is the weapon pick's
    // (WeaponAttack.OpportunityWeapon). So it is a weapon attack with no declared ability and no damage (its resolve is
    // CheckWeaponAttack's to refuse), bonus 0 and no effects, and its policy is never ifItChangesOutcome, which needs a
    // roll to judge (AB 7.3). No target and no forced movement are the rules every reaction meets.
    private static (string Field, string Problem)? CheckLeaveZone(AbilityDefinition ability, ReactionSpec leave, string at)
    {
        if (ability.DeclaredAbility is not null)
        {
            return (Member(at, "ability"), "a leaveZone reaction declares no roll ability; the weapon pick decides the attack.");
        }

        if (!ability.WeaponAttack)
        {
            return (Member(at, "weaponAttack"), "a leaveZone reaction is an opportunity attack; it needs weaponAttack: true.");
        }

        if (!ability.Damage.IsEmpty)
        {
            return (Member(at, "damage"), "a leaveZone reaction carries no damage; the weapon pick supplies it.");
        }

        if (!ability.Effects.IsEmpty)
        {
            return (Member(at, "effects"), "a leaveZone reaction applies no effects.");
        }

        string reactionAt = Member(at, "reaction");
        if (leave.Bonus != 0)
        {
            return (Member(reactionAt, "bonus"), "a leaveZone reaction adds no bonus; its bonus is 0.");
        }

        return leave.Policy == ReactionMode.IfItChangesOutcome
            ? (Member(reactionAt, "policy"), "ifItChangesOutcome needs a roll to judge, and a leaveZone reaction has none; give it always, whilePoolAtLeastHalf or never (AB 7.3).")
            : null;
    }

    // Forced movement (M1-13b plan call 6): each part a push, pull or shift of 1 to 3 squares; non-verb parts before verb
    // parts; no shift beside a push or pull; at most 3 squares in all; none on a reaction; a Technique's push (M1-20a-1) is
    // a push of an onHit ability, not verb-sourced. A default or empty list is none (so an empty list is the loader's to
    // refuse).
    private static (string Field, string Problem)? CheckForced(AbilityDefinition ability, string at)
    {
        var parts = ability.ForcedMovement;
        if (parts.Length == 0)
        {
            return null;
        }

        if (ability.Kind == AbilityKind.Reaction)
        {
            return (at, "a reaction ability has no forced movement.");
        }

        int sum = 0;
        bool shift = false;
        bool pushPull = false;
        bool verb = false;
        for (int j = 0; j < parts.Length; j++)
        {
            var p = parts[j];
            string partAt = Item(at, j);
            if (p.Kind is not (ForcedKind.Push or ForcedKind.Pull or ForcedKind.Shift))
            {
                return (Member(partAt, "kind"), "the kinds are push, pull and shift.");
            }

            if (p.Squares is < 1 or > 3)
            {
                return (Member(partAt, "squares"), "the value is 1 to 3.");
            }

            if (p.VerbSourced)
            {
                verb = true;
            }
            else if (verb)
            {
                return (Member(partAt, "verbSourced"), "parts that are not verb-sourced come before verb-sourced parts.");
            }

            shift |= p.Kind == ForcedKind.Shift;
            pushPull |= p.Kind != ForcedKind.Shift;
            if (shift && pushPull)
            {
                return (Member(partAt, "kind"), "a shift is not mixed with a push or pull.");
            }

            sum += p.Squares;
            if (sum > 3)
            {
                return (Member(partAt, "squares"), "the parts move at most 3 squares in all.");
            }

            if (p.TechniquePush && (p.VerbSourced || p.Kind != ForcedKind.Push || ability.Cost.Kind != CostKind.OnHit))
            {
                return (Member(partAt, "techniquePush"), "a Technique's push is a push of an onHit ability, and not verb-sourced (VG 3.3 D1; 8.3).");
            }
        }

        return null;
    }

    // A skill contest (M1-14a plan call 2): defined values, and a scope that fits the shape.
    private static (string Field, string Problem)? CheckSkill(SkillResolve skill, TargetSpec? target, string at)
    {
        if (!Enum.IsDefined(skill.Skill) || !Enum.IsDefined(skill.Defence))
        {
            return (at, "the skill or the defence is not a defined value.");
        }

        return skill.Scope switch
        {
            SkillScope.Target when target?.Shape != TargetShape.Single =>
                (Member(at, "scope"), "a skill contest on its target needs a single target; hide and search need shape self."),
            SkillScope.Hide or SkillScope.Search when target?.Shape != TargetShape.Self =>
                (Member(at, "scope"), $"scope \"{LowerFirst(skill.Scope.ToString())}\" needs shape self."),
            SkillScope.Target or SkillScope.Hide or SkillScope.Search => null,
            _ => (Member(at, "scope"), $"unknown scope {(int)skill.Scope}; the scopes are target, hide and search."),
        };
    }

    // A hook (M1-14a plan call 2; disengage, M1-14b plan call 2; raise, M1-17f-1; onslaught, M1-20b): never beside a
    // resolve; rally names one ally or the user; raise is the user's own; onslaught is the user's own, on a turn, and paid
    // by its pool alone, so it is a camp spend by construction (M1-20b plan call 5).
    private static (string Field, string Problem)? CheckHook(AbilityDefinition ability, string at)
    {
        switch (ability.Hook)
        {
            case ActionHook.None:
                return null;
            case ActionHook.Dash or ActionHook.Rally or ActionHook.Disengage or ActionHook.Raise or ActionHook.Onslaught
                when ability.Resolve is not null:
                return (at, "a hook runs in place of a resolve; an ability has one or the other.");
            case ActionHook.Rally when ability.Target is not { Shape: TargetShape.Single, Who: TargetWho.AllyOrSelf }:
                return (at, "the rally hook needs a single target with who \"allyOrSelf\".");
            case ActionHook.Raise when ability.Target is not { Shape: TargetShape.Self }:
                return (at, "the raise hook needs a self target.");
            case ActionHook.Onslaught when ability.Target is not { Shape: TargetShape.Self }:
                return (at, "the onslaught hook needs a self target.");
            case ActionHook.Onslaught when ability.Cost.Kind != CostKind.None:
                return (at, "the onslaught hook costs no turn part; its price is its pool (VG 7.3).");
            case ActionHook.Onslaught when !ability.CombatOnly:
                return (at, "the onslaught hook needs combatOnly; there is no turn to add an action to outside combat.");
            case ActionHook.Onslaught when ability.Pool is null:
                return (at, "the onslaught hook needs a pool; an extra action is a camp spend (VG 7.3).");
            case ActionHook.Dash or ActionHook.Rally or ActionHook.Disengage or ActionHook.Raise or ActionHook.Onslaught:
                return null;
            default:
                return (at, $"unknown hook {(int)ability.Hook}; the hooks are none, dash, rally, disengage, raise and onslaught.");
        }
    }

    private static string? CheckCost(AbilityCost cost)
    {
        switch (cost.Kind)
        {
            case CostKind.OnEvent: return "the \"onEvent:<id>\" cost is reserved to M2-04.";
            case CostKind.Move:
                return cost.Move >= 1 && cost.Event is null ? null : "a movement cost is move:N with N a whole number of at least 1.";
            case CostKind.Action or CostKind.Attack or CostKind.Bonus or CostKind.Reaction or CostKind.Free or CostKind.None or CostKind.OnHit:
                return cost.Move == 0 && cost.Event is null ? null : "only move:N carries a count, and only onEvent an event id.";
            default:
                return $"unknown cost {(int)cost.Kind}; the costs are action, attack, bonus, reaction, free, none, onHit and move:N.";
        }
    }

    private static (string Field, string Problem)? CheckTarget(TargetSpec t, string at)
    {
        // who (M1-14a plan call 2) filters the units a single use names; no other shape names any.
        if (!Enum.IsDefined(t.Who))
        {
            return (Member(at, "who"), $"unknown who {(int)t.Who}; the filters are any, foe and allyOrSelf.");
        }

        if (t.Who != TargetWho.Any && t.Shape != TargetShape.Single)
        {
            return (Member(at, "who"), "who applies to a single target only.");
        }

        switch (t.Shape)
        {
            case TargetShape.Single:
                if (t.Size != 0)
                {
                    return (Member(at, "radius"), "radius and length do not apply to a single target.");
                }

                if (t.Range < 0)
                {
                    return (Member(at, "range"), "the value is at least 0.");
                }

                return t.Count < 1 ? (Member(at, "count"), "the value is at least 1.") : null;
            case TargetShape.Burst:
                if (t.Count != 0)
                {
                    return (Member(at, "count"), "count does not apply to this shape.");
                }

                if (t.Size < 1)
                {
                    return (Member(at, "radius"), "the value is at least 1.");
                }

                return t.Range < 0 ? (Member(at, "range"), "the value is at least 0.") : null;
            case TargetShape.Cone or TargetShape.Line:
                if (t.Range != 0)
                {
                    return (Member(at, "range"), "range does not apply to this shape.");
                }

                if (t.Count != 0)
                {
                    return (Member(at, "count"), "count does not apply to this shape.");
                }

                return t.Size < 1 ? (Member(at, "length"), "the value is at least 1.") : null;
            case TargetShape.Self:
                if (t.Range != 0)
                {
                    return (Member(at, "range"), "range does not apply to this shape.");
                }

                if (t.Count != 0)
                {
                    return (Member(at, "count"), "count does not apply to this shape.");
                }

                if (t.Size != 0)
                {
                    return (Member(at, "radius"), "radius and length do not apply to this shape.");
                }

                return t.Selective ? (Member(at, "selective"), "selective does not apply to this shape.") : null;
            default:
                return (Member(at, "shape"), $"unknown shape {(int)t.Shape}; the shapes are single, burst, cone, line and self.");
        }
    }

    private static string LowerFirst(string s) => s.Length == 0 ? s : char.ToLowerInvariant(s[0]) + s.Substring(1);
}
