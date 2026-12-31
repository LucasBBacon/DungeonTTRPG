using System;
using System.Collections.Immutable;
using System.Linq;
using Dungeon.Core.Combat;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using CoreConditions = Dungeon.Core.Conditions.Conditions;

namespace Dungeon.Core.AbilityModel;

/// <summary>
/// What a weapon attack is made with, at a distance (M1-16b-2 plan call 1): its <see cref="Kind"/>, the
/// <see cref="Input"/> mode it was selected from, the <see cref="Item"/> record and its <see cref="Instance"/> id in the
/// active set's <see cref="Hand"/> (both null for an unarmed strike), the weapon <see cref="Die"/> of part 0 (<c>(0, 0)</c>
/// unarmed), its damage <see cref="Type"/> (bludgeoning for an unarmed strike, an improvised blow and the haft, W 13), the
/// distances it reaches, and whether it is the <see cref="Haft"/> strike or a <see cref="Natural"/> attack. A monster's
/// attack (M1-16b-2 Task 18) carries its <see cref="Profile"/>: its <see cref="Instance"/> is null, and its
/// <see cref="Item"/> is the profile's weapon record, null for a natural attack. <see cref="Hand"/> (M1-16c-2 Task 12;
/// lead's call 10) is the hand the source sits in: for a weapon, <see cref="WeaponAttack.HandOf"/> its ability (the off
/// hand for <c>act.offhand</c>, else the main hand; always the main hand for an unarmed strike and a monster's attack);
/// a bash: Off (M1-17d-2 lead's call 1), the shield's hand, while its ability's hand stays main. <see cref="ShortGrip"/>
/// (M1-16e-2 Task 9; lead's call 17; owner answer 25) marks Short Grip's thrust inside the weapon's <c>minReach</c>
/// (<see cref="WeaponAttack.ShortGripFor"/>): one extra disadvantage, folded with Strained and ranged in melee.
/// </summary>
internal sealed record AttackSource(
    AttackKind Kind,
    AttackMode Input,
    ItemDefinition? Item,
    int? Instance,
    WeaponDice Die,
    DamageType Type,
    int MinRange,
    int MaxRange,
    bool Haft,
    bool Natural,
    MonsterAttackProfile? Profile = null,
    Hand Hand = Hand.Main,
    bool ShortGrip = false);

/// <summary>
/// What an opportunity attack is made with (M1-16d-1 lead's calls 5 and 6): the attack <see cref="Ability"/>
/// (<c>act.attack</c>, <c>act.offhand</c> or a monster's profile ability) and the input <see cref="Mode"/>
/// (<see cref="WeaponAttack.OpportunityWeapon"/>).
/// </summary>
internal readonly record struct ReactionWeapon(AbilityDefinition Ability, AttackMode Mode);

/// <summary>
/// What a weapon attack on one target rolls and deals, on the paid state, before the draw (M1-16b-2 plan calls 9 and 10): <see cref="WeaponAttack.Plan"/>.
/// <list type="bullet">
/// <item><see cref="Source"/>: what the attack is made with.</item>
/// <item><see cref="Spec"/>: the chosen (or declared, or pinned) roll ability and whether the user is trained.</item>
/// <item><see cref="Strained"/> (W 10.1) and <see cref="RangedInMelee"/> (W 9.2): each one disadvantage, folded once
/// into <see cref="Setup"/>, with Short Grip's thrust (<see cref="AttackSource.ShortGrip"/>; M1-16e-2 lead's call
/// 17).</item>
/// <item><see cref="Parts"/>: <c>[part 0, Exploit?, ..the record's damage]</c>, every flat on part 0.</item>
/// <item><see cref="ExploitDice"/>: the Exploit dice (W 6.3), 0 when not taken.</item>
/// <item><see cref="Verb"/>: the wielded weapon's verb when it is on (W 7.2 rule 5), whatever its trigger; null when it
/// is off (<see cref="WeaponAttack.VerbOf"/>).</item>
/// <item><see cref="Aim"/> and <see cref="Lunge"/> (M1-16c-2 Task 9): whether the attack aims (advantage for Exploit
/// only, W 6.3) or lunges (one more advantage source in <see cref="Setup"/>, W 7.1).</item>
/// <item><see cref="Forestroke"/> (M1-16e-3 lead's call 21; owner answer 26): whether the attack is the source item's
/// first of the fight (one more advantage source in <see cref="Setup"/>, with Lunge's); <c>Resolution.RecordAttackFacts</c>
/// spends its pool. Never on the Cleave plan.</item>
/// <item><see cref="Ac"/> (M1-17b lead's call 11): what the attack asks of the target's AC, <see cref="WeaponAttack.AcOf"/>,
/// read once after the Cleave null and never recomputed after the decline; every candidate's <see cref="Setup"/> meets
/// <see cref="Armour.AC"/> with it.</item>
/// <item><see cref="Pried"/>: the shield part Pry removed from <see cref="Setup"/>'s target, <see cref="Armour.ShieldPart"/>
/// on the paid state; 0 when not Pry.</item>
/// <item><see cref="PriedInterpose"/> (M1-17e lead's call 17; owner answer OQ1 (a)): whether Pry denies an adjacent ally's
/// Interpose: the attack is Pry's, its role is not a reaction, and <see cref="Reactions.AllyCandidates"/> on the target
/// against the user is non-empty on the paid state (policy-free: an Interposer on <c>never</c> still stands against it).
/// Pry never spends an Interposer, so a Replan reproduces it.</item>
/// <item><see cref="Gear"/> (M1-17f-2; AR 8.1 rule 6, the roll-mode cap): the one gear effect that changed the mode
/// (<see cref="Armour.GearRollMode"/>; <see cref="GearMode.From"/> is the mode before it), folded into
/// <see cref="Setup"/> as one more disadvantage, so Exploit and the ability choice read the post-gear mode; null when no
/// gear applied. Derived on the paid state, so a Replan reproduces it.</item>
/// <item><see cref="WindowShut"/> (M1-17f-2; owner answer OQ2 (b)): a gear effect applied and the final mode is
/// Disadvantage, so the reaction window offers nothing. Computed from <see cref="Gear"/> and <see cref="Setup"/>, never
/// stored.</item>
/// <item><see cref="CritGuard"/> (M1-17g-2; AR 8.1 rule 7): the gear that downgrades a crit against the target
/// (<see cref="Armour.CritGuardOf"/> on the paid state, so a Replan reproduces it); <see cref="WeaponAttack.AtStepSix"/>
/// applies it, and the landing spends it.</item>
/// <item><see cref="Empowered"/> (M1-20e; VG 6.6): the line a paid Empower makes act on this hit, set by
/// <see cref="EmpowerRules.On"/> alone; <see cref="WeaponAttack.Plan"/> never sets it, so the preview and a hit without
/// Empower read null.</item>
/// </list>
/// </summary>
internal sealed record AttackPlan(
    AttackSource Source,
    AttackSpec Spec,
    bool Strained,
    bool RangedInMelee,
    ContestSetup Setup,
    ImmutableArray<DamagePart> Parts,
    int ExploitDice,
    VerbDefinition? Verb = null,
    bool Aim = false,
    bool Lunge = false,
    AttackRole Role = AttackRole.Primary,
    bool Forestroke = false,
    AcAttack Ac = default,
    int Pried = 0,
    bool PriedInterpose = false,
    GearMode? Gear = null,
    CritGuard? CritGuard = null,
    EmpoweredLine? Empowered = null)
{
    /// <summary>Whether a gear effect applied and left the roll at Disadvantage (owner answer OQ2 (b)).</summary>
    internal bool WindowShut => Gear is not null && Setup.Mode == RollMode.Disadvantage;
}

/// <summary>
/// A part 0 die a weapon attack can build (M1-16b-2 final review RC-1; <see cref="WeaponAttack.DerivedBoundProblem"/>):
/// the <see cref="Die"/>, and whether an Exploit part can follow it (<see cref="Exploit"/>: a melee, reach, throw or
/// launcher source; never the unarmed strike, an improvised blow, the haft or the shield bash dice, which Exploit cannot
/// follow, M1-17d-2).
/// </summary>
internal readonly record struct DerivedDie(WeaponDice Die, bool Exploit);

/// <summary>
/// The weapon-attack builder (M1-16b-2). Stage A, target-free and draw-free, serves <c>AbilityUse.Targetable</c>:
/// <see cref="Ready"/> (<see cref="CommandError.NoWeapon"/>, then <see cref="CommandError.LoadingSpent"/>) and
/// <see cref="Source"/> (the selection table, then <see cref="CommandError.TooClose"/> or
/// <see cref="CommandError.OutOfRange"/>). It reads the ability's hand of the user's active set (<see cref="HandOf"/>,
/// <see cref="Weapons.Held"/>): the off hand for <see cref="OffHandAbility"/> (M1-16c-2 Task 12), else the main hand.
/// Stage B, <see cref="Plan"/>, serves the preview, resolution and every resume on the paid state, before the draw: the
/// ability choice, the parts, Exploit, Precision, Strained and a ranged attack made in melee.
/// </summary>
internal static class WeaponAttack
{
    /// <summary>
    /// The most own-turn squares a unit may have moved for Aim (W 7.6 :983-986): none. The default; Settled Aim widens it
    /// per item (<see cref="AimMaxMovedFor"/>).
    /// </summary>
    internal const int AimMaxMoved = 0;

    /// <summary>
    /// The fewest own-turn squares a unit must have moved for Lunge (W 7.6 :987-992): 2. The default; Quick Lunge narrows
    /// it per item (<see cref="LungeMinMovedFor"/>), which <c>Resolution.RecordAttackFacts</c> reads for
    /// <see cref="CombatState.LungeUsed"/>.
    /// </summary>
    internal const int LungeMinMoved = 2;

    /// <summary>
    /// The most own-turn squares the wielder of <paramref name="item"/> may have moved for Aim (M1-16e-1 lead's call 20;
    /// W 18.4 Settled Aim, W 7.6 :983-986): the largest <see cref="PropertyDefinition.AimMaxMoved"/> among the item's
    /// property records, never below <see cref="AimMaxMoved"/>. A signature is off when its verb is off (W 18.4
    /// :1872-1873), so the item's records count only when <paramref name="verb"/>, the attack's verb when it is on, is
    /// <c>verb.aim</c>; otherwise, and for no item, the default. Pure; draws nothing.
    /// </summary>
    internal static int AimMaxMovedFor(RulesContext rules, ItemDefinition? item, VerbDefinition? verb)
    {
        int most = AimMaxMoved;
        if (item is not null && IsVerb(verb, VerbIds.Aim))
        {
            foreach (var property in Properties.Of(rules, item))
            {
                most = property.AimMaxMoved is { } m ? Math.Max(most, m) : most;
            }
        }

        return most;
    }

    /// <summary>
    /// The fewest own-turn squares the wielder of <paramref name="item"/> must have moved for Lunge (M1-16e-1 lead's call
    /// 20; W 18.4 Quick Lunge, W 7.6 :987-992): the smallest <see cref="PropertyDefinition.LungeMinMoved"/> among the
    /// item's property records, never above <see cref="LungeMinMoved"/>. The item's records count only when
    /// <paramref name="verb"/>, the attack's verb when it is on, is <c>verb.lunge</c> (W 18.4 :1872-1873); otherwise, and
    /// for no item, the default. Pure; draws nothing.
    /// </summary>
    internal static int LungeMinMovedFor(RulesContext rules, ItemDefinition? item, VerbDefinition? verb)
    {
        int fewest = LungeMinMoved;
        if (item is not null && IsVerb(verb, VerbIds.Lunge))
        {
            foreach (var property in Properties.Of(rules, item))
            {
                fewest = property.LungeMinMoved is { } m ? Math.Min(fewest, m) : fewest;
            }
        }

        return fewest;
    }

    /// <summary>
    /// The squares Push's verb part moves a target hit with <paramref name="item"/> (M1-16e-2 lead's call 10; W 18.4
    /// Heavy Push, W 7.1 :659): the largest <see cref="PropertyDefinition.PushSquares"/> among the item's property
    /// records, never below 1. The item's records count only when <paramref name="verb"/>, the attack's verb when it is
    /// on, is <c>verb.push</c> (W 18.4 :1872-1873); otherwise, and for no item, 1. It keys off the attack's verb and
    /// source item, not the family, so any Push source can carry it. Pure; draws nothing.
    /// </summary>
    internal static int PushSquaresFor(RulesContext rules, ItemDefinition? item, VerbDefinition? verb)
    {
        int most = 1;
        if (item is not null && IsVerb(verb, VerbIds.Push))
        {
            foreach (var property in Properties.Of(rules, item))
            {
                most = property.PushSquares is { } m ? Math.Max(most, m) : most;
            }
        }

        return most;
    }

    /// <summary>
    /// The most a miss made with <paramref name="item"/> may fall short of the target number and still attempt Topple
    /// (M1-16e-2 lead's calls 2 and 5; W 18.4 Floorer): the largest <see cref="PropertyDefinition.ToppleMissBy"/> among
    /// the item's property records, else 0 (no Floorer). The item's records count only when <paramref name="verb"/>, the
    /// attack's verb when it is on, is <c>verb.topple</c> (W 18.4 :1872-1873); otherwise, and for no item, 0.
    /// <see cref="FloorerQualifies"/> reads it. Pure; draws nothing.
    /// </summary>
    internal static int ToppleMissByFor(RulesContext rules, ItemDefinition? item, VerbDefinition? verb)
    {
        int most = 0;
        if (item is not null && IsVerb(verb, VerbIds.Topple))
        {
            foreach (var property in Properties.Of(rules, item))
            {
                most = property.ToppleMissBy is { } m ? Math.Max(most, m) : most;
            }
        }

        return most;
    }

