using System;
using System.Collections.Immutable;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.ClassModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;

namespace Dungeon.Core;

using CoreConditions = Dungeon.Core.Conditions.Conditions;

/// <summary>Read-only questions about a game state. Queries never change the state.</summary>
public static partial class Queries
{
    /// <summary>
    /// Who would make an opportunity attack on <paramref name="mover"/>'s own step <paramref name="dir"/> (M1-14b plan
    /// call 3; W 8): in unit id order, every unit for which <see cref="Threat.Provokes"/> holds (M1-16d-1 lead's call 1),
    /// that is every unit of the other faction with HP above 0 that holds a legal
    /// <see cref="ReactionTrigger.LeaveZone"/> reaction (<see cref="Reactions.Legal"/>: reaction unused, no
    /// <c>noReaction</c>, pool spendable) and whose threatened zone (<see cref="Threat.InZone"/>) holds the mover's square
    /// (per holder, M1-16d-1) but not the square the step reaches, and, for the holder's Lunging target, not on a granted
    /// step (<see cref="Lunging.GrantedStep"/>; M1-16e-4 lead's call 18), nor for a holder under Lunge's Empower line
    /// (M1-20e). With <paramref name="drag"/> set, the unit the mover drags (<see cref="ForcedMovement.Dragged"/>) is left
    /// out (owner Q1). Empty when the mover is exempt: it holds Hidden, its budget is
    /// <see cref="TurnBudget.Disengaged"/>, or
    /// <see cref="CoreConditions.FearExempt(RulesContext, GameState, UnitId)"/> holds (O4); and when the mover is not in
    /// the state.
    /// <para>
    /// The query does not check that the step is legal, reads no reaction policy, draws nothing and ignores party
    /// knowledge: it is the rules-true provoker set. A player-facing preview must filter it (DH 17.6).
    /// </para>
    /// </summary>
    public static ImmutableArray<UnitId> Provokers(RulesContext rules, GameState s, UnitId mover, Direction dir, bool drag)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        if (s.FindUnit(mover) is not { } unit || Threat.Exempt(rules, s, unit))
        {
            return ImmutableArray<UnitId>.Empty;
        }

        var from = unit.Pos;
        var to = from.Step(dir);
        UnitId? dragged = drag ? ForcedMovement.Dragged(s, mover)?.Id : null;
        var provokers = ImmutableArray.CreateBuilder<UnitId>();
        foreach (var holder in s.Units)
        {
            if (Threat.Provokes(rules, s, unit, holder, from, to, dragged))
            {
                provokers.Add(holder.Id);
            }
        }

