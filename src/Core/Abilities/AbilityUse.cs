using System;
using System.Collections.Immutable;
using System.Linq;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;

namespace Dungeon.Core.AbilityModel;

/// <summary>
/// Ability use outside resolution (M1-11 plan calls 2 to 5): the units an ability affects, and the two validation
/// stages of AB 14.3. Every check reads the <em>view</em> the command acts on (plan call 4): in combat the stored state;
/// out of combat, for an opener (a use that affects a unit of another faction, plan call 5), the combat-start view (the
/// combat-start condition step, then every budget fresh and every <see cref="RefillTag.Fight"/> pool refilled; owner
/// ruling 2; M1-12a plan call 14), because the opener is paid after combat start; for any other use, the tick view
/// (every budget fresh, every <see cref="RefillTag.Turn"/> pool refilled; AB 6.8), because it runs on a new tick as a
/// step does.
/// </summary>
public static partial class AbilityUse
{
    /// <summary>
    /// The squares and units <paramref name="ability"/> used by <paramref name="user"/> on <paramref name="target"/>
    /// covers and affects, on <paramref name="s"/> as given (no view is taken). For a single-target ability: no squares,
    /// and the listed units. For a self ability (M1-14a plan call 2): no squares, and exactly the user. For an area: <see cref="Areas.Covered"/> (a burst centred on the point, a cone or line from
    /// the user's square along the aim), and the units standing on those squares, less the user (AB 8.2: "A caster is
    /// never affected by its own casts' areas"), and less the user's own faction when the ability is
    /// <see cref="TargetSpec.Selective"/> or <see cref="AbilityKind.AtWill"/> ("At-wills never hit allies"). Units are in
    /// id order. The preview and resolution read the same function. Throws <see cref="ArgumentException"/> for an unknown
    /// user, an ability with no targeting, or a target of the wrong shape.
    /// </summary>
    public static (ImmutableArray<GridPos> Squares, ImmutableArray<UnitId> Units) Affected(
        RulesContext rules, GameState s, UnitId user, AbilityDefinition ability, AbilityTarget target)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(ability);
        var holder = s.FindUnit(user) ?? throw new ArgumentException($"Unknown unit {user.Value}.", nameof(user));
        var spec = ability.Target ?? throw new ArgumentException($"Ability \"{ability.Id}\" has no targeting.", nameof(ability));

        if (spec.Shape == TargetShape.Single)
        {
            var listed = target as UnitsTarget ?? throw WrongShape(ability, target);
            ImmutableArray<UnitId> ids = listed.Units.IsDefault ? [] : listed.Units;
            var sorted = ImmutableArray.CreateBuilder<UnitId>(ids.Length);
            foreach (var unit in s.Units)
            {
                if (ids.Contains(unit.Id))
                {
                    sorted.Add(unit.Id);
                }
            }

            return (ImmutableArray<GridPos>.Empty, sorted.ToImmutable());
        }

        if (spec.Shape == TargetShape.Self)
        {
            return target is SelfTarget ? (ImmutableArray<GridPos>.Empty, [user]) : throw WrongShape(ability, target);
        }

        var squares = spec.Shape switch
        {
            TargetShape.Burst => Areas.Covered(
                s.Map, new Burst(spec.Size), (target as PointTarget ?? throw WrongShape(ability, target)).Point, null),
            TargetShape.Cone => Areas.Covered(s.Map, new Cone(spec.Size), holder.Pos, Aim(ability, target)),
            TargetShape.Line => Areas.Covered(s.Map, new Line(spec.Size), holder.Pos, Aim(ability, target)),
            _ => throw new ArgumentException($"Ability \"{ability.Id}\" has an unknown shape.", nameof(ability)),
        };

        bool spareAllies = spec.Selective || ability.Kind == AbilityKind.AtWill;
        var units = ImmutableArray.CreateBuilder<UnitId>();
        foreach (var unit in s.Units)
        {
            if (unit.Id != user && !(spareAllies && unit.Faction == holder.Faction) && squares.Contains(unit.Pos))
            {
                units.Add(unit.Id);
            }
        }

