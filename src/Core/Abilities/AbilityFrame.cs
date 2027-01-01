using System.Collections.Immutable;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;

namespace Dungeon.Core.AbilityModel;

/// <summary>
/// What a hit's <c>onHit</c> ability was taken with (M1-21c; VG 6.7): <see cref="Paid"/>, its own cost;
/// <see cref="Momentum"/>, the user's Momentum in place of it; <see cref="PractisedHand"/>, the once-per-round use of the
/// feature Practised Hand in place of it (M1-21e; VG 8.1). Written by name.
/// </summary>
public enum ChargePayer { Paid, Momentum, PractisedHand }

/// <summary>
/// An ability use suspended on an "ask me" reaction (M1-11 plan call 12; AB 7.3, 14.3), held in
/// <see cref="GameState.Resolution"/> while a <see cref="DecisionKind.Reaction"/> decision is pending, or a weapon attack
/// suspended on its step-7 <c>onHit</c> choice while a <see cref="DecisionKind.OnHit"/> decision is pending (M1-16b-2
/// plan call 17), or on what a talent makes of the choice taken while a <see cref="DecisionKind.OnHitTalent"/> decision is
/// (M1-21c).
/// <see cref="User"/> used <see cref="AbilityId"/> on <see cref="Target"/>; the cost is paid and <see cref="Locked"/> holds
/// the targets in unit order. <see cref="Index"/> is the current target, <c>Locked[Index]</c>, whose reaction window
/// <see cref="Window"/> is open (an attack roll's or an own save's, M1-17e; null for an OnHit frame, which opens no window): its d20 is drawn (<see cref="Roll"/>) and <see cref="Setup"/> is the contest it meets.
/// <see cref="Candidate"/> is the ability id of the ward being asked; declining moves on to the next candidate after it
/// in the window's tiers (M1-17e Task 1: the resume cursor is derived from the candidate's pool, so the frame needs no
/// tier field). On a weapon attack's frame it may instead be <c>"verb.parry"</c> (M1-16d-1 lead's call 2), the
/// reactor's Parry, which comes first; declining it walks the tier-1 wards from their start. <see cref="SaveDifficulty"/> is the save DC captured when the targets locked, null for an attack.
/// <see cref="Held"/> holds the events of the suspended command(s) that can fire triggers (M1-12a plan call 12; review
/// finding C1): nothing is dispatched while the use is suspended, and the command that completes it dispatches them
/// first, then its own. <c>Resolution</c> creates it empty and <c>frame with { Candidate = … }</c> keeps it; the engine
/// fills it (<c>Engine.Dispatchable</c>). The record compares <see cref="Locked"/> and <see cref="Held"/> by reference;
/// compare frames by their saves.
/// <see cref="Harmful"/> (M1-13b plan call 10) records that the use was already harmful when it suspended
/// (<c>Resolution.IsHarmful</c> over its events so far, or carried from an earlier suspension of the same use), so the
/// Hidden end on the resumed path sees harm done before the suspension that is not held. <c>frame with { … }</c> keeps it.
/// <para>
/// A weapon attack's frame (M1-16b-2 Task 15; plan calls 7, 17 and 21) also holds its <see cref="Mode"/> input, the
/// <see cref="Weapon"/> it is made with, its roll <see cref="AttackAbility"/> (the chosen or declared ability, which the
/// resume pins) and the <see cref="Aim"/> bit (the plan's, M1-16c-2 Task 9; the resume checks it). For a Reaction frame, <see cref="Setup"/> is the setup before
/// the window; an OnHit frame (Task 16) has a null <see cref="Window"/>, holds the setup after the window, which with
/// <see cref="Roll"/> hit, and asks <see cref="User"/> about the <c>onHit</c> ability <see cref="Candidate"/>. <see cref="Weapon"/> is always a held instance: the active set's instance in the attack's hand, the off hand for
/// <c>act.offhand</c> and the main hand otherwise (M1-16c-2 Task 12; <c>WeaponAttack.HandOf</c> reads it from
/// <see cref="AbilityId"/>, so the frame needs no hand field; a thrown weapon stays with the thrower), or null for an
/// unarmed or profile attack. A frame of any other ability holds null, null, null and
/// false.
/// </para>
/// <para>
/// M1-16c-2 adds three weapon-frame fields. <see cref="DeclineVerb"/> is the use's verb opt-out (lead's call 6), so a
/// resume plans as the command did. <see cref="Secondary"/> is a Cleave follow-up's second target (lead's call 7), and
/// <c>Locked[Index]</c> stays the primary: on a reaction frame it is the asked reactor, and on an OnHit frame (M1-20d) the
/// unit the Cleave hit, <see cref="User"/> being asked about a charge of its own on that hit. <see cref="PrimaryExploit"/>
/// is the primary's Exploit dice, which the resumed Cleave still raises (0 without a secondary). A frame of any other
/// ability holds false, null and 0.
/// </para>
/// <para>
/// A frame that asks a hit's second question (M1-21c; <see cref="DecisionKind.OnHitTalent"/>) is an on-hit frame whose
/// <see cref="Candidate"/> is the talent asked about, <see cref="Taken"/> the <c>onHit</c> ability the hit has already taken
/// and <see cref="Payer"/> what it was taken with, so that the resume pays nothing for it; a talent's turn allowance
/// is spent only when its Shove is made (M1-21d). Any other frame holds null and null.
/// </para>
/// </summary>
public sealed record AbilityFrame(
    UnitId User,
    string AbilityId,
    AbilityTarget Target,
    ImmutableArray<UnitId> Locked,
    int Index,
    ReactionTrigger? Window,
    ContestSetup Setup,
    D20Roll Roll,
    string Candidate,
    long? SaveDifficulty,
    ImmutableArray<GameEvent> Held,
    bool Harmful,
    AttackMode? Mode = null,
    int? Weapon = null,
    Ability? AttackAbility = null,
    bool Aim = false,
    bool DeclineVerb = false,
    UnitId? Secondary = null,
    int PrimaryExploit = 0,
    string? Taken = null,
    ChargePayer? Payer = null);