        return provokers.ToImmutable();
    }

    /// <summary>
    /// Who Receives <paramref name="mover"/>'s own step <paramref name="dir"/> (W 7.1, W 8; M1-16d-2 lead's call 12),
    /// read on the state <b>after</b> the step: the mover stands on the square it entered, and the step began on
    /// <c>from = mover.Pos.Step(dir.Opposite())</c>. In unit id order, every unit for which <see cref="Threat.Receives"/>
    /// holds. With <paramref name="drag"/> set, the unit the mover drags (<see cref="ForcedMovement.Dragged"/>, now on
    /// <c>from</c>) is left out. Empty when the mover is not in the state. Applies the <c>nonMinion</c> filter but no
    /// policy, does not check that the step was legal, draws nothing and ignores party knowledge (the rules-true set).
    /// </summary>
    public static ImmutableArray<UnitId> Receivers(RulesContext rules, GameState s, UnitId mover, Direction dir, bool drag)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        if (s.FindUnit(mover) is not { } unit)
        {
            return ImmutableArray<UnitId>.Empty;
        }

        var from = unit.Pos.Step(dir.Opposite());
        UnitId? dragged = drag ? ForcedMovement.Dragged(s, mover)?.Id : null;
        var receivers = ImmutableArray.CreateBuilder<UnitId>();
        foreach (var holder in s.Units)
        {
            if (Threat.Receives(rules, s, unit, holder, from, dragged))
            {
                receivers.Add(holder.Id);
            }
        }

        return receivers.ToImmutable();
    }

    /// <summary>
    /// The squares where <paramref name="holder"/> would Receive a hostile entering from outside its zone (W 7.2 rule 7,
    /// the <c>zoneRing</c> preview hint; M1-16d-2 lead's call 21; drawing it is M1-25's): row by row, then column by
    /// column, every square at distance 1 to <see cref="Items.WeaponsTuning.ReachMax"/> that the holder sees
    /// (<see cref="Sight.CanSee"/>: on the map, not a wall) and at whose distance it has a Receive weapon
    /// (<see cref="WeaponAttack.ReceiveWeapon"/>). Empty when the holder is not in the state, has no Receive hand
    /// (<see cref="WeaponAttack.GuardHand"/>), its reaction is used, it holds <c>noReaction</c>, or its HP is 0. Reads no
    /// policy and no party knowledge, and draws nothing.
    /// </summary>
    public static ImmutableArray<GridPos> ReceiveRing(RulesContext rules, GameState s, UnitId holder)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        if (s.FindUnit(holder) is not { } unit || unit.Hp <= 0 || unit.Budget.ReactionUsed
            || CoreConditions.HasFlag(rules, s, holder, CoreConditions.NoReactionFlag)
            || WeaponAttack.GuardHand(rules, s, holder, VerbIds.Receive) is null)
        {
            return ImmutableArray<GridPos>.Empty;
        }

        int reach = rules.Weapons.ReachMax;
        var ring = ImmutableArray.CreateBuilder<GridPos>();
        for (long y = (long)unit.Pos.Y - reach; y <= (long)unit.Pos.Y + reach; y++)
        {
            for (long x = (long)unit.Pos.X - reach; x <= (long)unit.Pos.X + reach; x++)
            {
                if (x < 0 || y < 0 || x >= s.Map.Width || y >= s.Map.Height)
                {
                    continue;
                }

                var square = new GridPos(checked((int)x), checked((int)y));
                int distance = GridPos.Distance(unit.Pos, square);
                if (distance >= 1 && Sight.CanSee(s.Map, unit.Pos, square)
                    && WeaponAttack.ReceiveWeapon(rules, s, holder, distance) is not null)
                {
                    ring.Add(square);
                }
            }
        }

        return ring.ToImmutable();
    }

    /// <summary>
    /// Who is offered Kiter's Step on <paramref name="mover"/>'s own step <paramref name="dir"/> (M1-16e-4 lead's calls
    /// 6-9; W 8, W 18.2), read on the state <b>after</b> the step, as <see cref="Receivers"/>: the mover stands on the
    /// square it entered, the step began on <c>from = mover.Pos.Step(dir.Opposite())</c>, and with <paramref name="drag"/>
    /// set the unit the mover drags (<see cref="ForcedMovement.Dragged"/>, now on <c>from</c>) is left out. In unit id
    /// order, every unit for which <see cref="Threat.KiterOffered"/> holds. Empty when the mover is not in the state.
    /// Reads no policy, does not check that the step was legal and draws nothing.
    /// </summary>
    public static ImmutableArray<UnitId> KiterSteppers(RulesContext rules, GameState s, UnitId mover, Direction dir, bool drag)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        if (s.FindUnit(mover) is not { } unit)
        {
            return ImmutableArray<UnitId>.Empty;
        }

        var from = unit.Pos.Step(dir.Opposite());
        UnitId? dragged = drag ? ForcedMovement.Dragged(s, mover)?.Id : null;
        var steppers = ImmutableArray.CreateBuilder<UnitId>();
        foreach (var holder in s.Units)
        {
            if (Threat.KiterOffered(rules, s, unit, holder, from, dragged))
            {
                steppers.Add(holder.Id);
            }
        }

        return steppers.ToImmutable();
    }

    /// <summary>
    /// The square <paramref name="holder"/>'s Kiter's Step goes to, away from <paramref name="mover"/> (M1-16e-4 lead's
    /// call 9; picked automatically until M1-25, RM:2298), or null when there is none (the step is then not offered) or
    /// either unit is not in the state. The candidates are the holder's 8 neighbours in row-major order
    /// (<see cref="ForcedMovement.Neighbours"/>) that are legal (<c>Engine.CheckStep</c> gives
    /// <see cref="CommandError.None"/>, and the step goes toward no feared source, <c>Conditions.StepTowardFear</c>) and at
    /// distance 2 or more from the mover. The rank: a square adjacent to no other living unit of another faction first
    /// (deliberately simpler than W 9.2's <see cref="WeaponAttack.HostileAdjacent"/>), then the one nearest the line from
    /// the mover through the holder (the cross product <c>ForcedMovement</c>'s line walk scores), then row-major. Pure;
    /// draws nothing.
    /// </summary>
    public static GridPos? KiterSquare(RulesContext rules, GameState s, UnitId holder, UnitId mover)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        if (s.FindUnit(holder) is not { } h || s.FindUnit(mover) is not { } m)
        {
            return null;
        }

        GridPos? pick = null;
        bool pickClear = false;
        long pickScore = long.MaxValue;
        long dx = checked((long)h.Pos.X - m.Pos.X);
        long dy = checked((long)h.Pos.Y - m.Pos.Y);
        foreach (var n in ForcedMovement.Neighbours(h.Pos))
        {
            if (Engine.CheckStep(s, h, ForcedMovement.DirectionOf(h.Pos, n)) != CommandError.None
                || CoreConditions.StepTowardFear(rules, s, h, n) || GridPos.Distance(n, m.Pos) < 2)
            {
                continue;
            }

            bool clear = true;
            foreach (var u in s.Units)
            {
                if (u.Id != h.Id && u.Faction != h.Faction && u.Hp > 0 && GridPos.Distance(u.Pos, n) == 1)
                {
                    clear = false;
                    break;
                }
            }

            // Twice the area of the triangle mover-holder-n: 0 on the line, growing off it.
            long score = Math.Abs(checked((dx * ((long)n.Y - m.Pos.Y)) - (dy * ((long)n.X - m.Pos.X))));
            if (pick is null || (clear && !pickClear) || (clear == pickClear && score < pickScore))
            {
                pick = n;
                pickClear = clear;
                pickScore = score;
            }
        }

        return pick;
    }
}