        return (squares, units.ToImmutable());
    }

    /// <summary>
    /// The action-bar stage (AB 15.4; plan call 4): the reasons that do not depend on a target, in AB 14.3's order. The
    /// first failure: <see cref="CommandError.UnknownUnit"/>; <see cref="CommandError.UnknownAbility"/> (the unit does not
    /// hold it, or the rules lack it); <see cref="CommandError.InvalidOption"/> (M1-16b-2 Task 18: a weapon attack that
    /// declares its roll ability, or a <c>natural.*</c> attack, with no monster profile for the user,
    /// <see cref="RulesContext.MonsterProfile"/>); <see cref="CommandError.ReactionOnly"/> (a reaction is never used by command);
    /// <see cref="CommandError.OnHitOnly"/> (an onHit ability is offered by the hit, never used by command);
    /// <see cref="CommandError.NotYourTurn"/> (in combat, unless the user holds a live turn); the cost
    /// (<see cref="CommandError.NoActionLeft"/>, <see cref="CommandError.NoBonusActionLeft"/>,
    /// <see cref="CommandError.NoFreeInteraction"/>, <see cref="CommandError.NoMovementLeft"/>); then the pool spend
    /// (<see cref="Pools.CheckSpend"/>: <see cref="CommandError.NoUsesLeft"/>, then
    /// <see cref="CommandError.CampSpendUsed"/>); last, for an ability that heals,
    /// <see cref="CommandError.FullHealth"/> (M1-20b plan call 9: the user's HP is at its maximum, on the HP stored before
    /// a tick's own damage; not when a talent on the heal would act, M1-21b, <see cref="HealRider.Acts"/>).
    /// Otherwise <see cref="CommandError.None"/>. Out of combat, whether a use
    /// opens a fight depends on its target, so the bar reads both views: the ability is usable when it is usable on the
    /// tick view or on the combat-start view (<see cref="Turns.CombatStartView"/>), and otherwise the tick view's code is
    /// returned.
    /// </summary>
    public static CommandError CheckUsable(RulesContext rules, GameState s, UnitId user, string abilityId)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        if (s.CombatActive)
        {
            return Usable(rules, s, user, abilityId);
        }

        var error = Usable(rules, TickView(rules, s), user, abilityId);
        return error != CommandError.None && Usable(rules, Turns.CombatStartView(rules, s, surprised: default), user, abilityId) == CommandError.None
            ? CommandError.None
            : error;
    }

    /// <summary>
    /// Both stages (plan call 4): <see cref="CheckUsable"/>, then the target-dependent checks in AB 14.3's order. The
    /// target shape (<see cref="CommandError.InvalidTarget"/>): <see cref="UnitsTarget"/> only for
    /// <see cref="TargetShape.Single"/>, with 1 to the ability's count of distinct living units that pass its
    /// <see cref="TargetSpec.Who"/> (M1-14a plan call 2: <see cref="TargetWho.Foe"/> refuses the user's faction,
    /// <see cref="TargetWho.AllyOrSelf"/> any other), none of them the user unless the filter is
    /// <see cref="TargetWho.AllyOrSelf"/>; <see cref="SelfTarget"/> only for <see cref="TargetShape.Self"/>;
    /// <see cref="PointTarget"/> only for <see cref="TargetShape.Burst"/>, in bounds and not a wall;
    /// <see cref="AimTarget"/> only for <see cref="TargetShape.Cone"/> and <see cref="TargetShape.Line"/>, one of the
    /// eight directions. Then the range (<see cref="CommandError.OutOfRange"/>: Chebyshev from the user to each unit or
    /// to the point) and the sight (<see cref="CommandError.NoLineOfSight"/>: <see cref="Sight.CanSee"/> from the user's
    /// square). Then Hidden (<see cref="CommandError.TargetHidden"/>; M1-13a plan call 9, owner ruling 4): a
    /// <see cref="TargetShape.Single"/> use naming a unit of another faction from the user that holds <c>cond.hidden</c>.
    /// Then, out of combat: a use that is not an opener (it affects no unit of another faction) and draws (it
    /// has a <c>resolve</c>, or dice in its damage) or is <see cref="AbilityDefinition.CombatOnly"/> (M1-14a plan calls 2
    /// and 4) is <see cref="CommandError.NotInCombat"/> (plan call 5; D-23 ruled
    /// 2026-11-28: the refusal stays in M1; the D-23 wave uses <c>h:roll</c> (M1-11 rulings record 2)); an opener draws on
    /// the combat stream once combat has started. Out of combat it reads the combat-start view for an opener and the
    /// tick view otherwise (<see cref="View"/>). Then the Lunging lock (M1-16e-4 lead's call 22; owner answers 31 and 33):
    /// <see cref="CommandError.LungingTargetOnly"/> for a weapon attack naming a unit other than the grant's target once a
    /// granted square is used (<see cref="Lunging.LocksAttack"/>). Then the action refusals (M1-14a plan call 4), in order:
    /// <see cref="CommandError.TargetTooLarge"/> (a skill contest under <see cref="SkillResolve.SizeRule"/> naming a unit
    /// whose <see cref="Unit.Size"/> is more than the user's + 1) and <see cref="CommandError.Untrained"/> (a
    /// <see cref="SkillResolve.TrainedOnly"/> contest by a user not trained in its skill), then, for the grapple action
    /// (a skill contest whose effects include <c>cond.grappled</c>; owner ruling 5),
    /// <see cref="CommandError.AlreadyGrappling"/> (the user is the source of a <c>cond.grappled</c> instance) and
    /// <see cref="CommandError.AlreadyGrappled"/> (a named unit holds one), then
    /// <see cref="CommandError.AlreadyProne"/> (a <see cref="TargetShape.Self"/> use whose effects include
    /// <c>cond.prone</c>, by a user that holds it). Between the grapple refusals and <see cref="CommandError.AlreadyProne"/>,
    /// for a skill contest of scope <see cref="SkillScope.Hide"/> (owner ruling 7):
    /// <see cref="CommandError.SeenByEnemy"/> (a living unit of another faction can see the user,
    /// <see cref="Sight.CanSee"/>, at any distance), then <see cref="CommandError.AlreadyHidden"/> (the user holds
    /// <c>cond.hidden</c>). A Search is never refused for having nothing to find. Last, for the Rally hook (owner ruling 2,
    /// D-16): <see cref="CommandError.AlreadyRallied"/> (a named unit is in the user's <see cref="Unit.Rallied"/>), then
    /// <see cref="CommandError.NothingToCure"/> (a named unit holds no instance whose record lists the <c>rally</c> cure).
    /// The command refuses with this code. A weapon attack (M1-16b-2; <paramref name="mode"/> null is melee) is checked
    /// by <see cref="WeaponAttack.Ready"/> before the shape (<see cref="CommandError.NoWeapon"/>, then
    /// <see cref="CommandError.LoadingSpent"/>), and its range is its source's (<see cref="WeaponAttack.Source"/>:
    /// <see cref="CommandError.TooClose"/>, then <see cref="CommandError.OutOfRange"/>); the rest is unchanged. The verb
    /// opt-out (<paramref name="declineVerb"/>; M1-16c-2 lead's call 6) is <see cref="CommandError.InvalidOption"/> on an
    /// ability that is not a weapon attack (with the mode's refusal), and, once <see cref="WeaponAttack.Ready"/> passes,
    /// on a weapon attack that is not <see cref="WeaponAttack.Declinable"/>. The condition a talent on the heal is to end
    /// (<paramref name="cure"/>; M1-21b, VG 7.6) is <see cref="CommandError.InvalidOption"/>, straight after the mode's
    /// refusal and so before the shape, unless the ability heals, a talent of the user ends that condition on it, and the user
    /// holds it before the heal (<see cref="HealRider.Allows"/>). If the heal itself ends it first, the talent ends nothing
    /// else.
    /// </summary>
    public static CommandError CheckTarget(
        RulesContext rules, GameState s, UnitId user, string abilityId, AbilityTarget target, AttackMode? mode = null,
        bool declineVerb = false, string? cure = null)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        return Targetable(rules, View(rules, s, user, abilityId, target), user, abilityId, target, mode, declineVerb, cure);
    }

    /// <summary>
    /// The state a use is validated and resolved on (plan call 4; M1-12a plan calls 13 and 14): <paramref name="s"/> in
    /// combat; out of combat, the combat-start view (<see cref="Turns.CombatStartView"/>: the combat-start condition
    /// step, then step 4) when the use <see cref="Opens"/> a fight, and the tick view otherwise
    /// (<see cref="TickView"/>).
    /// </summary>
    internal static GameState View(RulesContext rules, GameState s, UnitId user, string abilityId, AbilityTarget target)
    {
        if (s.CombatActive)
        {
            return s;
        }

        // No unit is surprised until M1-35; the opener's BeginCombat (Engine.ApplyOpener) is given the same set.
        return Opens(rules, s, user, abilityId, target) ? Turns.CombatStartView(rules, s, surprised: default) : TickView(rules, s);
    }

    /// <summary>
    /// The state a use that opens no fight is validated on out of combat (M1-12a plan call 13). Inside a tick's step
    /// phase (<see cref="ClockStep.Act"/>), where the engine validates and resolves the command after every unit's
    /// turn-start step, it is <paramref name="s"/> itself. Between ticks (the action bar, the preview, the engine's first
    /// check on the stored state) it is the tick's resets (<see cref="Engine.TickResets"/>: fresh budgets, turn pools
    /// refilled); the turn-start condition steps (ticks, window ends) are not run there, since they dispatch triggers.
    /// </summary>
    internal static GameState TickView(RulesContext rules, GameState s) =>
        s.Step == ClockStep.Act ? s : Engine.TickResets(rules, s);

    /// <summary>
    /// Whether the use is an opener (plan call 5): out of combat, by a unit that holds the ability, on a target that fits
    /// its shape, affecting at least one unit of another faction (<see cref="Affected"/>), or, for an ability with forced
    /// movement, planned to strike one in a collision (<see cref="ForcedPlan.Struck"/> of each affected unit's plan that
    /// <see cref="ForcedPlan.Collides"/>, on <paramref name="s"/>, as
    /// <see cref="Resolution.ForcedPlanOf(RulesContext, GameState, UnitId, AbilityDefinition, UnitId)"/> gives it; final
    /// review F1). A planned strike counts before any roll, as the targets do. Budgets and pools play no part, so the
    /// answer is the same on <paramref name="s"/> and on either view of it. Noticing is M1-35's.
    /// </summary>
    internal static bool Opens(RulesContext rules, GameState s, UnitId user, string abilityId, AbilityTarget target)
    {
        if (s.CombatActive || s.FindUnit(user) is not { } holder || abilityId is null
            || !holder.Abilities.Contains(abilityId, StringComparer.Ordinal)
            || rules.FindAbility(abilityId) is not { Target: { } spec } ability
            || !ShapeFits(s, holder, spec, target))
        {
            return false;
        }

        var affected = Affected(rules, s, user, ability, target).Units;
        foreach (var id in affected)
        {
            if (s.FindUnit(id)!.Faction != holder.Faction)
            {
                return true;
            }
        }

        // A collision affects the unit it strikes (final review F1): each affected unit's planned forced move, on s as it
        // stands, is read for its struck unit when the plan collides (a verb-only stop at a unit touches no one). A planned strike counts before any roll, as the targets do.
        foreach (var id in ability.ForcedMovement.IsEmpty ? [] : affected)
        {
            if (Resolution.ForcedPlanOf(rules, s, user, ability, id) is { Collides: true, Struck: { } struck }
                && s.FindUnit(struck) is { } hit && hit.Faction != holder.Faction)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary><see cref="CheckUsable"/> on a view already taken.</summary>
    internal static CommandError Usable(RulesContext rules, GameState s, UnitId user, string abilityId)
    {
        var unit = s.FindUnit(user);
        if (unit is null)
        {
            return CommandError.UnknownUnit;
        }

        // M1-17f-1 lead's call 4: an ability the unit holds, or one its gear grants (ItemPools.GearGrants). A held ability
        // wins: only an ability the unit does not hold has a grantor, which pays it from its pool.
        if (abilityId is null)
        {
            return CommandError.UnknownAbility;
        }

        bool held = unit.Abilities.Contains(abilityId, StringComparer.Ordinal);
        int? grantor = held ? null : ItemPools.GearGrantor(rules, s, user, abilityId);
        var ability = held || grantor is not null ? rules.FindAbility(abilityId) : null;
        if (ability is null)
        {
            return CommandError.UnknownAbility;
        }

        // M1-16b-2 ruling 1, lead's calls 1 and 13: a weapon attack that declares its roll ability, and a natural.* attack,
        // is made only through the user's monster profile, keyed on the unit, never on its faction. Without one (a hero
        // holding such a record, or a monster with no profile for it) it is refused.
        if (((ability.WeaponAttack && ability.DeclaredAbility is not null)
                || ability.Id.StartsWith(MonsterWeapons.NaturalPrefix, StringComparison.Ordinal))
            && rules.MonsterProfile(user, ability.Id) is null)
        {
            return CommandError.InvalidOption;
        }

        if (ability.Cost.Kind == CostKind.Reaction || ability.Kind == AbilityKind.Reaction)
        {
            return CommandError.ReactionOnly;
        }

        if (ability.Cost.Kind == CostKind.OnHit)
        {
            return CommandError.OnHitOnly;
        }

        if (s.Combat is { } combat && !combat.HoldsTurn(user))
        {
            return CommandError.NotYourTurn;
        }

        var payable = Payable(rules, s, user, ability, grantor);
        if (payable != CommandError.None)
        {
            return payable;
        }

        // M1-20b plan call 9 (VG 7.2): as a potion, a heal is refused when there is nothing to gain, so no one pays for it.
        // M1-21b: a talent on the heal that would act is something to gain (VG 7.6).
        return ability.Heal is not null && unit.Hp >= HitPoints.Max(rules, s, user)
            && !HealRider.Of(rules, unit, abilityId).Acts(s, user)
            ? CommandError.FullHealth
            : CommandError.None;
    }

    /// <summary>
    /// The cost and pool stages alone (AB 14.3): whether <paramref name="user"/>, which must exist, can pay
    /// <paramref name="ability"/> on <paramref name="s"/> as it stands. The opener rechecks it after the
    /// <c>combatStarted</c> triggers, while no unit holds the turn (plan call 8). First the user's conditions' turn-part
    /// denials (CO 7.1; M1-12b plan call 22): an action-costing use is refused (<see cref="CommandError.ActionDenied"/>)
    /// while a held instance denies the action, or denies <c>oneOf</c> and the bonus action is already spent; a bonus-action
    /// use likewise (<see cref="CommandError.BonusActionDenied"/>). Movement is not denied here. An
    /// <see cref="ActionHook.Onslaught"/> use costs no turn part but is denied as an action is (VG 7.3; M1-20b plan call 7).
    /// The off-hand attack (<see cref="WeaponAttack.OffHandAbility"/>; M1-16c-2 Task 13) has its own cost stage first:
    /// <see cref="CommandError.NoWeapon"/>, the denial (as the action under Nick, <see cref="WeaponAttack.NickApplies"/>),
    /// <see cref="CommandError.OffHandNotReady"/>, <see cref="CommandError.OffHandUsed"/>, then
    /// <see cref="CommandError.NoBonusActionLeft"/> unless Nick.
    /// With a <paramref name="grantor"/> (M1-16e-3 lead's calls 6 and 7: an <c>onHit</c> charge the attack's source instance
    /// grants; M1-17f-1 lead's call 4: the shield or armour instance whose gear grant it is, <see cref="ItemPools.GearGrantor"/>),
    /// the pool stage is the item's instead: <see cref="ItemPools.CheckSpend"/> on that instance and the property
    /// that grants the ability (<see cref="ItemPools.GrantingProperty"/>), <see cref="CommandError.NoUsesLeft"/> when the
    /// instance is gone or grants nothing; a unit pool the ability also names is checked after it.
    /// </summary>
    internal static CommandError Payable(RulesContext rules, GameState s, UnitId user, AbilityDefinition ability, int? grantor = null)
    {
        var budget = s.FindUnit(user)!.Budget;
        if (WeaponAttack.HandOf(ability) == Hand.Off)
        {
            var offHand = OffHandPayable(rules, s, user, budget);
            if (offHand != CommandError.None)
            {
                return offHand;
            }

            return ability.Pool is { } offHandPool ? Pools.CheckSpend(rules, s, user, offHandPool.PoolId, offHandPool.Count) : CommandError.None;
        }

        // Onslaught gives an action, so whatever denies the action refuses it (VG 7.3), though it charges none.
        var cost = ability.Cost;
        var deniedAs = ability.Hook == ActionHook.Onslaught ? CostKind.Action : cost.Kind;
        if (Denied(rules, s, user, deniedAs, budget) is { } denied)
        {
            return denied;
        }

        // Ruling 5, WA-38 (M1-16b-2): an attack-cost use continues an open Attack action at no further cost, or opens one
        // with an action, as an action-cost use spends one; the actions a turn are Turns.ActionsPerTurn. The denial above
        // runs first, so oneOf refuses a continuing attack after a bonus action (B9).
        var error = cost.Kind switch
        {
            CostKind.Attack => budget.IsAttackOpen ? CommandError.None
                : budget.ActionsUsed >= Turns.ActionsPerTurn(rules, s, user) ? CommandError.NoActionLeft : CommandError.None,
            CostKind.Action => budget.ActionsUsed >= Turns.ActionsPerTurn(rules, s, user) ? CommandError.NoActionLeft : CommandError.None,
            CostKind.Bonus => budget.BonusUsed ? CommandError.NoBonusActionLeft : CommandError.None,
            CostKind.Free => budget.FreeUsed ? CommandError.NoFreeInteraction : CommandError.None,
            CostKind.Move => Turns.MovementLeft(rules, s, user) < cost.Move ? CommandError.NoMovementLeft : CommandError.None,
            CostKind.None => CommandError.None,
            CostKind.OnHit => CommandError.None,
            _ => throw new InvalidOperationException(
                $"Ability \"{ability.Id}\" has cost {cost.Kind}, which M1 cannot pay (M2-04)."),
        };
        if (error != CommandError.None)
        {
            return error;
        }

        if (grantor is { } instance)
        {
            var item = Inventory.Find(s, instance);
            var property = item is null ? null : ItemPools.GrantingProperty(rules, item, ability.Id);
            var spend = item is null || property is null ? CommandError.NoUsesLeft : ItemPools.CheckSpend(rules, s, item, property);
            if (spend != CommandError.None)
            {
                return spend;
            }
        }

        return ability.Pool is { } pool ? Pools.CheckSpend(rules, s, user, pool.PoolId, pool.Count) : CommandError.None;
    }

    // M1-16c-2 Task 13 (W 11.3 :1263-1276; owner answers 2, 5 and 7; lead's call 10): the off-hand attack's cost stage,
    // in this order. NoWeapon first: no weapon in the off hand of the active set, or a monster, which has no off-hand
    // attack at all (WeaponAttack.Ready repeats both). Then the turn-part denial, as the action for a Nick attack
    // (WeaponAttack.NickApplies; it is part of the Attack action) and as the bonus action otherwise. Then the trigger:
    // no light Attack-action attack this turn (TurnBudget.LightAttackAction 0; never set by the opener, and kept across a
    // set or hand swap). Then once per turn (TurnKeys.OffHand). Then, for the bonus form only, the bonus action itself.
    // Payable checks a pool after it, as for any ability (act.offhand holds none).
    private static CommandError OffHandPayable(RulesContext rules, GameState s, UnitId user, TurnBudget budget)
    {
        if (Weapons.Held(rules, s, user, Hand.Off) is null || WeaponAttack.IsMonster(rules, user))
        {
            return CommandError.NoWeapon;
        }

        bool nick = WeaponAttack.NickApplies(rules, s, user);
        if (Denied(rules, s, user, nick ? CostKind.Attack : CostKind.Bonus, budget) is { } denied)
        {
            return denied;
        }

        if (budget.LightAttackAction == 0)
        {
            return CommandError.OffHandNotReady;
        }

        if (WeaponAttack.Spent(s, user, TurnKeys.OffHand))
        {
            return CommandError.OffHandUsed;
        }

        return !nick && budget.BonusUsed ? CommandError.NoBonusActionLeft : CommandError.None;
    }

    // Plan call 22: the turn part an action or bonus-action use spends, refused while a held condition denies it. Stand's
    // action route asks it for the action (M1-13b plan call 4). An attack-cost use is denied as the action, whether it
    // opens an Attack action or continues an open one (M1-16b-2 ruling 5, WA-55).
    internal static CommandError? Denied(RulesContext rules, GameState s, UnitId user, CostKind kind, TurnBudget budget)
    {
        if (kind is not (CostKind.Action or CostKind.Attack or CostKind.Bonus))
        {
            return null;
        }

        bool action = kind != CostKind.Bonus;
        foreach (var e in s.Effects)
        {
            if (e.Holder != user || e.Condition is null)
            {
                continue;
            }

            var denies = Conditions.Conditions.Read(rules, e).Definition.Denies;
            bool otherSpent = action ? budget.BonusUsed : budget.ActionsUsed > 0;
            if ((action ? denies.Action : denies.Bonus) || (denies.OneOf && otherSpent))
            {
                return action ? CommandError.ActionDenied : CommandError.BonusActionDenied;
            }
        }

        return null;
    }

    /// <summary><see cref="CheckTarget"/> on a view already taken.</summary>
    internal static CommandError Targetable(
        RulesContext rules, GameState s, UnitId user, string abilityId, AbilityTarget target, AttackMode? mode = null,
        bool declineVerb = false, string? cure = null)
    {
        var usable = Usable(rules, s, user, abilityId);
        if (usable != CommandError.None)
        {
            return usable;
        }

        if (mode is { } m && !Enum.IsDefined(m))
        {
            throw new ArgumentOutOfRangeException(nameof(mode));
        }

        var holder = s.FindUnit(user)!;
        var ability = rules.Ability(abilityId);
        if ((mode is not null || declineVerb) && !ability.WeaponAttack)
        {
            return CommandError.InvalidOption;
        }

        // M1-21b (VG 7.6): the condition a talent on the heal is to end, held before the heal.
        if (cure is not null && (ability.Heal is null || !HealRider.Of(rules, holder, abilityId).Allows(s, user, cure)))
        {
            return CommandError.InvalidOption;
        }

        // M1-16b-2 plan calls 3 and 4: a weapon attack's mode is melee unless given; NoWeapon and LoadingSpent are
        // target-free and cost-like (AB 14.3 step 2), so they come before the shape.
        var attackMode = mode ?? AttackMode.Melee;
        if (ability.WeaponAttack)
        {
            var ready = WeaponAttack.Ready(rules, s, user, ability, attackMode);
            if (ready != CommandError.None)
            {
                return ready;
            }

            // M1-16c-2 lead's call 6: the opt-out needs an optional verb, decided after NoWeapon and LoadingSpent.
            if (declineVerb && !WeaponAttack.Declinable(rules, s, user, ability, attackMode))
            {
                return CommandError.InvalidOption;
            }
        }

        var spec = ability.Target;
        if (spec is null || !ShapeFits(s, holder, spec, target))
        {
            return CommandError.InvalidTarget;
        }

        // Range, then sight, to each named unit or to the point; cones and lines start at the user and have neither. A
        // weapon attack's range is its source's (WA-13, lead's call 10): per named unit, TooClose then OutOfRange.
        var aimed = Aimed(s, target);
        foreach (var at in aimed)
        {
            if (ability.WeaponAttack)
            {
                var (error, _) = WeaponAttack.Source(rules, s, user, ability, attackMode, GridPos.Distance(holder.Pos, at));
                if (error != CommandError.None)
                {
                    return error;
                }
            }
            else if (GridPos.Distance(holder.Pos, at) > spec.Range)
            {
                return CommandError.OutOfRange;
            }
        }

        foreach (var at in aimed)
        {
            if (!Sight.CanSee(s.Map, holder.Pos, at))
            {
                return CommandError.NoLineOfSight;
            }
        }

        // M1-13a plan call 9 (owner ruling 4): Hidden is whole-unit, so a single-target use refuses a named unit of
        // another faction that holds it. Areas still reach it, and allies may target it.
        if (spec.Shape == TargetShape.Single && target is UnitsTarget named)
        {
            foreach (var id in named.Units)
            {
                if (s.FindUnit(id)!.Faction != holder.Faction && Conditions.Conditions.HoldsHidden(s, id))
                {
                    return CommandError.TargetHidden;
                }
            }
        }

        // Plan call 5: out of combat only an opener may draw, on the combat stream once its fight has started. D-23 ruled
        // 2026-11-28: the refusal stays in M1; the D-23 wave uses h:roll (M1-11 rulings record 2). The refusal is
        // decided before any noticing roll (record 2.3).
        // M1-14a plan calls 2 and 4: a combatOnly use is held to the same gate, straight after the target checks.
        if (!s.CombatActive && (Draws(ability) || ability.CombatOnly) && !Opens(rules, s, user, abilityId, target))
        {
            return CommandError.NotInCombat;
        }

        // M1-16e-4 lead's call 22 (owner answers 31 and 33): once a Lunging granted square is used, a declared weapon
        // attack (the primary, the off-hand, Nick's) must name only the grant's target. The first fight-concept refusal.
        if (ability.WeaponAttack && target is UnitsTarget locked && locked.Units.Any(u => Lunging.LocksAttack(s, user, u)))
        {
            return CommandError.LungingTargetOnly;
        }

        // M1-17f-1 lead's call 7: Raise needs a trained shield (AR 14.5), keyed on the hook. A shield in the spare set or
        // none was refused UnknownAbility by Usable, since the grant is derived.
        if (ability.Hook == ActionHook.Raise && !Armour.IsShieldTrained(rules, s, user))
        {
            return CommandError.Untrained;
        }

        // M1-14a plan call 4: the action refusals, fight concepts all, so after NotInCombat. The size rule (AB 7.2) reads
        // each named unit; the trained-only gate (SM 7.2) the user's training in the contest's skill.
        if (ability.Resolve is SkillResolve skill)
        {
            if (skill.SizeRule && target is UnitsTarget sized)
            {
                foreach (var id in sized.Units)
                {
                    if (TooLarge(holder.Size, s.FindUnit(id)!.Size))
                    {
                        return CommandError.TargetTooLarge;
                    }
                }
            }

            if (skill.TrainedOnly && !holder.Stats.IsTrained(skill.Skill))
            {
                return CommandError.Untrained;
            }
        }

        // M1-14a plan call 4 (owner ruling 5): the grapple action (a skill contest applying cond.grappled) by a user that
        // already grapples, then on a unit already held. Any other grab is not refused: the pipeline resists it (call 6).
        if (ability.Resolve is SkillResolve && Applies(ability, Conditions.Conditions.GrappledId))
        {
            if (Conditions.Conditions.Grapples(s, user))
            {
                return CommandError.AlreadyGrappling;
            }

            if (target is UnitsTarget grabbed)
            {
                foreach (var id in grabbed.Units)
                {
                    if (Conditions.Conditions.HoldsGrappled(s, id))
                    {
                        return CommandError.AlreadyGrappled;
                    }
                }
            }
        }

        // M1-14a plan call 4 (owner ruling 7): a Hide while a living enemy can see the user, then by a user already Hidden.
        if (ability.Resolve is SkillResolve { Scope: SkillScope.Hide })
        {
            if (SeenByEnemy(s, holder))
            {
                return CommandError.SeenByEnemy;
            }

            if (Conditions.Conditions.HoldsHidden(s, user))
            {
                return CommandError.AlreadyHidden;
            }
        }

        // M1-14a plan call 4: dropping prone (a self use applying cond.prone) by a user that already holds it.
        if (spec.Shape == TargetShape.Self && Conditions.Conditions.HoldsProne(s, user) && Applies(ability, Conditions.Conditions.ProneId))
        {
            return CommandError.AlreadyProne;
        }

        // M1-14a plan call 4 (owner ruling 2, D-16): a Rally of a unit the user has already Rallied this fight, then of a
        // unit holding nothing the rally cure ends.
        if (ability.Hook == ActionHook.Rally && target is UnitsTarget rallied)
        {
            foreach (var id in rallied.Units)
            {
                if (holder.Rallied.Contains(id))
                {
                    return CommandError.AlreadyRallied;
                }
            }

            foreach (var id in rallied.Units)
            {
                if (!Cures.Curable(rules, s, id, Resolution.RallyCure))
                {
                    return CommandError.NothingToCure;
                }
            }
        }

        return CommandError.None;
    }

    /// <summary>
    /// Whether resolving <paramref name="ability"/> draws: it is a weapon attack (M1-16b-2; it always rolls), it has a
    /// <c>resolve</c> (an attack roll or a save) or dice in its damage. Out of combat such a use has no stream (plan call
    /// 5; D-23 ruled 2026-11-28: the refusal stays in M1; the D-23 wave uses <c>h:roll</c> (M1-11 rulings record 2)).
    /// </summary>
    internal static bool Draws(AbilityDefinition ability)
    {
        if (ability.WeaponAttack)
        {
            return true;
        }

        if (ability.Resolve is not null)
        {
            return true;
        }

        foreach (var part in ability.Damage.IsDefault ? [] : ability.Damage)
        {
            if (part.Dice > 0)
            {
                return true;
            }
        }

        return false;
    }

    // Whether the ability's effects include `condition` (M1-14a plan call 4: AlreadyProne, AlreadyGrappling, AlreadyGrappled).
    internal static bool Applies(AbilityDefinition ability, string condition)
    {
        foreach (var effect in ability.Effects.IsDefault ? [] : ability.Effects)
        {
            if (string.Equals(effect.Id, condition, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static bool ShapeFits(GameState s, Unit user, TargetSpec spec, AbilityTarget target)
    {
        switch (spec.Shape, target)
        {
            case (TargetShape.Single, UnitsTarget listed):
                var units = listed.Units;
                if (units.IsDefaultOrEmpty || units.Length > spec.Count)
                {
                    return false;
                }

                for (int i = 0; i < units.Length; i++)
                {
                    if (s.FindUnit(units[i]) is not { Hp: > 0 } named || units.IndexOf(units[i]) != i || !PassesWho(spec.Who, user, named))
                    {
                        return false;
                    }
                }

                return true;

            case (TargetShape.Self, SelfTarget):
                return true;

            case (TargetShape.Burst, PointTarget point):
                return s.Map.InBounds(point.Point) && s.Map[point.Point] != Tile.Wall;

            case (TargetShape.Cone or TargetShape.Line, AimTarget aim):
                return Enum.IsDefined(aim.Aim);

            default:
                return false;
        }
    }

    // M1-14a plan call 4 (owner ruling 7): whether a living unit of another faction can see `user`, at any distance.
    private static bool SeenByEnemy(GameState s, Unit user)
    {
        foreach (var other in s.Units)
        {
            if (other.Faction != user.Faction && other.Hp > 0 && Sight.CanSee(s.Map, other.Pos, user.Pos))
            {
                return true;
            }
        }

        return false;
    }

    // M1-14a plan call 4 (AB 7.2): a target more than one size larger than the user is refused.
    internal static bool TooLarge(UnitSize user, UnitSize target) => (int)target > (int)user + 1;

    // M1-14a plan call 2: the who filter on one named unit. Only allyOrSelf lets the user name itself.
    private static bool PassesWho(TargetWho who, Unit user, Unit named) => who switch
    {
        TargetWho.Any => named.Id != user.Id,
        TargetWho.Foe => named.Faction != user.Faction,
        TargetWho.AllyOrSelf => named.Faction == user.Faction,
        _ => false,
    };

    // The squares range and sight are measured to: each named unit's, or the point. None for an aim or the user.
    private static ImmutableArray<GridPos> Aimed(GameState s, AbilityTarget target) => target switch
    {
        UnitsTarget listed => [.. listed.Units.Select(id => s.FindUnit(id)!.Pos)],
        PointTarget point => [point.Point],
        _ => [],
    };

    private static Direction Aim(AbilityDefinition ability, AbilityTarget target) =>
        (target as AimTarget ?? throw WrongShape(ability, target)).Aim;

    private static ArgumentException WrongShape(AbilityDefinition ability, AbilityTarget target) =>
        new($"Target {target?.GetType().Name ?? "null"} does not fit ability \"{ability.Id}\".", nameof(target));
}