    /// <summary>
    /// Whether a weapon attack's <paramref name="result"/>, after the reaction window, floors (M1-16e-2 lead's call 5; owner
    /// answer 24; W 18.4 Floorer): a <paramref name="margin"/> above 0 (<see cref="ToppleMissByFor"/>), the roll missed, no
    /// reaction raised the target's AC in the window (<paramref name="warded"/> false; owner answer 36; W 18.4; Graze's
    /// test for a miss a reaction caused is W 7.6 :1000-1003), the kept die is not a natural 1, and the total fell short
    /// of the target by at most <paramref name="margin"/>. Resolution and the preview (<c>AbilityUse.NearMissFaces</c>)
    /// both read it. Pure.
    /// </summary>
    internal static bool FloorerQualifies(AttackResult result, bool warded, int margin) =>
        margin > 0 && !result.Hit && !warded && result.Roll.Kept != 1 && checked(result.Target - result.Total) <= margin;

    /// <summary>
    /// The AC Skewer's second unit <paramref name="second"/> meets on <paramref name="s"/> (W 7.5 step 12; M1-17b lead's
    /// call 14): <see cref="Armour.AC"/> with <see cref="AcOf"/> of <paramref name="user"/>'s attack on it with the plan's
    /// verb. So Pry's Empower line on the first target (M1-20e) leaves the second its shield, and one on the second drops it.
    /// Resolution's <c>Skewered</c> reads it on the state after the key is spent, the preview's <c>SkewerLine</c> on the paid
    /// state. A Skewer weapon has no Pry of its own in M1: a weapon has one verb.
    /// </summary>
    internal static long SecondAc(RulesContext rules, GameState s, UnitId user, UnitId second, AttackPlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        return Armour.AC(rules, s, second, AcOf(s, user, second, plan.Verb));
    }

    /// <summary>
    /// What an attack of <paramref name="user"/> on <paramref name="target"/> asks of its AC (M1-17b lead's call 11): Pry when
    /// the attack's <paramref name="verb"/> is Pry, or when the user holds the mark of Pry's Empower line on the target this turn
    /// (M1-20e; VG 6.6: "your other attacks on this target this turn also have Pry"), whatever the attack is made with. Pure.
    /// </summary>
    internal static AcAttack AcOf(GameState s, UnitId user, UnitId target, VerbDefinition? verb) =>
        GameState.EmpowerMarked(s, user, VerbIds.Pry, target) ? new AcAttack(Pry: true) : AcAttack.Of(verb);

    /// <summary>
    /// The ally squares Skewer's line may pass over when made with <paramref name="item"/> (M1-16e-2 lead's call 12; W 18.4
    /// Long Skewer b1, W 7.6 :944-956): the largest <see cref="PropertyDefinition.SkewerAllySkips"/> among the item's
    /// property records, else 0. The item's records count only when <paramref name="verb"/>, the attack's verb when it is
    /// on, is <c>verb.skewer</c> (W 18.4 :1872-1873); otherwise, and for no item, 0. <see cref="Skewer.SecondOf"/> reads it.
    /// Pure; draws nothing.
    /// </summary>
    internal static int SkewerAllySkipsFor(RulesContext rules, ItemDefinition? item, VerbDefinition? verb)
    {
        int most = 0;
        if (item is not null && IsVerb(verb, TurnKeys.Skewer))
        {
            foreach (var property in Properties.Of(rules, item))
            {
                most = property.SkewerAllySkips is { } m ? Math.Max(most, m) : most;
            }
        }

        return most;
    }

    /// <summary>
    /// The ally squares the Skewer of <paramref name="plan"/>'s hit may pass over: <see cref="SkewerAllySkipsFor"/> of its source
    /// item and verb, or the 1 of Skewer's Empower line (M1-20e; VG 6.6) if that is more, never their sum: both let the one line
    /// pass over an ally.
    /// </summary>
    internal static int SkewerAllySkips(RulesContext rules, AttackPlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        int skips = SkewerAllySkipsFor(rules, plan.Source.Item, plan.Verb);
        return IsVerb(plan.Empowered?.Verb, TurnKeys.Skewer) ? Math.Max(skips, 1) : skips;
    }

    /// <summary>
    /// The squares a successful Parry made with <paramref name="item"/> pushes the attacker (M1-16e-2 lead's calls 7 to 9;
    /// W 18.4 Binding Parry, W 7.5 step 6b): the largest <see cref="PropertyDefinition.ParryPush"/> among the item's
    /// property records, else 0. The item's records count only when <paramref name="verb"/>, the parrying weapon's verb
    /// when it is on, is <c>verb.parry</c> (W 18.4 :1872-1873); otherwise, and for no item, 0. <c>Resolution</c>'s Binding
    /// Parry reads it. Pure; draws nothing.
    /// </summary>
    internal static int ParryPushFor(RulesContext rules, ItemDefinition? item, VerbDefinition? verb)
    {
        int most = 0;
        if (item is not null && IsVerb(verb, VerbIds.Parry))
        {
            foreach (var property in Properties.Of(rules, item))
            {
                most = property.ParryPush is { } m ? Math.Max(most, m) : most;
            }
        }

        return most;
    }