/// <summary>The threatened zone (W 8; M1-14b plan call 3; M1-16d-1 per-holder reach).</summary>
internal static class Threat
{
    /// <summary>
    /// Whether <paramref name="square"/> is in <paramref name="holder"/>'s threatened zone (W 8; M1-16d-1 lead's call 5): at
    /// Chebyshev distance <c>d</c> of 1 up to <see cref="Items.WeaponsTuning.ReachMax"/> from the holder, seen from the
    /// holder's square (<see cref="Sight.CanSee"/>, symmetric), and struck by the holder's opportunity weapon at
    /// <c>d</c> (<see cref="WeaponAttack.OpportunityWeapon"/>): reach weapons threaten their reach (2, or 3 with Long
    /// Haft), the haft, the shield bash, an improvised blow and the unarmed strike threaten 1, so an itemless unit still
    /// threatens 1 (owner answer 9). With reach 2 or more a square can be in range but unseen, past a wall corner (the M1-14b "Reach 2+"
    /// carry); at distance 1 a square next to an in-zone square is always seen, as a sealed diagonal has both orthogonals
    /// walled.
    /// </summary>
    internal static bool InZone(RulesContext rules, GameState s, Unit holder, GridPos square)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(holder);
        int distance = GridPos.Distance(holder.Pos, square);
        return distance >= 1
            && distance <= rules.Weapons.ReachMax
            && Sight.CanSee(s.Map, holder.Pos, square)
            && WeaponAttack.OpportunityWeapon(rules, s, holder.Id, distance) is not null;
    }

    /// <summary>
    /// Whether <paramref name="holder"/> would make an opportunity attack on <paramref name="mover"/>'s own step from
    /// <paramref name="from"/> to <paramref name="to"/> (W 8; M1-16d-1 lead's call 1): the one predicate
    /// <see cref="Queries.Provokers"/>, the engine's walk before each provoker (<c>Engine.Provoke</c>) and a resumed move
    /// frame (<c>Engine.ResolveMoveReaction</c>) share. It holds when the holder is of another faction, is not
    /// <paramref name="dragged"/> (owner Q1), has HP above 0, has <paramref name="from"/> and not <paramref name="to"/> in
    /// its zone (<see cref="InZone"/>), the mover is not <see cref="Exempt(RulesContext, GameState, Unit)"/>, and the
    /// holder holds a legal <see cref="ReactionTrigger.LeaveZone"/> reaction (<see cref="HoldsLegalOpportunity"/>), and
    /// the holder is not the mover's Lunging target on a granted step (<see cref="Lunging.GrantedStep"/>; M1-16e-4
    /// lead's call 18; owner answer 22), judged on the state before the step (the grant's <c>Used</c> rises only in
    /// <c>Engine.Moved</c>). An OA fires only when the mover leaves a zone (W:1023), so that clause acts only when the
    /// lunger walks out of its target's zone; the target still Receives (<see cref="Receives"/> is unchanged; owner
    /// answer 32). A holder on which the mover holds the mark of Lunge's Empower line does not attack it either, for the
    /// turn (M1-20e; VG 6.6: "the target makes no opportunity attack against you this turn"), on any step; it still
    /// Receives. In M1 no ask-me OA pauses a granted step: the lunger is party (the command refuses any other user) and
    /// only party reactors are asked, so the Leave resume's "can only shrink" reading holds. Each caller computes
    /// <paramref name="dragged"/> on the state it passes (<see cref="ForcedMovement.Dragged"/> when the step drags).
    /// Reads no policy and draws nothing.
    /// </summary>
    internal static bool Provokes(RulesContext rules, GameState s, Unit mover, Unit holder, GridPos from, GridPos to, UnitId? dragged)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(mover);
        ArgumentNullException.ThrowIfNull(holder);
        return holder.Faction != mover.Faction
            && holder.Id != dragged
            && holder.Hp > 0
            && InZone(rules, s, holder, from)
            && !InZone(rules, s, holder, to)
            && !Exempt(rules, s, mover)
            && HoldsLegalOpportunity(rules, s, holder)
            && !(s.Combat?.Lunging is { } g && holder.Id == g.Target
                && Lunging.GrantedStep(rules, s, mover.Id, to, dragged is not null))
            && !GameState.EmpowerMarked(s, mover.Id, Items.VerbIds.Lunge, holder.Id);
    }

    /// <summary>
    /// The id of the stance with which a hit of <paramref name="reactor"/>'s opportunity attack stops
    /// <paramref name="mover"/> (Bar the Way, VG 7.4; VG-16; M1-20c plan call 7), or null when a hit would not stop it: the
    /// first of the reactor's learned stances (<see cref="UnitClass.Stances"/>) whose record is keyed to
    /// <see cref="StanceTrigger.LeaveZone"/> and names <see cref="ClassEffectKinds.StopsMovement"/>. Null too when either
    /// unit is not in the state or both are of one faction. It says nothing of whether the reactor attacks
    /// (<see cref="Provokes"/>) or hits. <see cref="Resolution.Opportunity"/> stops by it, so a caller that prices the stop
    /// (M1-23) reads what the engine does. Never reads the class id. Pure; draws nothing.
    /// </summary>
    internal static string? WouldStop(RulesContext rules, GameState s, UnitId reactor, UnitId mover)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        if (s.FindUnit(reactor) is not { Class: { } held } holder || s.FindUnit(mover) is not { } target
            || holder.Faction == target.Faction)
        {
            return null;
        }

        foreach (string id in held.Stances)
        {
            if (rules.FindStance(id) is { } stance && stance.KeyedTriggers.Contains(StanceTrigger.LeaveZone)
                && stance.EffectKinds.Contains(ClassEffectKinds.StopsMovement, StringComparer.Ordinal))
            {
                return id;
            }
        }

        return null;
    }

    /// <summary>
    /// Whether <paramref name="mover"/>'s own steps provoke no opportunity attack from anyone: it holds Hidden (M1-13a
    /// ruling 4), its budget is <see cref="TurnBudget.Disengaged"/>, or
    /// <see cref="CoreConditions.FearExempt(RulesContext, GameState, UnitId)"/> holds (O4). As
    /// <see cref="Exempt(RulesContext, GameState, Unit, GridPos)"/> judged from the mover's own square.
    /// </summary>
    internal static bool Exempt(RulesContext rules, GameState s, Unit mover)
    {
        ArgumentNullException.ThrowIfNull(mover);
        return Exempt(rules, s, mover, mover.Pos);
    }

    /// <summary>
    /// Whether <paramref name="mover"/>'s step that began on <paramref name="at"/> is exempt from the OA's and Receive's
    /// strikes (owner answers 12 and 16; M1-16d-2 lead's call 6): it holds Hidden, its budget is
    /// <see cref="TurnBudget.Disengaged"/> (neither depends on a square), or it is Frightened of a source it can see from
    /// <paramref name="at"/> (<see cref="CoreConditions.FearExempt(RulesContext, GameState, UnitId, GridPos)"/>).
    /// </summary>
    internal static bool Exempt(RulesContext rules, GameState s, Unit mover, GridPos at)
    {
        ArgumentNullException.ThrowIfNull(mover);
        return CoreConditions.HoldsHidden(s, mover.Id) || mover.Budget.Disengaged || CoreConditions.FearExempt(rules, s, mover.Id, at);
    }

    /// <summary>
    /// Whether <paramref name="holder"/> Receives <paramref name="mover"/>'s own step from <paramref name="from"/> (W 7.1,
    /// W 8 "Receive on entry"; M1-16d-2 lead's call 5): the one predicate <see cref="Queries.Receivers"/> (and through it
    /// the engine's enter walk and the Enter resume) and <see cref="Queries.ReceiveRing"/>'s reading share. It is judged
    /// on the state <b>after</b> the step: the mover stands on the square it entered. It holds when the holder is of
    /// another faction, is not <paramref name="dragged"/> (a dragged unit never Receives its dragger; it now stands on
    /// <paramref name="from"/>), has HP above 0, has the mover's square and not <paramref name="from"/> in its zone
    /// (<see cref="InZone"/>: it entered from outside), the mover is not <see cref="Exempt(RulesContext, GameState, Unit, GridPos)"/>
    /// judged at <paramref name="from"/> (owner answer 16), and <see cref="Reactions.ReceiveOffered"/> holds (the
    /// reaction, <c>noReaction</c>, the Receive weapon at the distance, and the <c>nonMinion</c> filter). Reads no policy
    /// and draws nothing.
    /// </summary>
    internal static bool Receives(RulesContext rules, GameState s, Unit mover, Unit holder, GridPos from, UnitId? dragged)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(mover);
        ArgumentNullException.ThrowIfNull(holder);
        return holder.Faction != mover.Faction
            && holder.Id != dragged
            && holder.Hp > 0
            && InZone(rules, s, holder, mover.Pos)
            && !InZone(rules, s, holder, from)
            && !Exempt(rules, s, mover, from)
            && Reactions.ReceiveOffered(rules, s, holder.Id, mover.Id);
    }

    /// <summary>
    /// Whether <paramref name="holder"/> is offered Kiter's Step on <paramref name="mover"/>'s own step from
    /// <paramref name="from"/> (M1-16e-4 lead's calls 6-8; W 8 "by its own movement", the step model W:1046-1051; W 18.2).
    /// The one predicate <see cref="Queries.KiterSteppers"/> and the engine's walk share. It is judged on the state
    /// <b>after</b> the step: the mover stands on the square it entered. The trigger: the mover is of another faction, has
    /// HP above 0, is not Hidden (the holder cannot react to what it does not see; Disengage and fear exempt a mover only
    /// from strikes, and this strikes nothing), and now stands at distance 1 from the holder, while <paramref name="from"/>
    /// was not (the step that makes it adjacent); the holder is not <paramref name="dragged"/>. The holder: a party unit
    /// with HP above 0, its reaction unused, no <c>noReaction</c>, a payer in its active set
    /// (<see cref="ItemPools.HeldPayer"/>), Driving's step gates (<see cref="WeaponAttack.DriveSquare"/>: no
    /// <c>noOwnMovement</c>, not <c>crawling</c>, speed not 0, holding no grapple), and a square
    /// (<see cref="Queries.KiterSquare"/>). Reads no policy and draws nothing.
    /// </summary>
    internal static bool KiterOffered(RulesContext rules, GameState s, Unit mover, Unit holder, GridPos from, UnitId? dragged)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(mover);
        ArgumentNullException.ThrowIfNull(holder);
        return holder.Faction == Faction.Party
            && holder.Faction != mover.Faction
            && holder.Id != dragged
            && mover.Hp > 0
            && holder.Hp > 0
            && GridPos.Distance(mover.Pos, holder.Pos) == 1
            && GridPos.Distance(from, holder.Pos) != 1
            && !CoreConditions.HoldsHidden(s, mover.Id)
            && !holder.Budget.ReactionUsed
            && !CoreConditions.HasFlag(rules, s, holder.Id, CoreConditions.NoReactionFlag)
            && ItemPools.HeldPayer(rules, s, holder.Id, holder.ActiveSet, PropertyRules.KitersStepId) is not null
            && !CoreConditions.HasFlag(rules, s, holder.Id, CoreConditions.NoOwnMovementFlag)
            && !CoreConditions.HasFlag(rules, s, holder.Id, CoreConditions.CrawlingFlag)
            && Effects.Effects.Number(rules, s, holder.Id, "speed") != 0
            && ForcedMovement.Dragged(s, holder.Id) is null
            && Queries.KiterSquare(rules, s, holder.Id, mover.Id) is not null;
    }


    /// <summary>
    /// Whether <paramref name="holder"/> holds a <see cref="ReactionTrigger.LeaveZone"/> reaction it may take now
    /// (<see cref="Reactions.Legal"/>), walking <see cref="Unit.Abilities"/> in their ordinal order. Reads no policy.
    /// </summary>
    internal static bool HoldsLegalOpportunity(RulesContext rules, GameState s, Unit holder)
    {
        foreach (var id in holder.Abilities)
        {
            if (rules.FindAbility(id) is { Reaction.Trigger: ReactionTrigger.LeaveZone } ability && Reactions.Legal(rules, s, holder, ability))
            {
                return true;
            }
        }

        return false;
    }
}