    /// <summary>
    /// Whether a Cleave made with <paramref name="item"/> may take its second target beside the wielder too (M1-16e-2
    /// lead's call 11; W 18.4 Wide Cleave b1): the item holds <see cref="PropertyRules.WideCleaveId"/> and
    /// <paramref name="verb"/>, the attack's verb when it is on, is <c>verb.cleave</c> (W 18.4 :1872-1873). False for no
    /// item. <see cref="CleaveCandidate"/> reads it. Pure; draws nothing.
    /// </summary>
    internal static bool WideCleaveFor(RulesContext rules, ItemDefinition? item, VerbDefinition? verb)
    {
        if (item is null || !IsVerb(verb, TurnKeys.Cleave))
        {
            return false;
        }

        foreach (var property in Properties.Of(rules, item))
        {
            if (string.Equals(property.Id, PropertyRules.WideCleaveId, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Whether an off-hand Nick throw made with <paramref name="item"/> drops the ranged-in-melee disadvantage (M1-16e-2
    /// lead's call 16; W 18.4 Paired Throw, W 9.2): the item holds <see cref="PropertyRules.PairedThrowId"/> and
    /// <paramref name="verb"/>, the attack's verb when it is on, is <c>verb.nick</c> (W 18.4 :1872-1873). False for no
    /// item. <see cref="FrameOf"/> reads it, only for an off-hand throw that <see cref="NickApplies"/> to. Pure; draws
    /// nothing.
    /// </summary>
    internal static bool PairedThrowFor(RulesContext rules, ItemDefinition? item, VerbDefinition? verb)
    {
        if (item is null || !IsVerb(verb, VerbIds.Nick))
        {
            return false;
        }

        foreach (var property in Properties.Of(rules, item))
        {
            if (string.Equals(property.Id, PropertyRules.PairedThrowId, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Whether a push made with <paramref name="item"/> steps its wielder into the vacated square (M1-16e-2 lead's call
    /// 18; W 18.4 Driving): the item holds <see cref="PropertyRules.DrivingId"/> and <paramref name="verb"/>, the attack's
    /// verb when it is on, is <c>verb.push</c> (W 18.4 :1872-1873). False for no item. <see cref="DriveSquare"/> reads it.
    /// Pure; draws nothing.
    /// </summary>
    internal static bool DrivingFor(RulesContext rules, ItemDefinition? item, VerbDefinition? verb)
    {
        if (item is null || !IsVerb(verb, VerbIds.Push))
        {
            return false;
        }

        foreach (var property in Properties.Of(rules, item))
        {
            if (string.Equals(property.Id, PropertyRules.DrivingId, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// The square Driving steps <paramref name="user"/> into after its push moves <paramref name="target"/> to
    /// <paramref name="landing"/> (M1-16e-2 lead's call 18; W 18.4 Driving; W 7.5 step 14), judged on
    /// <paramref name="before"/>, the state just before step 10: <paramref name="target"/>'s square there, or null. Null
    /// when the run has ended; the plan's role is a reaction's (<see cref="IsReaction"/>); it is not the user's own turn
    /// (<see cref="Turns.OwnTurn"/>: no fight, the turn held, or the opener); the plan's item and verb give no Driving
    /// (<see cref="DrivingFor"/>); the user or the target is gone; <paramref name="landing"/> is the target's square (it
    /// moved none); that square is not next to the user; <c>Engine.CheckStep</c> refuses the step for anything but
    /// <see cref="CommandError.Occupied"/> (the target still stands there on <paramref name="before"/>; an edge, a wall or a
    /// corner cut refuses); the user holds <c>noOwnMovement</c> or <c>crawling</c> (Prone: an automatic free crawl has no
    /// spec text); the step goes toward a feared source (<c>Conditions.StepTowardFear</c>); the user's speed is 0
    /// (Grappled); or the user holds a grapple (<see cref="ForcedMovement.Dragged"/>: an automatic step never breaks a
    /// hold). Resolution and the preview's Push line both read it. Pure; draws nothing.
    /// </summary>
    internal static GridPos? DriveSquare(
        RulesContext rules, GameState before, UnitId user, UnitId target, AttackPlan plan, GridPos landing)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(plan);
        if (before.Ended is not null || IsReaction(plan.Role) || !Turns.OwnTurn(before, user)
            || !DrivingFor(rules, plan.Source.Item, plan.Verb)
            || before.FindUnit(user) is not { } wielder || before.FindUnit(target) is not { } moved)
        {
            return null;
        }

        var square = moved.Pos;
        if (landing == square || GridPos.Distance(wielder.Pos, square) != 1
            || Engine.CheckStep(before, wielder, ForcedMovement.DirectionOf(wielder.Pos, square))
                is not (CommandError.None or CommandError.Occupied))
        {
            return null;
        }

        if (CoreConditions.HasFlag(rules, before, user, CoreConditions.NoOwnMovementFlag)
            || CoreConditions.HasFlag(rules, before, user, CoreConditions.CrawlingFlag)
            || CoreConditions.StepTowardFear(rules, before, wielder, square)
            || Effects.Effects.Number(rules, before, user, "speed") == 0
            || ForcedMovement.Dragged(before, user) is not null)
        {
            return null;
        }

        return square;
    }

    /// <summary>
    /// Whether <paramref name="unit"/>'s weapon <paramref name="item"/> in <paramref name="hand"/> thrusts inside its
    /// <c>minReach</c> (M1-16e-2 lead's calls 14 and 17; owner answer 25; W 18.4 Short Grip): <paramref name="hand"/> is
    /// <see cref="GuardHand"/>'s for <c>verb.receive</c> and the item holds <see cref="PropertyRules.ShortGripId"/>. Short
    /// Grip is decided in Stage A, before <see cref="VerbOf"/> runs, so "off when the verb is off" is read through
    /// <see cref="GuardHand"/>: a monster, an untrained or Strained holder, a minion with an inert verb, and a weapon not
    /// in the active set give false. Pure; draws nothing. The same throws as <see cref="GuardHand"/>.
    /// </summary>
    internal static bool ShortGripFor(RulesContext rules, GameState s, UnitId unit, ItemDefinition item, Hand hand)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (GuardHand(rules, s, unit, VerbIds.Receive) != hand)
        {
            return false;
        }

        foreach (var property in Properties.Of(rules, item))
        {
            if (string.Equals(property.Id, PropertyRules.ShortGripId, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsVerb(VerbDefinition? verb, string id) =>
        verb is not null && string.Equals(verb.Id, id, StringComparison.Ordinal);

    /// <summary>
    /// The target-free checks (plan call 4; AB 14.3 step 2, cost-like, so before the target shape). First the off-hand
    /// attack (<see cref="OffHandAbility"/>; M1-16c-2 Task 12, lead's call 10): an improvised or unarmed input is
    /// <see cref="CommandError.InvalidOption"/> (a bash too, M1-17d-2), and a monster (a unit with any monster profile) has none,
    /// <see cref="CommandError.NoWeapon"/>. Otherwise a monster
    /// profile's attack (M1-16b-2 Task 18; plan call 25): the melee input only (and the unarmed input on a profile keyed to
    /// <see cref="AttackAbility"/>, M1-16d-1), else <see cref="CommandError.InvalidOption"/>, and nothing else is checked (no held weapon, no Loading). A <c>natural.*</c> id or a record with a declared ability
    /// and no profile is <see cref="CommandError.InvalidOption"/> (<c>AbilityUse.Usable</c> refuses it first). A bash
    /// (M1-17d-2; AR 10.2) is <see cref="CommandError.InvalidOption"/> for an ability whose cost is not an attack (lead's
    /// call 2), a monster or a unit of the monster armour seam (AR 10.5; lead's call 3), else
    /// <see cref="CommandError.NoWeapon"/> with no bashing shield in the active set's off hand
    /// (<see cref="Armour.BashShield"/>; lead's call 4), and nothing else is checked. Then
    /// <see cref="CommandError.NoWeapon"/> (plan call 32): a melee, throw or
    /// improvised attack with no weapon in the ability's hand (<see cref="HandOf"/>: empty, or a focus or shield), or a
    /// throw with a weapon that has no thrown range or is a launcher. Then <see cref="CommandError.LoadingSpent"/> (WA-38): a
    /// <see cref="LoadingInstance"/> shot when the open Attack action's weapon (an attack cost) or this turn's bonus
    /// weapon (a bonus cost) is that instance. <paramref name="loading"/> false skips that last check, for a caller on the
    /// paid state (<see cref="Plan"/>), whose budget already holds this shot's own instance (M1-16b-2 Task 14).
    /// </summary>
    internal static CommandError Ready(
        RulesContext rules, GameState s, UnitId user, AbilityDefinition ability, AttackMode mode, bool loading = true)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(ability);
        var hand = HandOf(ability);
        if (hand == Hand.Off)
        {
            if (mode is AttackMode.Improvised or AttackMode.Unarmed or AttackMode.Bash)
            {
                return CommandError.InvalidOption;
            }

            if (IsMonster(rules, user))
            {
                return CommandError.NoWeapon;
            }
        }
        else if (rules.MonsterProfile(user, ability.Id) is not null)
        {
            // A profile keyed to act.attack itself leaves the unarmed punch open (M1-16d-1 owner answer 15; lead's call 6).
            return mode == AttackMode.Melee || (mode == AttackMode.Unarmed && string.Equals(ability.Id, AttackAbility, StringComparison.Ordinal))
                ? CommandError.None
                : CommandError.InvalidOption;
        }

        if (ability.Id.StartsWith(MonsterWeapons.NaturalPrefix, StringComparison.Ordinal) || ability.DeclaredAbility is not null)
        {
            return CommandError.InvalidOption;
        }

        if (mode == AttackMode.Unarmed)
        {
            return CommandError.None;
        }

        if (mode == AttackMode.Bash)
        {
            // AR 10.2 / W 17.9: the bash replaces one attack of the Attack action (lead's call 2).
            // AR 10.5: a monster's bash is an authored at-will (M1-22); a seam shield has no instance (lead's call 3).
            if (ability.Cost.Kind != CostKind.Attack || IsMonster(rules, user) || rules.MonsterArmourOf(user) is not null)
            {
                return CommandError.InvalidOption;
            }

            return Armour.BashShield(rules, s, user) is null ? CommandError.NoWeapon : CommandError.None;
        }

        var held = Weapons.Held(rules, s, user, hand);
        if (held is null)
        {
            return CommandError.NoWeapon;
        }

        if (mode == AttackMode.Throw && (held.Weapon!.ThrownRange is null || held.Weapon.Range is not null))
        {
            return CommandError.NoWeapon;
        }

        if (loading && LoadingInstance(rules, s, user, ability, mode) is { } instance)
        {
            var budget = s.FindUnit(user)!.Budget;
            bool spent = ability.Cost.Kind switch
            {
                CostKind.Attack => budget.IsAttackOpen && budget.ActionWeapon == instance,
                CostKind.Bonus => budget.BonusWeapon == instance,
                _ => false,
            };
            if (spent)
            {
                return CommandError.LoadingSpent;
            }
        }

        return CommandError.None;
    }

    /// <summary>
    /// The instance id in the ability's hand (<see cref="HandOf"/>) of the user's active set when the attack is a
    /// <see cref="AttackKind.Launcher"/> shot (a melee input) with a <c>Loading</c> weapon (W 9.3, plan call 12), otherwise
    /// null. No M1 Loading weapon is light, so the off hand never reaches it before M2's hand crossbow. An improvised
    /// blow with a crossbow is not Loading-limited, and a monster profile's attack holds no instance and is never
    /// Loading-limited (plan call 25).
    /// </summary>
    internal static int? LoadingInstance(RulesContext rules, GameState s, UnitId user, AbilityDefinition ability, AttackMode mode)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(ability);
        var hand = HandOf(ability);
        if (mode != AttackMode.Melee
            || (hand == Hand.Main && rules.MonsterProfile(user, ability.Id) is not null)
            || Weapons.Held(rules, s, user, hand) is not { Weapon: { Range: not null, Loading: true } })
        {
            return null;
        }

        return InstanceIn(s, user, hand);
    }

    /// <summary>
    /// The core id of the off-hand attack (M1-16c-2 Task 12; W 11.3; lead's call 10): the derived ability
    /// <c>act.offhand</c>, a weapon attack at the bonus cost made with the off hand of the active set (<see cref="HandOf"/>).
    /// </summary>
    internal const string OffHandAbility = "act.offhand";

    /// <summary>The id of the plain weapon attack ability (M1-16d-1).</summary>
    internal const string AttackAbility = "act.attack";

    /// <summary>Whether <paramref name="role"/> is a reaction's attack, an opportunity attack or a Receive (M1-16d-1).</summary>
    internal static bool IsReaction(AttackRole role) => role is AttackRole.Opportunity or AttackRole.Receive;

    /// <summary>
    /// The role of the attack <paramref name="ability"/> declares: <see cref="AttackRole.OffHand"/> for the off-hand
    /// attack (<see cref="HandOf"/>), else <see cref="AttackRole.Primary"/> (M1-16c-2 Task 12; lead's call 10).
    /// </summary>
    internal static AttackRole RoleOf(AbilityDefinition ability) =>
        HandOf(ability) == Hand.Off ? AttackRole.OffHand : AttackRole.Primary;

    /// <summary>The armour-class bonus a Parry adds to the attack's target (W 7.1 :669; M1-16d-1 lead's call 14).</summary>
    internal const int ParryBonus = 2;

    /// <summary>
    /// Whether an attack from <paramref name="source"/> is a close attack, the delivery Parry answers (M1-16d-1 lead's call
    /// 13; owner answer 14: Parry's "melee" is every close attack): a melee or reach weapon, an improvised blow (the haft
    /// strike included: kind <see cref="AttackKind.Improvised"/> with <see cref="AttackSource.Haft"/>), a shield bash
    /// (<see cref="AttackKind.Bash"/>; M1-17d-2 lead's call 10), or an unarmed strike; a natural attack takes these
    /// kinds through <c>Profiled</c>. A throw and a launcher's shot are not. This is how Parry's data
    /// <see cref="VerbDefinition.Modes"/> (<c>["melee"]</c>) is read: as the delivery of the incoming roll against
    /// the parrier, not as the wielder's own delivery (<see cref="VerbOf"/>'s reading, which Parry's trigger never acts
    /// on).
    /// </summary>
    internal static bool IsMeleeRoll(AttackSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return source.Kind is AttackKind.Melee or AttackKind.Reach or AttackKind.Improvised or AttackKind.Unarmed or AttackKind.Bash;
    }

    /// <summary>
    /// The guard verb <paramref name="verbId"/> <paramref name="unit"/> can use now (M1-16d-1 lead's calls 2, 9 and 11;
    /// W 7.1 "this weapon", W 11.2), or null. A unit with a monster attack profile (<see cref="IsMonster"/>) never has one
    /// (lead's call 9: no M1 monster parries). Otherwise the active set's main hand, then its off hand
    /// (<see cref="Weapons.Held"/>), is the first weapon whose verb is <paramref name="verbId"/>, of a built wave, that
    /// the unit is trained with (<see cref="Training.IsTrained"/>), is not Strained with
    /// (<see cref="Weapons.IsStrained"/>), and that is not inert on it as a minion (W 21.1 rule 7,
    /// <see cref="Weapons.InertOnMinion"/>). Draws nothing. Throws <see cref="ArgumentException"/> for a unit not in the
    /// state, or a held weapon whose family is not in the rules (<see cref="Weapons.FamilyOf"/>). The hand is
    /// <see cref="GuardHand"/>'s; this is that verb's record when it is not null.
    /// </summary>
    internal static VerbDefinition? GuardVerb(RulesContext rules, GameState s, UnitId unit, string verbId) =>
        GuardHand(rules, s, unit, verbId) is not null ? rules.FindVerb(verbId) : null;

    /// <summary>
    /// The hand of the active set whose weapon gives <paramref name="unit"/> the guard verb <paramref name="verbId"/> now
    /// (M1-16d-2 lead's call 7: Receive strikes "with this weapon"), or null: <see cref="GuardVerb"/>'s tests, the main
    /// hand before the off hand. Draws nothing. The same throws as <see cref="GuardVerb"/>, in the same order.
    /// </summary>
    internal static Hand? GuardHand(RulesContext rules, GameState s, UnitId unit, string verbId)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(verbId);
        var self = s.FindUnit(unit) ?? throw new ArgumentException($"Unit {unit.Value} is not in the state.", nameof(unit));
        if (IsMonster(rules, unit) || rules.FindVerb(verbId) is not { } verb || Waves.IsInert(verb.Wave)
            || (self.Rank == UnitRank.Minion && Weapons.InertOnMinion(verb)))
        {
            return null;
        }

        return Guards(rules, s, unit, Hand.Main, verb) ? Hand.Main
            : Guards(rules, s, unit, Hand.Off, verb) ? Hand.Off
            : null;
    }

    // Whether the weapon in `hand` of `unit`'s active set carries `verb` and the unit is trained with it and not Strained.
    private static bool Guards(RulesContext rules, GameState s, UnitId unit, Hand hand, VerbDefinition verb) =>
        Weapons.Held(rules, s, unit, hand) is { } item
        && string.Equals(item.Weapon!.Verb, verb.Id, StringComparison.Ordinal)
        && Training.IsTrained(rules, s, unit, Weapons.FamilyOf(rules, item))
        && !Weapons.IsStrained(rules, s, unit, item);

    /// <summary>
    /// The hand <paramref name="ability"/>'s weapon attack is made with (M1-16c-2 lead's call 10): <see cref="Hand.Off"/>
    /// for <see cref="OffHandAbility"/>, <see cref="Hand.Main"/> for every other ability. The hand is read from the
    /// ability, never input, so the command, its log and a suspended frame need no hand field.
    /// </summary>
    internal static Hand HandOf(AbilityDefinition ability)
    {
        ArgumentNullException.ThrowIfNull(ability);
        return string.Equals(ability.Id, OffHandAbility, StringComparison.Ordinal) ? Hand.Off : Hand.Main;
    }

    /// <summary>
    /// Whether <paramref name="user"/>'s off-hand attack is a Nick attack (W 7.1 :664, W 11.3; REC ruling 5; M1-16c-2
    /// lead's calls 5 and 10): the weapon in the off hand of the active set has <see cref="VerbIds.Nick"/>, that verb is
    /// on (<see cref="VerbOf"/>'s tests without the delivery: not of an inert wave, trained, not Strained, not inert on a
    /// minion), and the off-hand attack comes in the action whose light Attack-action attack unlocked it
    /// (<see cref="TurnBudget.LightAttackAction"/> is this turn's <see cref="TurnBudget.ActionsUsed"/>, so another action
    /// lapses it). A Nick attack is part of the Attack action: <c>AbilityUse.Payable</c> denies it as the action and
    /// <c>Resolution.Pay</c> charges nothing. It raises no <see cref="VerbFired"/> (lead's call 5). Draws nothing.
    /// </summary>
    internal static bool NickApplies(RulesContext rules, GameState s, UnitId user)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        var self = s.FindUnit(user) ?? throw new ArgumentException($"Unit {user.Value} is not in the state.", nameof(user));
        var b = self.Budget;
        if (b.LightAttackAction <= 0 || b.LightAttackAction != b.ActionsUsed
            || Weapons.Held(rules, s, user, Hand.Off) is not { } item
            || !string.Equals(item.Weapon!.Verb, VerbIds.Nick, StringComparison.Ordinal))
        {
            return false;
        }

        var verb = rules.FindVerb(VerbIds.Nick);
        return verb is not null
            && !Waves.IsInert(verb.Wave)
            && Training.IsTrained(rules, s, user, Weapons.FamilyOf(rules, item))
            && !Weapons.IsStrained(rules, s, user, item)
            && !(self.Rank == UnitRank.Minion && Weapons.InertOnMinion(verb));
    }

    /// <summary>
    /// Whether <paramref name="plan"/>, <paramref name="ability"/>'s own-turn attack, unlocks the off-hand attack (W 11.3; REC
    /// ruling 5; M1-16c-2 lead's call 10): the primary attack of an Attack action, with a light main-hand weapon, melee, reach or
    /// thrown. The landing sets <see cref="TurnBudget.LightAttackAction"/> by it. Pure.
    /// </summary>
    internal static bool UnlocksOffHand(AbilityDefinition ability, AttackPlan plan)
    {
        ArgumentNullException.ThrowIfNull(ability);
        ArgumentNullException.ThrowIfNull(plan);
        return plan.Role == AttackRole.Primary
            && ability.Cost.Kind == CostKind.Attack
            && plan.Source.Profile is null
            && plan.Source.Hand == Hand.Main
            && plan.Source.Kind is AttackKind.Melee or AttackKind.Reach or AttackKind.Throw
            && ItemRules.IsLight(plan.Source.Item!);
    }

    // Whether `user` is a monster: it has a monster attack profile (M1-16b-2 Task 18) for any ability. A monster has no
    // off-hand attack (its profile folds the off hand into its die, MonsterAttackProfile.OffHandEmpty); Ready and
    // AbilityUse.Payable refuse it NoWeapon.
    internal static bool IsMonster(RulesContext rules, UnitId user)
    {
        foreach (var profile in rules.MonsterProfiles)
        {
            if (profile.Unit == user)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// What the attack is made with at <paramref name="distance"/>: first <see cref="Ready"/>, then the selection table
    /// (plan calls 1 and 2; lead's call 10), then <see cref="CommandError.TooClose"/> or <see cref="CommandError.OutOfRange"/>.
    /// Each weapon row reads the weapon in the ability's hand (<see cref="HandOf"/>; M1-16c-2 Task 12) and records that
    /// hand in <see cref="AttackSource.Hand"/>.
    /// <list type="bullet">
    /// <item>Unarmed: <see cref="AttackKind.Unarmed"/>, die (0, 0), bludgeoning, distance 1.</item>
    /// <item>Bash (M1-17d-2; AR 10.2): <see cref="AttackKind.Bash"/> with the active set's off-hand shield
    /// (<see cref="Armour.BashShield"/>) and its instance, the bash's first die, its type after Spiked Boss
    /// (<see cref="Properties.TypeOf"/>; lead's call 5), distance 1, in <see cref="Hand.Off"/> (lead's call 1).</item>
    /// <item>Melee with a launcher: <see cref="AttackKind.Launcher"/>, its damage die, 1 to its range.</item>
    /// <item>Melee within reach: <see cref="AttackKind.Melee"/> at distance 1, <see cref="AttackKind.Reach"/> at 2 or more;
    /// the damage die (versatile when the off hand is empty), its reach.</item>
    /// <item>Melee inside a <c>minReach</c>: with Short Grip (<see cref="ShortGripFor"/>; M1-16e-2 lead's call 17, owner
    /// answer 25) the thrust, <see cref="AttackKind.Melee"/> with <see cref="AttackSource.ShortGrip"/>, the weapon's die and
    /// type, 1 to its reach's max; else the haft strike (<see cref="AttackKind.Improvised"/>, <see cref="AttackSource.Haft"/>)
    /// when the family has <c>haftStrike</c>, its improvised die, bludgeoning, distance 1; otherwise
    /// <see cref="CommandError.TooClose"/>.</item>
    /// <item>Throw: <see cref="AttackKind.Throw"/>, its thrown die, 1 to its thrown range. The weapon stays held (W 9.3).</item>
    /// <item>Improvised: <see cref="AttackKind.Improvised"/>, the family's improvised die, bludgeoning, distance 1; the haft
    /// iff the family has <c>haftStrike</c>.</item>
    /// <item>A monster profile (always the melee input; plan calls 1 and 25): one die, <see cref="MonsterWeapons.Die"/> for
    /// the profile's item or <see cref="MonsterWeapons.NaturalDie"/>, by the unit's level and minion rank. An item's type and
    /// reach (1 to its range for a launcher, <see cref="AttackKind.Launcher"/>), else <see cref="AttackKind.Melee"/> at
    /// distance 1 and <see cref="AttackKind.Reach"/> at 2 or more; a natural attack's type and 1 to its reach, with
    /// <see cref="AttackSource.Natural"/>. Inside an item's <c>minReach</c>, the haft strike as for a hero's weapon (the
    /// profile kept; M1-16d-1 owner answer 15), else <see cref="CommandError.TooClose"/>. No instance. A profile keyed to
    /// <see cref="AttackAbility"/> leaves the unarmed input to the unarmed row.</item>
    /// </list>
    /// On <see cref="CommandError.None"/> and on <see cref="CommandError.OutOfRange"/> the selected source comes with the
    /// error, so a caller can tell which kind was refused; on a <see cref="Ready"/> refusal and on
    /// <see cref="CommandError.TooClose"/> it is null. <paramref name="loading"/> is passed to <see cref="Ready"/>.
    /// </summary>
    internal static (CommandError Error, AttackSource? Source) Source(
        RulesContext rules, GameState s, UnitId user, AbilityDefinition ability, AttackMode mode, int distance, bool loading = true)
    {
        var ready = Ready(rules, s, user, ability, mode, loading);
        if (ready != CommandError.None)
        {
            return (ready, null);
        }

        var hand = HandOf(ability);
        AttackSource? source = mode != AttackMode.Unarmed && rules.MonsterProfile(user, ability.Id) is { } profile
            ? Profiled(rules, s, user, profile, distance)
            : mode switch
            {
                AttackMode.Unarmed => new AttackSource(
                    AttackKind.Unarmed, mode, null, null, new WeaponDice(0, 0), DamageType.Bludgeoning, 1, Weapons.Unarmed.Reach,
                    false, false, Hand: hand),
                AttackMode.Melee => Melee(rules, s, user, distance, hand),
                AttackMode.Throw => Thrown(rules, s, user, hand),
                AttackMode.Improvised => Improvised(rules, s, user, mode, hand),
                AttackMode.Bash => Bashed(rules, s, user),
                _ => throw new ArgumentOutOfRangeException(nameof(mode)),
            };
        if (source is null || distance < source.MinRange)
        {
            return (CommandError.TooClose, null);
        }

        return (distance > source.MaxRange ? CommandError.OutOfRange : CommandError.None, source);
    }

    /// <summary>
    /// The weapon <paramref name="holder"/> would strike with at <paramref name="distance"/> on an opportunity attack, or
    /// null (M1-16d-1 lead's calls 5 and 6; W 8 :1012-1026; owner answers 9 and 15): the one pick the threatened zone
    /// (<c>Threat.InZone</c>), the attack and its preview read. Null outside 1 to <see cref="WeaponsTuning.ReachMax"/>.
    /// Every step needs <see cref="Source"/> (Loading not checked) to give <see cref="CommandError.None"/>; the abilities are
    /// the rules' records, which the holder need not hold. A hero tries, in order:
    /// <list type="number">
    /// <item><c>act.attack</c> with <see cref="AttackMode.Melee"/>, of kind <see cref="AttackKind.Melee"/> or
    /// <see cref="AttackKind.Reach"/> (not a launcher, not the haft; Short Grip's thrust at 1 included, M1-16e-2 owner
    /// answer 25);</item>
    /// <item><c>act.offhand</c> with <see cref="AttackMode.Melee"/>, likewise;</item>
    /// <item>at distance 1, the haft: <c>act.attack</c> with <see cref="AttackMode.Melee"/>, an
    /// <see cref="AttackKind.Improvised"/> source with <see cref="AttackSource.Haft"/>;</item>
    /// <item>at distance 1, the shield bash: <c>act.attack</c> with <see cref="AttackMode.Bash"/>, when the holder is
    /// shield-trained (owner answer Q6 (b); M1-17d-2 lead's call 9);</item>
    /// <item>at distance 1, an improvised blow: <c>act.attack</c> with <see cref="AttackMode.Improvised"/> (a launcher
    /// included, W 9.5);</item>
    /// <item>at distance 1, the unarmed strike: <c>act.attack</c> with <see cref="AttackMode.Unarmed"/>.</item>
    /// </list>
    /// A focus holder falls to the unarmed strike: the focus bash (W 14) is M2. A monster (<see cref="IsMonster"/>)
    /// walks its <see cref="Unit.Abilities"/> in their ordinal order, skipping <see cref="AbilityKind.Reaction"/>
    /// records and abilities with no profile, and takes the first whose melee source is of kind Melee or Reach; at
    /// distance 1 with none, the first whose melee source is the haft (an item profile inside its <c>minReach</c>),
    /// then the unarmed punch (<c>act.attack</c>, <see cref="AttackMode.Unarmed"/>). Draws nothing.
    /// </summary>
    internal static ReactionWeapon? OpportunityWeapon(RulesContext rules, GameState s, UnitId holder, int distance)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        var unit = s.FindUnit(holder) ?? throw new ArgumentException($"Unit {holder.Value} is not in the state.", nameof(holder));
        if (distance < 1 || distance > rules.Weapons.ReachMax)
        {
            return null;
        }

        var attack = rules.FindAbility(AttackAbility);
        if (IsMonster(rules, holder))
        {
            foreach (var id in unit.Abilities)
            {
                if (ProfiledAttack(rules, holder, id) is { } ability
                    && Reaching(rules, s, holder, ability, AttackMode.Melee, distance) is { Kind: AttackKind.Melee or AttackKind.Reach })
                {
                    return new ReactionWeapon(ability, AttackMode.Melee);
                }
            }

            if (distance != 1)
            {
                return null;
            }

            foreach (var id in unit.Abilities)
            {
                if (ProfiledAttack(rules, holder, id) is { } ability
                    && Reaching(rules, s, holder, ability, AttackMode.Melee, distance) is { Kind: AttackKind.Improvised, Haft: true })
                {
                    return new ReactionWeapon(ability, AttackMode.Melee);
                }
            }

            return Picked(rules, s, holder, attack, AttackMode.Unarmed, distance);
        }

        if (Reaching(rules, s, holder, attack, AttackMode.Melee, distance) is { Kind: AttackKind.Melee or AttackKind.Reach })
        {
            return new ReactionWeapon(attack!, AttackMode.Melee);
        }

        var offHand = rules.FindAbility(OffHandAbility);
        if (Reaching(rules, s, holder, offHand, AttackMode.Melee, distance) is { Kind: AttackKind.Melee or AttackKind.Reach })
        {
            return new ReactionWeapon(offHand!, AttackMode.Melee);
        }

        if (distance != 1)
        {
            return null;
        }

        if (Reaching(rules, s, holder, attack, AttackMode.Melee, distance) is { Kind: AttackKind.Improvised, Haft: true })
        {
            return new ReactionWeapon(attack!, AttackMode.Melee);
        }

        // The bash needs its own training gate: Ready accepts an untrained bash (lead's call 9). Source refuses NoWeapon
        // with no bashing shield in the active set and InvalidOption for a seam unit; the monster branch has returned.
        if (Armour.IsShieldTrained(rules, s, holder)
            && Reaching(rules, s, holder, attack, AttackMode.Bash, distance) is { Kind: AttackKind.Bash })
        {
            return new ReactionWeapon(attack!, AttackMode.Bash);
        }

        return Picked(rules, s, holder, attack, AttackMode.Improvised, distance)
            ?? Picked(rules, s, holder, attack, AttackMode.Unarmed, distance);
    }

    /// <summary>
    /// The weapon <paramref name="holder"/> would Receive with at <paramref name="distance"/>, or null (M1-16d-2 lead's
    /// calls 7 and 8; W 7.1 "with this weapon", W 8 :1009-1010): the one pick the Receive offer
    /// (<c>Reactions.ReceiveOffered</c>), the ring (<see cref="Queries.ReceiveRing"/>), the walk and its preview read.
    /// Null outside 1 to <see cref="WeaponsTuning.ReachMax"/>, for a monster (<see cref="IsMonster"/>; monster Receive is
    /// M1-22's), and when no hand gives Receive (<see cref="GuardHand"/>: untrained, Strained, not in the active set, a
    /// minion). Otherwise the Receive hand's own ability (<c>act.attack</c> for the main hand, <c>act.offhand</c> for the
    /// off hand) in <see cref="AttackMode.Melee"/>, when its source (Loading not checked) is of kind
    /// <see cref="AttackKind.Melee"/> or <see cref="AttackKind.Reach"/>, or the haft (<see cref="AttackKind.Improvised"/>
    /// with <see cref="AttackSource.Haft"/>); never an improvised blow, a throw, a launcher shot, a shield bash or the
    /// unarmed strike.
    /// So a pike Receives at 2 with its reach (2 and 3 with Long Haft, through <c>Weapons.Reach(rules, item)</c>), at 1
    /// with its haft or, with Short Grip, its thrust (M1-16e-2 Task 9: kind Melee, so a haftless Short Grip pike Receives
    /// at 1 too), and a plain haftless pike not at 1. A Receive weapon at a distance implies an opportunity weapon there
    /// (<see cref="OpportunityWeapon"/>), so the square is in the zone when seen. Draws nothing. Throws
    /// <see cref="ArgumentException"/> for a holder not in the state.
    /// </summary>
    internal static ReactionWeapon? ReceiveWeapon(RulesContext rules, GameState s, UnitId holder, int distance)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        if (s.FindUnit(holder) is null)
        {
            throw new ArgumentException($"Unit {holder.Value} is not in the state.", nameof(holder));
        }

        if (distance < 1 || distance > rules.Weapons.ReachMax || IsMonster(rules, holder)
            || GuardHand(rules, s, holder, VerbIds.Receive) is not { } hand)
        {
            return null;
        }

        var ability = rules.FindAbility(hand == Hand.Main ? AttackAbility : OffHandAbility);
        return Reaching(rules, s, holder, ability, AttackMode.Melee, distance)
            is { Kind: AttackKind.Melee or AttackKind.Reach } or { Kind: AttackKind.Improvised, Haft: true }
            ? new ReactionWeapon(ability!, AttackMode.Melee)
            : null;
    }

    // The source of `ability` with `mode` at `distance` when it is error-free (Loading not checked), else null.
    private static AttackSource? Reaching(
        RulesContext rules, GameState s, UnitId holder, AbilityDefinition? ability, AttackMode mode, int distance)
    {
        if (ability is null)
        {
            return null;
        }

        var (error, source) = Source(rules, s, holder, ability, mode, distance, loading: false);
        return error == CommandError.None ? source : null;
    }

    // `ability` with `mode` when its source at `distance` is error-free, else null.
    private static ReactionWeapon? Picked(
        RulesContext rules, GameState s, UnitId holder, AbilityDefinition? ability, AttackMode mode, int distance) =>
        Reaching(rules, s, holder, ability, mode, distance) is not null ? new ReactionWeapon(ability!, mode) : null;

    // A monster's attack record `id` when it has a profile and is not a reaction record, else null.
    private static AbilityDefinition? ProfiledAttack(RulesContext rules, UnitId holder, string id) =>
        rules.MonsterProfile(holder, id) is not null && rules.FindAbility(id) is { } ability && ability.Kind != AbilityKind.Reaction
            ? ability
            : null;

    // The melee input with the weapon in `hand`: a launcher's shot to its range (Far-flight by the user's band,
    // Weapons.LauncherRange), the weapon at its reach, or inside a minReach Short Grip's thrust (ShortGripFor; M1-16e-2
    // lead's call 17, owner answer 25: kind Melee, 1 to the reach's max, the weapon's die and type, ShortGrip set), else
    // the haft strike (null: TooClose). Weapons.Reach and minReach never change. The die is the hand's
    // (Weapons.DamageDice: versatile only in the main hand); the type is the weapon's (Converted, Weapons.DamageTypeOf),
    // the haft strike's bludgeoning.
    private static AttackSource? Melee(RulesContext rules, GameState s, UnitId user, int distance, Hand hand)
    {
        var item = Weapons.Held(rules, s, user, hand)!;
        var type = Weapons.DamageTypeOf(rules, item);
        var die = Weapons.DamageDice(rules, s, user, hand)!.Value[0];
        int instance = InstanceIn(s, user, hand);
        if (Weapons.LauncherRange(rules, item, s.FindUnit(user)!.Stats.Level) is { } range)
        {
            return new AttackSource(
                AttackKind.Launcher, AttackMode.Melee, item, instance, die, type, 1, range, false, false, Hand: hand);
        }

        var (min, max) = Weapons.Reach(rules, item)!.Value;
        if (distance < min)
        {
            if (ShortGripFor(rules, s, user, item, hand))
            {
                return new AttackSource(
                    AttackKind.Melee, AttackMode.Melee, item, instance, die, type, 1, max, false, false, Hand: hand, ShortGrip: true);
            }

            return Weapons.Improvised(rules, item).HaftStrike ? Improvised(rules, s, user, AttackMode.Melee, hand) : null;
        }

        var kind = distance >= 2 && max >= 2 ? AttackKind.Reach : AttackKind.Melee;
        return new AttackSource(kind, AttackMode.Melee, item, instance, die, type, min, max, false, false, Hand: hand);
    }

    // A monster profile's attack (plan calls 1 and 25): one die from the row, the item's (Weapons.DamageTypeOf) or the
    // natural attack's type and reach, and no instance; inside an item's minReach the haft strike, or null (TooClose) with
    // no haftStrike (M1-16d-1); always the main hand (Ready refuses a monster's off-hand attack).
    private static AttackSource? Profiled(RulesContext rules, GameState s, UnitId user, MonsterAttackProfile profile, int distance)
    {
        var unit = s.FindUnit(user)!;
        int level = unit.Stats.Level;
        bool minion = unit.Rank == UnitRank.Minion;
        if (profile.Natural is { } natural)
        {
            var bite = new WeaponDice(1, MonsterWeapons.NaturalDie(rules.Weapons, level, minion));
            var biteKind = distance >= 2 ? AttackKind.Reach : AttackKind.Melee;
            return new AttackSource(
                biteKind, AttackMode.Melee, null, null, bite, natural.Type, 1, natural.Reach, false, true, profile, Hand.Main);
        }

        var item = profile.Item!;
        var block = item.Weapon!;
        var type = Weapons.DamageTypeOf(rules, item);
        var die = new WeaponDice(1, MonsterWeapons.Die(rules.Weapons, block, level, minion, profile.OffHandEmpty));
        if (Weapons.LauncherRange(rules, item, level) is { } range)
        {
            return new AttackSource(
                AttackKind.Launcher, AttackMode.Melee, item, null, die, type, 1, range, false, false, profile, Hand.Main);
        }

        var (min, max) = Weapons.Reach(rules, item)!.Value;
        if (distance < min)
        {
            // Inside a minReach, the haft strike a hero's weapon gets (M1-16d-1 owner answer 15; lead's call 6): the
            // family's improvised die, bludgeoning, distance 1, the profile kept; with no haftStrike, null (TooClose).
            var improvised = Weapons.Improvised(rules, item);
            if (!improvised.HaftStrike)
            {
                return null;
            }

            // Capped at the profile's own die, minion step-down included (final ruling TP-1): W 13 :1324 scales monster
            // improvised attacks down, never up; its full -30% rule is M1-22's.
            var haft = improvised.Dice[0] with { Sides = Math.Min(improvised.Dice[0].Sides, die.Sides) };
            return new AttackSource(
                AttackKind.Improvised, AttackMode.Melee, item, null, haft, DamageType.Bludgeoning, 1, 1, true, false, profile, Hand.Main);
        }

        var kind = distance >= 2 ? AttackKind.Reach : AttackKind.Melee;
        return new AttackSource(kind, AttackMode.Melee, item, null, die, type, min, max, false, false, profile, Hand.Main);
    }

    // The throw input with the weapon in `hand`: Ready has checked the thrown range. Far-flight raises it by the user's
    // band (Weapons.ThrownRange); the type is the weapon's (Weapons.DamageTypeOf).
    private static AttackSource Thrown(RulesContext rules, GameState s, UnitId user, Hand hand)
    {
        var item = Weapons.Held(rules, s, user, hand)!;
        var type = Weapons.DamageTypeOf(rules, item);
        int range = Weapons.ThrownRange(rules, item, s.FindUnit(user)!.Stats.Level)!.Value;
        return new AttackSource(
            AttackKind.Throw, AttackMode.Throw, item, InstanceIn(s, user, hand), Weapons.ThrownDice(item)!.Value[0], type,
            1, range, false, false, Hand: hand);
    }

    // An improvised blow (W 13) with the weapon in `hand`: the family's die, bludgeoning, distance 1; the haft iff the
    // family has haftStrike. The off hand reaches it only as a haft strike (Ready refuses an off-hand improvised input).
    private static AttackSource Improvised(RulesContext rules, GameState s, UnitId user, AttackMode input, Hand hand)
    {
        var item = Weapons.Held(rules, s, user, hand)!;
        var improvised = Weapons.Improvised(rules, item);
        return new AttackSource(
            AttackKind.Improvised, input, item, InstanceIn(s, user, hand), improvised.Dice[0], DamageType.Bludgeoning, 1, 1,
            improvised.HaftStrike, false, Hand: hand);
    }

    // The shield bash (M1-17d-2; AR 10.2): the active set's off-hand shield, which Ready has checked bashes; the bash's
    // first die, its type after Spiked Boss (Properties.TypeOf; lead's call 5: fixed here, so it stays on untrained or
    // Strained), distance 1, the shield's instance, in the off hand (lead's call 1).
    private static AttackSource Bashed(RulesContext rules, GameState s, UnitId user)
    {
        var shield = Armour.BashShield(rules, s, user)!;
        var bash = shield.Shield!.Bash!;
        return new AttackSource(
            AttackKind.Bash, AttackMode.Bash, shield, InstanceIn(s, user, Hand.Off), bash.Dice[0],
            Properties.TypeOf(rules, shield, bash.DamageType), 1, 1, Haft: false, Natural: false, Hand: Hand.Off);
    }

    // The instance id in `hand` of the active set; Ready or the caller has checked it holds a weapon, or for a bash a
    // shield.
    private static int InstanceIn(GameState s, UnitId user, Hand hand) =>
        Inventory.At(s, new WeaponSetSlot(user, Inventory.Active(s, user), hand))!.Id;

    // --- Stage B: the plan (W 6.2-6.6, 9.2, 10.1) ---

    // The face scale of the ability choice (plan call 9): 20 faces, or 400 face pairs under advantage or disadvantage.
    private const long ChoiceFaces = 400;

    // The candidate-free part of a plan: the source, the flags every candidate shares, the verb when it is on (VerbOf),
    // whether the attack aims or lunges (AimOf, LungeOf; M1-16c-2 Task 9), and whether it has Forestroke (ForestrokeOf;
    // M1-16e-3 lead's call 21).
    private readonly record struct Frame(
        AttackSource Source, bool Trained, bool Strained, bool RangedInMelee, VerbDefinition? Verb, bool Aim, bool Lunge,
        bool Forestroke);

    // One candidate ability: its setup, part 0's flat and its Exploit dice.
    private readonly record struct Option(Ability Ability, ContestSetup Setup, int Flat, int ExploitDice);

    /// <summary>
    /// Builder stage B (M1-16b-2 Task 11): the plan of <paramref name="user"/>'s weapon attack of <paramref name="mode"/>
    /// on <paramref name="target"/>, on the <paramref name="paid"/> state. It draws nothing.
    /// <list type="bullet">
    /// <item>Trained: <see cref="Training.IsTrained"/> in the weapon's family for a weapon, reach, throw or launcher attack
    /// (a profile's item included); the haft strike likewise, and never an improvised blow (W 13); always unarmed and
    /// always a natural attack (ruling 1), which has no family to ask. A bash (M1-17d-2 lead's call 6) is trained when
    /// the user is shield-trained (<see cref="Armour.IsShieldTrained"/>).</item>
    /// <item>Strained (W 10.1): any attack with an item whose holder is below its Strength threshold, the haft and an
    /// improvised blow included; never unarmed, and never a bash (lead's call 7: a Strained shield turns the bash's verb
    /// off, <see cref="Armour.IsStrainedBy"/>, but gives no attack disadvantage).</item>
    /// <item>Ranged in melee (W 9.2): a throw or launcher shot, not with a <c>pointBlank</c> weapon, while
    /// <see cref="HostileAdjacent"/>.</item>
    /// <item>Candidates: for a monster profile, the record's declared ability, else Strength (plan call 25); otherwise the
    /// record's declared ability, else <paramref name="pinned"/> (a resume), else
    /// <see cref="Weapons.AttackAbilities"/>. Each is prepared with Strained or ranged in melee as one extra
    /// disadvantage. With two, the higher <see cref="ChoiceValue"/> wins and a tie goes to Dexterity (W 6.2).</item>
    /// <item>Part 0's flat: Strength for a Strength roll (an improvised blow and the haft included), min(0, Strength) for
    /// a Dexterity melee or throw (W 6.2), Precision for a Dexterity launcher shot (W 6.5), and 1 + Strength unarmed
    /// (W 13). A monster profile's is its flat, plus Precision for a Dexterity launcher shot, with no ability term. The
    /// off-hand attack (role <see cref="AttackRole.OffHand"/>; W 11.3, M1-16c-2 Task 12, M1-16d-1 lead's call 7) adds no
    /// positive modifier: min(0, Strength) whichever ability rolls, and 0 for a launcher shot. The flat is keyed on the
    /// role, not the hand: a reaction made with the off-hand weapon is not the off-hand attack and takes the full flat.
    /// Its Exploit gate is the same, on the shared <see cref="TurnKeys.Exploit"/> key.</item>
    /// <item>Aim and Lunge (M1-16c-2 Task 9; W 7.1, W 7.6 :983-992; <see cref="AimOf"/>, <see cref="LungeOf"/>): Lunge is
    /// one more advantage source in each candidate's setup, folded once with the rest (W 7.5 step 2); Aim changes no
    /// roll mode. Forestroke (M1-16e-3 lead's call 21; <see cref="ForestrokeOf"/>) joins Lunge as that one source.</item>
    /// <item>The roll-mode cap (M1-17f-2; AR 8.1 rule 6; lead's calls 3 and 4): <see cref="GearOf"/>, read once after the
    /// AC input and shared with <see cref="ChoiceValue"/>, gives at most one gear effect, only when one more disadvantage
    /// changes the fold; it joins each candidate's setup as that one disadvantage (<see cref="AttackPlan.Gear"/>).</item>
    /// <item>Exploit (W 6.3, W 20.3): a melee, reach, throw or launcher attack, not <c>natural.*</c>, rolled with
    /// Dexterity at advantage or aimed, with Exploit not yet used this turn (<see cref="TurnKeys.Exploit"/> at
    /// <see cref="GameState.TurnId"/>), takes <see cref="WeaponsTuning.ExploitDiceAt"/> dice of part 0's type and sides.</item>
    /// </list>
    /// Throws <see cref="InvalidOperationException"/> when <see cref="Source"/> refuses (the caller's <c>Targetable</c>
    /// has accepted) or the parts fail <see cref="AbilityUse.CheckPreviewable"/>, which <see cref="DerivedBoundProblem"/>
    /// rules out for every ability a <see cref="RulesContext"/> holds (final review RC-1).
    /// <para>
    /// The verb is <see cref="VerbOf"/>'s, read with its reaction input when the role is a reaction
    /// (<see cref="IsReaction"/>), and dropped when <paramref name="declineVerb"/> and it is optional (M1-16c-2 lead's
    /// call 6, W 7.1). The opt-out is applied here, not in <see cref="VerbOf"/>.
    /// </para>
    /// <para>
    /// <paramref name="role"/> defaults to <see cref="RoleOf"/> of the ability (M1-16d-1 lead's call 7), so an own-turn
    /// caller that passes none keeps its role, the off-hand attack included. Role <see cref="AttackRole.Cleave"/> (M1-16c-2 Task 10; W 7.6 :969-972, W 19 :1946-1948; lead's
    /// call 7) plans Cleave's second attack: the ability is chosen again (never pinned by the caller), each candidate's
    /// flat is min(0, Strength) with no Exploit and no Precision, the parts are part 0 alone (no record damage), and the
    /// plan has no verb, no Aim, no Lunge and no Forestroke. The hand is the source's, as for any attack of the ability
    /// (<see cref="HandOf"/>), whatever the role. Role <see cref="AttackRole.OffHand"/> (M1-16c-2 Task 12) gives the
    /// off-hand flat above. A reaction role (<see cref="AttackRole.Opportunity"/>, <see cref="AttackRole.Receive"/>)
    /// turns off the verbs <see cref="VerbOf"/> names for reactions.
    /// </para>
    /// </summary>
    internal static AttackPlan Plan(
        RulesContext rules, GameState paid, UnitId user, AbilityDefinition ability, AttackMode mode, UnitId target, Ability? pinned = null,
        bool declineVerb = false, AttackRole? role = null)
    {
        ArgumentNullException.ThrowIfNull(ability);
        var r = role ?? RoleOf(ability);
        var frame = FrameOf(rules, paid, user, ability, mode, target, r);
        bool cleave = r == AttackRole.Cleave;
        if (cleave)
        {
            frame = frame with { Verb = null, Aim = false, Lunge = false, Forestroke = false };
        }

        var source = frame.Source;
        ImmutableArray<Ability> candidates = source.Profile is not null ? [ability.DeclaredAbility ?? Ability.Strength]
            : ability.DeclaredAbility is { } declared ? [declared]
            : pinned is { } pin ? [pin]
            : Weapons.AttackAbilities(source.Item, CandidateMode(source));

        // M1-17b lead's call 11: the one Pry source, read after the Cleave null and before any option.
        var ac = AcOf(paid, user, target, frame.Verb);
        // M1-17f-2 lead's call 4: the roll-mode cap, decided once per plan, before any option.
        var gear = GearOf(rules, paid, user, target, frame, r, ac);
        // M1-17g-2 lead's call 1: AR 8.1 rule 7's crit guard, decided once per plan beside the gear.
        var guard = Armour.CritGuardOf(rules, paid, user, target);
        var best = OptionOf(rules, paid, user, ability, target, frame, candidates[0], r, ac, gear is not null);
        if (candidates.Length > 1)
        {
            long bestValue = Value(best, source.Die, guard is not null);
            for (int i = 1; i < candidates.Length; i++)
            {
                var option = OptionOf(rules, paid, user, ability, target, frame, candidates[i], r, ac, gear is not null);
                long value = Value(option, source.Die, guard is not null);
                if (value > bestValue || (value == bestValue && option.Ability == Ability.Dexterity))
                {
                    (best, bestValue) = (option, value);
                }
            }
        }

        var parts = ImmutableArray.CreateBuilder<DamagePart>();
        parts.Add(new DamagePart(source.Type, source.Die.Count, source.Die.Sides, best.Flat));
        if (best.ExploitDice > 0)
        {
            parts.Add(new DamagePart(source.Type, best.ExploitDice, source.Die.Sides, 0));
        }

        if (!ability.Damage.IsDefault && !cleave)
        {
            parts.AddRange(ability.Damage);
        }

        var built = parts.ToImmutable();
        if (AbilityUse.CheckPreviewable(built) is { } problem)
        {
            throw new InvalidOperationException(
                $"The weapon attack {ability.Id} of unit {user.Value} builds unpreviewable parts: part {problem.Part} {problem.Field}: {problem.Problem}");
        }

        // Pry is not optional (VerbRecordTests' optional column), so the decline never drops it and `ac` is never
        // recomputed here (M1-17b lead's call 11).
        var verb = frame.Verb;
        if (declineVerb && verb is { Optional: true })
        {
            verb = null;
        }

        return new AttackPlan(
            source, new AttackSpec(best.Ability, frame.Trained), frame.Strained, frame.RangedInMelee, best.Setup, built, best.ExploitDice,
            verb, Aim: frame.Aim, Lunge: frame.Lunge, Role: r, Forestroke: frame.Forestroke, Ac: ac,
            Pried: ac.Pry ? Armour.ShieldPart(rules, paid, target) : 0,
            PriedInterpose: ac.Pry && !IsReaction(r) && !Reactions.AllyCandidates(rules, paid, target, user).IsEmpty,
            Gear: gear, CritGuard: guard);
    }

    /// <summary>
    /// W 7.5 step 6 with AR 8.1 rule 7: a crit the plan guards becomes a normal hit; <c>Hit</c> is kept (a downgraded
    /// natural 20 still hits). Weapon attacks only (lead's call 1); the guard's charge is spent at the landing.
    /// </summary>
    internal static AttackResult AtStepSix(AttackPlan plan, AttackResult r)
    {
        ArgumentNullException.ThrowIfNull(plan);
        return r.Crit && plan.CritGuard is not null ? r with { Crit = false } : r;
    }

    /// <summary>
    /// Whether <paramref name="user"/> may decline the verb of its weapon attack of <paramref name="mode"/> (M1-16c-2
    /// lead's call 6; W 7.1): its weapon's verb is <c>optional</c> (Push, Topple, Cleave). Never for an unarmed strike or
    /// an improvised blow. A monster profile reads its item's verb (none for a natural attack); a bash reads its shield's
    /// bash verb (M1-17d-2 lead's call 8); otherwise the ability's
    /// hand of the active set (<see cref="HandOf"/>, <see cref="Weapons.Held"/>; M1-16c-2 Task 12). It reads the weapon,
    /// not whether the verb is on for this attack, so an optional verb that is off (untrained, Strained, a delivery
    /// outside its modes) is still declinable, a no-op. Draws nothing; the command boundary (<c>AbilityUse.Targetable</c>)
    /// and the preview both read it.
    /// </summary>
    internal static bool Declinable(RulesContext rules, GameState s, UnitId user, AbilityDefinition ability, AttackMode mode)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(ability);
        string? verb;
        if (rules.MonsterProfile(user, ability.Id) is { } profile)
        {
            verb = profile.Item?.Weapon?.Verb;
        }
        else if (mode is AttackMode.Unarmed or AttackMode.Improvised)
        {
            return false;
        }
        else if (mode == AttackMode.Bash)
        {
            verb = Armour.BashShield(rules, s, user)?.Shield!.Bash!.Verb;
        }
        else
        {
            verb = Weapons.Held(rules, s, user, HandOf(ability))?.Weapon?.Verb;
        }

        return verb is not null && rules.FindVerb(verb)?.Optional == true;
    }

    /// <summary>
    /// The verb of <paramref name="user"/>'s weapon attack from <paramref name="source"/> on the <paramref name="paid"/>
    /// state when it is on (W 7.2 rule 5), whatever its trigger; null when it is off:
    /// <list type="bullet">
    /// <item>no item: an unarmed strike or a <c>natural.*</c> attack (W 13);</item>
    /// <item>an improvised blow, the haft strike included (W 13);</item>
    /// <item>untrained (W 10.2) or Strained (W 10.1), or for a bash a shield's strain (AR 7.1);</item>
    /// <item>no such verb, or one of a later wave (W 21.1);</item>
    /// <item>a delivery outside the verb's <c>modes</c> (a melee or reach attack is <see cref="VerbDelivery.Melee"/>);</item>
    /// <item>a minion wielder with a verb inert on a minion (W 21.1 rule 7, <see cref="Weapons.InertOnMinion"/>).</item>
    /// </list>
    /// When <paramref name="reaction"/> (W 7.2 rule 3; M1-16d-1 lead's call 21), the verb is also off when it is
    /// <c>ownTurnOnly</c> (Aim, Lunge), applies a condition (Topple: <see cref="VerbDefinition.ConditionsUsed"/>), or has
    /// the trigger <see cref="VerbTrigger.OffHandAttack"/> (Nick: a reaction attack is never the Attack action, W 11.3);
    /// Push, Cleave, Skewer and Graze stay on. <see cref="Plan"/> reads it once, through its frame, with
    /// <c>reaction</c> = <see cref="IsReaction"/> of the role.
    /// </summary>
    internal static VerbDefinition? VerbOf(
        RulesContext rules, GameState paid, UnitId user, AttackSource source, bool trained, bool strained, bool reaction = false)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(paid);
        ArgumentNullException.ThrowIfNull(source);
        if (source.Item is null || source.Kind == AttackKind.Improvised || !trained || strained)
        {
            return null;
        }

        var verb = rules.FindVerb(source.Kind == AttackKind.Bash ? source.Item.Shield!.Bash!.Verb : source.Item.Weapon!.Verb);
        if (verb is null || Waves.IsInert(verb.Wave))
        {
            return null;
        }

        VerbDelivery delivery = source.Kind switch
        {
            AttackKind.Melee or AttackKind.Reach or AttackKind.Bash => VerbDelivery.Melee,
            AttackKind.Throw => VerbDelivery.Thrown,
            AttackKind.Launcher => VerbDelivery.Launcher,
            _ => throw new InvalidOperationException($"An attack of kind {source.Kind} with an item has no verb delivery."),
        };
        if (!verb.Modes.Contains(delivery))
        {
            return null;
        }

        var self = paid.FindUnit(user) ?? throw new ArgumentException($"Unit {user.Value} is not in the state.", nameof(user));
        if (self.Rank == UnitRank.Minion && Weapons.InertOnMinion(verb))
        {
            return null;
        }

        if (reaction && (verb.OwnTurnOnly || !verb.ConditionsUsed.IsDefaultOrEmpty || verb.Trigger == VerbTrigger.OffHandAttack))
        {
            return null;
        }

        return verb;
    }

    /// <summary>
    /// The load-time derived-part bound (M1-16b-2 plan call 8, lead's call 4, WA-53; final review RC-1): the first part 0
    /// die of <paramref name="dice"/>, Exploit die count and part 0 flat behind which <see cref="Plan"/> could build
    /// <c>[part 0, Exploit?, ..stored]</c> parts that fail <see cref="AbilityUse.CheckPreviewable"/>; null when it never
    /// can. <see cref="RulesContext"/> refuses an ability for which this is not null, so <see cref="Plan"/> never throws on
    /// the parts of an ability the rules hold.
    /// <para>
    /// Plan's part 0 is n dice of s sides with a flat f; its Exploit part is e dice of the same s sides with flat 0, where
    /// e is 0 or an entry of <paramref name="exploitDice"/>, never for a <c>natural.*</c> ability nor behind a die that
    /// cannot take Exploit. Each (n, s) and each e is tried exactly. The flat f is tried at -MaxPartFlat and +MaxPartFlat
    /// only, which covers every f: a flat past them fails CheckPreviewable on part 0 alone, whatever is stored, and inside
    /// them the A term grows with |f| while part 0's L(n) · L(2n) is s^n · s^2n at f = -MaxPartFlat (f + 2n &lt; 2), 4 · 4 at
    /// f = +MaxPartFlat for even s, and at most the larger of those for any f between: an odd s gives s^n · s^2n at any
    /// f, and an even s gives 4 · 4 (f + n &gt;= 2), s^n · 4 &lt;= s^n · s^2n (f + n &lt; 2 &lt;= f + 2n, as s^2n &gt;= 4) or
    /// s^n · s^2n. So when every tried list passes, every list Plan can build passes.
    /// </para>
    /// </summary>
    internal static (WeaponDice Die, int ExploitDice, int Flat)? DerivedBoundProblem(
        AbilityDefinition ability, ImmutableArray<DerivedDie> dice, ImmutableArray<int> exploitDice)
    {
        ArgumentNullException.ThrowIfNull(ability);
        if (!ability.WeaponAttack)
        {
            return null;
        }

        bool natural = ability.Id.StartsWith(MonsterWeapons.NaturalPrefix, StringComparison.Ordinal);
        foreach (var derived in dice)
        {
            var die = derived.Die;
            for (int x = -1; x < exploitDice.Length; x++)
            {
                int exploit = x < 0 ? 0 : exploitDice[x];
                if (exploit > 0 && (natural || !derived.Exploit))
                {
                    continue;
                }

                foreach (int flat in ExtremeFlats)
                {
                    var parts = ImmutableArray.CreateBuilder<DamagePart>();
                    parts.Add(new DamagePart(DamageType.Bludgeoning, die.Count, die.Sides, flat));
                    if (exploit > 0)
                    {
                        parts.Add(new DamagePart(DamageType.Bludgeoning, exploit, die.Sides, 0));
                    }

                    if (!ability.Damage.IsDefault)
                    {
                        parts.AddRange(ability.Damage);
                    }

                    if (AbilityUse.CheckPreviewable(parts.ToImmutable()) is not null)
                    {
                        return (die, exploit, flat);
                    }
                }
            }
        }

        return null;
    }

    // The part 0 flats DerivedBoundProblem tries: the extremes CheckPreviewable accepts.
    private static readonly ImmutableArray<int> ExtremeFlats = [-AbilityUse.MaxPartFlat, AbilityUse.MaxPartFlat];

    /// <summary>
    /// The ability choice's value of rolling <paramref name="candidate"/> (W 6.2; lead's call 2, plan call 9), the number
    /// <see cref="Plan"/> compares: with (Hits, Crits, Faces) = <see cref="AbilityUse.AttackFaces"/> (hits include crits)
    /// and k = 400 / Faces, E = k · Hits · ((n + e)(s + 1) + 2 · flat) + k · Crits · (n + e)(s + 1), for part 0's n dice of
    /// s sides, the candidate's Exploit dice e and part 0's flat. Raw linear averages with no clamp and no ladder
    /// (ruling 6), so the target's resistances never change it; a crit the target's gear would downgrade (M1-17g-2 lead's
    /// call 7, <see cref="Armour.CritGuardOf"/>) is valued as a normal hit: its crit term is 0.
    /// </summary>
    internal static long ChoiceValue(
        RulesContext rules, GameState paid, UnitId user, AbilityDefinition ability, AttackMode mode, UnitId target, Ability candidate)
    {
        ArgumentNullException.ThrowIfNull(ability);
        var role = RoleOf(ability);
        var frame = FrameOf(rules, paid, user, ability, mode, target, role);
        // M1-17b lead's call 11: the same Pry source as Plan's, so the value Plan compares is the value reported here.
        var ac = AcOf(paid, user, target, frame.Verb);
        // M1-17f-2 lead's call 4: Plan's gear, so the post-gear mode is the one valued.
        var gear = GearOf(rules, paid, user, target, frame, role, ac);
        // M1-17g-2 lead's call 7: Plan's crit guard, so a guarded crit is valued as a normal hit.
        var guard = Armour.CritGuardOf(rules, paid, user, target);
        return Value(
            OptionOf(rules, paid, user, ability, target, frame, candidate, role, ac, gear is not null), frame.Source.Die,
            guard is not null);
    }

    // M1-17f-2 (AR 8.1 rule 6; lead's calls 3 and 4): the roll-mode cap's one gear effect, shared by Plan and ChoiceValue.
    // The fold is taken without and with one more disadvantage (Contests.AttackRollMode, the one owner of the fold pairs);
    // only when they differ would gear change the mode, and Armour.GearRollMode picks the effect.
    private static GearMode? GearOf(
        RulesContext rules, GameState paid, UnitId user, UnitId target, Frame frame, AttackRole role, AcAttack ac)
    {
        bool dis = frame.Strained || frame.RangedInMelee || frame.Source.ShortGrip;
        bool adv = frame.Lunge || frame.Forestroke;
        var from = Contests.AttackRollMode(rules, paid, user, target, dis, adv);
        return Contests.AttackRollMode(rules, paid, user, target, true, adv) == from ? null
            : Armour.GearRollMode(rules, paid, user, target, frame.Source, role, ac, from);
    }

    /// <summary>
    /// Whether a hostile is adjacent to <paramref name="user"/> for a ranged attack made in melee (W 9.2): some unit of
    /// another faction, above 0 HP, not incapacitated, at distance 1, that can see the user (<see cref="Sight.CanSee"/>).
    /// The W 21.2 test 10 exceptions with no M1 content stay deferred (RM:1336-1338).
    /// </summary>
    internal static bool HostileAdjacent(RulesContext rules, GameState s, UnitId user)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        var self = s.FindUnit(user) ?? throw new ArgumentException($"Unit {user.Value} is not in the state.", nameof(user));
        foreach (var h in s.Units)
        {
            if (h.Faction != self.Faction
                && h.Hp > 0
                && GridPos.Distance(h.Pos, self.Pos) == 1
                && !Conditions.Conditions.Incapacitated(rules, s, h.Id)
                && Sight.CanSee(s.Map, h.Pos, self.Pos))
            {
                return true;
            }
        }

        return false;
    }

    // The source at the target's distance and the flags every candidate shares.
    private static Frame FrameOf(
        RulesContext rules, GameState paid, UnitId user, AbilityDefinition ability, AttackMode mode, UnitId target, AttackRole role)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(paid);
        ArgumentNullException.ThrowIfNull(ability);
        var self = paid.FindUnit(user) ?? throw new ArgumentException($"Unit {user.Value} is not in the state.", nameof(user));
        var them = paid.FindUnit(target) ?? throw new ArgumentException($"Unit {target.Value} is not in the state.", nameof(target));
        // The paid budget already records this shot's Loading weapon (Task 14), so Loading was judged before the pay.
        var (error, found) = Source(rules, paid, user, ability, mode, GridPos.Distance(self.Pos, them.Pos), loading: false);
        if (error != CommandError.None || found is null)
        {
            throw new InvalidOperationException(
                $"The weapon attack {ability.Id} of unit {user.Value} on unit {target.Value} has no source ({error}); Targetable accepts first.");
        }

        var item = found.Item;
        bool trained = found.Kind switch
        {
            _ when found.Natural => true,
            AttackKind.Unarmed => true,
            AttackKind.Improvised => found.Haft && Training.IsTrained(rules, paid, user, Weapons.FamilyOf(rules, item!)),
            // M1-17d-2 lead's call 6: the shield's training, never the weapon seam. Not seam-aware (PartsOf's `entry is not
            // null ||` form): Ready refuses a seam unit's bash, so it never reaches here.
            AttackKind.Bash => Armour.IsShieldTrained(rules, paid, user),
            _ => Training.IsTrained(rules, paid, user, Weapons.FamilyOf(rules, item!)),
        };
        bool strained = found.Kind != AttackKind.Bash && item is not null && Weapons.IsStrained(rules, paid, user, item);
        // M1-17d-2 lead's call 7 (AR 7.1): a Strained shield turns the bash's verb off; the frame's Strained (W 10.1's
        // attack disadvantage) stays false for a bash.
        bool verbOff = found.Kind == AttackKind.Bash ? Armour.IsStrainedBy(rules, paid, user, item!) : strained;
        var verb = VerbOf(rules, paid, user, found, trained, verbOff, reaction: IsReaction(role));
        // M1-16e-2 lead's call 16 (W 18.4 Paired Throw): the off-hand Nick throw of a Paired Throw weapon is not made
        // ranged in melee; nor, for any weapon, in a turn that holds the mark of Nick's Empower line (M1-20e; VG 6.6). A
        // main-hand throw, and an off-hand throw Nick does not apply to, keep W 9.2's disadvantage.
        bool pairedThrow = role == AttackRole.OffHand
            && found.Kind == AttackKind.Throw
            && NickApplies(rules, paid, user)
            && (PairedThrowFor(rules, item, verb) || GameState.EmpowerMarked(paid, user, VerbIds.Nick));
        bool rangedInMelee = found.Kind is AttackKind.Throw or AttackKind.Launcher
            && !item!.Weapon!.PointBlank
            && !pairedThrow
            && HostileAdjacent(rules, paid, user);
        return new Frame(
            found, trained, strained, rangedInMelee, verb, AimOf(rules, paid, user, verb, item),
            LungeOf(rules, paid, user, target, verb, item, self.Pos, them.Pos), ForestrokeOf(rules, paid, found, role));
    }

    // M1-16e-3 lead's call 21 (owner answer 26): Forestroke is on when the role is not Cleave, the source is the item used
    // as a weapon (lead's call 12: kind melee, reach, throw or launcher, no monster profile; an improvised blow, the haft
    // included, gets none), its instance holds PropertyRules.ForestrokeId and that pool's ItemPools.Current is at least 1.
    // Not on the verb gate (W 10.2): it works untrained or Strained. Resolution.RecordAttackFacts spends it.
    private static bool ForestrokeOf(RulesContext rules, GameState paid, AttackSource source, AttackRole role) =>
        role != AttackRole.Cleave
        && source.Profile is null
        && source.Kind is AttackKind.Melee or AttackKind.Reach or AttackKind.Throw or AttackKind.Launcher
        && source.Instance is { } id
        && Inventory.Find(paid, id) is { } item
        && ItemPools.Current(rules, paid, item, PropertyRules.ForestrokeId) is >= 1;

    // M1-16c-2 Task 9 (W 6.3, W 7.1 :666-668, W 7.6 :983-986; owner answer 5; lead's call 14): Aim is on when the verb is
    // verb.aim, read on the wielder's own turn when ownTurnOnly (the opener counts, Turns.OwnTurn), and the attack is the
    // first one declared this turn (TurnBudget.AttacksDeclared 0; a shove is no attack, lead's call 8) before the wielder
    // has moved more than AimMaxMovedFor the attack's item squares (M1-16e-1 lead's call 20: Settled Aim).
    private static bool AimOf(RulesContext rules, GameState paid, UnitId user, VerbDefinition? verb, ItemDefinition? item)
    {
        if (verb is null || !IsVerb(verb, VerbIds.Aim)
            || (verb.OwnTurnOnly && !Turns.OwnTurn(paid, user)))
        {
            return false;
        }

        var budget = paid.FindUnit(user)!.Budget;
        return budget.AttacksDeclared == 0 && budget.SquaresMoved <= AimMaxMovedFor(rules, item, verb);
    }

    // M1-16c-2 Task 9 (W 7.1 :666-668, W 7.2 rule 3, W 7.6 :987-992; owner answer 5; lead's call 14): Lunge is on when the
    // verb is verb.lunge, read on the wielder's own turn when ownTurnOnly, while the wielder holds the turn (so never as
    // the opener), after it has moved at least LungeMinMovedFor the attack's item squares (M1-16e-1 lead's call 20: Quick
    // Lunge), on a target at distance 1 that is in neither CombatState.TurnStartAdjacent nor CombatState.LungeUsed.
    private static bool LungeOf(
        RulesContext rules, GameState paid, UnitId user, UnitId target, VerbDefinition? verb, ItemDefinition? item, GridPos at,
        GridPos targetAt)
    {
        if (verb is null || !IsVerb(verb, VerbIds.Lunge)
            || (verb.OwnTurnOnly && !Turns.OwnTurn(paid, user))
            || paid.Combat is not { } c || !c.HoldsTurn(user))
        {
            return false;
        }

        return paid.FindUnit(user)!.Budget.SquaresMoved >= LungeMinMovedFor(rules, item, verb)
            && GridPos.Distance(at, targetAt) == 1
            && !c.TurnStartAdjacent.Contains(target)
            && !c.LungeUsed.Contains(target);
    }

    // The mode whose abilities an attack of this source may roll: an improvised blow (the haft included) is Strength.
    private static AttackMode CandidateMode(AttackSource source) =>
        source.Kind == AttackKind.Improvised ? AttackMode.Improvised : source.Input;

    // One candidate: its setup (Strained, ranged in melee, Short Grip's thrust or the plan's gear effect, `gear`, as one
    // extra disadvantage; M1-16e-2 lead's call 17, M1-17f-2 lead's call 4), part 0's flat and Exploit dice, which read the
    // post-gear mode.
    // A Cleave candidate (role Cleave) has the flat min(0, Strength) and no Exploit (M1-16c-2 Task 10). The off-hand flat
    // is keyed on role OffHand, not on the hand (M1-16d-1 lead's call 7). `ac` is the plan's one Pry source (M1-17b lead's
    // call 11): every caller passes AcOf of the frame's verb.
    private static Option OptionOf(
        RulesContext rules, GameState paid, UnitId user, AbilityDefinition ability, UnitId target, Frame frame, Ability candidate,
        AttackRole role, AcAttack ac, bool gear)
    {
        var source = frame.Source;
        var setup = Contests.PrepareAttack(
            rules, paid, user, target, new AttackSpec(candidate, frame.Trained),
            frame.Strained || frame.RangedInMelee || source.ShortGrip || gear, frame.Lunge || frame.Forestroke, ac);
        int level = paid.FindUnit(user)!.Stats.Level;
        int strength = checked((int)Effects.Effects.Number(rules, paid, user, StatIds.Number(Ability.Strength)));
        if (role == AttackRole.Cleave)
        {
            return new Option(candidate, setup, Math.Min(0, strength), 0);
        }

        int flat = (source.Kind, candidate) switch
        {
            _ when source.Profile is { } profile => checked(profile.Flat
                + (source.Kind == AttackKind.Launcher && candidate == Ability.Dexterity ? rules.Weapons.PrecisionAt(level) : 0)),
            _ when role == AttackRole.OffHand => source.Kind == AttackKind.Launcher ? 0 : Math.Min(0, strength),
            (AttackKind.Unarmed, _) => checked(Weapons.Unarmed.Base + strength),
            (AttackKind.Launcher, Ability.Dexterity) => rules.Weapons.PrecisionAt(level),
            (_, Ability.Dexterity) => Math.Min(0, strength),
            _ => strength,
        };

        bool exploit = source.Kind is AttackKind.Melee or AttackKind.Reach or AttackKind.Throw or AttackKind.Launcher
            && !ability.Id.StartsWith(MonsterWeapons.NaturalPrefix, StringComparison.Ordinal)
            && candidate == Ability.Dexterity
            && (setup.Mode == RollMode.Advantage || frame.Aim)
            && !Spent(paid, user, TurnKeys.Exploit);
        return new Option(candidate, setup, flat, exploit ? rules.Weapons.ExploitDiceAt(level) : 0);
    }

    /// <summary>
    /// Topple's save (M1-16c-2 Task 6; W 7.1 :661, W 7.5 step 9, W 19 :1943-1945; lead's call 12): the target's Fortitude
    /// save against <paramref name="user"/>'s <c>abilityDifficulty</c> on <paramref name="s"/>, when Topple would be
    /// attempted on <paramref name="target"/> after <paramref name="plan"/>'s hit; else null. It would when the plan's verb
    /// is <see cref="VerbIds.Topple"/> (on, and not declined: <see cref="Plan"/>), the target is present (it survived
    /// step 8), is not Prone, holds no live <see cref="RoundKeys.Topple"/> round mark (from any attacker: once per round
    /// per target; asked only of a verb that shares Topple's count, <see cref="VerbDefinition.SharesToppleCount"/>, VG 6.4
    /// rule 6) and its save slot is free: <paramref name="reserved"/> is true when a taken charge with a <c>resolve</c>
    /// holds it (M1-16e-3 lead's call 14; W:905-910), and the preview, the decline path, never passes it. No own-turn gate
    /// here: Topple is off on reactions through <see cref="VerbOf"/>. A target whose Sure-Footed is on saves with advantage
    /// (<see cref="Armour.SaveAdvantageAgainst"/>, M1-17f-1 lead's call 20); with Topple's Empower line acting
    /// (<see cref="AttackPlan.Empowered"/>, M1-20e) the save has disadvantage, and the two cancel. An
    /// <c>autoFail.fortitude</c> target still gets the setup; the caller reads the auto-fail. The preview (on the paid
    /// state), resolution (after step 8) and <see cref="FreeShove.Options"/> (on the step-7 state, before the damage) read it.
    /// </summary>
    internal static ContestSetup? ToppleSave(
        RulesContext rules, GameState s, UnitId user, UnitId target, AttackPlan plan, bool reserved = false)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(plan);
        if (plan.Verb is not { } verb || !string.Equals(verb.Id, VerbIds.Topple, StringComparison.Ordinal)
            || s.FindUnit(target) is null || CoreConditions.HoldsProne(s, target)
            || (verb.SharesToppleCount && GameState.RoundMarked(s, target, RoundKeys.Topple)) || !SaveSlotFree(reserved))
        {
            return null;
        }

        long difficulty = Effects.Effects.Number(rules, s, user, "abilityDifficulty");
        return Contests.PrepareSave(
            rules, s, target, Save.Fortitude, difficulty, Armour.SaveAdvantageAgainst(rules, s, target, CoreConditions.ProneId),
            extraDisadvantage: IsVerb(plan.Empowered?.Verb, VerbIds.Topple));
    }

    /// <summary>
    /// The squares Push moves its target (W 7.1 :659): 1, or the attack's item's <c>pushSquares</c> while Push is on
    /// (Heavy Push, M1-16e-2): <see cref="PushSquaresFor"/> of the plan's source item and verb. Push's Empower line gives its
    /// own figure, and the larger of the two counts, never their sum (M1-20e): both say how far the one push goes.
    /// </summary>
    internal static int PushSquares(RulesContext rules, AttackPlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        int squares = PushSquaresFor(rules, plan.Source.Item, plan.Verb);
        return plan.Empowered is { } line && IsVerb(line.Verb, VerbIds.Push) ? Math.Max(squares, line.PushSquares) : squares;
    }

    /// <summary>
    /// W 7.5 step 10's forced-movement parts with where Push's part is (M1-16e-3 lead's call 13; Critic S10): see
    /// <see cref="WeaponAttack.StepTenOf"/>. <see cref="PushPart"/> is Push's verb part's index in <see cref="Parts"/>
    /// (null when the part is absent); <see cref="ChargeParts"/> are the ascending indices of the charge's parts (empty
    /// without a charge; not contiguous, as the order interleaves the record's parts). The square a free Shove adds
    /// (M1-21d) is in <see cref="Parts"/> alone: neither of the other two names it.
    /// </summary>
    internal sealed record StepTen(ImmutableArray<ForcedPart> Parts, int? PushPart, ImmutableArray<int> ChargeParts);

    /// <summary>
    /// The forced-movement parts of <paramref name="ability"/>'s hit on <paramref name="target"/> at W 7.5 step 10, as
    /// <see cref="StepTenOf"/> gives them; kept for callers that want the parts alone.
    /// </summary>
    internal static ImmutableArray<ForcedPart> StepTenParts(
        RulesContext rules, GameState s, UnitId user, UnitId target, AbilityDefinition ability, AttackPlan plan) =>
        StepTenOf(rules, s, user, target, ability, plan).Parts;

    /// <summary>
    /// The forced-movement parts of <paramref name="ability"/>'s hit on <paramref name="target"/> at W 7.5 step 10
    /// (M1-16c-2 Task 7; W 7.1 :659, W 7.2 rule 4; lead's calls 13 and 15), with Push's index. With neither a
    /// <paramref name="charge"/> nor <paramref name="farther"/> the record's own parts come as stated, then Push's verb
    /// part. With a charge the order is W 7.2's (:702-705): the record's non-verb parts, the charge's non-verb parts, the
    /// record's verb parts, the charge's verb parts, then Push's verb part. A charge's part marked
    /// <see cref="ForcedPart.TechniquePush"/> (M1-20d; VG 6.5, Press: "normal size limit") is left out when the target is
    /// more than one size larger than <paramref name="user"/> (<see cref="AbilityUse.TooLarge"/>); any other part of a
    /// charge has no limit. With a <paramref name="move"/> (M1-21c; VG 7.6, Pivot) each such marked part is that move
    /// instead, still marked: a pull of the part's own squares,
    /// or a shift of <see cref="TechniqueMove.ShiftSquares"/>. Push's part, a push of <see cref="PushSquares"/> verb-sourced
    /// as the verb's <c>verbSourcedMove</c> says, is there when the plan's verb is <see cref="VerbIds.Push"/> (on, and not declined:
    /// <see cref="Plan"/>) and the target is no more than one size larger than <paramref name="user"/>
    /// (<see cref="AbilityUse.TooLarge"/>), and a <paramref name="move"/> declines it: a shift and a push cannot combine, and
    /// a push and a pull cancel. With <paramref name="farther"/> (M1-21d; VG 6.4 rule 6, VG 7.6, Drive Through) a push of 1 that
    /// is not verb-sourced comes after every other such part and before every verb-sourced one, with a charge or without: the
    /// cut to 3 takes a verb's push first, and the move collides. It is no part of the charge.
    /// The verb-moved drop and the cut to 3 are the plan's
    /// (<see cref="Resolution.ForcedPlanOf(RulesContext, GameState, UnitId, ImmutableArray{ForcedPart}, UnitId, Nullable{GridPos})"/>).
    /// On a Receive with Receive's Empower line acting (M1-20e) the line's push comes last instead; it raises no
    /// <see cref="VerbFired"/>, as a Receive raises none, and has no size limit, since its text states none.
    /// Resolution reads it after step 9; the preview on the paid state, and <see cref="PushChoice.Options"/> and
    /// <see cref="FreeShove.Options"/> on the step-7 state (all three assuming the target survives step 8).
    /// </summary>
    internal static StepTen StepTenOf(
        RulesContext rules, GameState s, UnitId user, UnitId target, AbilityDefinition ability, AttackPlan plan,
        AbilityDefinition? charge = null, TechniqueMove? move = null, bool farther = false)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(ability);
        ArgumentNullException.ThrowIfNull(plan);
        ImmutableArray<ForcedPart> record = ability.ForcedMovement.IsDefault ? [] : ability.ForcedMovement;
        ImmutableArray<ForcedPart> parts = record;
        var chargeParts = ImmutableArray<int>.Empty;
        bool tooLarge = s.FindUnit(user) is { } wielder && s.FindUnit(target) is { } moved
            && AbilityUse.TooLarge(wielder.Size, moved.Size);
        ImmutableArray<ForcedPart> own = charge is null || charge.ForcedMovement.IsDefault ? []
            : tooLarge ? charge.ForcedMovement.RemoveAll(part => part.TechniquePush)
            : charge.ForcedMovement;
        if (move is not null)
        {
            own = [.. own.Select(part => !part.TechniquePush ? part : part with
            {
                Kind = move.Kind, Squares = move.Kind == ForcedKind.Shift ? TechniqueMove.ShiftSquares : part.Squares,
            })];
        }

        if (!own.IsEmpty || farther)
        {
            var builder = ImmutableArray.CreateBuilder<ForcedPart>();
            var marks = ImmutableArray.CreateBuilder<int>();
            foreach (var part in record)
            {
                if (!part.VerbSourced)
                {
                    builder.Add(part);
                }
            }

            foreach (var part in own)
            {
                if (!part.VerbSourced)
                {
                    marks.Add(builder.Count);
                    builder.Add(part);
                }
            }

            if (farther)
            {
                builder.Add(new ForcedPart(ForcedKind.Push, 1, VerbSourced: false));
            }

            foreach (var part in record)
            {
                if (part.VerbSourced)
                {
                    builder.Add(part);
                }
            }

            foreach (var part in own)
            {
                if (part.VerbSourced)
                {
                    marks.Add(builder.Count);
                    builder.Add(part);
                }
            }

            parts = builder.ToImmutable();
            chargeParts = marks.ToImmutable();
        }

        // Receive's Empower line (M1-20e; VG 6.6): the entrant is pushed, verb-sourced, whatever its size.
        if (plan.Role == AttackRole.Receive && plan.Empowered is { } line && IsVerb(line.Verb, VerbIds.Receive))
        {
            return new StepTen(parts.Add(new ForcedPart(ForcedKind.Push, line.PushSquares, VerbSourced: true)), null, chargeParts);
        }

        if (plan.Verb is not { } verb || !string.Equals(verb.Id, VerbIds.Push, StringComparison.Ordinal)
            || s.FindUnit(user) is null || s.FindUnit(target) is null || tooLarge || move is not null)
        {
            return new StepTen(parts, null, chargeParts);
        }

        return new StepTen(
            parts.Add(new ForcedPart(ForcedKind.Push, PushSquares(rules, plan), VerbSourced: verb.VerbSourcedMove)),
            parts.Length,
            chargeParts);
    }

    /// <summary>
    /// Whether Push's verb part of <paramref name="stepTen"/> contributes to <paramref name="forced"/>, their step-10
    /// plan: the part is there (<see cref="StepTen.PushPart"/>, wherever it sits among a charge's parts) and keeps at
    /// least 1 square after the verb-moved drop and the cut to 3 (<see cref="ForcedMovement.Contributes"/>). Only then
    /// does the hit raise Push's <see cref="VerbFired"/> or show its preview line (lead's call 13).
    /// </summary>
    internal static bool PushContributes(StepTen stepTen, ForcedPlan? forced)
    {
        ArgumentNullException.ThrowIfNull(stepTen);
        return forced is not null && stepTen.PushPart is { } i && ForcedMovement.Contributes(forced, stepTen.Parts, i);
    }

    /// <summary>
    /// The damage parts the taken <c>onHit</c> <paramref name="charge"/> adds to a hit of <paramref name="plan"/> at W 7.5
    /// step 8 (M1-20d; VG 6.5, Hew), in the record's order: a part of the weapon's type (<see cref="DamagePart.FromWeapon"/>)
    /// takes the type of the plan's part 0, which is a weapon's, an unarmed strike's or a natural attack's alike; any other
    /// part comes as stated. Empty when the charge has none.
    /// </summary>
    internal static ImmutableArray<DamagePart> ChargeDamage(AttackPlan plan, AbilityDefinition charge)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(charge);
        if (charge.Damage.IsDefaultOrEmpty)
        {
            return [];
        }

        var parts = ImmutableArray.CreateBuilder<DamagePart>(charge.Damage.Length);
        foreach (var part in charge.Damage)
        {
            parts.Add(part.FromWeapon ? part with { Type = plan.Source.Type, FromWeapon = false } : part);
        }

        return parts.MoveToImmutable();
    }

    /// <summary>
    /// Whether the <c>onHit</c> <paramref name="charge"/> would predictably do nothing on <paramref name="ability"/>'s hit
    /// on <paramref name="target"/> (M1-16e-3 lead's call 11; 16d-2 call 14's pattern): it has no effects and no resolve,
    /// the target is immune to every damage part it has (<see cref="ChargeDamage"/>; M1-20d; a part that is not immune deals at
    /// least 1), and none of its forced parts contributes (<see cref="ForcedMovement.Contributes"/>) to the step-10 plan of
    /// <see cref="StepTenOf"/> with it, planned on <paramref name="s"/> (the step-7 state; steps 8-9 move nobody, so only a
    /// kill makes the prediction wrong, and a kill stays paid). No plan counts as void. Such a charge is not offered.
    /// A class's Empower (<see cref="RulesContext.IsEmpower"/>; M1-20e) is not void when its line acts
    /// (<see cref="EmpowerRules.On"/>), whatever its record has of its own.
    /// Pure; draws nothing.
    /// </summary>
    internal static bool ChargeVoid(
        RulesContext rules, GameState s, UnitId user, UnitId target, AbilityDefinition ability, AttackPlan plan,
        AbilityDefinition charge)
    {
        ArgumentNullException.ThrowIfNull(charge);
        if (!charge.Effects.IsDefaultOrEmpty || charge.Resolve is not null
            || EmpowerRules.On(rules, s, user, target, ability, plan, charge).Empowered is not null)
        {
            return false;
        }

        foreach (var part in ChargeDamage(plan, charge))
        {
            if (Dungeon.Core.Damage.Damage.StepFor(rules, s, target, part) != LadderStep.Immune)
            {
                return false;
            }
        }

        var stepTen = StepTenOf(rules, s, user, target, ability, plan, charge);
        if (Resolution.ForcedPlanOf(rules, s, user, stepTen.Parts, target) is not { } forced)
        {
            return true;
        }

        foreach (int i in stepTen.ChargeParts)
        {
            if (ForcedMovement.Contributes(forced, stepTen.Parts, i))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Cleave's second target (M1-16c-2 Task 10; W 7.6 :969-972; owner answer 3; lead's call 7): the first unit, walking
    /// <see cref="Areas.BurstSquares"/>(1, <paramref name="anchor"/>) less the anchor in row-major order, that is not
    /// <paramref name="primary"/>, is of another faction than <paramref name="user"/>, does not hold <c>cond.hidden</c>,
    /// is seen from the user's square (<see cref="Sight.CanSee"/>), is in reach of <paramref name="ability"/>'s melee
    /// attack (<see cref="Source"/> at its distance gives <see cref="CommandError.None"/>) and is
    /// <see cref="Skewer.SecondaryEligible"/>. The anchor is the primary's square after W 7.5 step 10, or the square it
    /// fell on (owner answer 4). Wide Cleave b1 (M1-16e-2 lead's call 11; W 18.4) adds a second ring: when
    /// <see cref="WideCleaveFor"/> <paramref name="item"/> and <paramref name="verb"/> (the attack plan's source item and
    /// verb), and the anchor ring gives none, the first unit walking <see cref="Areas.BurstSquares"/>(1, the wielder's
    /// square) less that square in row-major order, with the same filters. So the anchor's ring comes first, then the
    /// wielder's, each row-major, the first match taken; reach still goes through <see cref="Source"/>, so Long Haft
    /// composes. <paramref name="empowered"/> gives the wielder's ring to any weapon: Cleave's Empower line (M1-20e; VG 6.6, "any
    /// hostile adjacent to you"). Null when neither ring gives one. The preview (on the paid state, at the step-10 landing) and resolution
    /// (after the landing) both read it. Draws nothing.
    /// </summary>
    internal static UnitId? CleaveCandidate(
        RulesContext rules, GameState s, UnitId user, AbilityDefinition ability, UnitId primary, GridPos anchor,
        ItemDefinition? item, VerbDefinition? verb, bool empowered = false)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(ability);
        var wielder = s.FindUnit(user) ?? throw new ArgumentException($"Unit {user.Value} is not in the state.", nameof(user));
        return RingCandidate(rules, s, wielder, ability, primary, anchor)
            ?? (empowered || WideCleaveFor(rules, item, verb) ? RingCandidate(rules, s, wielder, ability, primary, wielder.Pos) : null);
    }

    /// <summary>
    /// The second target of <paramref name="plan"/>'s hit at W 7.5 step 12, from the primary's square <paramref name="anchor"/>:
    /// a Skewer's (<see cref="Skewer.SecondOf"/>), a Cleave's (<see cref="CleaveCandidate"/>), or null: the verb is neither, its
    /// key is spent this turn, or nobody stands there. The Empower line of the plan counts. Resolution's steps 12 and
    /// <see cref="EmpowerRules.On"/> both read it. Pure; draws nothing.
    /// </summary>
    internal static UnitId? SecondOf(
        RulesContext rules, GameState s, UnitId user, UnitId target, AbilityDefinition ability, AttackPlan plan, GridPos anchor)
    {
        ArgumentNullException.ThrowIfNull(plan);
        return plan.Verb is not { } verb || Spent(s, user, verb.Id) ? null
            : IsVerb(verb, TurnKeys.Skewer) ? Skewer.SecondOf(rules, s, user, anchor, SkewerAllySkips(rules, plan))
            : IsVerb(verb, TurnKeys.Cleave) ? CleaveCandidate(
                rules, s, user, ability, target, anchor, plan.Source.Item, verb, empowered: plan.Empowered is not null)
            : null;
    }

    // The first Cleave candidate around centre, row-major, centre excluded, by CleaveCandidate's filters.
    private static UnitId? RingCandidate(
        RulesContext rules, GameState s, Unit wielder, AbilityDefinition ability, UnitId primary, GridPos centre)
    {
        foreach (var square in Areas.BurstSquares(1, centre))
        {
            if (square == centre || s.UnitAt(square) is not { } unit || unit.Id == primary || unit.Faction == wielder.Faction
                || CoreConditions.HoldsHidden(s, unit.Id) || !Sight.CanSee(s.Map, wielder.Pos, square)
                || Source(rules, s, wielder.Id, ability, AttackMode.Melee, GridPos.Distance(wielder.Pos, square), loading: false).Error != CommandError.None
                || !Skewer.SecondaryEligible(s, unit.Id))
            {
                continue;
            }

            return unit.Id;
        }

        return null;
    }

    // The target's rider save slot (W 7.2): free unless `reserved`, a taken charge with a resolve holding it for its
    // step-11 save (M1-16e-3 lead's call 14; W:905-910: Thunderous gives up the hit's Topple). M2's rider saves fill it too.
    private static bool SaveSlotFree(bool reserved) => !reserved;

    // Whether the user's LastUsed holds key at the current turn id (W 20.3; plan call 14; W 7.2 rule 10).
    internal static bool Spent(GameState s, UnitId user, string key)
    {
        foreach (var use in s.FindUnit(user)!.LastUsed)
        {
            if (string.Equals(use.Key, key, StringComparison.Ordinal) && use.TurnId == s.TurnId)
            {
                return true;
            }
        }

        return false;
    }

    // E of ChoiceValue, scaled to 400 faces; a guarded crit's term is 0 (M1-17g-2 lead's call 7).
    private static long Value(Option option, WeaponDice die, bool guarded)
    {
        var (hits, crits, faces) = AbilityUse.AttackFaces(option.Setup);
        long k = IntMath.FloorDiv(ChoiceFaces, faces);
        long critExtraX2 = checked((long)(die.Count + option.ExploitDice) * (die.Sides + 1));
        long avgHitX2 = checked(critExtraX2 + (2L * option.Flat));
        return checked((k * hits * avgHitX2) + (guarded ? 0 : checked(k * crits * critExtraX2)));
    }
}
